package io.github.eushullyhub

import android.content.Context
import android.os.StatFs
import android.os.SystemClock
import org.json.JSONObject
import java.io.BufferedInputStream
import java.io.BufferedOutputStream
import java.io.File
import java.io.FileInputStream
import java.io.FileOutputStream
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URL
import java.net.URLEncoder
import java.security.MessageDigest
import java.util.Collections
import java.util.Locale
import java.util.concurrent.ExecutorService
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit
import java.util.concurrent.TimeoutException
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.atomic.AtomicInteger
import java.util.concurrent.atomic.AtomicLong
import java.util.concurrent.atomic.AtomicReference
import java.util.zip.ZipInputStream

data class OnlineManifestEntry(
    val path: String,
    val key: String,
    val size: Long,
    val sha256: String,
    val extract: Boolean
)

data class OnlineManifest(
    val gameName: String,
    val baseName: String,
    val totalBytes: Long,
    val files: List<OnlineManifestEntry>
)

data class OnlineInstallProgress(
    val currentFile: String,
    val fileIndex: Int,
    val fileCount: Int,
    val doneBytes: Long,
    val totalBytes: Long,
    val speedBps: Long,
    val phase: String
)

class InstallPausedException : IOException("Paused")
class InstallCancelledException : IOException("Cancelled")

/**
 * AliceHub-compatible online game installer for EushullyHub.
 * Downloads manifest.json from https://eushully.000.moe/<game>/manifest.json
 * (Cloudflare Worker streaming proxy backed by Hugging Face Dataset storage),
 * downloads files concurrently (honoring AppSettings.getDownloadConcurrency),
 * resumes partial downloads via HTTP Range, verifies SHA-256 of every file,
 * and safely extracts zip bundles (e.g. official_patch.zip + mai_cn_patch.zip / patch_cn.zip).
 */
object OnlineInstaller {
    const val CDN_ROOT = "https://eushully.000.moe"
    private const val USER_AGENT = "EushullyHub/1.0 (Android)"
    private const val STAGING_BASE_ONLY_MARKER = ".staging_base_only_v2"
    private const val PHASE2_COMPLETE_MARKER = ".phase2_complete"
    private const val STAGING_DISCARD_PREFIX = ".staging_discard_"
    private val SHA256_REGEX = Regex("^[0-9a-fA-F]{64}$")
    private val SAFE_GAME_ID_REGEX = Regex("^[a-z0-9_-]+$")

    private fun isSafeManifestRelPath(p: String): Boolean {
        if (p.isEmpty() || p.startsWith("/") || p.endsWith("/") || p.contains("\\") || p.contains('\u0000')) {
            return false
        }
        return p.split('/').none { it.isEmpty() || it == "." || it == ".." }
    }

    fun cdnUrlForGame(gameId: String): String? {
        val clean = gameId.trim().lowercase(Locale.ROOT)
        return if (GameCatalog.isBuiltInGameId(clean)) "$CDN_ROOT/$clean" else null
    }

    fun isOnlineCnPatchEntry(entry: OnlineManifestEntry): Boolean {
        if (!entry.extract) return false
        val name = entry.path.substringAfterLast('/').lowercase(Locale.ROOT)
        return name == "mai_cn_patch.zip" || name == "patch_cn.zip" || name.contains("cn_patch")
    }

    fun findOnlineCnPatchEntries(manifest: OnlineManifest): List<OnlineManifestEntry> =
        manifest.files.filter(::isOnlineCnPatchEntry)

    fun baseInstallEntries(manifest: OnlineManifest): List<OnlineManifestEntry> =
        manifest.files.filterNot(::isOnlineCnPatchEntry)

    fun baseInstallTotalBytes(manifest: OnlineManifest): Long =
        baseInstallEntries(manifest).sumOf { it.size }

    fun downloadAndVerifyPatchZip(
        cdnBase: String,
        entry: OnlineManifestEntry,
        destZip: File,
        cancelled: AtomicBoolean,
        onProgress: (doneBytes: Long, totalBytes: Long, phase: String) -> Unit
    ) {
        fun checkAbort() {
            if (cancelled.get()) throw InstallCancelledException()
        }
        destZip.parentFile?.mkdirs()
        val partFile = File(destZip.parentFile, "${destZip.name}.part")
        val encodedKey = entry.key.split("/").joinToString("/") {
            URLEncoder.encode(it, "UTF-8").replace("+", "%20")
        }
        val fileUrl = "${cdnBase.trimEnd('/')}/files/$encodedKey"
        val streamedSha = downloadWithResume(
            url = fileUrl,
            partFile = partFile,
            expectedSize = entry.size,
            checkAbort = ::checkAbort,
            activeConnections = null
        ) { done, _ ->
            onProgress(done.coerceAtMost(entry.size), entry.size, "download")
        }
        checkAbort()
        onProgress(entry.size, entry.size, "verify")
        val actualSha = streamedSha ?: sha256Hex(partFile, ::checkAbort)
        if (actualSha != entry.sha256) {
            partFile.delete()
            throw IOException("SHA-256 mismatch for ${entry.path}")
        }
        if (destZip.exists()) destZip.delete()
        if (!partFile.renameTo(destZip)) {
            partFile.copyTo(destZip, overwrite = true, bufferSize = 256 * 1024)
            partFile.delete()
        }
    }

    fun extractVerifiedZip(zipFile: File, destDir: File, cancelled: AtomicBoolean) {
        extractZipSafe(zipFile, destDir) {
            if (cancelled.get()) throw InstallCancelledException()
        }
    }

    fun formatSize(bytes: Long): String {
        if (bytes < 0L) return ""
        val kb = 1024.0
        val mb = kb * 1024.0
        val gb = mb * 1024.0
        return when {
            bytes >= gb -> String.format(Locale.US, "%.2f GB", bytes / gb)
            bytes >= mb -> String.format(Locale.US, "%.1f MB", bytes / mb)
            bytes >= kb -> String.format(Locale.US, "%.1f KB", bytes / kb)
            else -> "$bytes B"
        }
    }

    fun formatSpeed(bps: Long): String {
        if (bps <= 0L) return "0 KB/s"
        val kb = 1024.0
        val mb = kb * 1024.0
        return when {
            bps >= mb -> String.format(Locale.US, "%.1f MB/s", bps / mb)
            else -> String.format(Locale.US, "%.0f KB/s", bps / kb)
        }
    }

    fun fetchManifest(cdnBaseUrl: String): OnlineManifest {
        val url = "${cdnBaseUrl.trimEnd('/')}/manifest.json"
        var lastErr: Exception? = null
        for (attempt in 0 until 3) {
            var conn: HttpURLConnection? = null
            try {
                conn = openConnection(url, readTimeoutMs = 20_000)
                val code = conn.responseCode
                if (code != HttpURLConnection.HTTP_OK) {
                    throw IOException("Manifest HTTP $code")
                }
                val raw = conn.inputStream.bufferedReader(Charsets.UTF_8).use { it.readText() }
                return parseManifest(raw)
            } catch (e: Exception) {
                lastErr = e
                if (attempt < 2) Thread.sleep(1000L * (attempt + 1))
            } finally {
                conn?.disconnect()
            }
        }
        throw IOException("Failed to fetch online manifest: ${lastErr?.message}", lastErr)
    }

    fun parseManifest(raw: String): OnlineManifest {
        val root = JSONObject(raw)
        val gameName = root.optString("gameName", "战女神ZERO")
        val baseName = root.optString("baseName", GameCatalog.ID_BG0)
        val arr = root.getJSONArray("files")
        val list = ArrayList<OnlineManifestEntry>(arr.length())
        var sum = 0L
        for (i in 0 until arr.length()) {
            val obj = arr.getJSONObject(i)
            val path = obj.getString("path").trim()
            val key = obj.getString("key").trim()
            val size = obj.getLong("size")
            val sha = obj.getString("sha256").trim().lowercase(Locale.ROOT)
            val extract = obj.optBoolean("extract", false)
            if (!isSafeManifestRelPath(path)) {
                throw IOException("Unsafe manifest path: $path")
            }
            if (!isSafeManifestRelPath(key)) {
                throw IOException("Unsafe manifest key: $key")
            }
            if (size < 0L || !SHA256_REGEX.matches(sha)) {
                throw IOException("Invalid manifest entry: $path")
            }
            sum += size
            list.add(OnlineManifestEntry(path, key, size, sha, extract))
        }
        val total = root.optLong("totalBytes", sum).takeIf { it > 0L } ?: sum
        return OnlineManifest(gameName, baseName, total, list)
    }

    fun installGame(
        context: Context,
        gameId: String,
        paused: AtomicBoolean,
        cancelled: AtomicBoolean,
        onProgress: (OnlineInstallProgress) -> Unit
    ): File {
        val cleanGameId = gameId.trim().lowercase(Locale.ROOT)
        if (!SAFE_GAME_ID_REGEX.matches(cleanGameId)) {
            throw IOException("Invalid game ID: $gameId")
        }
        val cdnBase = cdnUrlForGame(cleanGameId)
            ?: throw IOException("Online install is not available for $gameId yet")

        fun checkAbort() {
            if (cancelled.get()) throw InstallCancelledException()
            if (paused.get()) throw InstallPausedException()
        }

        checkAbort()
        val manifest = fetchManifest(cdnBase)
        checkAbort()
        val baseFiles = baseInstallEntries(manifest)
        val baseTotalBytes = baseInstallTotalBytes(manifest)
        AppSettings.setCachedBaseGameSize(context, cdnBase, baseTotalBytes)

        val gamesDir = AppStorage.gamesDir(context)
        gamesDir.mkdirs()
        val gamesCanonPrefix = gamesDir.canonicalPath + File.separator

        val staging = File(gamesDir, ".staging_$cleanGameId")
        if (!staging.canonicalPath.startsWith(gamesCanonPrefix)) {
            throw IOException("Unsafe staging directory: ${staging.path}")
        }
        cleanupStaleDiscardedStagings(gamesDir, cleanGameId)
        sanitizeLegacyStagingIfNeeded(staging, baseFiles)
        val phase2AlreadyComplete = prepareStagingForResume(staging, baseFiles)

        val totalBytes = baseTotalBytes
        val fileCount = baseFiles.size
        val completedFiles = AtomicInteger(0)
        val totalDownloadedBytes = AtomicLong(0L)
        val windowStartMs = AtomicLong(SystemClock.elapsedRealtime())
        val windowBytes = AtomicLong(0L)
        val lastSpeedBps = AtomicLong(0L)
        val lastReportMs = AtomicLong(0L)
        val reportLock = Any()

        fun reportProgress(currentFile: String, phase: String, deltaBytes: Long = 0L, force: Boolean = false) {
            if (deltaBytes > 0L) windowBytes.addAndGet(deltaBytes)
            val now = SystemClock.elapsedRealtime()
            if (!force) {
                val prev = lastReportMs.get()
                if (now - prev < 250L) return
                if (!lastReportMs.compareAndSet(prev, now)) return
            }
            synchronized(reportLock) {
                if (force) {
                    lastReportMs.set(now)
                }
                val dt = now - windowStartMs.get()
                if (dt >= 750L) {
                    val wb = windowBytes.getAndSet(0L)
                    lastSpeedBps.set((wb * 1000L) / dt.coerceAtLeast(1L))
                    windowStartMs.set(now)
                }
                val sum = totalDownloadedBytes.get().coerceIn(0L, totalBytes)
                val idx = completedFiles.get().coerceIn(0, fileCount).let { if (it < fileCount) it + 1 else fileCount }
                onProgress(
                    OnlineInstallProgress(
                        currentFile = currentFile,
                        fileIndex = idx,
                        fileCount = fileCount,
                        doneBytes = sum,
                        totalBytes = totalBytes,
                        speedBps = if (phase == "download") lastSpeedBps.get() else 0L,
                        phase = phase
                    )
                )
            }
        }

        if (phase2AlreadyComplete) {
            if (cancelled.get()) {
                staging.deleteRecursively()
                throw InstallCancelledException()
            }
            if (paused.get()) {
                throw InstallPausedException()
            }
            completedFiles.set(fileCount)
            totalDownloadedBytes.set(totalBytes)
            reportProgress(baseFiles.lastOrNull()?.path.orEmpty(), "extract", force = true)
        } else {
            val existingStagedBytes = if (staging.isDirectory) {
                staging.walkTopDown().filter { it.isFile }.sumOf { it.length() }
            } else 0L

            val stat = StatFs(gamesDir.absolutePath)
            val needed = (baseTotalBytes - existingStagedBytes).coerceAtLeast(0L) + 256L * 1024L * 1024L
            if (stat.availableBytes < needed) {
                throw IOException(
                    "存储空间不足：还需约 ${formatSize(needed)}，当前可用 ${formatSize(stat.availableBytes)}"
                )
            }

            staging.mkdirs()
            val stagingMarker = File(staging, STAGING_BASE_ONLY_MARKER)
            if (!stagingMarker.isFile) {
                stagingMarker.writeText("base_only=2\n")
            }

            val concurrency = AppSettings.getDownloadConcurrency(context)
                .coerceIn(1, baseFiles.size.coerceAtLeast(1))
            val pool = Executors.newFixedThreadPool(concurrency)
            val failure = AtomicReference<Throwable?>(null)
            val stopWorkers = AtomicBoolean(false)
            val activeConnections = Collections.synchronizedSet(HashSet<HttpURLConnection>())
            val abortDispatched = AtomicBoolean(false)

            fun triggerImmediateAbort() {
                if (abortDispatched.compareAndSet(false, true)) {
                    stopWorkers.set(true)
                    pool.shutdownNow()
                    val snapshot = synchronized(activeConnections) { activeConnections.toList() }
                    for (c in snapshot) {
                        runCatching { c.disconnect() }
                    }
                }
            }

            fun awaitWorkersTerminated(): Boolean {
                triggerImmediateAbort()
                for (attempt in 0 until 10) {
                    val snapshot = synchronized(activeConnections) { activeConnections.toList() }
                    for (c in snapshot) {
                        runCatching { c.disconnect() }
                    }
                    val terminated = try {
                        pool.awaitTermination(300L, TimeUnit.MILLISECONDS)
                    } catch (_: InterruptedException) {
                        Thread.currentThread().interrupt()
                        pool.isTerminated
                    }
                    if (terminated) return true
                }
                return pool.isTerminated
            }

            // Phase 1: Download & SHA-256 verify all base-game entries concurrently.
            // Zip bundles (e.g. official_patch.zip) are staged as verified archives here and extracted
            // sequentially in manifest order in Phase 2 to prevent concurrent overwrite races.
            // Chinese translation patches (mai_cn_patch.zip / patch_cn.zip) are excluded here and
            // installed separately via ModManagerActivity.
            var workersTerminated: Boolean
            try {
                val futures = baseFiles.map { entry ->
                    pool.submit {
                        try {
                            if (stopWorkers.get()) return@submit
                            checkAbort()
                            var lastEntryBytes = 0L
                            fun updateEntryBytes(nextRaw: Long) {
                                val clamped = nextRaw.coerceIn(0L, entry.size)
                                val diff = clamped - lastEntryBytes
                                if (diff != 0L) {
                                    lastEntryBytes = clamped
                                    totalDownloadedBytes.addAndGet(diff)
                                }
                            }
                            val alreadyDone = downloadAndVerifyEntry(
                                cdnBase = cdnBase,
                                staging = staging,
                                entry = entry,
                                checkAbort = {
                                    if (stopWorkers.get()) throw InstallCancelledException()
                                    checkAbort()
                                },
                                shouldCleanupPart = {
                                    cancelled.get() || (stopWorkers.get() && !paused.get() && !staging.isDirectory)
                                },
                                activeConnections = activeConnections,
                                onFileProgress = { bytesInFile, delta, phase ->
                                    updateEntryBytes(bytesInFile)
                                    reportProgress(entry.path, phase, delta, force = phase != "download")
                                }
                            )
                            updateEntryBytes(entry.size)
                            if (!entry.extract || alreadyDone) {
                                completedFiles.incrementAndGet()
                            }
                            reportProgress(entry.path, "download", force = true)
                        } catch (t: Throwable) {
                            failure.compareAndSet(null, t)
                            stopWorkers.set(true)
                        }
                    }
                }
                var idx = 0
                while (idx < futures.size) {
                    if (paused.get() || cancelled.get() || stopWorkers.get()) {
                        triggerImmediateAbort()
                        break
                    }
                    try {
                        futures[idx].get(100L, TimeUnit.MILLISECONDS)
                        idx++
                    } catch (_: TimeoutException) {
                        // Re-check abort flags promptly so Pause/Cancel interrupts immediately.
                    } catch (_: Throwable) {
                        idx++
                    }
                }
                if (paused.get() || cancelled.get() || stopWorkers.get()) {
                    triggerImmediateAbort()
                }
                for (f in futures) {
                    try {
                        f.get(2000L, TimeUnit.MILLISECONDS)
                    } catch (_: Throwable) {
                    }
                }
            } finally {
                workersTerminated = awaitWorkersTerminated()
            }

            if (cancelled.get()) {
                cleanupStagingAfterCancel(staging, gamesDir, cleanGameId, pool, workersTerminated)
                throw InstallCancelledException()
            }
            if (paused.get()) {
                throw InstallPausedException()
            }
            failure.get()?.let { err ->
                if (err is InstallCancelledException) {
                    cleanupStagingAfterCancel(staging, gamesDir, cleanGameId, pool, workersTerminated)
                    throw err
                }
                if (err is InstallPausedException) {
                    throw err
                }
                throw (err as? Exception) ?: IOException(err.message ?: "Download error", err)
            }

            // Phase 2: Extract verified base-game zip bundles sequentially in exact manifest order.
            // Keep .pending_<hash>.zip intact until finalize so interrupted Phase 2 resumes cleanly.
            try {
                executePhase2Bundles(
                    staging = staging,
                    baseFiles = baseFiles,
                    checkAbort = ::checkAbort,
                    onBeforeExtract = { entry ->
                        reportProgress(entry.path, "extract", force = true)
                    },
                    onAfterExtract = { entry ->
                        completedFiles.incrementAndGet()
                        reportProgress(entry.path, "extract", force = true)
                    }
                )
            } catch (e: InstallCancelledException) {
                staging.deleteRecursively()
                throw e
            }
        }

        if (GameCatalog.isGameProcessRunning(context) && AppSettings.getRunningGameId(context) == cleanGameId) {
            val lctx = AppSettings.wrapThemeContext(context)
            throw IOException(
                GamepadBridge.tr(
                    lctx,
                    "该游戏正在后台运行，请先退出游戏后再完成安装",
                    "このゲームは実行中です。インストールを完了する前にゲームを終了してください",
                    "This game is currently running. Please exit the game before finishing installation."
                )
            )
        }

        val finalDir = File(gamesDir, cleanGameId)
        if (!finalDir.canonicalPath.startsWith(gamesCanonPrefix)) {
            throw IOException("Unsafe install directory: ${finalDir.path}")
        }
        var backupOld: File? = null
        if (finalDir.exists()) {
            val candidate = File(gamesDir, ".import_old_${System.currentTimeMillis()}_$cleanGameId")
            if (!finalDir.renameTo(candidate)) {
                throw IOException("Cannot back up existing $cleanGameId; existing installation preserved")
            }
            backupOld = candidate
        }
        if (!staging.renameTo(finalDir)) {
            backupOld?.let { old ->
                if (!finalDir.exists()) old.renameTo(finalDir)
            }
            throw IOException("Failed to finalize install directory: ${finalDir.absolutePath}")
        }
        // Remove staging/resume markers and pending patch archives only after finalDir is safely in place
        // so a retry after an aborted finalize (e.g. game running or rename failure) preserves patched data.
        cleanupFinalizedMarkers(finalDir)
        backupOld?.let { runCatching { it.deleteRecursively() } }
        return finalDir
    }

    internal fun phase2Fingerprint(baseFiles: List<OnlineManifestEntry>): String {
        val md = MessageDigest.getInstance("SHA-256")
        for (e in baseFiles) {
            md.update("${e.path}\u0000${e.sha256}\u0000${e.size}\u0000${e.extract}\n".toByteArray(Charsets.UTF_8))
        }
        return digestToHex(md.digest())
    }

    /**
     * Inspects an existing staging directory before starting/resuming an install:
     * - Returns `true` if `.phase2_complete` matches the current manifest fingerprint, allowing
     *   the caller to skip Phase 1 and Phase 2 and proceed directly to finalize without overwriting
     *   already-patched files with unpatched base files.
     * - Otherwise deletes any stale `.phase2_complete` and clears any partial `.extracted_*.ok`
     *   markers so Phase 1 verifies/restores base files + `.pending_*.zip` and Phase 2 cleanly
     *   re-applies all patch archives in manifest order.
     */
    internal fun prepareStagingForResume(staging: File, baseFiles: List<OnlineManifestEntry>): Boolean {
        if (!staging.isDirectory) return false
        val expected = phase2Fingerprint(baseFiles)
        val phase2Marker = File(staging, PHASE2_COMPLETE_MARKER)
        if (phase2Marker.isFile) {
            val actual = runCatching { phase2Marker.readText(Charsets.UTF_8).trim() }.getOrNull()
            if (actual == expected) {
                return true
            }
            phase2Marker.delete()
        }
        staging.listFiles()?.forEach { f ->
            if (f.isFile && f.name.startsWith(".extracted_") && f.name.endsWith(".ok")) {
                f.delete()
            }
        }
        return false
    }

    internal fun executePhase2Bundles(
        staging: File,
        baseFiles: List<OnlineManifestEntry>,
        checkAbort: () -> Unit,
        onBeforeExtract: (OnlineManifestEntry) -> Unit = {},
        onAfterExtract: (OnlineManifestEntry) -> Unit = {}
    ) {
        for (entry in baseFiles) {
            if (!entry.extract) continue
            checkAbort()
            val extractMarker = File(staging, ".extracted_${entry.sha256.take(16)}.ok")
            if (extractMarker.isFile) continue
            val pendingZip = File(staging, ".pending_${entry.sha256.take(16)}.zip")
            if (!pendingZip.isFile) {
                throw IOException("Missing verified archive for extraction: ${entry.path}")
            }
            onBeforeExtract(entry)
            extractZipSafe(pendingZip, staging, checkAbort)
            extractMarker.writeText("ok\n")
            onAfterExtract(entry)
        }
        checkAbort()
        File(staging, PHASE2_COMPLETE_MARKER).writeText(phase2Fingerprint(baseFiles) + "\n")
    }

    internal fun cleanupFinalizedMarkers(finalDir: File) {
        finalDir.listFiles()?.forEach { f ->
            if (f.isFile && (
                f.name == STAGING_BASE_ONLY_MARKER ||
                f.name == PHASE2_COMPLETE_MARKER ||
                (f.name.startsWith(".extracted_") && f.name.endsWith(".ok")) ||
                (f.name.startsWith(".pending_") && f.name.endsWith(".zip"))
            )) {
                f.delete()
            }
        }
    }

    private fun cleanupStaleDiscardedStagings(gamesDir: File, cleanGameId: String) {
        val prefix = "${STAGING_DISCARD_PREFIX}${cleanGameId}_"
        val cutoffMs = System.currentTimeMillis() - 60_000L
        gamesDir.listFiles()?.forEach { f ->
            if (f.isDirectory && f.name.startsWith(prefix) && f.lastModified() < cutoffMs) {
                runCatching { f.deleteRecursively() }
            }
        }
    }

    private fun cleanupStagingAfterCancel(
        staging: File,
        gamesDir: File,
        cleanGameId: String,
        pool: ExecutorService,
        workersTerminated: Boolean
    ) {
        if (workersTerminated) {
            runCatching { staging.deleteRecursively() }
            return
        }
        val discard = File(gamesDir, "${STAGING_DISCARD_PREFIX}${cleanGameId}_${System.currentTimeMillis()}")
        val target = if (staging.exists() && staging.renameTo(discard)) discard else staging
        Thread({
            try {
                pool.awaitTermination(30L, TimeUnit.SECONDS)
            } catch (_: InterruptedException) {
            }
            runCatching { target.deleteRecursively() }
        }, "OnlineInstaller-StagingCleanup").apply { isDaemon = true }.start()
    }

    /**
     * Purges unknown/extracted files left in a legacy `.staging_<baseName>` directory created by an
     * older release that bundled Chinese patch extraction into base installation, while preserving
     * resumable base-game downloads (`.ALF`, `.part`, and `.pending_<hash>.zip` for base entries).
     */
    private fun sanitizeLegacyStagingIfNeeded(staging: File, baseFiles: List<OnlineManifestEntry>) {
        if (!staging.isDirectory) return
        val marker = File(staging, STAGING_BASE_ONLY_MARKER)
        if (marker.isFile) return

        val allowedFiles = HashSet<String>(baseFiles.size * 3)
        for (entry in baseFiles) {
            val target = safeChild(staging, entry.path)
            if (entry.extract) {
                allowedFiles.add(File(staging, ".pending_${entry.sha256.take(16)}.zip").canonicalPath)
                allowedFiles.add(File(target.parentFile, "${target.name}.part").canonicalPath)
            } else {
                allowedFiles.add(target.canonicalPath)
                allowedFiles.add(File(target.parentFile, "${target.name}.part").canonicalPath)
            }
        }
        staging.walkBottomUp().forEach { f ->
            if (f == staging) return@forEach
            if (f.isFile) {
                if (f.canonicalPath !in allowedFiles) {
                    f.delete()
                }
            } else if (f.isDirectory) {
                if (f.list()?.isEmpty() == true) {
                    f.delete()
                }
            }
        }
        marker.writeText("base_only=2\n")
    }

    /**
     * Downloads and SHA-256 verifies a single manifest entry.
     * For `entry.extract == true`, saves the verified archive as `.pending_<hash>.zip` for Phase 2
     * sequential extraction and returns `true` iff it was already extracted in a prior run.
     */
    private fun downloadAndVerifyEntry(
        cdnBase: String,
        staging: File,
        entry: OnlineManifestEntry,
        checkAbort: () -> Unit,
        shouldCleanupPart: () -> Boolean,
        activeConnections: MutableSet<HttpURLConnection>?,
        onFileProgress: (bytesInFile: Long, deltaBytes: Long, phase: String) -> Unit
    ): Boolean {
        val target = safeChild(staging, entry.path)
        val extractMarker = File(staging, ".extracted_${entry.sha256.take(16)}.ok")
        val pendingZip = File(staging, ".pending_${entry.sha256.take(16)}.zip")

        if (entry.extract && extractMarker.isFile) {
            onFileProgress(entry.size, 0L, "skip")
            return true
        }
        if (entry.extract && pendingZip.isFile && pendingZip.length() == entry.size) {
            onFileProgress(entry.size, 0L, "verify")
            if (sha256Hex(pendingZip, checkAbort) == entry.sha256) {
                return false
            }
            pendingZip.delete()
        }
        if (!entry.extract && target.isFile && target.length() == entry.size) {
            onFileProgress(entry.size, 0L, "verify")
            if (sha256Hex(target, checkAbort) == entry.sha256) {
                return true
            }
        }

        checkAbort()
        val partFile = File(target.parentFile, "${target.name}.part")
        try {
            target.parentFile?.mkdirs()
            val encodedKey = entry.key.split("/").joinToString("/") {
                URLEncoder.encode(it, "UTF-8").replace("+", "%20")
            }
            val fileUrl = "${cdnBase.trimEnd('/')}/files/$encodedKey"

            val streamedSha = downloadWithResume(
                url = fileUrl,
                partFile = partFile,
                expectedSize = entry.size,
                checkAbort = checkAbort,
                activeConnections = activeConnections
            ) { done, delta ->
                onFileProgress(done, delta, "download")
            }

            checkAbort()
            val actualSha = if (streamedSha != null) {
                streamedSha
            } else {
                onFileProgress(entry.size, 0L, "verify")
                sha256Hex(partFile, checkAbort)
            }
            if (actualSha != entry.sha256) {
                partFile.delete()
                throw IOException("SHA-256 mismatch for ${entry.path}")
            }

            checkAbort()
            val dest = if (entry.extract) pendingZip else target
            if (dest.exists()) dest.delete()
            if (!partFile.renameTo(dest)) {
                partFile.copyTo(dest, overwrite = true, bufferSize = 256 * 1024)
                partFile.delete()
            }
            return !entry.extract
        } finally {
            if (shouldCleanupPart() && partFile.exists()) {
                runCatching { partFile.delete() }
            }
        }
    }

    /**
     * Downloads [url] to [partFile] with HTTP Range resume.
     * When starting cleanly from byte 0, computes SHA-256 incrementally while streaming and
     * returns the hex digest to avoid a full-file re-read; returns `null` when resuming from
     * an existing partial file so the caller falls back to [sha256Hex].
     */
    private fun downloadWithResume(
        url: String,
        partFile: File,
        expectedSize: Long,
        checkAbort: () -> Unit,
        activeConnections: MutableSet<HttpURLConnection>?,
        onBytes: (doneInFile: Long, deltaBytes: Long) -> Unit
    ): String? {
        var lastErr: Exception? = null
        var rangeResets = 0
        for (attempt in 0 until 5) {
            checkAbort()
            var existing = if (partFile.isFile) partFile.length() else 0L
            if (existing > expectedSize) {
                partFile.delete()
                existing = 0L
            }
            if (existing == expectedSize && expectedSize > 0L) {
                onBytes(expectedSize, 0L)
                return null
            }
            if (existing > 0L) {
                onBytes(existing, 0L)
            }

            var conn: HttpURLConnection? = null
            try {
                conn = openConnection(url, readTimeoutMs = 30_000)
                activeConnections?.add(conn)
                checkAbort()
                if (existing > 0L) {
                    conn.setRequestProperty("Range", "bytes=$existing-")
                }
                val code = conn.responseCode
                val append: Boolean
                var written: Long
                when (code) {
                    416 -> {
                        // Range Not Satisfiable: discard stale partial file and restart from byte 0.
                        partFile.delete()
                        onBytes(0L, 0L)
                        if (rangeResets < 2) {
                            rangeResets++
                            continue
                        }
                        throw IOException("HTTP 416 Range Not Satisfiable for $url")
                    }
                    HttpURLConnection.HTTP_PARTIAL -> {
                        val contentRange = conn.getHeaderField("Content-Range")?.trim()
                        val expectedPrefix = "bytes $existing-"
                        if (contentRange == null || !contentRange.startsWith(expectedPrefix, ignoreCase = true)) {
                            partFile.delete()
                            onBytes(0L, 0L)
                            if (rangeResets < 2) {
                                rangeResets++
                                continue
                            }
                            throw IOException("Invalid Content-Range '$contentRange' (expected '$expectedPrefix') for $url")
                        }
                        append = existing > 0L
                        written = existing
                    }
                    HttpURLConnection.HTTP_OK -> {
                        if (existing > 0L) {
                            onBytes(0L, 0L)
                        }
                        append = false
                        written = 0L
                    }
                    else -> throw IOException("HTTP $code for $url")
                }

                val digest = if (!append && written == 0L) MessageDigest.getInstance("SHA-256") else null
                val buf = ByteArray(256 * 1024)
                checkAbort()
                BufferedInputStream(conn.inputStream, 256 * 1024).use { input ->
                    checkAbort()
                    BufferedOutputStream(FileOutputStream(partFile, append), 256 * 1024).use { output ->
                        while (true) {
                            checkAbort()
                            val n = input.read(buf)
                            if (n < 0) break
                            output.write(buf, 0, n)
                            digest?.update(buf, 0, n)
                            written += n
                            onBytes(written, n.toLong())
                        }
                        output.flush()
                    }
                }
                if (written != expectedSize) {
                    throw IOException("Truncated download: got $written / $expectedSize bytes")
                }
                onBytes(written, 0L)
                return digest?.let { digestToHex(it.digest()) }
            } catch (e: InstallPausedException) {
                throw e
            } catch (e: InstallCancelledException) {
                throw e
            } catch (e: InterruptedException) {
                Thread.currentThread().interrupt()
                checkAbort()
                throw InstallCancelledException()
            } catch (e: Exception) {
                checkAbort()
                lastErr = e
                if (attempt < 4) {
                    try {
                        Thread.sleep(1500L * (attempt + 1))
                    } catch (_: InterruptedException) {
                        Thread.currentThread().interrupt()
                        checkAbort()
                        throw InstallCancelledException()
                    }
                }
            } finally {
                conn?.let { c ->
                    activeConnections?.remove(c)
                    runCatching { c.disconnect() }
                }
            }
        }
        throw IOException("Download failed for $url: ${lastErr?.message}", lastErr)
    }

    private fun extractZipSafe(zipFile: File, destDir: File, checkAbort: () -> Unit) {
        destDir.mkdirs()
        val canonRoot = destDir.canonicalPath + File.separator
        val resolver = ArchiveExtractor.CaseInsensitivePathResolver(destDir)
        val buf = ByteArray(256 * 1024)
        ZipInputStream(BufferedInputStream(FileInputStream(zipFile), 256 * 1024)).use { zis ->
            while (true) {
                checkAbort()
                val entry = zis.nextEntry ?: break
                val name = entry.name.replace('\\', '/').trimStart('/')
                val segments = name.trimEnd('/').split('/')
                if (name.isEmpty() || segments.any { it == ".." || it == "." }) {
                    zis.closeEntry()
                    continue
                }
                val rawCheck = File(destDir, name)
                if (!rawCheck.canonicalPath.startsWith(canonRoot) && rawCheck.canonicalFile != resolver.canonRoot) {
                    throw IOException("Zip slip detected: ${entry.name}")
                }
                if (entry.isDirectory) {
                    val outDir = resolver.resolveDir(name, createDirs = true)
                        ?: throw IOException("Zip slip detected: ${entry.name}")
                    outDir.mkdirs()
                } else {
                    val outFile = resolver.resolveFile(
                        rawRelPath = name,
                        createParentDirs = true
                    ) ?: throw IOException("Zip slip detected: ${entry.name}")
                    outFile.parentFile?.mkdirs()
                    BufferedOutputStream(FileOutputStream(outFile), 256 * 1024).use { fos ->
                        while (true) {
                            checkAbort()
                            val n = zis.read(buf)
                            if (n < 0) break
                            fos.write(buf, 0, n)
                        }
                    }
                }
                zis.closeEntry()
            }
        }
    }

    private fun openConnection(url: String, readTimeoutMs: Int): HttpURLConnection {
        val conn = (URL(url).openConnection() as HttpURLConnection)
        conn.instanceFollowRedirects = true
        conn.connectTimeout = 15_000
        conn.readTimeout = readTimeoutMs
        conn.setRequestProperty("User-Agent", USER_AGENT)
        conn.setRequestProperty("Accept-Encoding", "identity")
        return conn
    }

    private fun safeChild(root: File, relPath: String): File {
        val out = File(root, relPath)
        val canonRoot = root.canonicalPath + File.separator
        if (!out.canonicalPath.startsWith(canonRoot)) {
            throw IOException("Path escapes root: $relPath")
        }
        return out
    }

    private val HEX_CHARS = "0123456789abcdef".toCharArray()

    private fun digestToHex(digest: ByteArray): String {
        val chars = CharArray(digest.size * 2)
        for (i in digest.indices) {
            val v = digest[i].toInt() and 0xFF
            chars[i * 2] = HEX_CHARS[v ushr 4]
            chars[i * 2 + 1] = HEX_CHARS[v and 0x0F]
        }
        return String(chars)
    }

    private fun sha256Hex(file: File, checkAbort: () -> Unit = {}): String {
        val md = MessageDigest.getInstance("SHA-256")
        val buf = ByteArray(256 * 1024)
        FileInputStream(file).use { fis ->
            while (true) {
                checkAbort()
                val n = fis.read(buf)
                if (n < 0) break
                md.update(buf, 0, n)
            }
        }
        return digestToHex(md.digest())
    }
}
