package io.github.eushullyhub

import android.app.AlertDialog
import android.content.Intent
import android.net.Uri
import android.os.Bundle
import android.view.LayoutInflater
import android.view.MenuItem
import android.view.View
import android.view.ViewGroup
import android.widget.BaseAdapter
import android.widget.Button
import android.widget.ListView
import android.widget.TextView
import android.widget.Toast
import java.io.File
import java.util.concurrent.Executors

/**
 * Lossless Chinese patch / MOD overlay manager styled after AliceHub's ModManagerActivity.
 * Automatically backs up overwritten files into `.eushullyhub_backup/` before applying a patch archive
 * (e.g. `mai/` CN patch) and supports one-tap lossless restoration.
 */
class ModManagerActivity : ThemedActivity(), GameAccentHost {
    companion object {
        private const val REQ_PICK_PATCH = 4001
        private const val BACKUP_DIR_NAME = ".eushullyhub_backup"
        private const val ADDED_MANIFEST = ".added_files.txt"
        private const val CN_MARKER = "cn_patch.marker"
    }

    private lateinit var gameId: String
    private lateinit var descriptor: GameDescriptor
    private var gameRoot: File? = null
    private lateinit var listView: ListView
    private lateinit var titleView: TextView
    private lateinit var summaryView: TextView
    private lateinit var emptyView: TextView
    private var backedUpFiles: List<File> = emptyList()
    private lateinit var adapter: BackupAdapter
    private val ioExecutor = Executors.newSingleThreadExecutor()

    override fun activeGameAccentColor(): Int =
        if (::descriptor.isInitialized) descriptor.accentColor else UiKit.primaryColor(this)

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_mod_manager)
        actionBar?.setDisplayHomeAsUpEnabled(true)

        gameId = intent.getStringExtra(GameHubActivity.EXTRA_GAME_ID) ?: GameCatalog.ID_BG0
        descriptor = GameCatalog.descriptorFor(this, gameId)
        gameRoot = GameList.findInstalledById(this, gameId)?.gameRoot
        title = "${descriptor.localizedTitle(this)} · ${getString(R.string.mod_mgr_activity_title)}"

        listView = findViewById(R.id.mod_mgr_version_list)
        val header = LayoutInflater.from(this).inflate(R.layout.mod_manager_header, listView, false)
        listView.addHeaderView(header, null, false)

        val accent = descriptor.accentColor
        header.findViewById<View>(R.id.mod_mgr_header_card)?.background =
            UiKit.accentCard(this, accent, R.dimen.ui_radius_card, clickable = false)

        titleView = header.findViewById(R.id.mod_mgr_title)
        summaryView = header.findViewById(R.id.mod_mgr_summary)
        emptyView = header.findViewById(R.id.mod_mgr_empty_view)

        val btnUpdate = header.findViewById<Button>(R.id.btn_mod_mgr_update)
        val btnLocal = header.findViewById<Button>(R.id.btn_mod_mgr_local)
        val btnDir = header.findViewById<Button>(R.id.btn_mod_mgr_switch_game)
        val btnRestore = header.findViewById<Button>(R.id.btn_mod_mgr_restore)

        btnUpdate.background = UiKit.accentButtonBackground(this, accent, 14f)
        btnUpdate.setTextColor(UiKit.contrastOn(accent))
        btnLocal.visibility = View.GONE
        (btnUpdate.layoutParams as? android.view.ViewGroup.MarginLayoutParams)?.marginEnd = 0
        UiKit.styleTonalAccentButton(btnDir, accent)
        UiKit.styleWhiteDangerButton(btnRestore)

        btnUpdate.setOnClickListener { pickPatchArchive() }
        btnDir.setOnClickListener {
            val path = gameRoot?.absolutePath ?: "-"
            AlertDialog.Builder(this)
                .setTitle(R.string.mod_mgr_game_dir)
                .setMessage(path)
                .setPositiveButton(R.string.ok, null)
                .setNeutralButton(GamepadBridge.tr(this, "复制路径", "パスをコピー", "Copy Path")) { _, _ ->
                    val cm = getSystemService(CLIPBOARD_SERVICE) as? android.content.ClipboardManager
                    cm?.setPrimaryClip(android.content.ClipData.newPlainText("Game Directory", path))
                    Toast.makeText(
                        this,
                        GamepadBridge.tr(this, "已复制路径", "パスをコピーしました", "Path copied"),
                        Toast.LENGTH_SHORT
                    ).show()
                }
                .show()
                .also { UiKit.tintAlertDialog(it, accent) }
        }
        btnRestore.setOnClickListener { confirmRestore() }

        adapter = BackupAdapter()
        listView.adapter = adapter
        refresh()
    }

    override fun onDestroy() {
        ioExecutor.shutdownNow()
        super.onDestroy()
    }

    override fun onOptionsItemSelected(item: MenuItem): Boolean {
        if (item.itemId == android.R.id.home) {
            finish()
            return true
        }
        return super.onOptionsItemSelected(item)
    }

    private fun backupDir(): File? = gameRoot?.let { File(it, BACKUP_DIR_NAME) }

    private fun refresh() {
        titleView.text = descriptor.localizedTitle(this)
        val bdir = backupDir()
        backedUpFiles = if (bdir != null && bdir.isDirectory) {
            bdir.walkTopDown()
                .filter { it.isFile && it.name != ADDED_MANIFEST }
                .sortedBy { it.name }
                .toList()
        } else emptyList()

        val addedCount = readAddedManifest(bdir).size
        val hasMai = gameRoot?.let { GameList.detectMaiPatch(it) } == true
        val totalTouched = backedUpFiles.size + addedCount
        summaryView.text = when {
            hasMai -> getString(R.string.mod_mgr_status_cn_installed)
            totalTouched > 0 -> getString(R.string.mod_mgr_status_files, totalTouched)
            else -> getString(R.string.mod_mgr_status_none)
        }

        if (backedUpFiles.isEmpty()) {
            val emptyText = if (hasMai) {
                getString(R.string.mod_mgr_status_cn_installed)
            } else {
                getString(R.string.mod_mgr_empty)
            }
            UiKit.bindEmptyState(emptyView, R.drawable.ic_extension, emptyText)
            emptyView.visibility = View.VISIBLE
        } else {
            emptyView.visibility = View.GONE
        }
        adapter.notifyDataSetChanged()
    }

    private fun pickPatchArchive() {
        val intent = Intent(Intent.ACTION_OPEN_DOCUMENT).apply {
            addCategory(Intent.CATEGORY_OPENABLE)
            type = "*/*"
        }
        @Suppress("DEPRECATION")
        startActivityForResult(intent, REQ_PICK_PATCH)
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        @Suppress("DEPRECATION")
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode == REQ_PICK_PATCH && resultCode == RESULT_OK) {
            val uri = data?.data ?: return
            installPatchArchive(uri)
        }
    }

    private fun installPatchArchive(uri: Uri) {
        val root = gameRoot ?: return
        val progress = InstallManager.showIndefiniteDialog(
            this,
            getString(R.string.mod_mgr_activity_title),
            getString(R.string.import_extracting),
            descriptor.accentColor
        )
        ioExecutor.execute {
            val stage = File(AppStorage.cacheDir(this), "patch_${System.currentTimeMillis()}")
            try {
                val res = ArchiveExtractor.extractUriToDirectory(this, uri, stage)
                if (res.passwordProtected) {
                    stage.deleteRecursively()
                    runOnUiThread {
                        progress.dismiss()
                        Toast.makeText(this, R.string.import_encrypted_hint, Toast.LENGTH_LONG).show()
                    }
                    return@execute
                }
                val payloadRoot = unwrapPatchDir(stage)
                val bdir = File(root, BACKUP_DIR_NAME).apply { mkdirs() }
                var copied = 0
                var hasMaiPatch = GameList.detectMaiPatch(payloadRoot)
                var hasBinOrAgf = false
                var hasWinHookOnly = false
                val patchFiles = payloadRoot.walkTopDown().filter { it.isFile }.toList()
                for (f in patchFiles) {
                    val low = f.name.lowercase()
                    if (low == "word.mai") hasMaiPatch = true
                    if (low.endsWith(".bin") || low.endsWith(".agf") || low.endsWith(".alf") || low.endsWith(".aai")) hasBinOrAgf = true
                    if (low.endsWith(".exe") || low.endsWith(".dll")) hasWinHookOnly = true
                }
                if (hasWinHookOnly && !hasBinOrAgf && !hasMaiPatch) {
                    stage.deleteRecursively()
                    runOnUiThread {
                        progress.dismiss()
                        AlertDialog.Builder(this)
                            .setTitle(R.string.mod_mgr_activity_title)
                            .setMessage(R.string.mod_mgr_win_only_error)
                            .setPositiveButton(R.string.ok, null)
                            .show()
                            .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
                    }
                    return@execute
                }
                val patchLooksGbk = !hasMaiPatch && GameList.sampleLooksGbk(payloadRoot)
                val addedSet = readAddedManifest(bdir).toMutableSet()
                patchFiles.forEach { src ->
                    val low = src.name.lowercase()
                    if (hasMaiPatch && (low.endsWith(".exe") || low.endsWith(".dll"))) return@forEach
                    val rel = src.relativeTo(payloadRoot).path
                    val dst = File(root, rel)
                    if (dst.exists()) {
                        val bak = File(bdir, rel)
                        if (!bak.exists()) {
                            bak.parentFile?.mkdirs()
                            dst.copyTo(bak, overwrite = false)
                        }
                    } else {
                        addedSet.add(rel)
                    }
                    dst.parentFile?.mkdirs()
                    src.copyTo(dst, overwrite = true)
                    copied++
                }
                if (addedSet.isNotEmpty()) {
                    File(bdir, ADDED_MANIFEST).writeText(addedSet.sorted().joinToString("\n") + "\n")
                }
                if (hasMaiPatch) {
                    File(root, CN_MARKER).delete()
                    AppSettings.setGameCodePage(this, gameId, 0)
                } else if (patchLooksGbk) {
                    File(root, CN_MARKER).writeText("applied=${System.currentTimeMillis()}\n")
                    AppSettings.setGameCodePage(this, gameId, 0)
                } else if (hasBinOrAgf) {
                    AppSettings.setGameCodePage(this, gameId, 0)
                }
                stage.deleteRecursively()
                runOnUiThread {
                    progress.dismiss()
                    refresh()
                    Toast.makeText(this, R.string.mod_mgr_applied_toast, Toast.LENGTH_SHORT).show()
                }
            } catch (e: Exception) {
                stage.deleteRecursively()
                runOnUiThread {
                    progress.dismiss()
                    Toast.makeText(this, getString(R.string.import_failed, e.message ?: "unknown"), Toast.LENGTH_LONG).show()
                }
            }
        }
    }

    private fun unwrapPatchDir(dir: File): File {
        var cur = dir
        repeat(3) {
            val kids = cur.listFiles() ?: return cur
            if (kids.size == 1 && kids[0].isDirectory) cur = kids[0] else return cur
        }
        return cur
    }

    private fun readAddedManifest(bdir: File?): List<String> {
        if (bdir == null) return emptyList()
        val f = File(bdir, ADDED_MANIFEST)
        if (!f.isFile) return emptyList()
        return runCatching { f.readLines().map { it.trim() }.filter { it.isNotEmpty() } }.getOrDefault(emptyList())
    }

    private fun confirmRestore() {
        val root = gameRoot ?: return
        val bdir = backupDir() ?: return
        val added = readAddedManifest(bdir)
        val hasMai = GameList.detectMaiPatch(root)
        if (backedUpFiles.isEmpty() && added.isEmpty() && !hasMai) {
            Toast.makeText(this, R.string.mod_mgr_no_backup_toast, Toast.LENGTH_SHORT).show()
            return
        }
        AlertDialog.Builder(this)
            .setTitle(R.string.mod_mgr_restore_backup)
            .setMessage(R.string.mod_mgr_restore_confirm)
            .setPositiveButton(R.string.confirm) { _, _ ->
                val canonRoot = root.canonicalFile
                val canonPrefix = canonRoot.path + File.separator
                backedUpFiles.forEach { bak ->
                    val rel = ArchiveExtractor.sanitizeRelPath(bak.relativeTo(bdir).path) ?: return@forEach
                    val dst = File(canonRoot, rel).canonicalFile
                    if (!dst.path.startsWith(canonPrefix)) return@forEach
                    dst.parentFile?.mkdirs()
                    bak.copyTo(dst, overwrite = true)
                }
                added.forEach { rawRel ->
                    val rel = ArchiveExtractor.sanitizeRelPath(rawRel) ?: return@forEach
                    val target = File(canonRoot, rel).canonicalFile
                    if (target.path.startsWith(canonPrefix) && target.isFile) target.delete()
                }
                val maiDir = root.listFiles()?.firstOrNull { it.isDirectory && it.name.equals("mai", ignoreCase = true) }
                if (maiDir != null) {
                    maiDir.walkBottomUp().forEach { f ->
                        if (f.isDirectory && (f.list()?.isEmpty() == true)) f.delete()
                    }
                    if (added.isEmpty() && hasMai) maiDir.deleteRecursively()
                }
                bdir.deleteRecursively()
                File(root, CN_MARKER).delete()
                AppSettings.setGameCodePage(this, gameId, 0)
                refresh()
                Toast.makeText(this, R.string.mod_mgr_restored_toast, Toast.LENGTH_SHORT).show()
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
            .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
    }

    private inner class BackupAdapter : BaseAdapter() {
        override fun getCount(): Int = backedUpFiles.size
        override fun getItem(position: Int): File = backedUpFiles[position]
        override fun getItemId(position: Int): Long = position.toLong()

        override fun getView(position: Int, convertView: View?, parent: ViewGroup): View {
            val view = convertView ?: LayoutInflater.from(this@ModManagerActivity)
                .inflate(R.layout.list_item_entry, parent, false)
            val f = getItem(position)
            val bdir = backupDir()
            val rel = if (bdir != null) f.relativeTo(bdir).path else f.name
            view.findViewById<TextView>(R.id.title).text = rel
            view.findViewById<TextView>(R.id.meta).text = OnlineInstaller.formatSize(f.length())
            UiKit.bindChips(view, listOf(UiKit.Chip(getString(R.string.mod_mgr_tag_backup), UiKit.Tone.WARNING)))
            return view
        }
    }
}
