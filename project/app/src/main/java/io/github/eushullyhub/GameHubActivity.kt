package io.github.eushullyhub

import android.app.AlertDialog
import android.app.Dialog
import android.content.Intent
import android.graphics.Color
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.Menu
import android.view.MenuItem
import android.view.View
import android.widget.Button
import android.widget.ImageView
import android.widget.TextView
import android.widget.Toast
import java.util.concurrent.Executors

class GameHubActivity : ThemedActivity(), GameAccentHost {
    companion object {
        const val EXTRA_GAME_ID = "GAME_ID"
        private const val STATE_HUB_GAME_ID = "STATE_HUB_GAME_ID"
        private const val REQ_IMPORT_LOCAL = 2001
    }

    private var gameId: String = GameCatalog.ID_BG0
    private lateinit var descriptor: GameDescriptor
    private var currentGame: InstalledGame? = null
    private var progressDialog: Dialog? = null
    private val trackedDialogs = mutableListOf<Dialog>()
    private val sizeExecutor = Executors.newSingleThreadExecutor()
    private val mainHandler = Handler(Looper.getMainLooper())
    private var sizeRefreshStarted = false

    private val installListener: (InstallState) -> Unit = { st ->
        renderInstallState(st)
    }

    override fun activeGameAccentColor(): Int? =
        if (::descriptor.isInitialized) descriptor.accentColor else null

    private fun <T : Dialog> trackDialog(dlg: T): T {
        if (dlg is AlertDialog && ::descriptor.isInitialized) {
            UiKit.tintAlertDialog(dlg, descriptor.accentColor)
        }
        trackedDialogs.removeAll { !it.isShowing }
        trackedDialogs.add(dlg)
        return dlg
    }

    private fun dismissTrackedDialogs() {
        for (dlg in trackedDialogs.toList()) {
            if (dlg.isShowing) {
                try { dlg.dismiss() } catch (_: Throwable) {}
            }
        }
        trackedDialogs.clear()
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_game_hub)
        actionBar?.setDisplayHomeAsUpEnabled(true)

        findViewById<View>(R.id.hub_install_card).clipToOutline = true
        findViewById<View>(R.id.hub_tools_card).clipToOutline = true

        gameId = savedInstanceState?.getString(STATE_HUB_GAME_ID)?.takeIf { it.isNotBlank() }
            ?: intent.getStringExtra(EXTRA_GAME_ID)?.takeIf { it.isNotBlank() }
            ?: GameCatalog.ID_BG0

        findViewById<View>(R.id.btn_hub_switch_boot_entry).setOnClickListener { showEncodingPicker() }
        findViewById<View>(R.id.btn_hub_play).setOnClickListener { onPrimaryPlayClicked() }
        findViewById<View>(R.id.btn_hub_online_install).setOnClickListener { onOnlineInstallClicked() }
        findViewById<View>(R.id.btn_hub_local_install).setOnClickListener { launchLocalImportPicker() }
        findViewById<View>(R.id.btn_hub_mod_manager).setOnClickListener { openModManager() }
        findViewById<View>(R.id.btn_hub_save_manager).setOnClickListener { openSaveManager() }
        findViewById<View>(R.id.btn_hub_game_modifier).setOnClickListener { openGameModifier() }
        findViewById<View>(R.id.btn_hub_gamepad_settings).setOnClickListener { openGamepadSettings() }

        handleRestoreDialogIntent(intent)
        refreshState()
    }

    override fun onSaveInstanceState(outState: Bundle) {
        super.onSaveInstanceState(outState)
        outState.putString(STATE_HUB_GAME_ID, gameId)
    }

    override fun onNewIntent(intent: Intent?) {
        super.onNewIntent(intent)
        intent?.getStringExtra(EXTRA_GAME_ID)?.takeIf { it.isNotBlank() }?.let { gameId = it }
        handleRestoreDialogIntent(intent)
        refreshState()
        renderInstallState(InstallManager.state)
    }

    private fun handleRestoreDialogIntent(srcIntent: Intent?) {
        if (srcIntent?.getBooleanExtra(InstallForegroundService.EXTRA_RESTORE_INSTALL_DIALOG, false) == true) {
            srcIntent.removeExtra(InstallForegroundService.EXTRA_RESTORE_INSTALL_DIALOG)
            if (InstallManager.isInstallingForGame(gameId)) {
                InstallManager.restoreDialog()
            }
        }
    }

    override fun onRequestPermissionsResult(requestCode: Int, permissions: Array<out String>, grantResults: IntArray) {
        super.onRequestPermissionsResult(requestCode, permissions, grantResults)
        if (requestCode == InstallForegroundService.REQ_POST_NOTIFICATIONS) {
            InstallForegroundService.flushLatestNotification(this)
        }
    }

    override fun onResume() {
        super.onResume()
        InstallManager.addListener(installListener)
        refreshState()
        renderInstallState(InstallManager.state)
        refreshOnlineSizeIfNeeded()
    }

    override fun onPause() {
        InstallManager.removeListener(installListener)
        dismissProgressDialog()
        super.onPause()
    }

    override fun onDestroy() {
        dismissProgressDialog()
        dismissTrackedDialogs()
        sizeExecutor.shutdownNow()
        super.onDestroy()
    }

    override fun onCreateOptionsMenu(menu: Menu): Boolean {
        menuInflater.inflate(R.menu.game_hub_menu, menu)
        return true
    }

    override fun onPrepareOptionsMenu(menu: Menu): Boolean {
        val installed = currentGame?.isInstalled == true
        val deleteMenu = menu.findItem(R.id.menu_delete)
        deleteMenu?.isVisible = installed
        deleteMenu?.subMenu?.clearHeader()
        menu.findItem(R.id.uninstall_game)?.isVisible = installed
        menu.findItem(R.id.uninstall_mod)?.isVisible = installed
        return super.onPrepareOptionsMenu(menu)
    }

    override fun onOptionsItemSelected(item: MenuItem): Boolean {
        return when (item.itemId) {
            android.R.id.home -> {
                if (isTaskRoot) startActivity(Intent(this, LauncherActivity::class.java))
                finish()
                true
            }
            R.id.uninstall_game -> {
                confirmDeleteGame()
                true
            }
            R.id.uninstall_mod -> {
                openModManager()
                true
            }
            else -> super.onOptionsItemSelected(item)
        }
    }

    private fun refreshState() {
        val g = GameList.findInstalledById(this, gameId) ?: run {
            val desc = GameCatalog.descriptorFor(this, gameId)
            InstalledGame(desc, null, null, false)
        }
        currentGame = g
        descriptor = g.descriptor
        val desc = descriptor

        title = desc.localizedTitle(this)
        invalidateOptionsMenu()

        findViewById<View>(R.id.hub_hero_card).background = UiKit.accentCard(
            this, desc.accentColor, R.dimen.ui_radius_card, clickable = false
        )
        UiKit.bindGameIcon(
            frame = findViewById(R.id.hub_icon_frame),
            iconView = findViewById(R.id.hub_icon),
            desc = desc,
            gameRoot = g.gameRoot,
            installed = g.isInstalled,
            radiusDp = 20f
        )
        findViewById<TextView>(R.id.hub_title).text = desc.localizedTitle(this)

        val isInstallingHere = InstallManager.isInstallingForGame(desc.id)
        val isRunning = g.isInstalled && AppSettings.getRunningGameId(this) == desc.id

        val statusView = findViewById<TextView>(R.id.hub_status)
        val (statusText, statusTone) = when {
            isInstallingHere -> getString(R.string.game_status_installing) to UiKit.Tone.INFO
            isRunning -> getString(R.string.game_status_running) to UiKit.Tone.SUCCESS
            g.isInstalled -> getString(R.string.game_status_installed) to UiKit.Tone.SUCCESS
            else -> getString(R.string.game_status_not_installed) to UiKit.Tone.NEUTRAL
        }
        statusView.text = statusText
        UiKit.styleChip(statusView, statusTone, dot = true)

        val transView = findViewById<TextView>(R.id.hub_translation_badge)
        val (transLabel, transTone) = when {
            g.isInstalled && g.hasMaiPatch -> getString(R.string.badge_cn_mai) to UiKit.Tone.PRIMARY
            g.isInstalled && g.effectiveCodePage(this) == 936 -> getString(R.string.badge_cn_gbk) to UiKit.Tone.PRIMARY
            g.isInstalled -> getString(R.string.badge_jp_sjis) to UiKit.Tone.WARNING
            desc.hasOnlineChinesePack -> getString(R.string.game_translation_cn) to UiKit.Tone.PRIMARY
            else -> desc.engineBuild to UiKit.Tone.NEUTRAL
        }
        transView.text = transLabel
        UiKit.styleChip(transView, transTone, dot = false)
        transView.visibility = View.VISIBLE

        // Encoding selector row (shown when installed)
        val encodingRow = findViewById<View>(R.id.hub_boot_entry_row)
        val encodingValue = findViewById<TextView>(R.id.hub_boot_entry_value)
        if (g.isInstalled) {
            encodingRow.visibility = View.VISIBLE
            val cp = g.effectiveCodePage(this)
            val prefCp = AppSettings.getGameCodePage(this, desc.id)
            encodingValue.text = when {
                g.hasMaiPatch -> "mai/word.mai · ${getString(R.string.badge_cn_mai)}"
                prefCp == 936 -> getString(R.string.encoding_gbk)
                prefCp == 932 -> getString(R.string.encoding_sjis)
                else -> "${getString(R.string.encoding_auto)} (CP$cp)"
            }
            UiKit.styleTonalAccentButton(findViewById(R.id.btn_hub_switch_boot_entry), desc.accentColor)
        } else {
            encodingRow.visibility = View.GONE
        }

        // Primary CTA button (AliceHub centered icon + label + accent background)
        val playBtn = findViewById<Button>(R.id.btn_hub_play)
        playBtn.setTextColor(Color.WHITE)
        if (g.isInstalled) {
            playBtn.text = UiKit.iconLabel(
                this, R.drawable.ic_play_arrow, Color.WHITE,
                getString(if (isRunning) R.string.hub_btn_resume_game else R.string.hub_btn_start_game)
            )
            playBtn.background = UiKit.accentButtonBackground(this, desc.accentColor, 18f)
        } else {
            playBtn.text = UiKit.iconLabel(
                this, R.drawable.ic_download, Color.WHITE,
                getString(R.string.hub_btn_install_first)
            )
            playBtn.background = UiKit.accentButtonBackground(this, UiKit.withAlpha(desc.accentColor, 220), 18f)
        }

        // Action rows styled with AliceHub's 38dp tonal icons + trailing chevrons
        val rowAccent = UiKit.accentOnSurface(this, desc.accentColor)
        val onlineBtn = findViewById<Button>(R.id.btn_hub_online_install)
        val localBtn = findViewById<Button>(R.id.btn_hub_local_install)
        val modBtn = findViewById<Button>(R.id.btn_hub_mod_manager)
        val saveBtn = findViewById<Button>(R.id.btn_hub_save_manager)
        val modifierBtn = findViewById<Button>(R.id.btn_hub_game_modifier)
        val gamepadBtn = findViewById<Button>(R.id.btn_hub_gamepad_settings)

        val showOnlineRow = desc.supportsOnlineBaseInstall && AppSettings.isOnlineInstallEnabled(this)
        onlineBtn.visibility = if (showOnlineRow) View.VISIBLE else View.GONE
        onlineBtn.text = onlineInstallLabel()

        UiKit.styleActionRow(onlineBtn, R.drawable.ic_cloud_download, rowAccent)
        UiKit.styleActionRow(localBtn, R.drawable.ic_folder_open, rowAccent)
        UiKit.styleActionRow(modBtn, R.drawable.ic_extension, rowAccent)
        UiKit.styleActionRow(saveBtn, R.drawable.ic_save, rowAccent)
        UiKit.styleActionRow(modifierBtn, R.drawable.ic_tune, rowAccent)
        UiKit.styleActionRow(gamepadBtn, R.drawable.ic_gamepad, rowAccent)
    }

    private fun onlineInstallLabel(): String {
        val cdn = OnlineInstaller.cdnUrlForGame(gameId) ?: return getString(R.string.action_online_install)
        val bytes = AppSettings.getCachedBaseGameSize(this, cdn)
        return if (bytes > 0L) {
            getString(R.string.action_online_install_with_size, OnlineInstaller.formatSize(bytes))
        } else {
            getString(R.string.action_online_install)
        }
    }

    private fun refreshOnlineSizeIfNeeded() {
        if (sizeRefreshStarted) return
        val cdn = OnlineInstaller.cdnUrlForGame(gameId) ?: return
        if (!AppSettings.isOnlineInstallEnabled(this)) return
        sizeRefreshStarted = true
        val appCtx = applicationContext
        sizeExecutor.execute {
            runCatching {
                val manifest = OnlineInstaller.fetchManifest(cdn)
                if (manifest.totalBytes > 0L) {
                    AppSettings.setCachedBaseGameSize(appCtx, cdn, manifest.totalBytes)
                    mainHandler.post {
                        if (!isFinishing && !isDestroyed) {
                            findViewById<Button>(R.id.btn_hub_online_install)?.text = onlineInstallLabel()
                        }
                    }
                }
            }
        }
    }

    private fun onPrimaryPlayClicked() {
        val g = currentGame ?: return
        if (g.isInstalled) {
            launchGame(g)
            return
        }
        if (InstallManager.isInstallingForGame(gameId)) {
            InstallManager.restoreDialog()
            return
        }
        val options = mutableListOf<Pair<String, () -> Unit>>()
        if (descriptor.supportsOnlineBaseInstall) {
            val label = if (AppSettings.isOnlineInstallEnabled(this)) {
                onlineInstallLabel()
            } else {
                "${getString(R.string.action_online_install)} (${GamepadBridge.tr(this, "需同意条款", "規約同意が必要", "Requires terms")})"
            }
            options += label to { onOnlineInstallClicked() }
        }
        options += getString(R.string.action_local_install) to { launchLocalImportPicker() }

        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(R.string.hub_btn_install_first)
                .setItems(options.map { it.first }.toTypedArray()) { _, which ->
                    options[which].second.invoke()
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        )
    }

    private fun launchGame(g: InstalledGame) {
        val root = g.gameRoot ?: return
        val saveDir = AppStorage.gameSaveDir(this, g.descriptor.id)
        val cp = g.effectiveCodePage(this)
        AppSettings.setRunningGameId(this, g.descriptor.id)
        startActivity(Intent(this, EushullyActivity::class.java).apply {
            putExtra(EushullyActivity.EXTRA_GAME_ID, g.descriptor.id)
            putExtra(EushullyActivity.EXTRA_GAME_ROOT, root.absolutePath)
            putExtra(EushullyActivity.EXTRA_SAVE_DIR, saveDir.absolutePath)
            putExtra(EushullyActivity.EXTRA_CODE_PAGE, cp)
        })
    }

    private fun onOnlineInstallClicked() {
        if (InstallManager.isInstalling()) {
            if (InstallManager.isInstallingForGame(gameId)) {
                InstallManager.restoreDialog()
            } else {
                Toast.makeText(this, R.string.settings_clear_cache_busy_toast, Toast.LENGTH_SHORT).show()
            }
            return
        }
        if (!AppSettings.isOnlineInstallEnabled(this)) {
            trackDialog(
                AlertDialog.Builder(this)
                    .setTitle(R.string.online_disclaimer_title)
                    .setMessage(buildOnlineDisclaimerText())
                    .setPositiveButton(R.string.online_disclaimer_agree) { _, _ ->
                        AppSettings.setOnlineInstallEnabled(this, true)
                        refreshState()
                        confirmAndStartOnlineInstall()
                    }
                    .setNegativeButton(R.string.cancel, null)
                    .show()
                    .applyOnlineDisclaimerTypography()
            )
            return
        }
        confirmAndStartOnlineInstall()
    }

    private fun confirmAndStartOnlineInstall() {
        val cdn = OnlineInstaller.cdnUrlForGame(gameId) ?: return
        val cachedBytes = AppSettings.getCachedBaseGameSize(this, cdn)
        val msg = if (cachedBytes > 0L) {
            getString(R.string.online_base_confirm_msg_size, descriptor.localizedTitle(this), OnlineInstaller.formatSize(cachedBytes))
        } else {
            getString(R.string.online_base_confirm_msg, descriptor.localizedTitle(this))
        }
        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(R.string.online_base_confirm_title)
                .setMessage(msg)
                .setPositiveButton(R.string.ok) { _, _ ->
                    InstallForegroundService.requestNotificationPermissionIfNeeded(this)
                    InstallManager.startOnlineInstall(this, gameId)
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        )
    }

    private fun renderInstallState(st: InstallState) {
        when (st) {
            is InstallState.Idle -> {
                dismissProgressDialog()
            }
            is InstallState.Installing -> {
                if (!st.backgrounded && (st.targetGameId == null || st.targetGameId == gameId)) {
                    progressDialog = InstallManager.bindProgressDialog(this, progressDialog, st, descriptor.accentColor)
                } else {
                    dismissProgressDialog()
                }
                refreshState()
            }
            is InstallState.Succeeded -> {
                dismissProgressDialog()
                InstallManager.consumeTerminalState()
                refreshState()
                Toast.makeText(this, st.message, Toast.LENGTH_LONG).show()
            }
            is InstallState.Cancelled -> {
                dismissProgressDialog()
                InstallManager.consumeTerminalState()
                refreshState()
                Toast.makeText(
                    this,
                    if (st.paused) R.string.online_download_paused_toast else R.string.install_cancelled_toast,
                    Toast.LENGTH_SHORT
                ).show()
            }
            is InstallState.Failed -> {
                dismissProgressDialog()
                InstallManager.consumeTerminalState()
                refreshState()
                if (st.passwordProtected) {
                    trackDialog(
                        AlertDialog.Builder(this)
                            .setTitle(R.string.action_local_install)
                            .setMessage(st.errorMessage)
                            .setPositiveButton(R.string.ok, null)
                            .show()
                    )
                } else {
                    Toast.makeText(this, getString(R.string.import_failed, st.errorMessage), Toast.LENGTH_LONG).show()
                }
            }
        }
    }

    private fun dismissProgressDialog() {
        progressDialog?.let { if (it.isShowing) try { it.dismiss() } catch (_: Throwable) {} }
        progressDialog = null
    }

    private fun openModManager() {
        val g = currentGame ?: return
        if (!g.isInstalled) {
            Toast.makeText(this, R.string.install_first, Toast.LENGTH_SHORT).show()
            return
        }
        startActivity(Intent(this, ModManagerActivity::class.java).apply {
            putExtra(EXTRA_GAME_ID, g.descriptor.id)
        })
    }

    private fun openSaveManager() {
        startActivity(Intent(this, SaveManagerActivity::class.java).apply {
            putExtra(EXTRA_GAME_ID, gameId)
        })
    }

    private fun openGameModifier() {
        startActivity(Intent(this, GameModifierActivity::class.java).apply {
            putExtra(GameModifierActivity.EXTRA_GAME_ID, gameId)
        })
    }

    private fun openGamepadSettings() {
        startActivity(Intent(this, GamepadSettingsActivity::class.java).apply {
            putExtra(GamepadSettingsActivity.EXTRA_GAME_ID, gameId)
            putExtra(GamepadSettingsActivity.EXTRA_PROFILE_KEY, gameId)
            putExtra(GamepadSettingsActivity.EXTRA_GAME_TITLE, descriptor.localizedTitle(this@GameHubActivity))
        })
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
        trackDialog(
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
        )
    }

    private fun confirmDeleteGame() {
        val g = currentGame ?: return
        if (!g.isInstalled) return
        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(R.string.action_delete_base_game)
                .setMessage(getString(R.string.delete_base_game_message, g.descriptor.localizedTitle(this)))
                .setPositiveButton(R.string.confirm) { _, _ ->
                    GameList.deleteGame(this, g)
                    refreshState()
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        )
    }

    private fun launchLocalImportPicker() {
        if (InstallManager.isInstalling()) {
            Toast.makeText(this, R.string.settings_clear_cache_busy_toast, Toast.LENGTH_SHORT).show()
            return
        }
        val intent = Intent(Intent.ACTION_OPEN_DOCUMENT).apply {
            addCategory(Intent.CATEGORY_OPENABLE)
            type = "*/*"
        }
        @Suppress("DEPRECATION")
        startActivityForResult(intent, REQ_IMPORT_LOCAL)
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        @Suppress("DEPRECATION")
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode == REQ_IMPORT_LOCAL && resultCode == RESULT_OK) {
            val uri = data?.data ?: return
            InstallForegroundService.requestNotificationPermissionIfNeeded(this)
            InstallManager.startLocalArchiveImport(this, uri, targetGameId = gameId)
        }
    }
}
