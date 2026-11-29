package io.github.eushullyhub

import android.app.Activity
import android.app.AlertDialog
import android.app.ProgressDialog
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Bundle
import android.text.Editable
import android.text.TextWatcher
import android.view.LayoutInflater
import android.view.Menu
import android.view.MenuItem
import android.view.View
import android.view.ViewGroup
import android.widget.BaseAdapter
import android.widget.EditText
import android.widget.ImageButton
import android.widget.ImageView
import android.widget.ListView
import android.widget.TextView
import android.widget.Toast
import java.io.File
import java.util.concurrent.Executors

class LauncherActivity : Activity() {
    companion object {
        private const val REQ_IMPORT_ARCHIVE = 1001
        private const val REQ_SETTINGS = 1002
    }

    private lateinit var listView: ListView
    private lateinit var searchBar: View
    private lateinit var searchInput: EditText
    private lateinit var searchEmpty: TextView
    private lateinit var fabImport: ImageButton

    private val ioExecutor = Executors.newSingleThreadExecutor()
    private var allGames: List<InstalledGame> = emptyList()
    private var filteredGames: List<InstalledGame> = emptyList()
    private var currentPalette: String = ""
    private var currentLang: String = ""
    private lateinit var adapter: GameCardAdapter

    override fun attachBaseContext(newBase: Context) {
        super.attachBaseContext(AppSettings.wrapContext(newBase))
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        currentPalette = AppSettings.getPalette(this)
        currentLang = AppSettings.getLanguage(this)
        AppSettings.applyTheme(this)
        super.onCreate(savedInstanceState)
        setContentView(R.layout.launcher)

        actionBar?.title = getString(R.string.app_name)
        actionBar?.subtitle = getString(R.string.app_subtitle)

        listView = findViewById(R.id.list)
        searchBar = findViewById(R.id.search_bar_container)
        searchInput = findViewById(R.id.search_input)
        searchEmpty = findViewById(R.id.search_empty_view)
        fabImport = findViewById(R.id.fab_import_game)

        adapter = GameCardAdapter()
        listView.adapter = adapter
        listView.setOnItemClickListener { _, _, position, _ ->
            val item = filteredGames.getOrNull(position) ?: return@setOnItemClickListener
            val intent = Intent(this, GameHubActivity::class.java).apply {
                putExtra(GameHubActivity.EXTRA_GAME_ID, item.descriptor.id)
            }
            startActivity(intent)
        }

        findViewById<ImageButton>(R.id.btn_search_clear).setOnClickListener {
            searchInput.setText("")
            searchBar.visibility = View.GONE
            applyFilter("")
        }
        searchInput.addTextChangedListener(object : TextWatcher {
            override fun beforeTextChanged(s: CharSequence?, start: Int, count: Int, after: Int) {}
            override fun onTextChanged(s: CharSequence?, start: Int, before: Int, count: Int) {
                applyFilter(s?.toString().orEmpty())
            }
            override fun afterTextChanged(s: Editable?) {}
        })

        fabImport.setOnClickListener { showImportDialog() }
        reloadGames()
    }

    override fun onResume() {
        super.onResume()
        if (currentPalette != AppSettings.getPalette(this) || currentLang != AppSettings.getLanguage(this)) {
            recreate()
            return
        }
        reloadGames()
    }

    override fun onCreateOptionsMenu(menu: Menu): Boolean {
        menuInflater.inflate(R.menu.launcher_menu, menu)
        return true
    }

    override fun onOptionsItemSelected(item: MenuItem): Boolean {
        return when (item.itemId) {
            R.id.action_search -> {
                if (searchBar.visibility == View.VISIBLE) {
                    searchInput.setText("")
                    searchBar.visibility = View.GONE
                } else {
                    searchBar.visibility = View.VISIBLE
                    searchInput.requestFocus()
                }
                true
            }
            R.id.action_settings -> {
                startActivityForResult(Intent(this, SettingsActivity::class.java), REQ_SETTINGS)
                true
            }
            else -> super.onOptionsItemSelected(item)
        }
    }

    private fun reloadGames() {
        allGames = GameList.scanAll(this)
        applyFilter(searchInput.text?.toString().orEmpty())
    }

    private fun applyFilter(query: String) {
        val q = query.trim().lowercase()
        filteredGames = if (q.isEmpty()) {
            allGames
        } else {
            allGames.filter { g ->
                g.descriptor.titleZh.lowercase().contains(q) ||
                    g.descriptor.titleJa.lowercase().contains(q) ||
                    g.descriptor.titleEn.lowercase().contains(q) ||
                    g.descriptor.id.lowercase().contains(q)
            }
        }
        searchEmpty.visibility = if (filteredGames.isEmpty()) View.VISIBLE else View.GONE
        searchEmpty.text = getString(R.string.search_empty)
        adapter.notifyDataSetChanged()
    }

    private fun showImportDialog() {
        val gamesPath = AppStorage.gamesDir(this).absolutePath
        val items = arrayOf(
            getString(R.string.import_option_archive),
            getString(R.string.import_option_folder) + "\n($gamesPath)",
            getString(R.string.action_engine_selftest)
        )
        AlertDialog.Builder(this)
            .setTitle(R.string.import_dialog_title)
            .setItems(items) { _, which ->
                when (which) {
                    0 -> launchArchivePicker()
                    1 -> {
                        reloadGames()
                        val installedCount = allGames.count { it.isInstalled }
                        Toast.makeText(this, "${getString(R.string.status_installed)}: $installedCount", Toast.LENGTH_SHORT).show()
                    }
                    2 -> {
                        val intent = Intent(this, EushullyActivity::class.java).apply {
                            putExtra(EushullyActivity.EXTRA_SELFTEST, true)
                        }
                        startActivity(intent)
                    }
                }
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
    }

    private fun launchArchivePicker() {
        val intent = Intent(Intent.ACTION_OPEN_DOCUMENT).apply {
            addCategory(Intent.CATEGORY_OPENABLE)
            type = "*/*"
        }
        startActivityForResult(intent, REQ_IMPORT_ARCHIVE)
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode == REQ_IMPORT_ARCHIVE && resultCode == RESULT_OK) {
            val uri = data?.data ?: return
            extractArchiveToGames(uri)
        }
    }

    @Suppress("DEPRECATION")
    private fun extractArchiveToGames(uri: Uri) {
        val progress = ProgressDialog(this).apply {
            setTitle(getString(R.string.import_dialog_title))
            setMessage(getString(R.string.import_extracting))
            setCancelable(false)
            show()
        }
        ioExecutor.execute {
            val staging = File(AppStorage.gamesDir(this), "import_${System.currentTimeMillis()}")
            try {
                val res = ArchiveExtractor.extractUriToDirectory(this, uri, staging) { bytes, files ->
                    val mb = bytes / (1024 * 1024)
                    runOnUiThread {
                        progress.setMessage("${getString(R.string.import_extracting)} $files files (${mb} MB)")
                    }
                }
                if (res.passwordProtected) {
                    staging.deleteRecursively()
                    runOnUiThread {
                        progress.dismiss()
                        AlertDialog.Builder(this)
                            .setTitle(R.string.import_dialog_title)
                            .setMessage(getString(R.string.import_encrypted_hint, AppStorage.gamesDir(this).absolutePath))
                            .setPositiveButton(R.string.ok, null)
                            .show()
                    }
                    return@execute
                }
                val found = GameList.findSys4GameRoot(staging, 3)
                if (found != null) {
                    val (_, header) = found
                    val desc = GameCatalog.findByCatalog(header.revision, header.title)
                    if (desc != null) {
                        val canonical = File(AppStorage.gamesDir(this), desc.id)
                        if (canonical.exists()) canonical.deleteRecursively()
                        staging.renameTo(canonical)
                    }
                }
                runOnUiThread {
                    progress.dismiss()
                    reloadGames()
                    Toast.makeText(this, R.string.import_success, Toast.LENGTH_LONG).show()
                }
            } catch (e: Exception) {
                staging.deleteRecursively()
                runOnUiThread {
                    progress.dismiss()
                    Toast.makeText(this, getString(R.string.import_failed, e.message ?: "unknown"), Toast.LENGTH_LONG).show()
                }
            }
        }
    }

    private inner class GameCardAdapter : BaseAdapter() {
        override fun getCount(): Int = filteredGames.size
        override fun getItem(position: Int): InstalledGame = filteredGames[position]
        override fun getItemId(position: Int): Long = position.toLong()

        override fun getView(position: Int, convertView: View?, parent: ViewGroup): View {
            val view = convertView ?: LayoutInflater.from(this@LauncherActivity)
                .inflate(R.layout.launcher_item, parent, false)
            val game = getItem(position)
            val desc = game.descriptor

            val card = view.findViewById<View>(R.id.card_container)
            val icon = view.findViewById<ImageView>(R.id.icon)
            val title = view.findViewById<TextView>(R.id.title)
            val statusBadge = view.findViewById<TextView>(R.id.status_badge)
            val langBadge = view.findViewById<TextView>(R.id.translation_badge)

            card.background = UiKit.cardBackground(this@LauncherActivity, desc.accentColor)
            UiKit.bindGameMonogram(icon, desc, game.isInstalled)
            title.text = desc.localizedTitle(this@LauncherActivity)

            if (game.isInstalled) {
                UiKit.applyChip(statusBadge, "${getString(R.string.status_installed)} · ${desc.engineBuild}", UiKit.Tone.SUCCESS)
                val cp = game.effectiveCodePage(this@LauncherActivity)
                val (badgeText, badgeTone) = when {
                    game.hasMaiPatch -> getString(R.string.badge_cn_mai) to UiKit.Tone.PRIMARY
                    cp == 936 -> getString(R.string.badge_cn_gbk) to UiKit.Tone.PRIMARY
                    else -> getString(R.string.badge_jp_sjis) to UiKit.Tone.INFO
                }
                UiKit.applyChip(langBadge, badgeText, badgeTone)
                langBadge.visibility = View.VISIBLE
            } else {
                UiKit.applyChip(statusBadge, "${getString(R.string.status_not_installed)} · ${desc.engineBuild}", UiKit.Tone.NEUTRAL)
                langBadge.visibility = View.GONE
            }
            return view
        }
    }
}
