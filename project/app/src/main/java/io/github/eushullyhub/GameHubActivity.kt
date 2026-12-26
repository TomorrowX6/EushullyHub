package io.github.eushullyhub

import android.app.AlertDialog
import android.app.Dialog
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.graphics.Color
import android.os.Build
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
import java.io.File
import java.util.concurrent.Executors
import java.util.concurrent.RejectedExecutionException
import java.util.concurrent.atomic.AtomicInteger

class GameHubActivity : ThemedActivity(), GameAccentHost {
    companion object {
        const val EXTRA_GAME_ID = "GAME_ID"
        private const val STATE_HUB_GAME_ID = "STATE_HUB_GAME_ID"
        private const val STATE_PENDING_LINK_PERMISSION = "STATE_PENDING_LINK_PERMISSION"
        private const val REQ_IMPORT_ARCHIVE = 2001
        private const val REQ_IMPORT_FOLDER = 2002
        private const val REQ_LINK_FOLDER = 2003
    }

    private var gameId: String = GameCatalog.ID_BG0
    private lateinit var descriptor: GameDescriptor
    private var currentGame: InstalledGame? = null
    private var progressDialog: Dialog? = null
    private val trackedDialogs = mutableListOf<Dialog>()
    private val sizeExecutor = Executors.newSingleThreadExecutor { r ->
        Thread(r, "GameHubSize").apply { isDaemon = true }
    }
    private val ioExecutor = Executors.newSingleThreadExecutor { r ->
        Thread(r, "GameHubScan").apply { isDaemon = true }
    }
    private val refreshGeneration = AtomicInteger(0)
    private val mainHandler = Handler(Looper.getMainLooper())
    private var pendingLaunchRunnable: Runnable? = null
    private var pendingPostResumeAction: (() -> Unit)? = null
    private var pendingLinkAfterStoragePermission = false
    private var sizeRefreshStarted = false
    private var skipNextResumeRefresh = false
    private var lastInstallingHere = false
    private var lastStyledChromeKey: String? = null
    private var deletingGame = false
    private var gameProcessExitReceiverRegistered = false
    private val gameProcessExitReceiver = object : BroadcastReceiver() {
        override fun onReceive(context: Context?, intent: Intent?) {
            if (intent?.action == GameCatalog.ACTION_GAME_PROCESS_EXITED &&
                !isFinishing && !isDestroyed
            ) {
                refreshState()
            }
        }
    }

    private fun registerGameProcessExitReceiver() {
        if (gameProcessExitReceiverRegistered) return
        try {
            val filter = IntentFilter(GameCatalog.ACTION_GAME_PROCESS_EXITED)
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                registerReceiver(gameProcessExitReceiver, filter, Context.RECEIVER_NOT_EXPORTED)
            } else {
                registerReceiver(gameProcessExitReceiver, filter)
            }
            gameProcessExitReceiverRegistered = true
        } catch (_: Throwable) {
        }
    }

    private fun unregisterGameProcessExitReceiver() {
        if (!gameProcessExitReceiverRegistered) return
        gameProcessExitReceiverRegistered = false
        try {
            unregisterReceiver(gameProcessExitReceiver)
        } catch (_: Throwable) {
        }
    }

    private val installListener: (InstallState) -> Unit = { st ->
        renderInstallState(st)
    }

    override fun activeGameAccentColor(): Int? =
        if (::descriptor.isInitialized) descriptor.accentColor else null

    private fun <T : Dialog> trackDialog(dlg: T): T {
        HighRefreshRate.apply(dlg)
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
        pendingLinkAfterStoragePermission = savedInstanceState?.getBoolean(STATE_PENDING_LINK_PERMISSION) == true

        findViewById<View>(R.id.hub_linked_path_row).setOnClickListener {
            val g = currentGame?.takeIf { it.isInstalled && it.isLinked } ?: return@setOnClickListener
            val displayPath = g.linkedEntryPath ?: g.gameRoot?.absolutePath ?: return@setOnClickListener
            LinkedPathUi.showLinkedPathDetailDialog(this, displayPath, descriptor.accentColor) { trackDialog(it) }
        }
        findViewById<View>(R.id.btn_hub_switch_boot_entry).setOnClickListener { showEncodingPicker() }
        findViewById<View>(R.id.btn_hub_play).setOnClickListener { onPrimaryPlayClicked() }
        findViewById<View>(R.id.btn_hub_online_install).setOnClickListener { onOnlineInstallClicked() }
        findViewById<View>(R.id.btn_hub_local_install).setOnClickListener { launchLocalImportPicker() }
        findViewById<View>(R.id.btn_hub_mod_manager).setOnClickListener { openModManager() }
        findViewById<View>(R.id.btn_hub_save_manager).setOnClickListener { openSaveManager() }
        findViewById<View>(R.id.btn_hub_game_modifier).setOnClickListener { openGameModifier() }
        findViewById<View>(R.id.btn_hub_gamepad_settings).setOnClickListener { openGamepadSettings() }
        findViewById<View>(R.id.btn_hub_font_settings).setOnClickListener { openFontSettings() }
        findViewById<View>(R.id.btn_hub_ai_translate).setOnClickListener { openAiTranslateSettings() }
        findViewById<View>(R.id.btn_hub_touch_guide).setOnClickListener { openTouchGuide() }

        handleRestoreDialogIntent(intent)
        refreshState()
        skipNextResumeRefresh = true
    }

    override fun onSaveInstanceState(outState: Bundle) {
        super.onSaveInstanceState(outState)
        outState.putString(STATE_HUB_GAME_ID, gameId)
        outState.putBoolean(STATE_PENDING_LINK_PERMISSION, pendingLinkAfterStoragePermission)
    }

    override fun onNewIntent(intent: Intent?) {
        super.onNewIntent(intent)
        val incomingId = intent?.getStringExtra(EXTRA_GAME_ID)?.takeIf { it.isNotBlank() }
        if (incomingId != null && incomingId != gameId) {
            gameId = incomingId
            currentGame = null
            sizeRefreshStarted = false
            lastStyledChromeKey = null
        }
        handleRestoreDialogIntent(intent)
        refreshState()
        skipNextResumeRefresh = true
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
        } else if (requestCode == STORAGE_PERMISSION_REQUEST && pendingLinkAfterStoragePermission) {
            pendingLinkAfterStoragePermission = false
            if (AppStorage.hasPermission(this)) {
                pendingPostResumeAction = { startDirectPathLinkFlow() }
            }
        }
    }

    override fun onResume() {
        super.onResume()
        registerGameProcessExitReceiver()
        InstallManager.addListener(installListener)
        if (skipNextResumeRefresh) {
            skipNextResumeRefresh = false
        } else {
            refreshState()
        }
        renderInstallState(InstallManager.state)
        refreshOnlineSizeIfNeeded()
        ErrorReportKit.checkAndShowPendingCrash(this)
        WebDavSaveSync.flushPendingExitUploadAsync(this)
        pendingPostResumeAction?.let { action ->
            pendingPostResumeAction = null
            action()
        }
    }

    override fun onPause() {
        InstallManager.removeListener(installListener)
        dismissProgressDialog()
        unregisterGameProcessExitReceiver()
        super.onPause()
    }

    override fun onDestroy() {
        refreshGeneration.incrementAndGet()
        pendingLaunchRunnable?.let { mainHandler.removeCallbacks(it) }
        pendingLaunchRunnable = null
        dismissProgressDialog()
        dismissTrackedDialogs()
        unregisterGameProcessExitReceiver()
        sizeExecutor.shutdownNow()
        ioExecutor.shutdownNow()
        super.onDestroy()
    }

    override fun onCreateOptionsMenu(menu: Menu): Boolean {
        menuInflater.inflate(R.menu.game_hub_menu, menu)
        return true
    }

    override fun onPrepareOptionsMenu(menu: Menu): Boolean {
        val favItem = menu.findItem(R.id.menu_favorite)
        if (favItem != null && ::descriptor.isInitialized) {
            favItem.isVisible = true
            val isFavorite = AppSettings.isGameFavorite(this, descriptor.id)
            favItem.setIcon(if (isFavorite) R.drawable.ic_star_filled else R.drawable.ic_star_outline)
            val label = getString(if (isFavorite) R.string.action_unfavorite else R.string.action_favorite)
            favItem.title = label
            if (Build.VERSION.SDK_INT >= 26) {
                favItem.contentDescription = label
            }
        }
        val installed = currentGame?.isInstalled == true
        val isLinked = currentGame?.isLinked == true
        val deleteMenu = menu.findItem(R.id.menu_delete)
        deleteMenu?.isVisible = installed
        deleteMenu?.subMenu?.clearHeader()
        menu.findItem(R.id.uninstall_game)?.apply {
            isVisible = installed
            setTitle(if (isLinked) R.string.action_unlink_game else R.string.action_delete_base_game)
        }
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
            R.id.menu_favorite -> {
                if (::descriptor.isInitialized) {
                    val nowFavorite = AppSettings.toggleFavoriteGame(this, descriptor.id)
                    invalidateOptionsMenu()
                    Toast.makeText(
                        this,
                        if (nowFavorite) R.string.favorite_added_toast else R.string.favorite_removed_toast,
                        Toast.LENGTH_SHORT
                    ).show()
                }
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
        val targetId = gameId
        val cached = currentGame?.takeIf { it.descriptor.id == targetId }
        val knownDesc = GameCatalog.findById(targetId)
        descriptor = cached?.descriptor ?: knownDesc ?: GameCatalog.GAMES.first()

        if (cached != null) {
            bindGameState(cached)
        } else if (knownDesc != null) {
            bindDescriptorPreview(knownDesc)
        }

        val gen = refreshGeneration.incrementAndGet()
        val appCtx = applicationContext
        try {
            ioExecutor.execute {
                val resolved = runCatching {
                    val lctx = AppSettings.wrapThemeContext(appCtx)
                    GameList.findInstalledById(lctx, targetId) ?: run {
                        val desc = GameCatalog.findById(targetId) ?: GameCatalog.GAMES.first()
                        InstalledGame(desc, null, null, false)
                    }
                }.getOrNull() ?: return@execute
                mainHandler.post {
                    if (isFinishing || isDestroyed || refreshGeneration.get() != gen || gameId != targetId) {
                        return@post
                    }
                    currentGame = resolved
                    descriptor = resolved.descriptor
                    bindGameState(resolved)
                }
            }
        } catch (_: RejectedExecutionException) {
        }
    }

    private fun bindStaticChrome(desc: GameDescriptor, gameRoot: File?, installed: Boolean) {
        title = desc.localizedTitle(this)
        findViewById<TextView>(R.id.hub_title).text = desc.localizedTitle(this)
        UiKit.bindGameIcon(
            frame = findViewById(R.id.hub_icon_frame),
            iconView = findViewById(R.id.hub_icon),
            desc = desc,
            gameRoot = gameRoot,
            installed = installed,
            radiusDp = 20f
        )

        val onlineBtn = findViewById<Button>(R.id.btn_hub_online_install)
        val showOnlineRow = desc.supportsOnlineBaseInstall && AppSettings.isOnlineInstallEnabled(this)
        onlineBtn.visibility = if (showOnlineRow) View.VISIBLE else View.GONE
        onlineBtn.text = onlineInstallLabel()

        val chromeKey = "${desc.id}:${UiKit.isNight(this)}:$showOnlineRow"
        if (lastStyledChromeKey != chromeKey) {
            lastStyledChromeKey = chromeKey
            findViewById<View>(R.id.hub_hero_card).background = UiKit.accentCard(
                this, desc.accentColor, R.dimen.ui_radius_card, clickable = false
            )
            // Action rows styled with AliceHub's 38dp tonal icons + trailing chevrons
            val rowAccent = UiKit.accentOnSurface(this, desc.accentColor)
            val localBtn = findViewById<Button>(R.id.btn_hub_local_install)
            val modBtn = findViewById<Button>(R.id.btn_hub_mod_manager)
            val saveBtn = findViewById<Button>(R.id.btn_hub_save_manager)
            val modifierBtn = findViewById<Button>(R.id.btn_hub_game_modifier)
            val gamepadBtn = findViewById<Button>(R.id.btn_hub_gamepad_settings)
            val fontBtn = findViewById<Button>(R.id.btn_hub_font_settings)
            val aiTranslateBtn = findViewById<Button>(R.id.btn_hub_ai_translate)
            val touchGuideBtn = findViewById<Button>(R.id.btn_hub_touch_guide)

            UiKit.styleActionRow(onlineBtn, R.drawable.ic_cloud_download, rowAccent)
            UiKit.styleActionRow(localBtn, R.drawable.ic_folder_open, rowAccent)
            UiKit.styleActionRow(modBtn, R.drawable.ic_extension, rowAccent)
            UiKit.styleActionRow(saveBtn, R.drawable.ic_save, rowAccent)
            UiKit.styleActionRow(modifierBtn, R.drawable.ic_tune, rowAccent)
            UiKit.styleActionRow(gamepadBtn, R.drawable.ic_gamepad, rowAccent)
            UiKit.styleActionRow(fontBtn, R.drawable.ic_font, rowAccent)
            UiKit.styleActionRow(aiTranslateBtn, R.drawable.ic_language, rowAccent)
            UiKit.styleActionRow(touchGuideBtn, R.drawable.ic_touch_guide, rowAccent)
        }
    }

    private fun bindEngineBadge(desc: GameDescriptor) {
        val engineView = findViewById<TextView>(R.id.hub_engine_badge) ?: return
        val series = desc.engineSeries()
        if (series == null) {
            engineView.visibility = View.GONE
            return
        }
        engineView.text = series.badgeLabel
        UiKit.styleChip(engineView, UiKit.engineSeriesTone(series), dot = false)
        engineView.visibility = View.VISIBLE
    }

    private fun bindDescriptorPreview(desc: GameDescriptor) {
        bindStaticChrome(desc, gameRoot = null, installed = false)

        val isInstallingHere = InstallManager.isInstallingForGame(desc.id)
        lastInstallingHere = isInstallingHere
        val statusView = findViewById<TextView>(R.id.hub_status)
        if (isInstallingHere) {
            statusView.text = getString(R.string.game_status_installing)
            UiKit.styleChip(statusView, UiKit.Tone.INFO, dot = true)
            statusView.visibility = View.VISIBLE
        } else {
            statusView.visibility = View.INVISIBLE
        }

        val transView = findViewById<TextView>(R.id.hub_translation_badge)
        if (AppSettings.isOnlineInstallEnabled(this)) {
            val hasChinese = desc.hasChinese || desc.hasOnlineChinesePack
            transView.text = getString(
                if (hasChinese) R.string.game_translation_cn else R.string.game_translation_raw
            )
            UiKit.styleChip(
                transView,
                if (hasChinese) UiKit.Tone.PRIMARY else UiKit.Tone.WARNING,
                dot = false
            )
            transView.visibility = View.VISIBLE
        } else {
            transView.visibility = View.GONE
        }
        bindEngineBadge(desc)

        findViewById<View>(R.id.hub_linked_path_row).visibility = View.GONE
        findViewById<View>(R.id.hub_boot_entry_row).visibility = View.GONE

        val playBtn = findViewById<Button>(R.id.btn_hub_play)
        playBtn.setTextColor(Color.WHITE)
        playBtn.text = ""
        playBtn.background = UiKit.accentButtonBackground(this, desc.accentColor, 18f)
    }

    private fun bindGameState(g: InstalledGame) {
        val desc = g.descriptor
        invalidateOptionsMenu()
        bindStaticChrome(desc, g.gameRoot, g.isInstalled)

        val isInstallingHere = InstallManager.isInstallingForGame(desc.id)
        lastInstallingHere = isInstallingHere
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
        statusView.visibility = View.VISIBLE

        val transView = findViewById<TextView>(R.id.hub_translation_badge)
        if (AppSettings.isOnlineInstallEnabled(this)) {
            val hasChinese = GameCatalog.hasChineseTranslation(this, g)
            transView.text = getString(
                if (hasChinese) R.string.game_translation_cn else R.string.game_translation_raw
            )
            UiKit.styleChip(
                transView,
                if (hasChinese) UiKit.Tone.PRIMARY else UiKit.Tone.WARNING,
                dot = false
            )
            transView.visibility = View.VISIBLE
        } else {
            transView.visibility = View.GONE
        }
        bindEngineBadge(desc)

        val linkedPathRow = findViewById<View>(R.id.hub_linked_path_row)
        val linkedPathValue = findViewById<TextView>(R.id.hub_linked_path_value)
        val linkedPathChip = findViewById<TextView>(R.id.hub_linked_path_chip)
        if (g.isInstalled && g.isLinked) {
            linkedPathRow.visibility = View.VISIBLE
            linkedPathValue.text = g.linkedEntryPath ?: g.gameRoot?.absolutePath.orEmpty()
            UiKit.styleChip(linkedPathChip, UiKit.Tone.INFO, dot = false)
        } else {
            linkedPathRow.visibility = View.GONE
            linkedPathValue.text = ""
        }

        // Encoding selector row (shown when installed)
        val encodingRow = findViewById<View>(R.id.hub_boot_entry_row)
        val encodingValue = findViewById<TextView>(R.id.hub_boot_entry_value)
        if (g.isInstalled) {
            encodingRow.visibility = View.VISIBLE
            val prefCp = AppSettings.getGameCodePage(this, desc.id)
            encodingValue.text = when {
                prefCp == 936 -> getString(R.string.encoding_gbk)
                prefCp == 932 -> getString(R.string.encoding_sjis)
                prefCp == 65001 -> getString(R.string.encoding_utf8)
                g.hasMaiPatch -> getString(R.string.encoding_cn_patch)
                else -> getString(R.string.encoding_auto)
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
                val baseBytes = OnlineInstaller.baseInstallTotalBytes(manifest)
                if (baseBytes > 0L) {
                    AppSettings.setCachedBaseGameSize(appCtx, cdn, baseBytes)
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
            options += onlineInstallLabel() to { onOnlineInstallClicked() }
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

    private fun isThisGameRunning(): Boolean =
        GameCatalog.isGameProcessRunning(this) && AppSettings.getRunningGameId(this) == gameId

    private fun blockIfThisGameRunning(actionZh: String, actionJa: String, actionEn: String): Boolean {
        if (!isThisGameRunning()) return false
        val name = descriptor.localizedTitle(this)
        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(GamepadBridge.tr(this, "游戏正在运行", "ゲーム実行中", "Game Is Running"))
                .setMessage(
                    GamepadBridge.tr(
                        this,
                        "《$name》正在后台运行，请先退出游戏后再$actionZh。",
                        "「$name」が実行中です。${actionJa}前にゲームを終了してください。",
                        "\"$name\" is currently running. Please exit the game before $actionEn."
                    )
                )
                .setPositiveButton(R.string.ok, null)
                .show()
        )
        return true
    }

    internal fun launchGame(g: InstalledGame) {
        val root = g.gameRoot ?: return
        if (!root.isDirectory || root.list() == null) {
            Toast.makeText(this, R.string.link_error_not_readable, Toast.LENGTH_LONG).show()
            refreshState()
            return
        }
        val running = GameCatalog.isGameProcessRunning(this)
        val runningId = AppSettings.getRunningGameId(this)
        if (running && runningId == null) {
            // A marker-less :game process is either in final teardown or is a stale process
            // left behind after its task was dismissed. Never just ignore it: actively kill it
            // before relaunching so a stale process cannot block relaunch.
            forceCloseAndLaunchGame(g, root)
            return
        }
        if (running && runningId != g.descriptor.id) {
            showOtherGameRunningDialog(runningId!!, g, root)
            return
        }
        startGameActivityNow(g, root)
    }

    private fun startGameActivityNow(g: InstalledGame, root: File) {
        val saveDir = AppStorage.gameSaveDir(this, g.descriptor.id)
        val resumingSameGame = GameCatalog.isGameProcessRunning(this) &&
            AppSettings.getRunningGameId(this) == g.descriptor.id
        if (resumingSameGame) {
            launchGameActivityDirect(g, root, saveDir, clearTask = false)
            return
        }
        WebDavSettingsDialog.syncBeforeLaunch(
            activity = this,
            saveDir = saveDir
        ) {
            WebDavSaveSync.markGameSessionStartedAsync(this, saveDir)
            launchGameActivityDirect(g, root, saveDir, clearTask = true)
        }
    }

    internal fun buildGameLaunchIntent(
        g: InstalledGame,
        root: File,
        saveDir: File,
        clearTask: Boolean
    ): Intent {
        val cp = g.effectiveCodePage(this)
        val fontPath = GameFontSettings.resolveEffectiveFontPath(this, g.descriptor.id, root).orEmpty()
        return Intent(this, EushullyActivity::class.java).apply {
            // EushullyActivity has its own taskAffinity, so NEW_TASK puts the running game in a
            // separate task/window. On a fresh or restarted launch, CLEAR_TASK discards any stale
            // dead-process ActivityRecord/icicle so Android creates a fresh instance with the new
            // game and launch settings; resuming the active session uses SINGLE_TOP to reuse it.
            val taskFlags = if (clearTask) {
                Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK
            } else {
                Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_SINGLE_TOP
            }
            addFlags(taskFlags)
            putExtra(EushullyActivity.EXTRA_GAME_ID, g.descriptor.id)
            putExtra(EushullyActivity.EXTRA_GAME_ROOT, root.absolutePath)
            putExtra(EushullyActivity.EXTRA_SAVE_DIR, saveDir.absolutePath)
            putExtra(EushullyActivity.EXTRA_CODE_PAGE, cp)
            putExtra(EushullyActivity.EXTRA_GAME_FONT, fontPath)
        }
    }

    private fun launchGameActivityDirect(
        g: InstalledGame,
        root: File,
        saveDir: File,
        clearTask: Boolean = false
    ) {
        AppSettings.setRunningGameIdSync(this, g.descriptor.id)
        startActivity(buildGameLaunchIntent(g, root, saveDir, clearTask))
    }

    private fun showOtherGameRunningDialog(runningGameId: String, targetGame: InstalledGame, targetRoot: File) {
        val runningTitle = GameCatalog.descriptorFor(this, runningGameId).localizedTitle(this)
        val targetTitle = targetGame.descriptor.localizedTitle(this)
        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(GamepadBridge.tr(this, "已有游戏正在运行", "他のゲームが実行中です", "Another Game Is Running"))
                .setMessage(
                    GamepadBridge.tr(
                        this,
                        "《$runningTitle》仍在后台运行，请先切换回去保存退出，或强制关闭后再启动《$targetTitle》。",
                        "「$runningTitle」がバックグラウンドで実行中です。戻ってセーブ・終了するか、強制終了してから「$targetTitle」を起動してください。",
                        "\"$runningTitle\" is still running in the background. Switch back to save and exit, or force close it before launching \"$targetTitle\"."
                    )
                )
                .setPositiveButton(
                    GamepadBridge.tr(this, "切换回当前游戏", "実行中のゲームに戻る", "Switch to Running Game")
                ) { _, _ ->
                    startActivity(Intent(this, EushullyActivity::class.java).apply {
                        putExtra(EushullyActivity.EXTRA_GAME_ID, runningGameId)
                        addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_SINGLE_TOP)
                    })
                }
                .setNeutralButton(
                    GamepadBridge.tr(this, "强制关闭并启动", "強制終了して起動", "Force Close & Launch")
                ) { _, _ ->
                    forceCloseAndLaunchGame(targetGame, targetRoot)
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        )
    }

    private fun forceCloseAndLaunchGame(targetGame: InstalledGame, targetRoot: File) {
        pendingLaunchRunnable?.let { mainHandler.removeCallbacks(it) }
        pendingLaunchRunnable = null
        GameCatalog.killGameProcess(this)
        AppSettings.clearRunningGameIdSync(this)

        var attempts = 0
        val poll = object : Runnable {
            override fun run() {
                if (isFinishing || isDestroyed) {
                    pendingLaunchRunnable = null
                    return
                }
                if (!GameCatalog.isGameProcessRunning(this@GameHubActivity) || attempts >= 18) {
                    pendingLaunchRunnable = null
                    startGameActivityNow(targetGame, targetRoot)
                } else {
                    attempts++
                    mainHandler.postDelayed(this, 80L)
                }
            }
        }
        pendingLaunchRunnable = poll
        mainHandler.postDelayed(poll, 120L)
    }

    private fun onOnlineInstallClicked() {
        if (currentGame?.isInstalled == true &&
            blockIfThisGameRunning("重新安装游戏", "ゲームを再インストールする", "reinstalling this game")
        ) {
            return
        }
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
                val installingHere = InstallManager.isInstallingForGame(gameId)
                if (installingHere != lastInstallingHere) {
                    refreshState()
                }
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

    private fun openFontSettings() {
        startActivity(Intent(this, FontSettingsActivity::class.java).apply {
            putExtra(FontSettingsActivity.EXTRA_GAME_ID, gameId)
            putExtra(FontSettingsActivity.EXTRA_GAME_KEY, gameId)
            putExtra(FontSettingsActivity.EXTRA_GAME_TITLE, descriptor.localizedTitle(this@GameHubActivity))
        })
    }

    private fun openAiTranslateSettings() {
        startActivity(Intent(this, AiTranslateSettingsActivity::class.java).apply {
            putExtra(AiTranslateSettingsActivity.EXTRA_GAME_ID, gameId)
            putExtra(AiTranslateSettingsActivity.EXTRA_GAME_KEY, gameId)
            putExtra(AiTranslateSettingsActivity.EXTRA_GAME_TITLE, descriptor.localizedTitle(this@GameHubActivity))
        })
    }

    private fun openTouchGuide() {
        val accent = if (::descriptor.isInitialized) descriptor.accentColor else UiKit.primaryColor(this)
        TouchControlsGuide.showDialog(
            activity = this,
            accentColor = accent,
            onDialogCreated = { trackDialog(it) }
        )
    }

    private fun showEncodingPicker() {
        val g = currentGame ?: return
        val options = arrayOf(
            getString(R.string.encoding_auto),
            getString(R.string.encoding_sjis),
            getString(R.string.encoding_gbk),
            getString(R.string.encoding_utf8)
        )
        val previousCp = AppSettings.getGameCodePage(this, g.descriptor.id)
        val current = when (previousCp) {
            932 -> 1
            936 -> 2
            65001 -> 3
            else -> 0
        }
        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(R.string.encoding_dialog_title)
                .setSingleChoiceItems(options, current) { dialog, which ->
                    val cp = when (which) {
                        1 -> 932
                        2 -> 936
                        3 -> 65001
                        else -> 0
                    }
                    val changed = cp != previousCp
                    AppSettings.setGameCodePage(this, g.descriptor.id, cp)
                    dialog.dismiss()
                    refreshState()
                    if (changed) GameRestartHint.showIfSameGameRunning(this, g.descriptor.id)
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        )
    }

    private fun confirmDeleteGame() {
        val g = currentGame ?: return
        if (!g.isInstalled || deletingGame) return
        if (g.isLinked) {
            if (blockIfThisGameRunning("移除路径链接", "パス連携を解除する", "removing this linked path")) return
            val displayPath = g.linkedEntryPath ?: g.gameRoot?.absolutePath.orEmpty()
            trackDialog(
                AlertDialog.Builder(this)
                    .setTitle(R.string.action_unlink_game)
                    .setMessage(getString(R.string.unlink_game_message, g.descriptor.localizedTitle(this), displayPath))
                    .setPositiveButton(R.string.confirm) { _, _ ->
                        if (deletingGame) return@setPositiveButton
                        if (blockIfThisGameRunning("移除路径链接", "パス連携を解除する", "removing this linked path")) return@setPositiveButton
                        deletingGame = true
                        val appCtx = applicationContext
                        try {
                            ioExecutor.execute {
                                val unlinked = runCatching { GameList.deleteGame(appCtx, g) }.getOrDefault(false)
                                mainHandler.post {
                                    deletingGame = false
                                    if (isFinishing || isDestroyed) return@post
                                    if (unlinked) {
                                        Toast.makeText(this, R.string.unlink_game_done_toast, Toast.LENGTH_SHORT).show()
                                    }
                                    if (!GameCatalog.isBuiltInGameId(g.descriptor.id)) {
                                        finish()
                                    } else {
                                        if (gameId == g.descriptor.id) {
                                            currentGame = InstalledGame(g.descriptor, null, null, false)
                                        }
                                        refreshState()
                                    }
                                }
                            }
                        } catch (_: RejectedExecutionException) {
                            deletingGame = false
                        }
                    }
                    .setNegativeButton(R.string.cancel, null)
                    .show()
            )
            return
        }
        if (blockIfThisGameRunning("删除游戏", "ゲームを削除する", "deleting this game")) return
        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(R.string.action_delete_base_game)
                .setMessage(getString(R.string.delete_base_game_message, g.descriptor.localizedTitle(this)))
                .setPositiveButton(R.string.confirm) { _, _ ->
                    if (deletingGame) return@setPositiveButton
                    if (blockIfThisGameRunning("删除游戏", "ゲームを削除する", "deleting this game")) return@setPositiveButton
                    deletingGame = true
                    val busyDialog = trackDialog(
                        InstallManager.showIndefiniteDialog(
                            this,
                            getString(R.string.action_delete_base_game),
                            GamepadBridge.tr(
                                this,
                                "正在删除游戏文件…",
                                "ゲームファイルを削除中…",
                                "Deleting game files..."
                            ),
                            descriptor.accentColor
                        )
                    )
                    val appCtx = applicationContext
                    try {
                        ioExecutor.execute {
                            runCatching { GameList.deleteGame(appCtx, g) }
                            mainHandler.post {
                                deletingGame = false
                                try { if (busyDialog.isShowing) busyDialog.dismiss() } catch (_: Throwable) {}
                                if (!isFinishing && !isDestroyed) {
                                    if (gameId == g.descriptor.id) {
                                        currentGame = InstalledGame(g.descriptor, null, null, false)
                                    }
                                    refreshState()
                                }
                            }
                        }
                    } catch (_: RejectedExecutionException) {
                        deletingGame = false
                        try { if (busyDialog.isShowing) busyDialog.dismiss() } catch (_: Throwable) {}
                    }
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        )
    }

    private fun launchLocalImportPicker() {
        if (currentGame?.isInstalled == true &&
            blockIfThisGameRunning("重新导入游戏", "ゲームを再インポートする", "re-importing this game")
        ) {
            return
        }
        if (InstallManager.isInstalling()) {
            Toast.makeText(this, R.string.settings_clear_cache_busy_toast, Toast.LENGTH_SHORT).show()
            return
        }
        trackDialog(
            GameCatalog.showLocalGameImportDialog(
                activity = this,
                titleRes = R.string.action_local_install,
                archiveReqCode = REQ_IMPORT_ARCHIVE,
                dirReqCode = REQ_IMPORT_FOLDER,
                accentColor = descriptor.accentColor,
                onLinkDirectPath = { startDirectPathLinkFlow() }
            )
        )
    }

    private fun startDirectPathLinkFlow() {
        LinkedPathUi.showLinkPathChooser(
            activity = this,
            treePickerReqCode = REQ_LINK_FOLDER,
            accentColor = descriptor.accentColor,
            onPermissionRequested = { pendingLinkAfterStoragePermission = true },
            onManualPathSelected = { dir -> linkExternalDirectory(dir) },
            onTrackDialog = { trackDialog(it) }
        )
    }

    private fun linkExternalDirectory(dir: File) {
        val targetId = if (GameCatalog.isBuiltInGameId(gameId)) gameId else null
        GameList.linkDirectoryAsync(this, dir, targetGameId = targetId) { result ->
            if (isFinishing || isDestroyed) return@linkDirectoryAsync
            if (result.error == null) {
                if (targetId == null && result.addedGames.size == 1) {
                    val linkedNorm = LinkedGameStorage.normalizePath(result.addedGames[0])
                    val appCtx = applicationContext
                    try {
                        ioExecutor.execute {
                            val lctx = AppSettings.wrapThemeContext(appCtx)
                            val scanned = runCatching { GameList.scanAll(lctx, GameSortMode.CATALOG) }.getOrDefault(emptyList())
                            val matched = scanned.firstOrNull { g ->
                                val ep = g.linkedEntryPath?.let { LinkedGameStorage.normalizePathString(it) }
                                val rp = g.gameRoot?.let { LinkedGameStorage.normalizePath(it) }
                                ep == linkedNorm || rp == linkedNorm
                            }
                            mainHandler.post {
                                if (isFinishing || isDestroyed) return@post
                                if (matched != null && matched.descriptor.id != gameId) {
                                    gameId = matched.descriptor.id
                                    currentGame = null
                                    lastStyledChromeKey = null
                                }
                                refreshState()
                            }
                        }
                    } catch (_: RejectedExecutionException) {
                        refreshState()
                    }
                } else {
                    refreshState()
                }
            }
            LinkedPathUi.showLinkResultFeedback(
                activity = this,
                result = result,
                accentColor = descriptor.accentColor,
                onPermissionRequested = { pendingLinkAfterStoragePermission = true },
                onTrackDialog = { trackDialog(it) }
            )
        }
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        @Suppress("DEPRECATION")
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode == STORAGE_PERMISSION_REQUEST) {
            if (pendingLinkAfterStoragePermission) {
                pendingLinkAfterStoragePermission = false
                if (AppStorage.hasPermission(this)) {
                    pendingPostResumeAction = { startDirectPathLinkFlow() }
                }
            }
            return
        }
        if (resultCode == RESULT_OK) {
            val uri = data?.data ?: return
            if ((requestCode == REQ_IMPORT_ARCHIVE || requestCode == REQ_IMPORT_FOLDER || requestCode == REQ_LINK_FOLDER) &&
                currentGame?.isInstalled == true &&
                blockIfThisGameRunning("重新导入游戏", "ゲームを再インポートする", "re-importing this game")
            ) {
                return
            }
            when (requestCode) {
                REQ_IMPORT_ARCHIVE -> {
                    InstallForegroundService.requestNotificationPermissionIfNeeded(this)
                    InstallManager.startLocalArchiveImport(this, uri, targetGameId = gameId)
                }
                REQ_IMPORT_FOLDER -> {
                    InstallForegroundService.requestNotificationPermissionIfNeeded(this)
                    InstallManager.startLocalFolderImport(this, uri, targetGameId = gameId)
                }
                REQ_LINK_FOLDER -> {
                    pendingPostResumeAction = {
                        LinkedPathUi.handlePickedTreeUri(
                            activity = this,
                            uri = uri,
                            accentColor = descriptor.accentColor,
                            onResolvedDir = { dir -> linkExternalDirectory(dir) },
                            onTrackDialog = { trackDialog(it) }
                        )
                    }
                }
            }
        }
    }
}
