package io.github.eushullyhub

import android.app.AlertDialog
import android.app.Dialog
import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Bundle
import android.os.StatFs
import android.provider.DocumentsContract
import android.view.LayoutInflater
import android.view.MenuItem
import android.view.View
import android.view.ViewGroup
import android.widget.BaseAdapter
import android.widget.Button
import android.widget.ListView
import android.widget.TextView
import android.widget.Toast
import java.io.BufferedOutputStream
import java.io.File
import java.io.FileInputStream
import java.io.IOException
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.concurrent.Executors
import java.util.concurrent.RejectedExecutionException
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.atomic.AtomicInteger
import java.util.zip.ZipEntry
import java.util.zip.ZipOutputStream

class SaveManagerActivity : ThemedActivity(), GameAccentHost {
    companion object {
        private const val REQ_EXPORT_ZIP = 3001
        private const val REQ_IMPORT_ZIP = 3002
        private const val REQ_IMPORT_DIR = 3003
        private const val SAVE_BACKUP_KEEP = 5
        private const val SAVE_SPACE_MARGIN_BYTES = 16L * 1024L * 1024L
        private const val MAX_IMPORT_DIR_DEPTH = 16

        private fun isBackupableSaveFile(file: File): Boolean =
            file.isFile && !file.name.startsWith(".") && !SaveBackupRestore.isDiagnosticLogFile(file.name)

        private fun hasExistingSavesInDir(dir: File): Boolean =
            dir.isDirectory && dir.walkTopDown().any(::isBackupableSaveFile)

        internal fun listSaveBackupsFor(context: Context, gameId: String): List<File> =
            AppStorage.backupDir(context, gameId).listFiles()
                ?.filter { it.isFile && it.name.endsWith(".zip") }
                ?.sortedByDescending { it.name }
                .orEmpty()

        /**
         * Zips every save in [saveDir] into the backup folder before an import, clear, or restore
         * overwrites them, keeping the newest [SAVE_BACKUP_KEEP]. Returns null if there was
         * nothing to back up.
         */
        internal fun backupSavesInDir(context: Context, saveDir: File, gameId: String): File? {
            if (!saveDir.isDirectory) return null
            val files = saveDir.walkTopDown().filter(::isBackupableSaveFile).toList()
            if (files.isEmpty()) return null
            val dir = AppStorage.backupDir(context, gameId)
            dir.mkdirs()
            val stamp = SimpleDateFormat("yyyyMMdd_HHmmss_SSS", Locale.US).format(Date())
            val out = File(dir, "SaveData_$stamp.zip")
            val tmp = File(dir, ".${out.name}.tmp")
            try {
                ZipOutputStream(tmp.outputStream().buffered()).use { zos ->
                    for (f in files) {
                        val zipEntry = ZipEntry("SaveData/" + f.relativeTo(saveDir).invariantSeparatorsPath)
                        val lastModified = f.lastModified()
                        if (lastModified > 0L) {
                            zipEntry.time = lastModified
                        }
                        zos.putNextEntry(zipEntry)
                        f.inputStream().buffered().use { it.copyTo(zos) }
                        zos.closeEntry()
                    }
                }
                if (!tmp.isFile || tmp.length() <= 0L) {
                    throw IOException("Backup archive is empty")
                }
                if (!tmp.renameTo(out)) {
                    throw IOException("Cannot write save backup")
                }
            } catch (e: Exception) {
                tmp.delete()
                throw e
            }
            listSaveBackupsFor(context, gameId).drop(SAVE_BACKUP_KEEP).forEach { it.delete() }
            return out
        }
    }

    private data class SaveFileItem(
        val file: File,
        val relativePath: String,
        val sizeBytes: Long,
        val lastModifiedMs: Long,
        val isLog: Boolean,
        val extensionUpper: String
    )

    private lateinit var gameId: String
    private lateinit var descriptor: GameDescriptor
    private lateinit var saveDir: File
    private lateinit var listView: ListView
    private lateinit var emptyView: TextView
    private lateinit var targetTitle: TextView
    private lateinit var targetSummary: TextView
    private var files: List<SaveFileItem> = emptyList()
    private lateinit var adapter: SaveFileAdapter
    private val dateFmt = SimpleDateFormat("yyyy-MM-dd HH:mm", Locale.getDefault())
    private val ioExecutor = Executors.newSingleThreadExecutor { r ->
        Thread(r, "SaveManagerIO").apply { isDaemon = true }
    }
    private val refreshGeneration = AtomicInteger(0)
    private val opInProgress = AtomicBoolean(false)
    private var activeProgressDialog: Dialog? = null

    override fun activeGameAccentColor(): Int =
        if (::descriptor.isInitialized) descriptor.accentColor else UiKit.primaryColor(this)

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_save_manager)
        actionBar?.setDisplayHomeAsUpEnabled(true)

        gameId = intent.getStringExtra(GameHubActivity.EXTRA_GAME_ID) ?: GameCatalog.ID_BG0
        descriptor = GameCatalog.descriptorFor(this, gameId)
        saveDir = AppStorage.gameSaveDir(this, gameId)
        title = "${descriptor.localizedTitle(this)} · ${getString(R.string.action_save_manager)}"

        listView = findViewById(R.id.save_file_list)
        val header = LayoutInflater.from(this).inflate(R.layout.save_manager_header, listView, false)
        listView.addHeaderView(header, null, false)

        val accent = descriptor.accentColor
        header.findViewById<View>(R.id.save_header_card)?.background =
            UiKit.accentCard(this, accent, R.dimen.ui_radius_card, clickable = false)

        targetTitle = header.findViewById(R.id.save_target_title)
        targetSummary = header.findViewById(R.id.save_target_summary)
        emptyView = header.findViewById(R.id.save_empty_view)

        val btnImport = header.findViewById<Button>(R.id.btn_import_saves)
        val btnExport = header.findViewById<Button>(R.id.btn_export_saves)
        val btnPath = header.findViewById<Button>(R.id.btn_switch_game)
        val btnClear = header.findViewById<Button>(R.id.btn_clear_saves)

        UiKit.styleTonalAccentButton(btnImport, accent)
        UiKit.styleTonalAccentButton(btnExport, accent)
        UiKit.styleTonalAccentButton(btnPath, accent)
        UiKit.styleWhiteDangerButton(btnClear)

        btnImport.setOnClickListener {
            if (opInProgress.get()) return@setOnClickListener
            if (blockIfGameRunning()) return@setOnClickListener
            showImportDialog()
        }
        btnExport.setOnClickListener {
            if (opInProgress.get()) return@setOnClickListener
            val exportable = files.filterNot { it.isLog }
            if (exportable.isEmpty()) {
                Toast.makeText(this, R.string.save_manager_empty, Toast.LENGTH_SHORT).show()
                return@setOnClickListener
            }
            val intent = Intent(Intent.ACTION_CREATE_DOCUMENT).apply {
                addCategory(Intent.CATEGORY_OPENABLE)
                type = "application/zip"
                putExtra(Intent.EXTRA_TITLE, "${gameId}_saves_pc.zip")
            }
            try {
                @Suppress("DEPRECATION")
                startActivityForResult(intent, REQ_EXPORT_ZIP)
            } catch (_: ActivityNotFoundException) {
                Toast.makeText(this, R.string.picker_unavailable, Toast.LENGTH_SHORT).show()
            }
        }
        btnPath.setOnClickListener {
            val path = saveDir.absolutePath
            AlertDialog.Builder(this)
                .setTitle(R.string.save_manager_switch_dir)
                .setMessage(path)
                .setPositiveButton(R.string.ok, null)
                .setNeutralButton(GamepadBridge.tr(this, "复制路径", "パスをコピー", "Copy Path")) { _, _ ->
                    val cm = getSystemService(CLIPBOARD_SERVICE) as? android.content.ClipboardManager
                    cm?.setPrimaryClip(android.content.ClipData.newPlainText("Save Directory", path))
                    Toast.makeText(
                        this,
                        GamepadBridge.tr(this, "已复制路径", "パスをコピーしました", "Path copied"),
                        Toast.LENGTH_SHORT
                    ).show()
                }
                .show()
                .also { UiKit.tintAlertDialog(it, accent) }
        }
        btnClear.setOnClickListener {
            if (opInProgress.get()) return@setOnClickListener
            if (blockIfGameRunning()) return@setOnClickListener
            val clearableCount = files.count { !SaveBackupRestore.isDiagnosticLogFile(it.file.name) }
            if (clearableCount == 0) {
                Toast.makeText(this, R.string.save_manager_empty, Toast.LENGTH_SHORT).show()
                return@setOnClickListener
            }
            AlertDialog.Builder(this)
                .setTitle(R.string.save_manager_clear)
                .setMessage(getString(R.string.save_clear_confirm_msg, clearableCount))
                .setPositiveButton(R.string.confirm) { _, _ ->
                    if (blockIfGameRunning() || !opInProgress.compareAndSet(false, true)) return@setPositiveButton
                    val dlg = InstallManager.showIndefiniteDialog(
                        this,
                        getString(R.string.save_manager_clear),
                        GamepadBridge.tr(this, "正在清理存档…", "セーブデータを削除中…", "Clearing saves..."),
                        descriptor.accentColor
                    )
                    activeProgressDialog = dlg
                    val appCtx = applicationContext
                    ioExecutor.execute {
                        try {
                            if (isThisGameRunning()) {
                                throw IOException("Game is running")
                            }
                            backupSavesInDir(appCtx, saveDir, gameId)
                            SaveBackupRestore.clearSaveFiles(saveDir)
                            runOnUiThread {
                                safeDismissProgress(dlg)
                                if (!isFinishing && !isDestroyed) {
                                    refresh()
                                    Toast.makeText(this, R.string.save_cleared_toast, Toast.LENGTH_SHORT).show()
                                }
                            }
                        } catch (_: Exception) {
                            runOnUiThread {
                                safeDismissProgress(dlg)
                                if (!isFinishing && !isDestroyed) {
                                    refresh()
                                }
                            }
                        } finally {
                            opInProgress.set(false)
                        }
                    }
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
                .also { UiKit.tintAlertDialog(it, accent) }
        }

        adapter = SaveFileAdapter()
        listView.adapter = adapter
        listView.setOnItemClickListener { _, _, pos, _ ->
            val idx = pos - listView.headerViewsCount
            val f = files.getOrNull(idx) ?: return@setOnItemClickListener
            showSaveFileMenu(f)
        }
        refresh()
    }

    override fun onDestroy() {
        refreshGeneration.incrementAndGet()
        try { if (activeProgressDialog?.isShowing == true) activeProgressDialog?.dismiss() } catch (_: Throwable) {}
        activeProgressDialog = null
        ioExecutor.shutdownNow()
        super.onDestroy()
    }

    private fun safeDismissProgress(dlg: Dialog) {
        if (activeProgressDialog === dlg) {
            activeProgressDialog = null
        }
        try {
            if (dlg.isShowing) dlg.dismiss()
        } catch (_: Throwable) {
        }
    }

    private fun isThisGameRunning(): Boolean =
        GameCatalog.isGameProcessRunning(this) && AppSettings.getRunningGameId(this) == gameId

    private fun blockIfGameRunning(): Boolean {
        if (!isThisGameRunning()) return false
        val name = descriptor.localizedTitle(this)
        AlertDialog.Builder(this)
            .setTitle(R.string.action_save_manager)
            .setMessage(
                GamepadBridge.tr(
                    this,
                    "《$name》正在后台运行，请先退出游戏后再导入或修改存档。",
                    "「$name」が実行中です。セーブデータのインポートや変更前にゲームを終了してください。",
                    "\"$name\" is currently running. Please exit the game before importing or modifying saves."
                )
            )
            .setPositiveButton(R.string.ok, null)
            .show()
            .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
        return true
    }

    override fun onOptionsItemSelected(item: MenuItem): Boolean {
        if (item.itemId == android.R.id.home) {
            finish()
            return true
        }
        return super.onOptionsItemSelected(item)
    }

    private fun refresh() {
        targetTitle.text = descriptor.localizedTitle(this)
        val gen = refreshGeneration.incrementAndGet()
        val dir = saveDir
        try {
            ioExecutor.execute {
                val items = runCatching {
                    collectFiles(dir).map { f ->
                        val rel = f.relativeTo(dir).path
                        SaveFileItem(
                            file = f,
                            relativePath = rel,
                            sizeBytes = f.length(),
                            lastModifiedMs = f.lastModified(),
                            isLog = ErrorReportKit.isLogFile(f),
                            extensionUpper = f.extension.uppercase(Locale.ROOT)
                        )
                    }.sortedByDescending { it.lastModifiedMs }
                }.getOrDefault(emptyList())
                val totalBytes = items.sumOf { it.sizeBytes }
                runOnUiThread {
                    if (isFinishing || isDestroyed || refreshGeneration.get() != gen) return@runOnUiThread
                    files = items
                    targetSummary.text = getString(
                        R.string.save_manager_dir_summary,
                        items.size,
                        OnlineInstaller.formatSize(totalBytes)
                    )
                    if (items.isEmpty()) {
                        UiKit.bindEmptyState(emptyView, R.drawable.ic_save, getString(R.string.save_manager_empty))
                        emptyView.visibility = View.VISIBLE
                    } else {
                        emptyView.visibility = View.GONE
                    }
                    adapter.notifyDataSetChanged()
                }
            }
        } catch (_: RejectedExecutionException) {
        }
    }

    private fun deleteSingleFile(file: File) {
        try {
            ioExecutor.execute {
                runCatching { file.delete() }
                runOnUiThread {
                    if (!isFinishing && !isDestroyed) {
                        refresh()
                    }
                }
            }
        } catch (_: RejectedExecutionException) {
        }
    }

    private fun showSaveFileMenu(item: SaveFileItem) {
        val f = item.file
        val rel = item.relativePath
        if (item.isLog) {
            val options = arrayOf(
                getString(R.string.error_report_view),
                getString(R.string.error_report_share),
                getString(R.string.error_report_btn_export),
                getString(R.string.save_delete)
            )
            AlertDialog.Builder(this)
                .setTitle("$rel · ${OnlineInstaller.formatSize(item.sizeBytes)}")
                .setItems(options) { _, which ->
                    when (which) {
                        0 -> ErrorReportKit.showFromFile(this, f)
                        1 -> ErrorReportKit.shareFromFile(this, f)
                        2 -> ErrorReportKit.exportFromFile(this, f, f.name)
                        3 -> deleteSingleFile(f)
                    }
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
                .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
            return
        }
        AlertDialog.Builder(this)
            .setTitle(rel)
            .setMessage("${OnlineInstaller.formatSize(item.sizeBytes)} · ${dateFmt.format(Date(item.lastModifiedMs))}")
            .setPositiveButton(R.string.ok, null)
            .setNegativeButton(R.string.save_delete) { _, _ ->
                if (blockIfGameRunning()) return@setNegativeButton
                deleteSingleFile(f)
            }
            .show()
            .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
    }

    private fun collectFiles(dir: File): List<File> {
        val out = mutableListOf<File>()
        dir.walkTopDown()
            .onEnter { it == dir || !it.name.startsWith(".") }
            .forEach { if (it.isFile && !it.name.startsWith(".")) out += it }
        return out.sortedByDescending { it.lastModified() }
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        @Suppress("DEPRECATION")
        super.onActivityResult(requestCode, resultCode, data)
        val uri = data?.data ?: return
        if (resultCode != RESULT_OK) return
        when (requestCode) {
            REQ_EXPORT_ZIP -> exportZip(uri)
            REQ_IMPORT_ZIP -> importZip(uri)
            REQ_IMPORT_DIR -> importDirectory(uri)
        }
    }

    private fun showImportDialog() {
        val accent = descriptor.accentColor
        val latestBackup = listSaveBackupsFor(this, gameId).firstOrNull()
        val options = mutableListOf(
            getString(R.string.save_import_opt_files),
            getString(R.string.save_import_opt_dir)
        )
        if (latestBackup != null) {
            options.add(getString(R.string.save_import_opt_restore_backup, formatBackupTime(latestBackup)))
        }
        AlertDialog.Builder(this)
            .setTitle(R.string.save_import_title)
            .setItems(options.toTypedArray()) { _, which ->
                when (which) {
                    0 -> confirmImportOverwrite { chooseImportFiles() }
                    1 -> confirmImportOverwrite { chooseImportDirectory() }
                    2 -> latestBackup?.let { confirmRestoreBackup(it) }
                }
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
            .also { UiKit.tintAlertDialog(it, accent) }
    }

    private fun confirmImportOverwrite(proceed: () -> Unit) {
        if (!hasExistingSavesInDir(saveDir)) {
            proceed()
            return
        }
        AlertDialog.Builder(this)
            .setTitle(R.string.save_import_title)
            .setMessage(R.string.save_import_overwrite_msg)
            .setPositiveButton(R.string.ok) { _, _ -> proceed() }
            .setNegativeButton(R.string.cancel, null)
            .show()
            .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
    }

    private fun chooseImportFiles() {
        val intent = Intent(Intent.ACTION_OPEN_DOCUMENT).apply {
            addCategory(Intent.CATEGORY_OPENABLE)
            type = "*/*"
            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
        }
        try {
            @Suppress("DEPRECATION")
            startActivityForResult(intent, REQ_IMPORT_ZIP)
        } catch (_: ActivityNotFoundException) {
            Toast.makeText(this, R.string.picker_unavailable, Toast.LENGTH_SHORT).show()
        }
    }

    private fun chooseImportDirectory() {
        val intent = Intent(Intent.ACTION_OPEN_DOCUMENT_TREE).apply {
            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
        }
        try {
            @Suppress("DEPRECATION")
            startActivityForResult(intent, REQ_IMPORT_DIR)
        } catch (_: ActivityNotFoundException) {
            Toast.makeText(this, R.string.picker_unavailable, Toast.LENGTH_SHORT).show()
        }
    }

    private fun formatBackupTime(backup: File): String =
        SimpleDateFormat("yyyy-MM-dd HH:mm", Locale.getDefault()).format(Date(backup.lastModified()))

    private fun confirmRestoreBackup(backup: File) {
        AlertDialog.Builder(this)
            .setTitle(R.string.save_import_title)
            .setMessage(getString(R.string.save_restore_backup_confirm_msg, formatBackupTime(backup)))
            .setPositiveButton(R.string.ok) { _, _ -> restoreFromBackup(backup) }
            .setNegativeButton(R.string.cancel, null)
            .show()
            .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
    }

    private fun restoreFromBackup(backup: File) {
        if (blockIfGameRunning()) return
        if (!opInProgress.compareAndSet(false, true)) return
        val dlg = InstallManager.showIndefiniteDialog(
            this,
            getString(R.string.save_import_title),
            GamepadBridge.tr(this, "正在恢复自动备份…", "バックアップを復元中…", "Restoring backup..."),
            descriptor.accentColor
        )
        activeProgressDialog = dlg
        val appCtx = applicationContext
        try {
            ioExecutor.execute {
                try {
                    if (isThisGameRunning()) {
                        throw IOException("Game is running")
                    }
                    val count = SaveBackupRestore.restore(backup, saveDir, beforeSwap = {
                        if (isThisGameRunning()) {
                            throw IOException("Game is running")
                        }
                        backupSavesInDir(appCtx, saveDir, gameId)
                    })
                    runOnUiThread {
                        safeDismissProgress(dlg)
                        if (!isFinishing && !isDestroyed) {
                            refresh()
                            AlertDialog.Builder(this)
                                .setTitle(R.string.save_import_done_title)
                                .setMessage(getString(R.string.save_restore_backup_done_msg, count))
                                .setPositiveButton(R.string.ok, null)
                                .show()
                                .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
                        }
                    }
                } catch (_: Throwable) {
                    runOnUiThread {
                        safeDismissProgress(dlg)
                        if (!isFinishing && !isDestroyed) {
                            refresh()
                            Toast.makeText(this, R.string.save_import_failed_toast, Toast.LENGTH_SHORT).show()
                        }
                    }
                } finally {
                    opInProgress.set(false)
                    runOnUiThread { safeDismissProgress(dlg) }
                }
            }
        } catch (_: Throwable) {
            opInProgress.set(false)
            safeDismissProgress(dlg)
        }
    }

    private fun applyStagedSavesAtomically(
        appCtx: Context,
        workParent: File,
        stageDir: File,
        rollbackDir: File,
        stamp: Long,
        ignoreHidden: Boolean,
        onRollbackOutcome: (attempted: Boolean, complete: Boolean) -> Unit
    ): Int {
        val canonSave = saveDir.canonicalFile
        val canonSavePrefix = canonSave.path + File.separator
        val liveResolver = ArchiveExtractor.CaseInsensitivePathResolver(canonSave)
        val stagedFiles = stageDir.walkTopDown()
            .filter { it.isFile }
            .filter { f ->
                if (ignoreHidden && (f.name.startsWith(".") || SaveBackupRestore.isDiagnosticLogFile(f.name))) {
                    return@filter false
                }
                val rel = ArchiveExtractor.sanitizeRelPath(f.relativeTo(stageDir).path)
                rel != null &&
                    !rel.startsWith("__MACOSX/", ignoreCase = true) &&
                    !rel.substringAfterLast('/').equals(".DS_Store", ignoreCase = true)
            }
            .toList()
        if (stagedFiles.isEmpty()) {
            throw IOException("No valid save files found")
        }
        val stagedBytes = stagedFiles.sumOf { it.length() }
        val seenVariantPaths = HashSet<String>()
        var existingBackupBytes = 0L
        val planned = ArrayList<Triple<File, File, List<File>>>(stagedFiles.size)
        for (src in stagedFiles) {
            val rel = ArchiveExtractor.sanitizeRelPath(src.relativeTo(stageDir).path) ?: continue
            val variants = liveResolver.findCaseVariants(rel)
            val dst = if (variants.isNotEmpty()) {
                variants[0]
            } else {
                liveResolver.resolveFile(rawRelPath = rel, createParentDirs = false)?.canonicalFile ?: continue
            }
            if (!dst.path.startsWith(canonSavePrefix)) continue
            for (variant in variants) {
                if (seenVariantPaths.add(variant.path)) {
                    existingBackupBytes += variant.length()
                }
            }
            planned.add(Triple(src, dst, variants))
        }
        if (planned.isEmpty()) {
            throw IOException("No valid save files found")
        }

        // Pre-flight disk space check:
        // - On the same filesystem, staged files and existing originals already occupy their blocks and
        //   atomic renameTo uses 0 extra payload bytes, so only the safety margin is required here
        //   (and any fallback copy checks destination space explicitly before copying).
        // - Across different filesystems, budget incoming copies on saveDir and backup copies on workParent.
        val sameFs = runCatching {
            android.system.Os.stat(workParent.absolutePath).st_dev ==
                android.system.Os.stat(canonSave.absolutePath).st_dev
        }.getOrElse { workParent.canonicalFile == canonSave.parentFile }
        if (sameFs) {
            if (StatFs(canonSave.absolutePath).availableBytes < SAVE_SPACE_MARGIN_BYTES) {
                throw IOException(getString(R.string.import_no_space))
            }
        } else {
            if (StatFs(canonSave.absolutePath).availableBytes < stagedBytes + SAVE_SPACE_MARGIN_BYTES ||
                StatFs(workParent.absolutePath).availableBytes < existingBackupBytes + SAVE_SPACE_MARGIN_BYTES
            ) {
                throw IOException(getString(R.string.import_no_space))
            }
        }

        if (isThisGameRunning()) {
            throw IOException("Game is running")
        }

        // Auto-backup existing live saves before applying imported saves.
        backupSavesInDir(appCtx, saveDir, gameId)

        // Move all existing case-variant originals into same-FS rollbackDir, then move staged files in.
        val movedToRollback = ArrayList<Pair<File, File>>() // rollbackFile -> originalLiveFile
        val backedUpOriginalPaths = HashSet<String>()
        val writtenTargets = LinkedHashSet<File>()
        var appliedCount = 0

        fun moveFileSameFsFirst(from: File, to: File) {
            val toParent = to.parentFile ?: throw IOException("Missing parent for ${to.absolutePath}")
            toParent.mkdirs()
            if (from.renameTo(to)) return
            // Copy fallback allocates extra bytes on the destination filesystem; check before writing.
            if (StatFs(toParent.absolutePath).availableBytes < from.length() + SAVE_SPACE_MARGIN_BYTES) {
                throw IOException(getString(R.string.import_no_space))
            }
            val tmp = File(toParent, ".${to.name}.$stamp.tmp")
            try {
                from.copyTo(tmp, overwrite = true, bufferSize = 256 * 1024)
                if (!tmp.renameTo(to)) {
                    tmp.copyTo(to, overwrite = true, bufferSize = 256 * 1024)
                    tmp.delete()
                }
                from.delete()
            } catch (t: Throwable) {
                runCatching { tmp.delete() }
                throw t
            }
        }

        try {
            for ((src, dst, variants) in planned) {
                for (variant in variants) {
                    if (variant.isFile && backedUpOriginalPaths.add(variant.path)) {
                        val origRel = variant.relativeTo(canonSave).path.replace('\\', '/')
                        val bak = File(rollbackDir, origRel)
                        moveFileSameFsFirst(variant, bak)
                        movedToRollback.add(bak to variant)
                    }
                }
                writtenTargets.add(dst)
                moveFileSameFsFirst(src, dst)
                appliedCount++
            }
        } catch (applyErr: Throwable) {
            var complete = true
            for (written in writtenTargets) {
                runCatching { if (written.exists()) written.delete() }
            }
            for ((bak, origLive) in movedToRollback.asReversed()) {
                val restored = runCatching {
                    if (!bak.isFile) {
                        false
                    } else {
                        origLive.parentFile?.mkdirs()
                        if (origLive.exists()) origLive.delete()
                        if (bak.renameTo(origLive)) {
                            true
                        } else {
                            bak.copyTo(origLive, overwrite = true, bufferSize = 256 * 1024)
                            val ok = origLive.isFile && origLive.length() == bak.length()
                            if (ok) bak.delete()
                            ok
                        }
                    }
                }.getOrDefault(false)
                if (!restored) {
                    complete = false
                }
            }
            onRollbackOutcome(true, complete)
            throw applyErr
        }
        return appliedCount
    }

    private fun showRetainedRollbackAlert(retainedRollbackPath: String) {
        AlertDialog.Builder(this)
            .setTitle(R.string.save_manager_import)
            .setMessage(
                GamepadBridge.tr(
                    this,
                    "存档导入失败且部分原始存档未能自动还原。原始备份已保留在以下目录，请清理存储空间后手动恢复：\n$retainedRollbackPath",
                    "セーブのインポートに失敗し、一部の元データを自動復元できませんでした。元のバックアップは次のフォルダに保持されています：\n$retainedRollbackPath",
                    "Save import failed and some originals could not be restored automatically. Your original backups were kept intact at:\n$retainedRollbackPath"
                )
            )
            .setPositiveButton(R.string.ok, null)
            .show()
            .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
    }

    private fun importDirectory(treeUri: Uri) {
        if (blockIfGameRunning()) return
        if (!opInProgress.compareAndSet(false, true)) return
        val dlg = InstallManager.showIndefiniteDialog(
            this,
            getString(R.string.save_manager_import),
            GamepadBridge.tr(this, "正在导入存档文件夹…", "セーブフォルダをインポート中…", "Importing save folder..."),
            descriptor.accentColor
        )
        activeProgressDialog = dlg
        val appCtx = applicationContext
        try {
            ioExecutor.execute {
                saveDir.mkdirs()
                val workParent = saveDir.parentFile?.takeIf { it.isDirectory || it.mkdirs() } ?: AppStorage.cacheDir(appCtx)
                val stamp = System.currentTimeMillis()
                val stageDir = File(workParent, ".${saveDir.name}_import_dir_stage_$stamp")
                val rollbackDir = File(workParent, ".${saveDir.name}_import_dir_rollback_$stamp")
                var rollbackAttempted = false
                var rollbackComplete = true
                try {
                    if (StatFs(workParent.absolutePath).availableBytes < SAVE_SPACE_MARGIN_BYTES) {
                        throw IOException(getString(R.string.import_no_space))
                    }
                    stageDir.mkdirs()
                    val stageCanonPrefix = stageDir.canonicalPath + File.separator
                    val rootDocId = DocumentsContract.getTreeDocumentId(treeUri)
                    val visitedDocIds = HashSet<String>().apply { add(rootDocId) }
                    val copyBuf = ByteArray(256 * 1024)
                    var stagedBytes = 0L
                    var lastSpaceCheckBytes = 0L

                    fun ensureStagingSpace(extraNeeded: Long) {
                        val avail = StatFs(workParent.absolutePath).availableBytes
                        if (avail < extraNeeded.coerceAtLeast(0L) + SAVE_SPACE_MARGIN_BYTES) {
                            throw IOException(getString(R.string.import_no_space))
                        }
                    }

                    fun copyTree(parentDocId: String, dest: File, depth: Int) {
                        if (depth > MAX_IMPORT_DIR_DEPTH) return
                        dest.mkdirs()
                        val childrenUri = DocumentsContract.buildChildDocumentsUriUsingTree(treeUri, parentDocId)
                        val projection = arrayOf(
                            DocumentsContract.Document.COLUMN_DOCUMENT_ID,
                            DocumentsContract.Document.COLUMN_DISPLAY_NAME,
                            DocumentsContract.Document.COLUMN_MIME_TYPE,
                            DocumentsContract.Document.COLUMN_SIZE
                        )
                        appCtx.contentResolver.query(childrenUri, projection, null, null, null)?.use { c ->
                            val idIdx = c.getColumnIndex(DocumentsContract.Document.COLUMN_DOCUMENT_ID)
                            val nameIdx = c.getColumnIndex(DocumentsContract.Document.COLUMN_DISPLAY_NAME)
                            val mimeIdx = c.getColumnIndex(DocumentsContract.Document.COLUMN_MIME_TYPE)
                            val sizeIdx = c.getColumnIndex(DocumentsContract.Document.COLUMN_SIZE)
                            if (idIdx < 0 || nameIdx < 0) return
                            while (c.moveToNext()) {
                                if (c.isNull(idIdx) || c.isNull(nameIdx)) continue
                                val docId = c.getString(idIdx)?.takeIf { it.isNotEmpty() } ?: continue
                                val name = c.getString(nameIdx)?.takeIf { it.isNotEmpty() } ?: continue
                                if (name.startsWith(".") || name == "__MACOSX" || SaveBackupRestore.isDiagnosticLogFile(name)) continue
                                if ('/' in name || '\\' in name || name == "..") continue
                                val isDir = mimeIdx >= 0 && !c.isNull(mimeIdx) &&
                                    c.getString(mimeIdx) == DocumentsContract.Document.MIME_TYPE_DIR
                                val target = File(dest, name)
                                if (!target.canonicalPath.startsWith(stageCanonPrefix)) continue
                                if (isDir) {
                                    if (depth < MAX_IMPORT_DIR_DEPTH && visitedDocIds.add(docId)) {
                                        copyTree(docId, target, depth + 1)
                                    }
                                } else {
                                    val docSize = if (sizeIdx >= 0 && !c.isNull(sizeIdx)) {
                                        runCatching { c.getLong(sizeIdx) }.getOrDefault(-1L)
                                    } else -1L
                                    if (docSize >= 1024L * 1024L || stagedBytes - lastSpaceCheckBytes >= 4L * 1024L * 1024L) {
                                        lastSpaceCheckBytes = stagedBytes
                                        ensureStagingSpace(docSize.coerceAtLeast(0L))
                                    }
                                    val docUri = DocumentsContract.buildDocumentUriUsingTree(treeUri, docId)
                                    appCtx.contentResolver.openInputStream(docUri)?.use { input ->
                                        BufferedOutputStream(target.outputStream(), copyBuf.size).use { out ->
                                            while (true) {
                                                val n = input.read(copyBuf)
                                                if (n < 0) break
                                                out.write(copyBuf, 0, n)
                                                stagedBytes += n
                                                if (stagedBytes - lastSpaceCheckBytes >= 4L * 1024L * 1024L) {
                                                    lastSpaceCheckBytes = stagedBytes
                                                    ensureStagingSpace(0L)
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    copyTree(rootDocId, stageDir, 0)

                    val applied = applyStagedSavesAtomically(
                        appCtx = appCtx,
                        workParent = workParent,
                        stageDir = stageDir,
                        rollbackDir = rollbackDir,
                        stamp = stamp,
                        ignoreHidden = true,
                        onRollbackOutcome = { attempted, complete ->
                            rollbackAttempted = attempted
                            rollbackComplete = complete
                        }
                    )
                    runOnUiThread {
                        safeDismissProgress(dlg)
                        if (!isFinishing && !isDestroyed) {
                            refresh()
                            Toast.makeText(this, getString(R.string.save_import_done_toast, applied), Toast.LENGTH_SHORT).show()
                        }
                    }
                } catch (_: Throwable) {
                    val retainedRollbackPath = if (rollbackAttempted && !rollbackComplete && rollbackDir.exists()) {
                        rollbackDir.absolutePath
                    } else {
                        null
                    }
                    runOnUiThread {
                        safeDismissProgress(dlg)
                        if (!isFinishing && !isDestroyed) {
                            refresh()
                            if (retainedRollbackPath != null) {
                                showRetainedRollbackAlert(retainedRollbackPath)
                            } else {
                                Toast.makeText(this, R.string.save_import_failed_toast, Toast.LENGTH_SHORT).show()
                            }
                        }
                    }
                } finally {
                    runCatching { stageDir.deleteRecursively() }
                    if (!rollbackAttempted || rollbackComplete) {
                        runCatching { rollbackDir.deleteRecursively() }
                    }
                    opInProgress.set(false)
                    runOnUiThread { safeDismissProgress(dlg) }
                }
            }
        } catch (_: Throwable) {
            opInProgress.set(false)
            safeDismissProgress(dlg)
        }
    }

    private fun exportZip(uri: Uri) {
        if (!opInProgress.compareAndSet(false, true)) return
        val dlg = InstallManager.showIndefiniteDialog(
            this,
            getString(R.string.save_manager_export),
            GamepadBridge.tr(this, "正在导出存档…", "セーブデータをエクスポート中…", "Exporting saves..."),
            descriptor.accentColor
        )
        activeProgressDialog = dlg
        try {
            ioExecutor.execute {
                try {
                    val base = saveDir.canonicalFile
                    val snapshot = collectFiles(saveDir).filterNot { ErrorReportKit.isLogFile(it) }
                    val os = contentResolver.openOutputStream(uri)
                        ?: throw IOException("Cannot open export destination")
                    os.use { rawOut ->
                        ZipOutputStream(BufferedOutputStream(rawOut, 256 * 1024)).use { zos ->
                            snapshot.forEach { f ->
                                val rel = f.canonicalFile.relativeTo(base).path.replace('\\', '/')
                                zos.putNextEntry(ZipEntry(rel))
                                FileInputStream(f).use { it.copyTo(zos, bufferSize = 256 * 1024) }
                                zos.closeEntry()
                            }
                        }
                    }
                    runOnUiThread {
                        safeDismissProgress(dlg)
                        if (!isFinishing && !isDestroyed) {
                            Toast.makeText(this, getString(R.string.save_export_done_toast, snapshot.size), Toast.LENGTH_SHORT).show()
                        }
                    }
                } catch (_: Throwable) {
                    runOnUiThread {
                        safeDismissProgress(dlg)
                        if (!isFinishing && !isDestroyed) {
                            Toast.makeText(this, R.string.save_export_failed_toast, Toast.LENGTH_SHORT).show()
                        }
                    }
                } finally {
                    opInProgress.set(false)
                    runOnUiThread { safeDismissProgress(dlg) }
                }
            }
        } catch (_: Throwable) {
            opInProgress.set(false)
            safeDismissProgress(dlg)
        }
    }

    private fun importZip(uri: Uri) {
        if (blockIfGameRunning()) return
        if (!opInProgress.compareAndSet(false, true)) return
        val dlg = InstallManager.showIndefiniteDialog(
            this,
            getString(R.string.save_manager_import),
            GamepadBridge.tr(this, "正在验证并导入存档…", "セーブデータを検証・インポート中…", "Verifying and importing saves..."),
            descriptor.accentColor
        )
        activeProgressDialog = dlg
        val appCtx = applicationContext
        try {
            ioExecutor.execute {
                saveDir.mkdirs()
                val workParent = saveDir.parentFile?.takeIf { it.isDirectory || it.mkdirs() } ?: AppStorage.cacheDir(appCtx)
                val stamp = System.currentTimeMillis()
                val stageDir = File(workParent, ".${saveDir.name}_import_stage_$stamp")
                val rollbackDir = File(workParent, ".${saveDir.name}_import_rollback_$stamp")
                var rollbackAttempted = false
                var rollbackComplete = true
                try {
                    stageDir.mkdirs()
                    // Phase 1: Extract entire archive into temporary staging dir on the save filesystem via
                    // ArchiveExtractor (handles ZIP/7z/RAR and Shift-JIS/GBK/UTF-8 entry names safely).
                    val extractRes = ArchiveExtractor.extractUriToDirectory(
                        context = appCtx,
                        uri = uri,
                        destDir = stageDir,
                        spaceMarginBytes = SAVE_SPACE_MARGIN_BYTES
                    )
                    if (extractRes.passwordProtected) {
                        throw IOException(getString(R.string.import_encrypted_hint))
                    }

                    val appliedCount = applyStagedSavesAtomically(
                        appCtx = appCtx,
                        workParent = workParent,
                        stageDir = stageDir,
                        rollbackDir = rollbackDir,
                        stamp = stamp,
                        ignoreHidden = false,
                        onRollbackOutcome = { attempted, complete ->
                            rollbackAttempted = attempted
                            rollbackComplete = complete
                        }
                    )

                    runOnUiThread {
                        safeDismissProgress(dlg)
                        if (!isFinishing && !isDestroyed) {
                            refresh()
                            Toast.makeText(this, getString(R.string.save_import_done_toast, appliedCount), Toast.LENGTH_SHORT).show()
                        }
                    }
                } catch (_: Throwable) {
                    val retainedRollbackPath = if (rollbackAttempted && !rollbackComplete && rollbackDir.exists()) {
                        rollbackDir.absolutePath
                    } else {
                        null
                    }
                    runOnUiThread {
                        safeDismissProgress(dlg)
                        if (!isFinishing && !isDestroyed) {
                            refresh()
                            if (retainedRollbackPath != null) {
                                showRetainedRollbackAlert(retainedRollbackPath)
                            } else {
                                Toast.makeText(this, R.string.save_import_failed_toast, Toast.LENGTH_SHORT).show()
                            }
                        }
                    }
                } finally {
                    runCatching { stageDir.deleteRecursively() }
                    if (!rollbackAttempted || rollbackComplete) {
                        runCatching { rollbackDir.deleteRecursively() }
                    }
                    opInProgress.set(false)
                    runOnUiThread { safeDismissProgress(dlg) }
                }
            }
        } catch (_: Throwable) {
            opInProgress.set(false)
            safeDismissProgress(dlg)
        }
    }

    private class SaveViewHolder(
        val title: TextView,
        val meta: TextView,
        val chip1: TextView,
        var chipMode: Int = 0 // 0=unset, 1=log, 2=accent
    )

    private inner class SaveFileAdapter : BaseAdapter() {
        private val logTagLabel: String by lazy { getString(R.string.save_tag_log) }

        override fun getCount(): Int = files.size
        override fun getItem(position: Int): SaveFileItem = files[position]
        override fun getItemId(position: Int): Long = position.toLong()

        override fun getView(position: Int, convertView: View?, parent: ViewGroup): View {
            val view: View
            val holder: SaveViewHolder
            if (convertView != null && convertView.tag is SaveViewHolder) {
                view = convertView
                holder = view.tag as SaveViewHolder
            } else {
                view = LayoutInflater.from(this@SaveManagerActivity)
                    .inflate(R.layout.list_item_entry, parent, false)
                holder = SaveViewHolder(
                    title = view.findViewById(R.id.title),
                    meta = view.findViewById(R.id.meta),
                    chip1 = view.findViewById(R.id.chip1)
                )
                view.findViewById<View>(R.id.chip2)?.visibility = View.GONE
                view.findViewById<View>(R.id.chip3)?.visibility = View.GONE
                view.tag = holder
            }
            val item = getItem(position)
            holder.title.text = item.relativePath
            holder.meta.text =
                "${(item.sizeBytes + 1023) / 1024} KB · ${dateFmt.format(Date(item.lastModifiedMs))}"
            when {
                item.isLog -> {
                    holder.chip1.visibility = View.VISIBLE
                    holder.chip1.text = logTagLabel
                    if (holder.chipMode != 1) {
                        UiKit.styleChip(holder.chip1, UiKit.Tone.WARNING)
                        holder.chipMode = 1
                    }
                }
                item.extensionUpper.isNotEmpty() -> {
                    holder.chip1.visibility = View.VISIBLE
                    holder.chip1.text = item.extensionUpper
                    if (holder.chipMode != 2) {
                        UiKit.styleAccentChip(holder.chip1, descriptor.accentColor)
                        holder.chipMode = 2
                    }
                }
                else -> {
                    holder.chip1.visibility = View.GONE
                }
            }
            return view
        }
    }
}
