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
import java.util.concurrent.atomic.AtomicBoolean
import java.util.zip.ZipEntry
import java.util.zip.ZipInputStream
import java.util.zip.ZipOutputStream

class SaveManagerActivity : ThemedActivity(), GameAccentHost {
    companion object {
        private const val REQ_EXPORT_ZIP = 3001
        private const val REQ_IMPORT_ZIP = 3002
        private const val SAVE_SPACE_MARGIN_BYTES = 16L * 1024L * 1024L
    }

    private lateinit var gameId: String
    private lateinit var descriptor: GameDescriptor
    private lateinit var saveDir: File
    private lateinit var listView: ListView
    private lateinit var emptyView: TextView
    private lateinit var targetTitle: TextView
    private lateinit var targetSummary: TextView
    private var files: List<File> = emptyList()
    private lateinit var adapter: SaveFileAdapter
    private val dateFmt = SimpleDateFormat("yyyy-MM-dd HH:mm", Locale.getDefault())
    private val ioExecutor = Executors.newSingleThreadExecutor { r ->
        Thread(r, "SaveManagerIO").apply { isDaemon = true }
    }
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
            val exportable = files.filterNot { ErrorReportKit.isLogFile(it) }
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
        files = collectFiles(saveDir)
        val totalBytes = files.sumOf { it.length() }
        targetSummary.text = getString(R.string.save_manager_dir_summary, files.size, OnlineInstaller.formatSize(totalBytes))
        if (files.isEmpty()) {
            UiKit.bindEmptyState(emptyView, R.drawable.ic_save, getString(R.string.save_manager_empty))
            emptyView.visibility = View.VISIBLE
        } else {
            emptyView.visibility = View.GONE
        }
        adapter.notifyDataSetChanged()
    }

    private fun showSaveFileMenu(f: File) {
        val rel = f.relativeTo(saveDir).path
        if (ErrorReportKit.isLogFile(f)) {
            val options = arrayOf(
                getString(R.string.error_report_view),
                getString(R.string.error_report_share),
                getString(R.string.error_report_btn_export),
                getString(R.string.save_delete)
            )
            AlertDialog.Builder(this)
                .setTitle("$rel · ${OnlineInstaller.formatSize(f.length())}")
                .setItems(options) { _, which ->
                    when (which) {
                        0 -> ErrorReportKit.showFromFile(this, f)
                        1 -> ErrorReportKit.shareFromFile(this, f)
                        2 -> {
                            val report = ErrorReportKit.buildFromLogFile(this, f)
                            ErrorReportKit.startExport(this, report.exportText, f.name)
                        }
                        3 -> {
                            f.delete()
                            refresh()
                        }
                    }
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
                .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
            return
        }
        AlertDialog.Builder(this)
            .setTitle(rel)
            .setMessage("${OnlineInstaller.formatSize(f.length())} · ${dateFmt.format(Date(f.lastModified()))}")
            .setPositiveButton(R.string.ok, null)
            .setNegativeButton(R.string.save_delete) { _, _ ->
                if (blockIfGameRunning()) return@setNegativeButton
                f.delete()
                refresh()
            }
            .show()
            .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
    }

    private fun collectFiles(dir: File): List<File> {
        val out = mutableListOf<File>()
        dir.walkTopDown().forEach { if (it.isFile) out += it }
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
            val cacheDir = AppStorage.cacheDir(this)
            val stamp = System.currentTimeMillis()
            val stageDir = File(cacheDir, "save_import_$stamp")
            val rollbackDir = File(cacheDir, "save_rollback_$stamp")
            try {
                stageDir.mkdirs()
                val stageResolver = ArchiveExtractor.CaseInsensitivePathResolver(stageDir)
                var stagedCount = 0
                var stagedBytes = 0L
                val buf = ByteArray(64 * 1024)

                // Phase 1: Extract entire zip into temporary staging dir and verify integrity first.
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
                                createParentDirs = true,
                                purgeCaseDuplicates = true
                            ) ?: throw IOException("Unsafe zip entry: ${entry.name}")
                            stagedOut.parentFile?.mkdirs()
                            FileOutputStream(stagedOut).use { fos ->
                                while (true) {
                                    val n = zis.read(buf)
                                    if (n < 0) break
                                    fos.write(buf, 0, n)
                                    stagedBytes += n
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

                // Pre-flight disk space check on saveDir before modifying live saves.
                saveDir.mkdirs()
                val avail = StatFs(saveDir.absolutePath).availableBytes
                if (avail < stagedBytes + SAVE_SPACE_MARGIN_BYTES) {
                    throw IOException(getString(R.string.import_no_space))
                }

                // Phase 2: Copy validated files into live saveDir with backup/rollback protection.
                val canonSave = saveDir.canonicalFile
                val canonSavePrefix = canonSave.path + File.separator
                val liveResolver = ArchiveExtractor.CaseInsensitivePathResolver(canonSave)
                val stagedFiles = stageDir.walkTopDown().filter { it.isFile }.toList()
                val backedUpPairs = ArrayList<Pair<File, File>>() // rollbackFile -> liveTarget
                val newlyCreatedFiles = ArrayList<File>()
                var appliedCount = 0

                try {
                    for (src in stagedFiles) {
                        val rel = ArchiveExtractor.sanitizeRelPath(src.relativeTo(stageDir).path) ?: continue
                        val dst = liveResolver.resolveFile(
                            rawRelPath = rel,
                            createParentDirs = true,
                            purgeCaseDuplicates = true
                        )?.canonicalFile ?: continue
                        if (!dst.path.startsWith(canonSavePrefix)) continue

                        val actualRel = dst.relativeTo(canonSave).path.replace('\\', '/')
                        if (dst.isFile) {
                            val bak = File(rollbackDir, actualRel)
                            bak.parentFile?.mkdirs()
                            dst.copyTo(bak, overwrite = true)
                            backedUpPairs.add(bak to dst)
                        } else {
                            newlyCreatedFiles.add(dst)
                        }

                        dst.parentFile?.mkdirs()
                        val tmp = File(dst.parentFile, ".${dst.name}.$stamp.tmp")
                        try {
                            src.copyTo(tmp, overwrite = true)
                            if (!tmp.renameTo(dst)) {
                                tmp.copyTo(dst, overwrite = true)
                                tmp.delete()
                            }
                        } catch (t: Throwable) {
                            runCatching { tmp.delete() }
                            throw t
                        }
                        appliedCount++
                    }
                } catch (applyErr: Throwable) {
                    // Roll back live saveDir to its exact prior state on any mid-swap error.
                    for (added in newlyCreatedFiles) {
                        runCatching { added.delete() }
                    }
                    for ((bak, liveDst) in backedUpPairs) {
                        runCatching {
                            liveDst.parentFile?.mkdirs()
                            bak.copyTo(liveDst, overwrite = true)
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
                runOnUiThread {
                    safeDismissProgress(dlg)
                    if (!isFinishing && !isDestroyed) {
                        refresh()
                        Toast.makeText(this, R.string.save_import_failed_toast, Toast.LENGTH_SHORT).show()
                    }
                }
            } finally {
                runCatching { stageDir.deleteRecursively() }
                runCatching { rollbackDir.deleteRecursively() }
                opInProgress.set(false)
            }
        }
    }

    private inner class SaveFileAdapter : BaseAdapter() {
        override fun getCount(): Int = files.size
        override fun getItem(position: Int): File = files[position]
        override fun getItemId(position: Int): Long = position.toLong()

        override fun getView(position: Int, convertView: View?, parent: ViewGroup): View {
            val view = convertView ?: LayoutInflater.from(this@SaveManagerActivity)
                .inflate(R.layout.list_item_entry, parent, false)
            val f = getItem(position)
            val rel = f.relativeTo(saveDir).path
            view.findViewById<TextView>(R.id.title).text = rel
            view.findViewById<TextView>(R.id.meta).text =
                "${(f.length() + 1023) / 1024} KB · ${dateFmt.format(Date(f.lastModified()))}"
            val isLog = ErrorReportKit.isLogFile(f)
            val ext = f.extension.uppercase(Locale.ROOT)
            val chips = when {
                isLog -> listOf(UiKit.Chip(getString(R.string.save_tag_log), UiKit.Tone.WARNING))
                ext.isNotEmpty() -> listOf(UiKit.Chip(ext, UiKit.Tone.PRIMARY))
                else -> emptyList()
            }
            UiKit.bindChips(view, chips)
            if (chips.isNotEmpty() && !isLog) {
                view.findViewById<TextView>(R.id.chip1)?.let { UiKit.styleAccentChip(it, descriptor.accentColor) }
            }
            return view
        }
    }
}
