package io.github.eushullyhub

import android.app.Activity
import android.app.AlertDialog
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
import java.io.FileInputStream
import java.io.FileOutputStream
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.zip.ZipEntry
import java.util.zip.ZipInputStream
import java.util.zip.ZipOutputStream

class SaveManagerActivity : Activity() {
    companion object {
        private const val REQ_EXPORT_ZIP = 3001
        private const val REQ_IMPORT_ZIP = 3002
    }

    private lateinit var gameId: String
    private lateinit var saveDir: File
    private lateinit var listView: ListView
    private lateinit var emptyView: TextView
    private lateinit var targetTitle: TextView
    private lateinit var targetSummary: TextView
    private var files: List<File> = emptyList()
    private lateinit var adapter: SaveFileAdapter
    private val dateFmt = SimpleDateFormat("yyyy-MM-dd HH:mm", Locale.getDefault())

    override fun attachBaseContext(newBase: Context) {
        super.attachBaseContext(AppSettings.wrapContext(newBase))
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        AppSettings.applyTheme(this)
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_save_manager)
        actionBar?.setDisplayHomeAsUpEnabled(true)

        gameId = intent.getStringExtra(GameHubActivity.EXTRA_GAME_ID) ?: GameCatalog.ID_BG0
        saveDir = AppStorage.gameSaveDir(this, gameId)

        listView = findViewById(R.id.save_file_list)
        val header = LayoutInflater.from(this).inflate(R.layout.save_manager_header, listView, false)
        listView.addHeaderView(header, null, false)

        targetTitle = header.findViewById(R.id.save_target_title)
        targetSummary = header.findViewById(R.id.save_target_summary)
        emptyView = header.findViewById(R.id.save_empty_view)

        header.findViewById<Button>(R.id.btn_import_saves).setOnClickListener {
            val intent = Intent(Intent.ACTION_OPEN_DOCUMENT).apply {
                addCategory(Intent.CATEGORY_OPENABLE)
                type = "application/zip"
            }
            startActivityForResult(intent, REQ_IMPORT_ZIP)
        }
        header.findViewById<Button>(R.id.btn_export_saves).setOnClickListener {
            val intent = Intent(Intent.ACTION_CREATE_DOCUMENT).apply {
                addCategory(Intent.CATEGORY_OPENABLE)
                type = "application/zip"
                putExtra(Intent.EXTRA_TITLE, "${gameId}_saves_pc.zip")
            }
            startActivityForResult(intent, REQ_EXPORT_ZIP)
        }
        header.findViewById<Button>(R.id.btn_switch_game).setOnClickListener {
            Toast.makeText(this, saveDir.absolutePath, Toast.LENGTH_LONG).show()
        }
        header.findViewById<Button>(R.id.btn_clear_saves).setOnClickListener {
            AlertDialog.Builder(this)
                .setTitle(R.string.save_manager_clear)
                .setMessage(saveDir.absolutePath)
                .setPositiveButton(R.string.confirm) { _, _ ->
                    saveDir.listFiles()?.forEach { it.deleteRecursively() }
                    refresh()
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        }

        adapter = SaveFileAdapter()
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

    private fun refresh() {
        val desc = GameCatalog.findById(gameId)
        targetTitle.text = desc?.localizedTitle(this) ?: gameId
        files = collectFiles(saveDir)
        targetSummary.text = "${files.size} files · ${saveDir.absolutePath}"
        emptyView.visibility = if (files.isEmpty()) View.VISIBLE else View.GONE
        adapter.notifyDataSetChanged()
    }

    private fun collectFiles(dir: File): List<File> {
        val out = mutableListOf<File>()
        dir.walkTopDown().forEach { if (it.isFile) out += it }
        return out.sortedByDescending { it.lastModified() }
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        super.onActivityResult(requestCode, resultCode, data)
        val uri = data?.data ?: return
        if (resultCode != RESULT_OK) return
        when (requestCode) {
            REQ_EXPORT_ZIP -> exportZip(uri)
            REQ_IMPORT_ZIP -> importZip(uri)
        }
    }

    private fun exportZip(uri: Uri) {
        try {
            val base = saveDir.canonicalFile
            contentResolver.openOutputStream(uri)?.use { os ->
                ZipOutputStream(os).use { zos ->
                    collectFiles(saveDir).forEach { f ->
                        val rel = f.canonicalFile.relativeTo(base).path.replace('\\', '/')
                        zos.putNextEntry(ZipEntry(rel))
                        FileInputStream(f).use { it.copyTo(zos) }
                        zos.closeEntry()
                    }
                }
            }
            Toast.makeText(this, "Exported ${files.size} files", Toast.LENGTH_SHORT).show()
        } catch (e: Exception) {
            Toast.makeText(this, "Export failed: ${e.message}", Toast.LENGTH_LONG).show()
        }
    }

    private fun importZip(uri: Uri) {
        try {
            var count = 0
            contentResolver.openInputStream(uri)?.use { ins ->
                ZipInputStream(ins).use { zis ->
                    while (true) {
                        val entry = zis.nextEntry ?: break
                        val rel = ArchiveExtractor.sanitizeRelPath(entry.name) ?: continue
                        val target = File(saveDir, rel)
                        target.parentFile?.mkdirs()
                        FileOutputStream(target).use { zis.copyTo(it) }
                        count++
                    }
                }
            }
            refresh()
            Toast.makeText(this, "Imported $count files", Toast.LENGTH_SHORT).show()
        } catch (e: Exception) {
            Toast.makeText(this, "Import failed: ${e.message}", Toast.LENGTH_LONG).show()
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
            val chip1 = view.findViewById<TextView>(R.id.chip1)
            val ext = f.extension.uppercase(Locale.ROOT)
            if (ext.isNotEmpty()) {
                UiKit.applyChip(chip1, ext, UiKit.Tone.INFO)
                chip1.visibility = View.VISIBLE
            } else {
                chip1.visibility = View.GONE
            }
            return view
        }
    }
}
