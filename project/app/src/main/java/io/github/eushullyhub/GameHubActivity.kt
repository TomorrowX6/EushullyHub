package io.github.eushullyhub

import android.app.Activity
import android.app.AlertDialog
import android.app.ProgressDialog
import android.content.Context
import android.content.Intent
import android.graphics.Color
import android.net.Uri
import android.os.Bundle
import android.view.Menu
import android.view.MenuItem
import android.view.View
import android.widget.Button
import android.widget.ImageView
import android.widget.TextView
import android.widget.Toast
import java.io.File
import java.util.Locale
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

class GameHubActivity : Activity() {
    companion object {
        const val EXTRA_GAME_ID = "GAME_ID"
        private const val REQ_IMPORT_LOCAL = 2001
    }

    private lateinit var gameId: String
    private var currentGame: InstalledGame? = null
    private val ioExecutor = Executors.newSingleThreadExecutor()

    private lateinit var heroCard: View
    private lateinit var hubIcon: ImageView
    private lateinit var hubTitle: TextView
    private lateinit var hubStatus: TextView
    private lateinit var hubLangBadge: TextView
    private lateinit var encodingRow: View
    private lateinit var encodingValue: TextView
    private lateinit var btnSwitchEncoding: Button
    private lateinit var btnPlay: Button
    private lateinit var btnSelfTest: Button
    private lateinit var btnLocalInstall: Button
    private lateinit var btnModManager: Button
    private lateinit var btnSaveManager: Button
    private lateinit var btnModifier: Button
    private lateinit var btnGamepad: Button

    override fun attachBaseContext(newBase: Context) {
        super.attachBaseContext(AppSettings.wrapContext(newBase))
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        AppSettings.applyTheme(this)
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_game_hub)
        actionBar?.setDisplayHomeAsUpEnabled(true)

        gameId = intent.getStringExtra(EXTRA_GAME_ID) ?: GameCatalog.ID_BG0

        heroCard = findViewById(R.id.hub_hero_card)
        hubIcon = findViewById(R.id.hub_icon)
        hubTitle = findViewById(R.id.hub_title)
        hubStatus = findViewById(R.id.hub_status)
        hubLangBadge = findViewById(R.id.hub_translation_badge)
        encodingRow = findViewById(R.id.hub_boot_entry_row)
        encodingValue = findViewById(R.id.hub_boot_entry_value)
        btnSwitchEncoding = findViewById(R.id.btn_hub_switch_boot_entry)
        btnPlay = findViewById(R.id.btn_hub_play)
        btnSelfTest = findViewById(R.id.btn_hub_online_install)
        btnLocalInstall = findViewById(R.id.btn_hub_local_install)
        btnModManager = findViewById(R.id.btn_hub_mod_manager)
        btnSaveManager = findViewById(R.id.btn_hub_save_manager)
        btnModifier = findViewById(R.id.btn_hub_game_modifier)
        btnGamepad = findViewById(R.id.btn_hub_gamepad_settings)

        btnPlay.setOnClickListener { launchGame() }
        btnSwitchEncoding.setOnClickListener { showEncodingPicker() }
        btnSelfTest.setOnClickListener {
            if (OnlineInstaller.cdnUrlForGame(gameId) != null) {
                confirmAndStartOnlineInstall()
            } else {
                startActivity(Intent(this, EushullyActivity::class.java).apply {
                    putExtra(EushullyActivity.EXTRA_SELFTEST, true)
                })
            }
        }
        btnLocalInstall.setOnClickListener { launchLocalImportPicker() }
        btnModManager.setOnClickListener {
            val g = currentGame ?: return@setOnClickListener
            if (!g.isInstalled) {
                Toast.makeText(this, R.string.install_first, Toast.LENGTH_SHORT).show()
                return@setOnClickListener
            }
            startActivity(Intent(this, ModManagerActivity::class.java).apply {
                putExtra(EXTRA_GAME_ID, g.descriptor.id)
            })
        }
        btnSaveManager.setOnClickListener {
            startActivity(Intent(this, SaveManagerActivity::class.java).apply {
                putExtra(EXTRA_GAME_ID, gameId)
            })
        }
        btnModifier.setOnClickListener { showModifierPreviewDialog() }
        btnGamepad.setOnClickListener { toggleVirtualGamepad() }

        refreshState()
    }

    override fun onResume() {
        super.onResume()
        refreshState()
    }

    override fun onCreateOptionsMenu(menu: Menu): Boolean {
        menuInflater.inflate(R.menu.game_hub_menu, menu)
        return true
    }

    override fun onOptionsItemSelected(item: MenuItem): Boolean {
        return when (item.itemId) {
            android.R.id.home -> {
                finish()
                true
            }
            R.id.uninstall_game -> {
                confirmDeleteGame()
                true
            }
            R.id.uninstall_mod -> {
                val g = currentGame
                if (g?.isInstalled == true) {
                    startActivity(Intent(this, ModManagerActivity::class.java).apply {
                        putExtra(EXTRA_GAME_ID, g.descriptor.id)
                    })
                }
                true
            }
            else -> super.onOptionsItemSelected(item)
        }
    }

    private fun refreshState() {
        val g = GameList.findInstalledById(this, gameId) ?: run {
            val desc = GameCatalog.findById(gameId) ?: GameCatalog.GAMES.first()
            InstalledGame(desc, null, null, false)
        }
        currentGame = g
        val desc = g.descriptor

        actionBar?.title = desc.localizedTitle(this)
        heroCard.background = UiKit.heroCardBackground(this, desc.accentColor)
        UiKit.bindGameMonogram(hubIcon, desc, g.isInstalled)
        hubTitle.text = desc.localizedTitle(this)

        if (g.isInstalled) {
            UiKit.applyChip(hubStatus, "${getString(R.string.status_installed)} · ${desc.engineBuild}", UiKit.Tone.SUCCESS)
            val cp = g.effectiveCodePage(this)
            val (badgeText, badgeTone) = when {
                g.hasMaiPatch -> getString(R.string.badge_cn_mai) to UiKit.Tone.PRIMARY
                cp == 936 -> getString(R.string.badge_cn_gbk) to UiKit.Tone.PRIMARY
                else -> getString(R.string.badge_jp_sjis) to UiKit.Tone.INFO
            }
            UiKit.applyChip(hubLangBadge, badgeText, badgeTone)
            hubLangBadge.visibility = View.VISIBLE
            encodingRow.visibility = View.VISIBLE
            val prefCp = AppSettings.getGameCodePage(this, desc.id)
            encodingValue.text = when {
                g.hasMaiPatch -> "mai/word.mai (${getString(R.string.badge_cn_mai)})"
                prefCp == 936 -> getString(R.string.encoding_gbk)
                prefCp == 932 -> getString(R.string.encoding_sjis)
                else -> "${getString(R.string.encoding_auto)} (CP$cp)"
            }
        } else {
            UiKit.applyChip(hubStatus, "${getString(R.string.status_not_installed)} · ${desc.engineBuild}", UiKit.Tone.NEUTRAL)
            hubLangBadge.visibility = View.GONE
            encodingRow.visibility = View.GONE
        }

        btnPlay.isEnabled = g.isInstalled
        btnPlay.text = if (g.isInstalled) getString(R.string.play_game) else getString(R.string.install_first)
        btnPlay.setTextColor(if (g.isInstalled) Color.WHITE else getColor(R.color.ui_text_disabled))
        btnPlay.background = UiKit.primaryButtonBackground(this, desc.accentColor, g.isInstalled)

        val iconTint = desc.accentColor
        val hasOnlineCdn = OnlineInstaller.cdnUrlForGame(desc.id) != null
        btnSelfTest.text = if (hasOnlineCdn) {
            getString(R.string.action_online_install)
        } else {
            getString(R.string.action_engine_selftest)
        }
        UiKit.applyActionRowIcon(btnSelfTest, if (hasOnlineCdn) R.drawable.ic_download else R.drawable.ic_play_arrow, iconTint)
        UiKit.applyActionRowIcon(btnLocalInstall, R.drawable.ic_folder_open, iconTint)
        UiKit.applyActionRowIcon(btnModManager, R.drawable.ic_download, iconTint)
        UiKit.applyActionRowIcon(btnSaveManager, R.drawable.ic_settings, iconTint)
        UiKit.applyActionRowIcon(btnModifier, R.drawable.ic_settings, iconTint)
        UiKit.applyActionRowIcon(btnGamepad, R.drawable.ic_settings, iconTint)

        val gpOn = AppSettings.virtualGamepadDefault(this)
        btnGamepad.text = "${getString(R.string.settings_gamepad)} (${if (gpOn) "ON" else "OFF"})"
    }

    private fun launchGame() {
        val g = currentGame ?: return
        val root = g.gameRoot ?: return
        val saveDir = AppStorage.gameSaveDir(this, g.descriptor.id)
        val cp = g.effectiveCodePage(this)
        val intent = Intent(this, EushullyActivity::class.java).apply {
            putExtra(EushullyActivity.EXTRA_GAME_ID, g.descriptor.id)
            putExtra(EushullyActivity.EXTRA_GAME_ROOT, root.absolutePath)
            putExtra(EushullyActivity.EXTRA_SAVE_DIR, saveDir.absolutePath)
            putExtra(EushullyActivity.EXTRA_CODE_PAGE, cp)
        }
        startActivity(intent)
    }

    private fun showEncodingPicker() {
        val g = currentGame ?: return
        val options = arrayOf(
            getString(R.string.encoding_auto),
            getString(R.string.encoding_sjis),
            getString(R.string.encoding_gbk)
        )
        val current = when (AppSettings.getGameCodePage(this, g.descriptor.id)) {
            932 -> 1
            936 -> 2
            else -> 0
        }
        AlertDialog.Builder(this)
            .setTitle(R.string.encoding_dialog_title)
            .setSingleChoiceItems(options, current) { dialog, which ->
                val cp = when (which) {
                    1 -> 932
                    2 -> 936
                    else -> 0
                }
                AppSettings.setGameCodePage(this, g.descriptor.id, cp)
                dialog.dismiss()
                refreshState()
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
    }

    private fun toggleVirtualGamepad() {
        val next = !AppSettings.virtualGamepadDefault(this)
        AppSettings.setVirtualGamepadDefault(this, next)
        refreshState()
    }

    private fun showModifierPreviewDialog() {
        val g = currentGame ?: return
        val sb = StringBuilder()
        if (g.descriptor.modifierPresets.isNotEmpty()) {
            g.descriptor.modifierPresets.forEach { p ->
                sb.append("• ${p.label(this)}  (0x${p.address.toString(16)})\n")
            }
            sb.append("\n")
        }
        sb.append("游戏运行后，点击右上角悬浮菜单按钮「MENU → 实时修改器」即可实时读写全局数值并调整 0.5x–8x 游戏倍速。")
        AlertDialog.Builder(this)
            .setTitle(R.string.action_game_modifier)
            .setMessage(sb.toString())
            .setPositiveButton(R.string.ok, null)
            .show()
    }

    private fun confirmDeleteGame() {
        val g = currentGame ?: return
        if (!g.isInstalled) return
        AlertDialog.Builder(this)
            .setTitle(R.string.action_delete_base_game)
            .setMessage("${g.descriptor.localizedTitle(this)}\n${g.gameRoot?.absolutePath}")
            .setPositiveButton(R.string.confirm) { _, _ ->
                GameList.deleteGame(this, g)
                refreshState()
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
    }

    @Suppress("DEPRECATION")
    private fun confirmAndStartOnlineInstall() {
        val desc = GameCatalog.findById(gameId) ?: return
        val cdn = OnlineInstaller.cdnUrlForGame(gameId) ?: return
        AlertDialog.Builder(this)
            .setTitle(R.string.action_online_install)
            .setMessage("${desc.localizedTitle(this)}\n\n将从 $cdn 下载完整游戏数据（含 2.0 资料片与 mai/ 简体中文汉化补丁，约 4.0 GB），支持断点续传与 SHA-256 校验。")
            .setPositiveButton(R.string.confirm) { _, _ -> startOnlineInstall() }
            .setNegativeButton(R.string.cancel, null)
            .show()
    }

    @Suppress("DEPRECATION")
    private fun startOnlineInstall() {
        val cancelled = AtomicBoolean(false)
        val progress = ProgressDialog(this).apply {
            setTitle(getString(R.string.action_online_install))
            setMessage("正在获取文件清单…")
            setProgressStyle(ProgressDialog.STYLE_HORIZONTAL)
            max = 1000
            setCancelable(false)
            setButton(AlertDialog.BUTTON_NEGATIVE, getString(R.string.cancel)) { _, _ ->
                cancelled.set(true)
            }
            show()
        }
        ioExecutor.execute {
            try {
                OnlineInstaller.installGame(this, gameId, cancelled) { p ->
                    val permille = if (p.totalBytes > 0L) ((p.doneBytes * 1000L) / p.totalBytes).toInt().coerceIn(0, 1000) else 0
                    val doneMb = p.doneBytes / (1024.0 * 1024.0)
                    val totalMb = p.totalBytes / (1024.0 * 1024.0)
                    val speedMb = p.speedBps / (1024.0 * 1024.0)
                    val phaseLabel = when (p.phase) {
                        "verify" -> "校验中"
                        "extract" -> "解压中"
                        "skip" -> "已校验跳过"
                        else -> String.format(Locale.US, "%.1f MB/s", speedMb)
                    }
                    val msg = String.format(
                        Locale.US,
                        "[%d/%d] %s\n%.1f / %.1f MB · %s",
                        p.fileIndex, p.fileCount, p.currentFile, doneMb, totalMb, phaseLabel
                    )
                    runOnUiThread {
                        progress.progress = permille
                        progress.setMessage(msg)
                    }
                }
                runOnUiThread {
                    progress.dismiss()
                    refreshState()
                    Toast.makeText(this, R.string.import_success, Toast.LENGTH_LONG).show()
                }
            } catch (e: Exception) {
                runOnUiThread {
                    progress.dismiss()
                    val msg = if (cancelled.get()) {
                        "已暂停下载，下次点击在线安装将自动断点续传"
                    } else {
                        getString(R.string.import_failed, e.message ?: "unknown")
                    }
                    Toast.makeText(this, msg, Toast.LENGTH_LONG).show()
                }
            }
        }
    }

    private fun launchLocalImportPicker() {
        val intent = Intent(Intent.ACTION_OPEN_DOCUMENT).apply {
            addCategory(Intent.CATEGORY_OPENABLE)
            type = "*/*"
        }
        startActivityForResult(intent, REQ_IMPORT_LOCAL)
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode == REQ_IMPORT_LOCAL && resultCode == RESULT_OK) {
            val uri = data?.data ?: return
            extractForThisGame(uri)
        }
    }

    @Suppress("DEPRECATION")
    private fun extractForThisGame(uri: Uri) {
        val progress = ProgressDialog(this).apply {
            setTitle(getString(R.string.action_local_install))
            setMessage(getString(R.string.import_extracting))
            setCancelable(false)
            show()
        }
        ioExecutor.execute {
            val dest = File(AppStorage.gamesDir(this), gameId)
            val tmp = File(AppStorage.gamesDir(this), "${gameId}_importing_${System.currentTimeMillis()}")
            try {
                val res = ArchiveExtractor.extractUriToDirectory(this, uri, tmp) { bytes, files ->
                    runOnUiThread {
                        progress.setMessage("${getString(R.string.import_extracting)} $files files (${bytes / (1024 * 1024)} MB)")
                    }
                }
                if (res.passwordProtected) {
                    tmp.deleteRecursively()
                    runOnUiThread {
                        progress.dismiss()
                        AlertDialog.Builder(this)
                            .setTitle(R.string.action_local_install)
                            .setMessage(getString(R.string.import_encrypted_hint, AppStorage.gamesDir(this).absolutePath))
                            .setPositiveButton(R.string.ok, null)
                            .show()
                    }
                    return@execute
                }
                if (dest.exists()) dest.deleteRecursively()
                tmp.renameTo(dest)
                runOnUiThread {
                    progress.dismiss()
                    refreshState()
                    Toast.makeText(this, R.string.import_success, Toast.LENGTH_LONG).show()
                }
            } catch (e: Exception) {
                tmp.deleteRecursively()
                runOnUiThread {
                    progress.dismiss()
                    Toast.makeText(this, getString(R.string.import_failed, e.message ?: "unknown"), Toast.LENGTH_LONG).show()
                }
            }
        }
    }
}
