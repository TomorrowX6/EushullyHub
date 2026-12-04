package io.github.eushullyhub

import android.app.AlertDialog
import android.app.Dialog
import android.content.ActivityNotFoundException
import android.content.Intent
import android.net.Uri
import android.os.Bundle
import android.os.StatFs
import android.view.LayoutInflater
import android.view.MenuItem
import android.view.View
import android.view.ViewGroup
import android.widget.BaseAdapter
import android.widget.Button
import android.widget.ListView
import android.widget.TextView
import android.widget.Toast
import java.io.BufferedInputStream
import java.io.BufferedOutputStream
import java.io.File
import java.io.FileInputStream
import java.io.FileOutputStream
import java.io.IOException
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.concurrent.Executors
import java.util.concurrent.RejectedExecutionException
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.atomic.AtomicInteger
import java.util.zip.ZipEntry
import java.util.zip.ZipInputStream
import java.util.zip.ZipOutputStream

class SaveManagerActivity : ThemedActivity(), GameAccentHost {
    companion object {
        private const val REQ_EXPORT_ZIP = 3001
        private const val REQ_IMPORT_ZIP = 3002
        private const val SAVE_SPACE_MARGIN_BYTES = 16L * 1024L * 1024L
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
            if (files.isEmpty()) {
                Toast.makeText(this, R.string.save_manager_empty, Toast.LENGTH_SHORT).show()
                return@setOnClickListener
            }
            AlertDialog.Builder(this)
                .setTitle(R.string.save_manager_clear)
                .setMessage(getString(R.string.save_clear_confirm_msg, files.size))
                .setPositiveButton(R.string.confirm) { _, _ ->
                    if (blockIfGameRunning() || !opInProgress.compareAndSet(false, true)) return@setPositiveButton
                    val dlg = InstallManager.showIndefiniteDialog(
                        this,
                        getString(R.string.save_manager_clear),
                        GamepadBridge.tr(this, "正在清理存档…", "セーブデータを削除中…", "Clearing saves..."),
                        descriptor.accentColor
                    )
                    activeProgressDialog = dlg
                    ioExecutor.execute {
                        try {
                            saveDir.listFiles()?.forEach { it.deleteRecursively() }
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
                        2 -> {
                            val report = ErrorReportKit.buildFromLogFile(this, f)
                            ErrorReportKit.startExport(this, report.exportText, f.name)
                        }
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
        ioExecutor.execute {
            try {
                val base = saveDir.canonicalFile
                val snapshot = collectFiles(saveDir).filterNot { ErrorReportKit.isLogFile(it) }
                val os = contentResolver.openOutputStream(uri)
                    ?: throw IOException("Cannot open export destination")
                os.use { rawOut ->
                    ZipOutputStream(BufferedOutputStream(rawOut, 64 * 1024)).use { zos ->
                        snapshot.forEach { f ->
                            val rel = f.canonicalFile.relativeTo(base).path.replace('\\', '/')
                            zos.putNextEntry(ZipEntry(rel))
                            FileInputStream(f).use { it.copyTo(zos) }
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
            } catch (_: Exception) {
                runOnUiThread {
                    safeDismissProgress(dlg)
                    if (!isFinishing && !isDestroyed) {
                        Toast.makeText(this, R.string.save_export_failed_toast, Toast.LENGTH_SHORT).show()
                    }
                }
            } finally {
                opInProgress.set(false)
            }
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
        ioExecutor.execute {
            saveDir.mkdirs()
            val workParent = saveDir.parentFile?.takeIf { it.isDirectory || it.mkdirs() } ?: AppStorage.cacheDir(this)
            val stamp = System.currentTimeMillis()
            val stageDir = File(workParent, ".${saveDir.name}_import_stage_$stamp")
            val rollbackDir = File(workParent, ".${saveDir.name}_import_rollback_$stamp")
            var rollbackAttempted = false
            var rollbackComplete = true
            try {
                stageDir.mkdirs()
                val stageResolver = ArchiveExtractor.CaseInsensitivePathResolver(stageDir)
                var stagedCount = 0
                var stagedBytes = 0L
                var lastStageSpaceCheck = 0L
                val buf = ByteArray(64 * 1024)

                // Phase 1: Extract entire zip into temporary staging dir on the save filesystem and verify integrity first.
                val ins = contentResolver.openInputStream(uri)
                    ?: throw IOException("Cannot open selected archive")
                ins.use { rawIn ->
                    ZipInputStream(BufferedInputStream(rawIn, 64 * 1024)).use { zis ->
                        while (true) {
                            val entry = zis.nextEntry ?: break
                            if (entry.isDirectory) {
                                zis.closeEntry()
                                continue
                            }
                            val rel = ArchiveExtractor.sanitizeRelPath(entry.name)
                            if (rel == null ||
                                rel.startsWith("__MACOSX/", ignoreCase = true) ||
                                rel.substringAfterLast('/').equals(".DS_Store", ignoreCase = true)
                            ) {
                                zis.closeEntry()
                                continue
                            }
                            val stagedOut = stageResolver.resolveFile(
                                rawRelPath = rel,
                                createParentDirs = true
                            ) ?: throw IOException("Unsafe zip entry: ${entry.name}")
                            stagedOut.parentFile?.mkdirs()
                            FileOutputStream(stagedOut).use { fos ->
                                while (true) {
                                    val n = zis.read(buf)
                                    if (n < 0) break
                                    fos.write(buf, 0, n)
                                    stagedBytes += n
                                    if (stagedBytes - lastStageSpaceCheck >= 4L * 1024L * 1024L) {
                                        lastStageSpaceCheck = stagedBytes
                                        if (StatFs(workParent.absolutePath).availableBytes < SAVE_SPACE_MARGIN_BYTES) {
                                            throw IOException(getString(R.string.import_no_space))
                                        }
                                    }
                                }
                            }
                            zis.closeEntry()
                            stagedCount++
                        }
                    }
                }

                if (stagedCount <= 0) {
                    throw IOException("Archive contains no valid save files")
                }

                // Plan targets and enumerate ALL existing case variants before modifying live saves.
                val canonSave = saveDir.canonicalFile
                val canonSavePrefix = canonSave.path + File.separator
                val liveResolver = ArchiveExtractor.CaseInsensitivePathResolver(canonSave)
                val stagedFiles = stageDir.walkTopDown().filter { it.isFile }.toList()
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
                    throw IOException("Archive contains no valid save files")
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

                // Phase 2: Move all existing case-variant originals into same-FS rollbackDir, then move staged files in.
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
                        from.copyTo(tmp, overwrite = true)
                        if (!tmp.renameTo(to)) {
                            tmp.copyTo(to, overwrite = true)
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
                    rollbackAttempted = true
                    rollbackComplete = true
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
                                    bak.copyTo(origLive, overwrite = true)
                                    val ok = origLive.isFile && origLive.length() == bak.length()
                                    if (ok) bak.delete()
                                    ok
                                }
                            }
                        }.getOrDefault(false)
                        if (!restored) {
                            rollbackComplete = false
                        }
                    }
                    throw applyErr
                }

                runOnUiThread {
                    safeDismissProgress(dlg)
                    if (!isFinishing && !isDestroyed) {
                        refresh()
                        Toast.makeText(this, getString(R.string.save_import_done_toast, appliedCount), Toast.LENGTH_SHORT).show()
                    }
                }
            } catch (_: Exception) {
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
            }
        }
    }

    private inner class SaveFileAdapter : BaseAdapter() {
        override fun getCount(): Int = files.size
        override fun getItem(position: Int): SaveFileItem = files[position]
        override fun getItemId(position: Int): Long = position.toLong()

        override fun getView(position: Int, convertView: View?, parent: ViewGroup): View {
            val view = convertView ?: LayoutInflater.from(this@SaveManagerActivity)
                .inflate(R.layout.list_item_entry, parent, false)
            val item = getItem(position)
            view.findViewById<TextView>(R.id.title).text = item.relativePath
            view.findViewById<TextView>(R.id.meta).text =
                "${(item.sizeBytes + 1023) / 1024} KB · ${dateFmt.format(Date(item.lastModifiedMs))}"
            val chips = when {
                item.isLog -> listOf(UiKit.Chip(getString(R.string.save_tag_log), UiKit.Tone.WARNING))
                item.extensionUpper.isNotEmpty() -> listOf(UiKit.Chip(item.extensionUpper, UiKit.Tone.PRIMARY))
                else -> emptyList()
            }
            UiKit.bindChips(view, chips)
            if (chips.isNotEmpty() && !item.isLog) {
                view.findViewById<TextView>(R.id.chip1)?.let { UiKit.styleAccentChip(it, descriptor.accentColor) }
            }
            return view
        }
    }
}
