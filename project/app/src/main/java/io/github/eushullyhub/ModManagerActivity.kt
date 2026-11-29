package io.github.eushullyhub

import android.app.Activity
import android.app.AlertDialog
import android.app.ProgressDialog
import android.content.Context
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
 * Lossless Chinese patch / MOD overlay manager modeled after AliceHub's ModManagerActivity.
 * Automatically backs up overwritten files into `.eushullyhub_backup/` before applying a patch archive
 * (e.g. `0.6汉化.7z` or `战女神ZERO汉化补丁.rar`) and supports one-tap restoration.
 */
class ModManagerActivity : Activity() {
    companion object {
        private const val REQ_PICK_PATCH = 4001
        private const val BACKUP_DIR_NAME = ".eushullyhub_backup"
        private const val ADDED_MANIFEST = ".added_files.txt"
        private const val CN_MARKER = "cn_patch.marker"
    }

    private lateinit var gameId: String
    private var gameRoot: File? = null
    private lateinit var listView: ListView
    private lateinit var titleView: TextView
    private lateinit var summaryView: TextView
    private lateinit var emptyView: TextView
    private var backedUpFiles: List<File> = emptyList()
    private lateinit var adapter: BackupAdapter
    private val ioExecutor = Executors.newSingleThreadExecutor()

    override fun attachBaseContext(newBase: Context) {
        super.attachBaseContext(AppSettings.wrapContext(newBase))
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        AppSettings.applyTheme(this)
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_mod_manager)
        actionBar?.setDisplayHomeAsUpEnabled(true)

        gameId = intent.getStringExtra(GameHubActivity.EXTRA_GAME_ID) ?: GameCatalog.ID_BG0
        gameRoot = GameList.findInstalledById(this, gameId)?.gameRoot

        listView = findViewById(R.id.mod_mgr_version_list)
        val header = LayoutInflater.from(this).inflate(R.layout.mod_manager_header, listView, false)
        listView.addHeaderView(header, null, false)

        titleView = header.findViewById(R.id.mod_mgr_title)
        summaryView = header.findViewById(R.id.mod_mgr_summary)
        emptyView = header.findViewById(R.id.mod_mgr_empty_view)

        header.findViewById<Button>(R.id.btn_mod_mgr_update).setOnClickListener { pickPatchArchive() }
        header.findViewById<Button>(R.id.btn_mod_mgr_local).setOnClickListener { pickPatchArchive() }
        header.findViewById<Button>(R.id.btn_mod_mgr_switch_game).setOnClickListener {
            Toast.makeText(this, gameRoot?.absolutePath ?: "-", Toast.LENGTH_LONG).show()
        }
        header.findViewById<Button>(R.id.btn_mod_mgr_restore).setOnClickListener { confirmRestore() }

        adapter = BackupAdapter()
        listView.adapter = adapter
        refresh()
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
        val desc = GameCatalog.findById(gameId)
        titleView.text = desc?.localizedTitle(this) ?: gameId
        val bdir = backupDir()
        backedUpFiles = if (bdir != null && bdir.isDirectory) {
            bdir.walkTopDown()
                .filter { it.isFile && it.name != ADDED_MANIFEST }
                .sortedBy { it.name }
                .toList()
        } else {
            emptyList()
        }
        val addedCount = readAddedManifest(bdir).size
        val hasMai = gameRoot?.let { GameList.detectMaiPatch(it) } == true
        val statusTag = if (hasMai) "mai/ 汉化已生效 · " else ""
        summaryView.text = "${statusTag}${backedUpFiles.size} backed-up, $addedCount added · ${gameRoot?.absolutePath ?: ""}"
        emptyView.text = if (hasMai) {
            "已安装开放式 mai/ 汉化补丁（mai/word.mai + mai/sc/ + mai/img/），引擎启动时将自动加载简体中文脚本与界面图。点击上方“一键还原原文件”可无损卸载。"
        } else {
            getString(R.string.mod_mgr_empty)
        }
        emptyView.visibility = if (backedUpFiles.isEmpty()) View.VISIBLE else View.GONE
        adapter.notifyDataSetChanged()
    }

    private fun pickPatchArchive() {
        val intent = Intent(Intent.ACTION_OPEN_DOCUMENT).apply {
            addCategory(Intent.CATEGORY_OPENABLE)
            type = "*/*"
        }
        startActivityForResult(intent, REQ_PICK_PATCH)
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode == REQ_PICK_PATCH && resultCode == RESULT_OK) {
            val uri = data?.data ?: return
            installPatchArchive(uri)
        }
    }

    @Suppress("DEPRECATION")
    private fun installPatchArchive(uri: Uri) {
        val root = gameRoot ?: return
        val progress = ProgressDialog(this).apply {
            setTitle(getString(R.string.mod_mgr_activity_title))
            setMessage(getString(R.string.import_extracting))
            setCancelable(false)
            show()
        }
        ioExecutor.execute {
            val stage = File(AppStorage.cacheDir(this), "patch_${System.currentTimeMillis()}")
            try {
                val res = ArchiveExtractor.extractUriToDirectory(this, uri, stage)
                if (res.passwordProtected) {
                    stage.deleteRecursively()
                    runOnUiThread {
                        progress.dismiss()
                        Toast.makeText(this, getString(R.string.import_encrypted_hint, root.absolutePath), Toast.LENGTH_LONG).show()
                    }
                    return@execute
                }
                // Unwrap single top-level wrapper folder if present
                val payloadRoot = unwrapPatchDir(stage)
                val bdir = File(root, BACKUP_DIR_NAME).apply { mkdirs() }
                var copied = 0
                var looksLikeGbkPatch = false
                var hasMaiPatch = GameList.detectMaiPatch(payloadRoot)
                var hasBinOrAgf = false
                var hasWinHookOnly = false
                val patchFiles = payloadRoot.walkTopDown().filter { it.isFile }.toList()
                for (f in patchFiles) {
                    val low = f.name.lowercase()
                    if (low == "word.mai") hasMaiPatch = true
                    if (low.endsWith(".bin") || low.endsWith(".agf") || low.endsWith(".alf") || low.endsWith(".aai")) {
                        hasBinOrAgf = true
                    }
                    if (low.endsWith(".exe") || low.endsWith(".dll")) {
                        hasWinHookOnly = true
                    }
                }
                if (hasWinHookOnly && !hasBinOrAgf && !hasMaiPatch) {
                    stage.deleteRecursively()
                    runOnUiThread {
                        progress.dismiss()
                        AlertDialog.Builder(this)
                            .setTitle(R.string.mod_mgr_activity_title)
                            .setMessage("该补丁包仅包含 Windows 加密加壳程序（.EXE/.DLL），无法在 Android 原生引擎中直接加载。\n\n请使用标准开放文件汉化补丁（如 mai/ 目录 + word.mai + sc/*.BIN + img/*.AGF）或解包后的 .BIN / .AGF 汉化包。")
                            .setPositiveButton(R.string.ok, null)
                            .show()
                    }
                    return@execute
                }
                val addedSet = readAddedManifest(bdir).toMutableSet()
                patchFiles.forEach { src ->
                    val low = src.name.lowercase()
                    // For mai/ patches, skip unneeded Windows-only AGE_cn.exe / mai.dll binaries
                    if (hasMaiPatch && (low.endsWith(".exe") || low.endsWith(".dll"))) {
                        return@forEach
                    }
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
                    if (!hasMaiPatch && (low.endsWith(".bin") || low == "jprun.dll" || low == "winhook.dll")) {
                        looksLikeGbkPatch = true
                    }
                }
                if (addedSet.isNotEmpty()) {
                    File(bdir, ADDED_MANIFEST).writeText(addedSet.sorted().joinToString("\n") + "\n")
                }
                if (hasMaiPatch) {
                    // mai/word.mai is auto-detected natively over CP932; keep encoding on Auto
                    File(root, CN_MARKER).delete()
                    AppSettings.setGameCodePage(this, gameId, 0)
                } else if (looksLikeGbkPatch) {
                    File(root, CN_MARKER).writeText("applied=${System.currentTimeMillis()}\n")
                    AppSettings.setGameCodePage(this, gameId, 936)
                }
                stage.deleteRecursively()
                runOnUiThread {
                    progress.dismiss()
                    refresh()
                    val msg = if (hasMaiPatch) {
                        "已应用 mai/ 简体中文汉化补丁（$copied 个文件）"
                    } else {
                        "Applied $copied files"
                    }
                    Toast.makeText(this, msg, Toast.LENGTH_LONG).show()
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
        return runCatching {
            f.readLines().map { it.trim() }.filter { it.isNotEmpty() }
        }.getOrDefault(emptyList())
    }

    private fun confirmRestore() {
        val root = gameRoot ?: return
        val bdir = backupDir() ?: return
        val added = readAddedManifest(bdir)
        val hasMai = GameList.detectMaiPatch(root)
        if (backedUpFiles.isEmpty() && added.isEmpty() && !hasMai) {
            Toast.makeText(this, "No backup files to restore", Toast.LENGTH_SHORT).show()
            return
        }
        val summary = "Restore ${backedUpFiles.size} original files and remove ${added.size} added patch files?"
        AlertDialog.Builder(this)
            .setTitle(R.string.mod_mgr_restore_backup)
            .setMessage(summary)
            .setPositiveButton(R.string.confirm) { _, _ ->
                backedUpFiles.forEach { bak ->
                    val rel = bak.relativeTo(bdir).path
                    val dst = File(root, rel)
                    dst.parentFile?.mkdirs()
                    bak.copyTo(dst, overwrite = true)
                }
                added.forEach { rel ->
                    val target = File(root, rel)
                    if (target.isFile) target.delete()
                }
                // Clean up empty mai/ subdirectories (or whole mai/ if added by patch)
                val maiDir = root.listFiles()?.firstOrNull {
                    it.isDirectory && it.name.equals("mai", ignoreCase = true)
                }
                if (maiDir != null) {
                    maiDir.walkBottomUp().forEach { f ->
                        if (f.isDirectory && (f.list()?.isEmpty() == true)) f.delete()
                    }
                    if (added.isEmpty() && hasMai) {
                        maiDir.deleteRecursively()
                    }
                }
                bdir.deleteRecursively()
                File(root, CN_MARKER).delete()
                AppSettings.setGameCodePage(this, gameId, 0)
                refresh()
                Toast.makeText(this, "Restored original files", Toast.LENGTH_SHORT).show()
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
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
            view.findViewById<TextView>(R.id.meta).text = "${(f.length() + 1023) / 1024} KB (backup)"
            val chip1 = view.findViewById<TextView>(R.id.chip1)
            UiKit.applyChip(chip1, "BACKUP", UiKit.Tone.WARNING)
            chip1.visibility = View.VISIBLE
            return view
        }
    }
}
