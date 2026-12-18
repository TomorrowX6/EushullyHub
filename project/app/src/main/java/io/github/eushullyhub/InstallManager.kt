package io.github.eushullyhub

import android.app.Activity
import android.app.Dialog
import android.content.Context
import android.content.res.ColorStateList
import android.net.Uri
import android.os.Handler
import android.os.Looper
import android.os.StatFs
import android.os.SystemClock
import android.provider.DocumentsContract
import android.view.View
import android.widget.Button
import android.widget.ProgressBar
import android.widget.TextView
import android.widget.Toast
import java.io.BufferedOutputStream
import java.io.File
import java.io.FileOutputStream
import java.io.IOException
import java.util.ArrayDeque
import java.util.Locale
import java.util.concurrent.CopyOnWriteArraySet
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

sealed class InstallState {
    object Idle : InstallState()
    data class Installing(
        val targetGameId: String?,
        val title: String,
        val text: String,
        val permille: Int?,
        val cancellable: Boolean,
        val resumable: Boolean,
        val backgrounded: Boolean
    ) : InstallState()
    data class Succeeded(val targetGameId: String?, val message: String) : InstallState()
    data class Failed(val targetGameId: String?, val errorMessage: String, val passwordProtected: Boolean = false) : InstallState()
    data class Cancelled(val targetGameId: String?, val paused: Boolean) : InstallState()
}

/**
 * Singleton background installer coordinating OnlineInstaller, ArchiveExtractor,
 * InstallForegroundService notifications, LauncherActivity's banner, and GameHubActivity's
 * AliceHub-styled progress_dialog.xml dialog.
 */
object InstallManager {
    private val executor = Executors.newSingleThreadExecutor()
    private val mainHandler = Handler(Looper.getMainLooper())
    private val listeners = CopyOnWriteArraySet<(InstallState) -> Unit>()
    private val stateLock = Any()

    @Volatile
    var state: InstallState = InstallState.Idle
        private set

    private var activePaused: AtomicBoolean? = null
    private var activeCancelled: AtomicBoolean? = null

    fun addListener(listener: (InstallState) -> Unit) {
        listeners.add(listener)
    }

    fun removeListener(listener: (InstallState) -> Unit) {
        listeners.remove(listener)
    }

    fun isInstalling(): Boolean = state is InstallState.Installing

    fun isInstallingForGame(gameId: String): Boolean {
        val st = state as? InstallState.Installing ?: return false
        return st.targetGameId == gameId
    }

    fun activeGameId(): String? = (state as? InstallState.Installing)?.targetGameId

    fun moveToBackground(context: Context) {
        val updated = synchronized(stateLock) {
            val cur = state as? InstallState.Installing ?: return
            if (cur.backgrounded) return
            cur.copy(backgrounded = true).also { state = it }
        }
        notifyListeners(updated)
        Toast.makeText(context, R.string.install_background_toast, Toast.LENGTH_SHORT).show()
    }

    fun restoreDialog() {
        val updated = synchronized(stateLock) {
            val cur = state as? InstallState.Installing ?: return
            if (!cur.backgrounded) return
            cur.copy(backgrounded = false).also { state = it }
        }
        notifyListeners(updated)
    }

    fun pauseCurrent() {
        activePaused?.set(true)
    }

    fun cancelCurrent() {
        activeCancelled?.set(true)
    }

    fun consumeTerminalState() {
        val changed = synchronized(stateLock) {
            if (state !is InstallState.Installing && state != InstallState.Idle) {
                state = InstallState.Idle
                true
            } else {
                false
            }
        }
        if (changed) {
            notifyListeners(InstallState.Idle)
        }
    }

    private fun tryBeginInstalling(initial: InstallState.Installing): Boolean {
        val started = synchronized(stateLock) {
            if (state is InstallState.Installing) {
                false
            } else {
                state = initial
                true
            }
        }
        if (started) {
            notifyListeners(initial)
        }
        return started
    }

    private fun updateInstallingProgress(update: (InstallState.Installing) -> InstallState.Installing) {
        val updated = synchronized(stateLock) {
            val cur = state as? InstallState.Installing ?: return
            update(cur).copy(backgrounded = cur.backgrounded).also { state = it }
        }
        notifyListeners(updated)
    }

    private fun transitionToTerminal(next: InstallState): Boolean {
        val wasBackgrounded = synchronized(stateLock) {
            val bg = (state as? InstallState.Installing)?.backgrounded == true
            state = next
            bg
        }
        notifyListeners(next)
        return wasBackgrounded
    }

    private fun ensureNotStuckInstalling(appCtx: Context, targetGameId: String?) {
        val fallbackErr = "Install failed"
        val stuckBg = synchronized(stateLock) {
            val cur = state as? InstallState.Installing ?: return
            state = InstallState.Failed(targetGameId ?: cur.targetGameId, fallbackErr)
            cur.backgrounded
        }
        runCatching {
            InstallForegroundService.finishSessionFailed(
                appCtx,
                fallbackErr,
                postResultNotification = stuckBg || listeners.isEmpty()
            )
        }
        notifyListeners(state)
    }

    fun startOnlineInstall(context: Context, gameId: String) {
        if (state is InstallState.Installing) return
        val appCtx = context.applicationContext
        val lctx = AppSettings.wrapThemeContext(appCtx)
        if (GameCatalog.isGameProcessRunning(appCtx) && AppSettings.getRunningGameId(appCtx) == gameId) {
            mainHandler.post {
                Toast.makeText(
                    lctx,
                    GamepadBridge.tr(
                        lctx,
                        "该游戏正在后台运行，请先退出游戏后再重新安装",
                        "このゲームは実行中です。再インストール前にゲームを終了してください",
                        "This game is currently running. Please exit the game before reinstalling."
                    ),
                    Toast.LENGTH_LONG
                ).show()
            }
            return
        }
        val desc = GameCatalog.descriptorFor(lctx, gameId)
        val title = "${lctx.getString(R.string.notif_title_base_online)} · ${desc.localizedTitle(lctx)}"
        val initialText = lctx.getString(R.string.online_fetching_manifest)

        val paused = AtomicBoolean(false)
        val cancelled = AtomicBoolean(false)
        val initialState = InstallState.Installing(
            targetGameId = gameId,
            title = title,
            text = initialText,
            permille = null,
            cancellable = true,
            resumable = true,
            backgrounded = false
        )
        if (!tryBeginInstalling(initialState)) return

        activePaused = paused
        activeCancelled = cancelled
        InstallForegroundService.pauseCallback = { paused.set(true) }
        InstallForegroundService.cancelCallback = { cancelled.set(true) }
        try {
            InstallForegroundService.startSession(
                context = appCtx,
                title = title,
                initialText = initialText,
                initialPermille = null,
                isCancellable = true,
                isResumable = true,
                targetGameId = gameId
            )

            executor.execute {
                try {
                    OnlineInstaller.installGame(appCtx, gameId, paused, cancelled) { p ->
                        val permille = if (p.totalBytes > 0L) {
                            ((p.doneBytes * 1000L) / p.totalBytes).toInt().coerceIn(0, 1000)
                        } else 0
                        val doneMb = (p.doneBytes / (1024L * 1024L)).toInt()
                        val totalMb = (p.totalBytes / (1024L * 1024L)).toInt().coerceAtLeast(1)
                        val phaseLabel = when (p.phase) {
                            "verify" -> GamepadBridge.tr(lctx, "校验中", "検証中", "Verifying")
                            "extract" -> GamepadBridge.tr(lctx, "解压中", "展開中", "Extracting")
                            "skip" -> GamepadBridge.tr(lctx, "已校验", "検証済", "Verified")
                            else -> OnlineInstaller.formatSpeed(p.speedBps)
                        }
                        val pct = permille / 10
                        val msg = lctx.getString(
                            R.string.online_base_download_progress,
                            p.fileIndex, p.fileCount, pct, phaseLabel, doneMb, totalMb, p.currentFile
                        )
                        InstallForegroundService.updateProgress(
                            context = appCtx,
                            text = msg,
                            newPermille = permille,
                            isCancellable = true,
                            isResumable = true
                        )
                        updateInstallingProgress { cur ->
                            cur.copy(text = msg, permille = permille)
                        }
                    }
                    val wasBackgrounded = transitionToTerminal(
                        InstallState.Succeeded(gameId, lctx.getString(R.string.install_done_toast))
                    )
                    runCatching {
                        InstallForegroundService.finishSessionSucceeded(
                            appCtx,
                            postResultNotification = wasBackgrounded || listeners.isEmpty()
                        )
                    }
                } catch (_: InstallPausedException) {
                    transitionToTerminal(InstallState.Cancelled(gameId, paused = true))
                    runCatching { InstallForegroundService.finishSessionCancelled(appCtx) }
                } catch (_: InstallCancelledException) {
                    transitionToTerminal(InstallState.Cancelled(gameId, paused = false))
                    runCatching { InstallForegroundService.finishSessionCancelled(appCtx) }
                } catch (t: Throwable) {
                    val errMsg = t.message?.takeIf { it.isNotBlank() } ?: t.javaClass.simpleName
                    val wasBackgrounded = transitionToTerminal(InstallState.Failed(gameId, errMsg))
                    runCatching {
                        InstallForegroundService.finishSessionFailed(
                            appCtx,
                            errMsg,
                            postResultNotification = wasBackgrounded || listeners.isEmpty()
                        )
                    }
                } finally {
                    ensureNotStuckInstalling(appCtx, gameId)
                    activePaused = null
                    activeCancelled = null
                    InstallForegroundService.pauseCallback = null
                    InstallForegroundService.cancelCallback = null
                }
            }
        } catch (t: Throwable) {
            val errMsg = t.message?.takeIf { it.isNotBlank() } ?: t.javaClass.simpleName
            val wasBackgrounded = transitionToTerminal(InstallState.Failed(gameId, errMsg))
            runCatching {
                InstallForegroundService.finishSessionFailed(
                    appCtx,
                    errMsg,
                    postResultNotification = wasBackgrounded || listeners.isEmpty()
                )
            }
            activePaused = null
            activeCancelled = null
            InstallForegroundService.pauseCallback = null
            InstallForegroundService.cancelCallback = null
        }
    }

    fun startLocalArchiveImport(context: Context, uri: Uri, targetGameId: String?) {
        if (state is InstallState.Installing) return
        val appCtx = context.applicationContext
        val lctx = AppSettings.wrapThemeContext(appCtx)
        val title = if (!targetGameId.isNullOrBlank()) {
            val desc = GameCatalog.descriptorFor(lctx, targetGameId)
            "${lctx.getString(R.string.notif_title_local_game)} · ${desc.localizedTitle(lctx)}"
        } else {
            lctx.getString(R.string.notif_title_local_game)
        }
        val initialText = lctx.getString(R.string.import_extracting)

        val cancelled = AtomicBoolean(false)
        val initialState = InstallState.Installing(
            targetGameId = targetGameId,
            title = title,
            text = initialText,
            permille = null,
            cancellable = true,
            resumable = false,
            backgrounded = false
        )
        if (!tryBeginInstalling(initialState)) return

        activePaused = null
        activeCancelled = cancelled
        InstallForegroundService.pauseCallback = null
        InstallForegroundService.cancelCallback = { cancelled.set(true) }
        try {
            InstallForegroundService.startSession(
                context = appCtx,
                title = title,
                initialText = initialText,
                initialPermille = null,
                isCancellable = true,
                isResumable = false,
                targetGameId = targetGameId
            )

            executor.execute {
                val gamesDir = AppStorage.gamesDir(appCtx)
                val staging = File(gamesDir, ".import_${System.currentTimeMillis()}")
                try {
                    val emitExtractProgress: (Long, Int) -> Unit = { bytes, files ->
                        val mb = (bytes / (1024L * 1024L)).toInt()
                        val msg = lctx.getString(R.string.import_extract_progress, mb, files)
                        InstallForegroundService.updateProgress(
                            context = appCtx,
                            text = msg,
                            newPermille = null,
                            isCancellable = true,
                            isResumable = false
                        )
                        updateInstallingProgress { cur ->
                            cur.copy(text = msg, permille = null)
                        }
                    }

                    val displayName = ArchiveExtractor.querySafDisplayName(appCtx, uri)
                    val treatAsDisc = Iso9660Extractor.isDiscImageName(displayName) ||
                        Iso9660Extractor.isIsoOrMdfUri(appCtx, uri)

                    var usedDiscExtractor = false
                    if (treatAsDisc) {
                        try {
                            Iso9660Extractor.extractUriToDirectory(
                                context = appCtx,
                                uri = uri,
                                outDir = staging,
                                checkCancelled = { if (cancelled.get()) throw InstallCancelledException() },
                                onProgress = emitExtractProgress
                            )
                            usedDiscExtractor = true
                        } catch (e: IOException) {
                            val isBinFallback = displayName?.lowercase(Locale.ROOT)?.endsWith(".bin") == true &&
                                e.message?.contains("Unsupported or invalid ISO9660", ignoreCase = true) == true
                            if (!isBinFallback) throw e
                            runCatching { staging.deleteRecursively() }
                            staging.mkdirs()
                        }
                    }

                    if (!usedDiscExtractor) {
                        val res = ArchiveExtractor.extractUriToDirectory(
                            context = appCtx,
                            uri = uri,
                            destDir = staging,
                            onProgress = emitExtractProgress,
                            isCancelled = { cancelled.get() }
                        )
                        if (cancelled.get()) throw InstallCancelledException()
                        if (res.passwordProtected) {
                            staging.deleteRecursively()
                            transitionToTerminal(
                                InstallState.Failed(
                                    targetGameId = targetGameId,
                                    errorMessage = lctx.getString(R.string.import_encrypted_hint),
                                    passwordProtected = true
                                )
                            )
                            runCatching {
                                InstallForegroundService.finishSessionFailed(
                                    appCtx,
                                    "Encrypted archive",
                                    postResultNotification = false
                                )
                            }
                            return@execute
                        }
                    }
                    if (cancelled.get()) throw InstallCancelledException()

                    // If archive contained nested ISO/MDF/BIN disc image(s) without direct game files, extract sequentially.
                    var found = GameList.findSys4GameRoot(staging, 3)
                    if (found == null) {
                        val nestedDiscs = staging.walkTopDown().maxDepth(3)
                            .filter { f ->
                                f.isFile && Iso9660Extractor.isDiscImageName(f.name) && Iso9660Extractor.isIsoOrMdfFile(f)
                            }
                            .sortedBy { it.name.lowercase(Locale.ROOT) }
                            .toList()
                        if (nestedDiscs.isNotEmpty()) {
                            val discOut = File(staging, "_disc_extracted").apply { mkdirs() }
                            for (nestedDisc in nestedDiscs) {
                                if (cancelled.get()) throw InstallCancelledException()
                                Iso9660Extractor.extractFileToDirectory(
                                    isoFile = nestedDisc,
                                    outDir = discOut,
                                    checkCancelled = { if (cancelled.get()) throw InstallCancelledException() },
                                    onProgress = emitExtractProgress
                                )
                                nestedDisc.delete()
                            }
                            found = GameList.findSys4GameRoot(discOut, 3)
                        }
                    }
                    val resolvedFound = found
                        ?: throw IOException(lctx.getString(R.string.directory_no_game))
                    if (!hasRunnableGameAssets(resolvedFound.first)) {
                        throw IOException(lctx.getString(R.string.directory_no_game))
                    }
                    val (destId, _) = resolveImportTarget(lctx, resolvedFound.second.revision, resolvedFound.second.title, targetGameId)
                    if (cancelled.get()) throw InstallCancelledException()
                    if (GameCatalog.isGameProcessRunning(appCtx) && AppSettings.getRunningGameId(appCtx) == destId) {
                        throw IOException(
                            GamepadBridge.tr(
                                lctx,
                                "该游戏正在后台运行，请先退出游戏后再重新导入",
                                "このゲームは実行中です。再インポート前にゲームを終了してください",
                                "This game is currently running. Please exit the game before re-importing."
                            )
                        )
                    }
                    val sourceToMove = if (resolvedFound.first.canonicalFile != staging.canonicalFile) resolvedFound.first else staging
                    val finalDir = File(gamesDir, destId)
                    replaceDirectoryAtomically(sourceToMove, finalDir)

                    val wasBackgrounded = transitionToTerminal(
                        InstallState.Succeeded(destId, lctx.getString(R.string.import_success))
                    )
                    runCatching {
                        InstallForegroundService.finishSessionSucceeded(
                            appCtx,
                            postResultNotification = wasBackgrounded || listeners.isEmpty()
                        )
                    }
                } catch (_: InstallCancelledException) {
                    transitionToTerminal(InstallState.Cancelled(targetGameId, paused = false))
                    runCatching { InstallForegroundService.finishSessionCancelled(appCtx) }
                } catch (_: Iso9660Extractor.InsufficientSpaceException) {
                    val errMsg = lctx.getString(R.string.import_no_space)
                    val wasBackgrounded = transitionToTerminal(InstallState.Failed(targetGameId, errMsg))
                    runCatching {
                        InstallForegroundService.finishSessionFailed(
                            appCtx,
                            errMsg,
                            postResultNotification = wasBackgrounded || listeners.isEmpty()
                        )
                    }
                } catch (t: Throwable) {
                    val errMsg = t.message?.takeIf { it.isNotBlank() } ?: t.javaClass.simpleName
                    val wasBackgrounded = transitionToTerminal(InstallState.Failed(targetGameId, errMsg))
                    runCatching {
                        InstallForegroundService.finishSessionFailed(
                            appCtx,
                            errMsg,
                            postResultNotification = wasBackgrounded || listeners.isEmpty()
                        )
                    }
                } finally {
                    if (staging.exists()) {
                        runCatching { staging.deleteRecursively() }
                    }
                    ensureNotStuckInstalling(appCtx, targetGameId)
                    activeCancelled = null
                    InstallForegroundService.cancelCallback = null
                }
            }
        } catch (t: Throwable) {
            val errMsg = t.message?.takeIf { it.isNotBlank() } ?: t.javaClass.simpleName
            val wasBackgrounded = transitionToTerminal(InstallState.Failed(targetGameId, errMsg))
            runCatching {
                InstallForegroundService.finishSessionFailed(
                    appCtx,
                    errMsg,
                    postResultNotification = wasBackgrounded || listeners.isEmpty()
                )
            }
            activeCancelled = null
            InstallForegroundService.cancelCallback = null
        }
    }

    private const val IMPORT_SPACE_MARGIN_BYTES = 32L * 1024L * 1024L
    private const val FOLDER_COPY_BUFFER_BYTES = 256 * 1024
    private const val PROGRESS_THROTTLE_MS = 200L
    private const val MAX_SAF_SEARCH_DEPTH = 3
    private const val MAX_SAF_COPY_DEPTH = 16

    private val SKIP_DIR_NAMES = setOf(
        "__macosx", "directx", "redist", "savedata", ".git"
    )
    private val SKIP_FILE_NAMES = setOf(
        ".ds_store", "thumbs.db", "desktop.ini"
    )
    private fun isRunnablePayloadFileName(fileName: String): Boolean =
        GameList.isRunnablePayloadFileName(fileName)

    private fun hasRunnableGameAssets(rootDir: File): Boolean =
        GameList.hasRunnableGameAssets(rootDir)

    private data class SafDocument(
        val docId: String,
        val uri: Uri,
        val name: String,
        val isDir: Boolean,
        val size: Long
    )

    private data class SafGameRoot(
        val docId: String,
        val children: List<SafDocument>,
        val revision: String,
        val title: String
    )

    private data class SafCopyItem(
        val uri: Uri,
        val relParts: List<String>,
        val displayName: String,
        val size: Long
    )

    private fun shouldSkipImportEntry(name: String, isDir: Boolean): Boolean {
        if (name.isEmpty() || name == "." || name == ".." || '/' in name || '\\' in name) return true
        val low = name.lowercase(Locale.ROOT)
        if (isDir) return low in SKIP_DIR_NAMES
        return low in SKIP_FILE_NAMES || low.endsWith(".tmp")
    }

    private fun resolveImportTarget(
        lctx: Context,
        revision: String,
        title: String,
        targetGameId: String?
    ): Pair<String, GameDescriptor?> {
        val matched = GameCatalog.findByCatalog(revision, title)
        if (!targetGameId.isNullOrBlank() &&
            GameCatalog.isBuiltInGameId(targetGameId) &&
            matched != null &&
            matched.id != targetGameId
        ) {
            throw IOException(lctx.getString(R.string.import_wrong_game))
        }
        val destId = if (!targetGameId.isNullOrBlank()) {
            targetGameId
        } else {
            matched?.id ?: "imported_${System.currentTimeMillis()}"
        }
        return destId to matched
    }

    private fun replaceDirectoryAtomically(staging: File, finalDir: File) {
        var backupOld: File? = null
        if (finalDir.exists()) {
            val candidate = File(finalDir.parentFile, ".import_old_${System.currentTimeMillis()}_${finalDir.name}")
            if (!finalDir.renameTo(candidate)) {
                throw IOException("Cannot back up existing ${finalDir.name}; existing installation preserved")
            }
            backupOld = candidate
        }
        if (!staging.renameTo(finalDir)) {
            backupOld?.let { old ->
                if (!finalDir.exists()) old.renameTo(finalDir)
            }
            throw IOException("Failed to move imported files to ${finalDir.name}")
        }
        backupOld?.let { runCatching { it.deleteRecursively() } }
    }

    private fun listSafChildren(context: Context, treeUri: Uri, parentDocId: String): List<SafDocument> {
        val childUri = DocumentsContract.buildChildDocumentsUriUsingTree(treeUri, parentDocId)
        val projection = arrayOf(
            DocumentsContract.Document.COLUMN_DOCUMENT_ID,
            DocumentsContract.Document.COLUMN_DISPLAY_NAME,
            DocumentsContract.Document.COLUMN_MIME_TYPE,
            DocumentsContract.Document.COLUMN_SIZE
        )
        val result = mutableListOf<SafDocument>()
        val cursor = context.contentResolver.query(childUri, projection, null, null, null)
            ?: throw IOException("Cannot read selected directory")
        cursor.use { c ->
            val idIdx = c.getColumnIndex(DocumentsContract.Document.COLUMN_DOCUMENT_ID)
            val nameIdx = c.getColumnIndex(DocumentsContract.Document.COLUMN_DISPLAY_NAME)
            val mimeIdx = c.getColumnIndex(DocumentsContract.Document.COLUMN_MIME_TYPE)
            val sizeIdx = c.getColumnIndex(DocumentsContract.Document.COLUMN_SIZE)
            if (idIdx < 0 || nameIdx < 0) return result
            while (c.moveToNext()) {
                if (c.isNull(idIdx) || c.isNull(nameIdx)) continue
                val docId = c.getString(idIdx)?.takeIf { it.isNotEmpty() } ?: continue
                val name = c.getString(nameIdx)?.takeIf { it.isNotEmpty() } ?: continue
                val mime = if (mimeIdx >= 0 && !c.isNull(mimeIdx)) c.getString(mimeIdx) else null
                val size = if (sizeIdx >= 0 && !c.isNull(sizeIdx)) {
                    runCatching { c.getLong(sizeIdx) }.getOrDefault(-1L)
                } else {
                    -1L
                }
                result.add(
                    SafDocument(
                        docId = docId,
                        uri = DocumentsContract.buildDocumentUriUsingTree(treeUri, docId),
                        name = name,
                        isDir = mime == DocumentsContract.Document.MIME_TYPE_DIR,
                        size = size
                    )
                )
            }
        }
        return result
    }

    private fun readSafHeaderBytes(context: Context, docUri: Uri): ByteArray? {
        return try {
            val input = context.contentResolver.openInputStream(docUri) ?: return null
            input.use { stream ->
                val buf = ByteArray(480)
                var offset = 0
                while (offset < buf.size) {
                    val n = stream.read(buf, offset, buf.size - offset)
                    if (n < 0) break
                    offset += n
                }
                if (offset < 264) null else buf.copyOf(offset)
            }
        } catch (_: Exception) {
            null
        }
    }

    private fun findSafGameRoot(
        context: Context,
        treeUri: Uri,
        rootDocId: String,
        cancelled: AtomicBoolean
    ): SafGameRoot? {
        val queue = ArrayDeque<Pair<String, Int>>()
        val visited = HashSet<String>()
        queue.add(rootDocId to 0)
        visited.add(rootDocId)

        while (queue.isNotEmpty()) {
            if (cancelled.get()) throw InstallCancelledException()
            val (docId, depth) = queue.removeFirst()
            val children = listSafChildren(context, treeUri, docId)

            val iniDoc = children.firstOrNull { !it.isDir && it.name.equals("SYS5INI.BIN", ignoreCase = true) }
                ?: children.firstOrNull { !it.isDir && it.name.equals("SYS4INI.BIN", ignoreCase = true) }
                ?: children.firstOrNull { !it.isDir && it.name.equals("SYS3INI.BIN", ignoreCase = true) }
            if (iniDoc != null) {
                val buf = readSafHeaderBytes(context, iniDoc.uri)
                val parsed = buf?.let { GameList.parseSys4IniHeaderBytes(it) }
                if (parsed != null) {
                    return SafGameRoot(docId, children, parsed.first, parsed.second)
                }
            }

            if (depth < MAX_SAF_SEARCH_DEPTH) {
                children
                    .filter {
                        it.isDir &&
                            !it.name.startsWith(".") &&
                            !shouldSkipImportEntry(it.name, isDir = true)
                    }
                    .sortedBy { it.name }
                    .forEach { child ->
                        if (visited.add(child.docId)) {
                            queue.add(child.docId to (depth + 1))
                        }
                    }
            }
        }
        return null
    }

    private fun resolveCaseInsensitiveSubdir(parent: File, name: String): File {
        val exact = File(parent, name)
        if (exact.isDirectory) return exact
        val existing = parent.listFiles()?.firstOrNull {
            it.isDirectory && it.name.equals(name, ignoreCase = true)
        }
        return existing ?: exact
    }

    /**
     * Imports an extracted Eushully game folder selected via SAF (`ACTION_OPEN_DOCUMENT_TREE`),
     * modeled after AliceHub's `NativeGameImport.copyTree`.
     */
    fun startLocalFolderImport(context: Context, treeUri: Uri, targetGameId: String?) {
        if (state is InstallState.Installing) return
        val appCtx = context.applicationContext
        val lctx = AppSettings.wrapThemeContext(appCtx)
        var sessionTitle = if (!targetGameId.isNullOrBlank()) {
            val desc = GameCatalog.descriptorFor(lctx, targetGameId)
            "${lctx.getString(R.string.notif_title_local_game)} · ${desc.localizedTitle(lctx)}"
        } else {
            lctx.getString(R.string.notif_title_local_game)
        }
        val initialText = lctx.getString(R.string.import_scanning_folder)

        val cancelled = AtomicBoolean(false)
        val initialState = InstallState.Installing(
            targetGameId = targetGameId,
            title = sessionTitle,
            text = initialText,
            permille = null,
            cancellable = true,
            resumable = false,
            backgrounded = false
        )
        if (!tryBeginInstalling(initialState)) return

        activePaused = null
        activeCancelled = cancelled
        InstallForegroundService.pauseCallback = null
        InstallForegroundService.cancelCallback = { cancelled.set(true) }
        try {
            InstallForegroundService.startSession(
                context = appCtx,
                title = sessionTitle,
                initialText = initialText,
                initialPermille = null,
                isCancellable = true,
                isResumable = false,
                targetGameId = targetGameId
            )

            executor.execute {
                val gamesDir = AppStorage.gamesDir(appCtx)
                var staging: File? = null
                try {
                    val rootDocId = DocumentsContract.getTreeDocumentId(treeUri)
                    val gameRoot = findSafGameRoot(appCtx, treeUri, rootDocId, cancelled)
                        ?: throw IOException(lctx.getString(R.string.directory_no_game))

                    val (destId, matchedDesc) = resolveImportTarget(
                        lctx, gameRoot.revision, gameRoot.title, targetGameId
                    )
                    if (targetGameId.isNullOrBlank() && matchedDesc != null) {
                        sessionTitle = "${lctx.getString(R.string.notif_title_local_game)} · ${matchedDesc.localizedTitle(lctx)}"
                    }

                    // Walk located game root in SAF to collect all Eushully data/patch files & compute totalBytes
                    val items = ArrayList<SafCopyItem>(256)
                    var totalBytes = 0L
                    val visitedDirs = HashSet<String>().apply { add(gameRoot.docId) }

                    fun walkSaf(docs: List<SafDocument>, prefix: List<String>, depth: Int) {
                        if (cancelled.get()) throw InstallCancelledException()
                        for (doc in docs) {
                            if (cancelled.get()) throw InstallCancelledException()
                            if (shouldSkipImportEntry(doc.name, doc.isDir)) continue
                            if (doc.isDir) {
                                if (depth < MAX_SAF_COPY_DEPTH && visitedDirs.add(doc.docId)) {
                                    walkSaf(listSafChildren(appCtx, treeUri, doc.docId), prefix + doc.name, depth + 1)
                                }
                            } else {
                                items.add(SafCopyItem(doc.uri, prefix + doc.name, doc.name, doc.size))
                                if (doc.size > 0L) totalBytes += doc.size
                            }
                        }
                    }
                    walkSaf(gameRoot.children, emptyList(), 0)
                    val hasRunnablePayload = items.any { item ->
                        val inTopOrMaiSc = item.relParts.size == 1 ||
                            (item.relParts.size == 3 &&
                                item.relParts[0].equals("mai", ignoreCase = true) &&
                                item.relParts[1].equals("sc", ignoreCase = true))
                        inTopOrMaiSc && isRunnablePayloadFileName(item.displayName)
                    }
                    if (items.isEmpty() || !hasRunnablePayload) {
                        throw IOException(lctx.getString(R.string.directory_no_game))
                    }

                    // Pre-flight storage space check (totalBytes + 32 MiB margin)
                    val availBefore = StatFs(gamesDir.absolutePath).availableBytes
                    if (availBefore < totalBytes + IMPORT_SPACE_MARGIN_BYTES) {
                        throw IOException(lctx.getString(R.string.import_no_space))
                    }

                    val stageDir = File(gamesDir, ".import_${System.currentTimeMillis()}").canonicalFile
                    if (stageDir.parentFile != gamesDir.canonicalFile || !stageDir.mkdirs()) {
                        throw IOException("Cannot create import staging directory")
                    }
                    staging = stageDir
                    val stageCanonPrefix = stageDir.canonicalPath + File.separator

                    val buffer = ByteArray(FOLDER_COPY_BUFFER_BYTES)
                    var copied = 0L
                    var lastUpdate = 0L
                    var lastSpaceCheckCopied = 0L

                    fun emitProgress(fileName: String, force: Boolean = false) {
                        val now = SystemClock.elapsedRealtime()
                        if (!force && now - lastUpdate < PROGRESS_THROTTLE_MS) return
                        lastUpdate = now
                        val permille = if (totalBytes > 0L) {
                            ((copied * 1000L) / totalBytes).toInt().coerceIn(0, 1000)
                        } else null
                        val msg = if (totalBytes > 0L) {
                            val totalMb = (totalBytes / (1024L * 1024L)).toInt().coerceAtLeast(1)
                            val copiedMb = (copied / (1024L * 1024L)).toInt().coerceAtMost(totalMb)
                            lctx.getString(R.string.import_copy_progress, copiedMb, totalMb, fileName)
                        } else {
                            val copiedMb = (copied / (1024L * 1024L)).toInt()
                            lctx.getString(R.string.import_copy_progress_unknown, copiedMb, fileName)
                        }
                        InstallForegroundService.updateProgress(
                            context = appCtx,
                            text = msg,
                            newPermille = permille,
                            isCancellable = true,
                            isResumable = false,
                            forceImmediate = force
                        )
                        updateInstallingProgress { cur ->
                            cur.copy(title = sessionTitle, text = msg, permille = permille)
                        }
                    }

                    emitProgress(items.first().displayName, force = true)

                    for (item in items) {
                        if (cancelled.get()) throw InstallCancelledException()

                        // Periodic / large-file space check
                        if (item.size >= 4L * 1024L * 1024L || copied - lastSpaceCheckCopied >= 16L * 1024L * 1024L) {
                            lastSpaceCheckCopied = copied
                            val availNow = StatFs(gamesDir.absolutePath).availableBytes
                            val neededNow = item.size.coerceAtLeast(0L) + IMPORT_SPACE_MARGIN_BYTES
                            if (availNow < neededNow) {
                                throw IOException(lctx.getString(R.string.import_no_space))
                            }
                        }

                        var parentDir = stageDir
                        for (i in 0 until item.relParts.size - 1) {
                            parentDir = resolveCaseInsensitiveSubdir(parentDir, item.relParts[i])
                            if (!parentDir.isDirectory && !parentDir.mkdir()) {
                                throw IOException("Cannot create directory: ${item.relParts[i]}")
                            }
                        }
                        val targetFile = File(parentDir, item.relParts.last())
                        if (!targetFile.canonicalPath.startsWith(stageCanonPrefix)) {
                            throw IOException("Invalid target path: ${item.displayName}")
                        }

                        var fileBytes = 0L
                        val input = appCtx.contentResolver.openInputStream(item.uri)
                            ?: throw IOException("Cannot open ${item.displayName}")
                        input.use { src ->
                            BufferedOutputStream(FileOutputStream(targetFile), FOLDER_COPY_BUFFER_BYTES).use { out ->
                                while (true) {
                                    if (cancelled.get()) throw InstallCancelledException()
                                    val count = src.read(buffer)
                                    if (count < 0) break
                                    out.write(buffer, 0, count)
                                    copied += count
                                    fileBytes += count
                                    emitProgress(item.displayName)
                                }
                            }
                        }
                        if (item.size > 0L && fileBytes != item.size) {
                            throw IOException("Incomplete file: ${item.displayName}")
                        }
                    }

                    if (cancelled.get()) throw InstallCancelledException()
                    val stagedFound = GameList.findSys4GameRoot(stageDir, 3)
                    if (stagedFound == null || !hasRunnableGameAssets(stagedFound.first)) {
                        throw IOException(lctx.getString(R.string.directory_no_game))
                    }
                    if (GameCatalog.isGameProcessRunning(appCtx) && AppSettings.getRunningGameId(appCtx) == destId) {
                        throw IOException(
                            GamepadBridge.tr(
                                lctx,
                                "该游戏正在后台运行，请先退出游戏后再重新导入",
                                "このゲームは実行中です。再インポート前にゲームを終了してください",
                                "This game is currently running. Please exit the game before re-importing."
                            )
                        )
                    }

                    val finalDir = File(gamesDir, destId)
                    replaceDirectoryAtomically(stageDir, finalDir)

                    val wasBackgrounded = transitionToTerminal(
                        InstallState.Succeeded(destId, lctx.getString(R.string.import_success))
                    )
                    runCatching {
                        InstallForegroundService.finishSessionSucceeded(
                            appCtx,
                            postResultNotification = wasBackgrounded || listeners.isEmpty()
                        )
                    }
                } catch (_: InstallCancelledException) {
                    transitionToTerminal(InstallState.Cancelled(targetGameId, paused = false))
                    runCatching { InstallForegroundService.finishSessionCancelled(appCtx) }
                } catch (t: Throwable) {
                    val errMsg = t.message?.takeIf { it.isNotBlank() } ?: t.javaClass.simpleName
                    val wasBackgrounded = transitionToTerminal(InstallState.Failed(targetGameId, errMsg))
                    runCatching {
                        InstallForegroundService.finishSessionFailed(
                            appCtx,
                            errMsg,
                            postResultNotification = wasBackgrounded || listeners.isEmpty()
                        )
                    }
                } finally {
                    staging?.let { dir ->
                        if (dir.exists()) runCatching { dir.deleteRecursively() }
                    }
                    ensureNotStuckInstalling(appCtx, targetGameId)
                    activeCancelled = null
                    InstallForegroundService.cancelCallback = null
                }
            }
        } catch (t: Throwable) {
            val errMsg = t.message?.takeIf { it.isNotBlank() } ?: t.javaClass.simpleName
            val wasBackgrounded = transitionToTerminal(InstallState.Failed(targetGameId, errMsg))
            runCatching {
                InstallForegroundService.finishSessionFailed(
                    appCtx,
                    errMsg,
                    postResultNotification = wasBackgrounded || listeners.isEmpty()
                )
            }
            activeCancelled = null
            InstallForegroundService.cancelCallback = null
        }
    }

    private fun notifyListeners(snapshot: InstallState) {
        mainHandler.post {
            val toDeliver = if (snapshot is InstallState.Installing) {
                val live = state
                if (live is InstallState.Installing) live else return@post
            } else {
                snapshot
            }
            for (l in listeners) {
                try {
                    l(toDeliver)
                } catch (_: Throwable) {
                }
            }
        }
    }

    /**
     * Builds or updates AliceHub's custom rounded `progress_dialog.xml` Dialog with
     * Background / Pause / Cancel action buttons and per-game accent tinting.
     */
    fun bindProgressDialog(
        activity: Activity,
        existing: Dialog?,
        st: InstallState.Installing,
        accentColor: Int
    ): Dialog {
        val dlg = existing ?: Dialog(activity).apply {
            setContentView(R.layout.progress_dialog)
            setCancelable(false)
            setCanceledOnTouchOutside(false)
            findViewById<Button>(R.id.btn_bg_install)?.setOnClickListener {
                moveToBackground(activity)
            }
            findViewById<Button>(R.id.btn_pause_install)?.setOnClickListener {
                pauseCurrent()
            }
            findViewById<Button>(R.id.btn_cancel_install)?.setOnClickListener {
                cancelCurrent()
            }
        }
        dlg.setTitle(st.title)
        dlg.findViewById<TextView>(R.id.text)?.text = st.text

        val onColor = UiKit.accentOnSurface(activity, accentColor)
        dlg.findViewById<Button>(R.id.btn_bg_install)?.setTextColor(onColor)
        dlg.findViewById<Button>(R.id.btn_pause_install)?.apply {
            visibility = if (st.cancellable && st.resumable) View.VISIBLE else View.GONE
            setTextColor(onColor)
        }
        dlg.findViewById<Button>(R.id.btn_cancel_install)?.apply {
            visibility = if (st.cancellable) View.VISIBLE else View.GONE
        }
        dlg.findViewById<ProgressBar>(R.id.progress_bar)?.apply {
            val p = st.permille
            if (p != null) {
                visibility = View.VISIBLE
                isIndeterminate = false
                max = 1000
                progress = p.coerceIn(0, 1000)
                progressTintList = ColorStateList.valueOf(onColor)
            } else {
                visibility = View.GONE
            }
        }
        if (!dlg.isShowing && !activity.isFinishing && !activity.isDestroyed) {
            dlg.show()
        }
        return dlg
    }

    /** Simple themed indefinite busy dialog using `progress_dialog.xml` (replaces deprecated ProgressDialog). */
    fun showIndefiniteDialog(activity: Activity, title: String, message: String, accentColor: Int? = null): Dialog {
        val dlg = Dialog(activity).apply {
            setContentView(R.layout.progress_dialog)
            setTitle(title)
            setCancelable(false)
            setCanceledOnTouchOutside(false)
            findViewById<TextView>(R.id.text)?.text = message
            findViewById<View>(R.id.action_bar)?.visibility = View.GONE
            findViewById<View>(R.id.progress_bar)?.visibility = View.GONE
            val onColor = UiKit.accentOnSurface(activity, accentColor ?: UiKit.primaryColor(activity))
            findViewById<ProgressBar>(R.id.progress_bar)?.indeterminateTintList = ColorStateList.valueOf(onColor)
        }
        if (!activity.isFinishing && !activity.isDestroyed) {
            dlg.show()
        }
        return dlg
    }
}
