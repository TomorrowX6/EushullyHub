package io.github.eushullyhub

import android.app.AlertDialog
import android.app.Dialog
import android.content.ActivityNotFoundException
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.text.Editable
import android.text.TextWatcher
import android.view.LayoutInflater
import android.view.Menu
import android.view.MenuItem
import android.view.View
import android.view.ViewGroup
import android.view.inputmethod.EditorInfo
import android.view.inputmethod.InputMethodManager
import android.widget.BaseAdapter
import android.widget.EditText
import android.widget.ImageButton
import android.widget.ImageView
import android.widget.ListView
import android.widget.TextView
import android.widget.Toast
import android.window.OnBackInvokedCallback
import android.window.OnBackInvokedDispatcher
import java.io.File
import java.util.concurrent.Executors
import java.util.concurrent.RejectedExecutionException
import java.util.concurrent.atomic.AtomicInteger

class LauncherActivity : ThemedActivity() {
    companion object {
        private const val REQ_IMPORT_ARCHIVE = 1001
        private const val REQ_ONBOARDING = 1002
        private const val REQ_IMPORT_FOLDER = 1003
        private const val REQ_LINK_FOLDER = 1004
        private const val STATE_SEARCH_VISIBLE = "STATE_SEARCH_VISIBLE"
        private const val STATE_SEARCH_QUERY = "STATE_SEARCH_QUERY"
        private const val STATE_ONBOARDING_LAUNCHED = "STATE_ONBOARDING_LAUNCHED"
        private const val STATE_AVAILABLE_RELEASE = "STATE_AVAILABLE_RELEASE"
        private const val STATE_PENDING_LINK_PERMISSION = "STATE_PENDING_LINK_PERMISSION"
    }

    private lateinit var listView: ListView
    private lateinit var searchBar: View
    private lateinit var searchInput: EditText
    private lateinit var searchEmpty: TextView
    private lateinit var activeInstallBanner: TextView
    private lateinit var updateBanner: TextView
    private lateinit var fabImport: ImageButton

    private var allGames: List<InstalledGame> = emptyList()
    private var displayItems: List<AdapterItem> = emptyList()
    private var lastRenderedFavoriteIds: Set<String> = emptySet()
    private lateinit var adapter: GameCardAdapter
    private var progressDialog: Dialog? = null
    private var migrationProgressDialog: Dialog? = null
    private var onboardingLaunched = false
    private var backgroundUpdateCheckStarted = false
    private var availableRelease: String? = null
    private var storagePermissionPrompted = false
    private var pendingLinkAfterStoragePermission = false
    private var pendingPostResumeAction: (() -> Unit)? = null
    private val trackedDialogs = mutableListOf<Dialog>()
    @Volatile private var lastCheckedStorageModeKey: String? = null
    @Volatile private var migrationCheckedForCurrentMode: Boolean = false
    private var searchBackCallback: Any? = null
    private var cachedRunningGameId: String? = null
    private var lastInstallingStateKey: String? = null
    private val scanExecutor = Executors.newSingleThreadExecutor { r ->
        Thread(r, "LauncherGameScan").apply { isDaemon = true }
    }
    private val scanGeneration = AtomicInteger(0)
    private var hasLoadedGames = false

    private val installListener: (InstallState) -> Unit = { st ->
        renderInstallState(st)
    }

    private fun <T : Dialog> trackDialog(dlg: T): T {
        if (CustomPalette.activeTokens(this) != null) {
            CustomPalette.applyToDialog(dlg)
        } else if (dlg is AlertDialog) {
            UiKit.tintAlertDialog(dlg, UiKit.primaryColor(this))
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
        AppSettings.applyPlatformNightMode(this)
        setContentView(R.layout.launcher)
        title = getString(R.string.select_game_title)

        onboardingLaunched = savedInstanceState?.getBoolean(STATE_ONBOARDING_LAUNCHED) == true
        pendingLinkAfterStoragePermission = savedInstanceState?.getBoolean(STATE_PENDING_LINK_PERMISSION) == true
        availableRelease = savedInstanceState?.getString(STATE_AVAILABLE_RELEASE)

        listView = findViewById(R.id.list)
        searchBar = findViewById(R.id.search_bar_container)
        searchInput = findViewById(R.id.search_input)
        searchEmpty = findViewById(R.id.search_empty_view)
        activeInstallBanner = findViewById(R.id.active_install_banner)
        updateBanner = findViewById(R.id.update_banner)
        fabImport = findViewById(R.id.fab_import_game)
        renderUpdateBanner()

        UiKit.bindEmptyState(searchEmpty, R.drawable.ic_search, getString(R.string.search_empty))

        adapter = GameCardAdapter()
        listView.adapter = adapter
        listView.setOnItemClickListener { _, _, position, _ ->
            val item = adapter.getGame(position) ?: return@setOnItemClickListener
            startActivity(Intent(this, GameHubActivity::class.java).apply {
                putExtra(GameHubActivity.EXTRA_GAME_ID, item.descriptor.id)
            })
        }

        activeInstallBanner.setOnClickListener { onActiveInstallBannerClick() }
        updateBanner.setOnClickListener { onUpdateBannerClick() }

        findViewById<ImageButton>(R.id.btn_search_clear).setOnClickListener {
            if (searchInput.text.isNotEmpty()) {
                searchInput.setText("")
            } else {
                closeSearchBar()
            }
        }
        searchInput.addTextChangedListener(object : TextWatcher {
            override fun beforeTextChanged(s: CharSequence?, start: Int, count: Int, after: Int) {}
            override fun onTextChanged(s: CharSequence?, start: Int, before: Int, count: Int) {
                applyFilter(s?.toString().orEmpty())
            }
            override fun afterTextChanged(s: Editable?) {}
        })
        searchInput.setOnEditorActionListener { _, actionId, _ ->
            if (actionId == EditorInfo.IME_ACTION_SEARCH) {
                hideSoftKeyboard()
                true
            } else false
        }

        fabImport.setOnClickListener { showImportDialog() }

        val (initialGames, fromCache) = GameList.loadCachedSnapshot(this)
        allGames = initialGames
        hasLoadedGames = fromCache
        cachedRunningGameId = AppSettings.getRunningGameId(this)

        if (savedInstanceState?.getBoolean(STATE_SEARCH_VISIBLE) == true) {
            searchBar.visibility = View.VISIBLE
            searchInput.setText(savedInstanceState.getString(STATE_SEARCH_QUERY).orEmpty())
            registerSearchBackCallback()
        } else {
            applyFilter("")
        }

        if (!AppSettings.isOnboardingComplete(this) && !onboardingLaunched) {
            onboardingLaunched = true
            @Suppress("DEPRECATION")
            startActivityForResult(Intent(this, OnboardingActivity::class.java), REQ_ONBOARDING)
        } else if (savedInstanceState == null) {
            maybeStartBackgroundUpdateCheck()
        }
        renderUpdateBanner()
    }

    private fun maybeStartBackgroundUpdateCheck() {
        if (backgroundUpdateCheckStarted) return
        if (!AppSettings.isOnboardingComplete(this)) return
        if (!AppSettings.isUpdateCheckEnabled(this)) return
        backgroundUpdateCheckStarted = true
        AppUpdater.checkInBackground(this) { release ->
            availableRelease = release.tag
            renderUpdateBanner()
        }
    }

    private fun onUpdateBannerClick() {
        val tag = availableRelease ?: return
        val cached = AppUpdater.getAvailableRelease()?.takeIf { it.tag.equals(tag, ignoreCase = true) }
        if (cached != null) {
            AppUpdater.showUpdateDialog(this, cached)
        } else {
            AppUpdater.checkManually(this, onUpdateFound = { release ->
                availableRelease = release.tag
                renderUpdateBanner()
            })
        }
    }

    private fun renderUpdateBanner() {
        if (!::updateBanner.isInitialized) return
        if (!AppSettings.isUpdateCheckEnabled(this)) {
            availableRelease = null
        } else if (availableRelease == null) {
            availableRelease = AppUpdater.getAvailableRelease()?.tag
        }
        val tag = availableRelease
        updateBanner.visibility = if (tag == null) View.GONE else View.VISIBLE
        if (tag != null) {
            updateBanner.text = getString(R.string.update_available_message, tag)
        }
    }

    override fun onSaveInstanceState(outState: Bundle) {
        super.onSaveInstanceState(outState)
        outState.putBoolean(STATE_ONBOARDING_LAUNCHED, onboardingLaunched)
        outState.putBoolean(STATE_PENDING_LINK_PERMISSION, pendingLinkAfterStoragePermission)
        outState.putString(STATE_AVAILABLE_RELEASE, availableRelease)
        outState.putBoolean(STATE_SEARCH_VISIBLE, ::searchBar.isInitialized && searchBar.visibility == View.VISIBLE)
        outState.putString(STATE_SEARCH_QUERY, if (::searchInput.isInitialized) searchInput.text?.toString().orEmpty() else "")
    }

    override fun onResume() {
        super.onResume()
        InstallManager.addListener(installListener)
        val currentFavs = AppSettings.getFavoriteGameIds(this)
        if (hasLoadedGames && currentFavs != lastRenderedFavoriteIds) {
            applyFilter(searchInput.text?.toString().orEmpty())
        }
        reloadGames()
        renderInstallState(InstallManager.state)
        maybeStartBackgroundUpdateCheck()
        renderUpdateBanner()
        checkPublicStorageState()
        ErrorReportKit.checkAndShowPendingCrash(this)
        WebDavSaveSync.flushPendingExitUploadAsync(this)
        AppUpdater.resumePendingInstall(this)
        pendingPostResumeAction?.let { action ->
            pendingPostResumeAction = null
            action()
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

    private fun checkPublicStorageState() {
        val onboardingComplete = AppSettings.isOnboardingComplete(this)
        val prefersPublic = AppSettings.prefersPublicStorage(this)
        val hasPerm = AppStorage.hasPermission(this)
        val modeKey = "$onboardingComplete:$prefersPublic:$hasPerm"
        if (lastCheckedStorageModeKey != modeKey) {
            lastCheckedStorageModeKey = modeKey
            migrationCheckedForCurrentMode = false
        }
        if (!onboardingComplete) return
        if (!prefersPublic) return
        if (!hasPerm) {
            if (!storagePermissionPrompted) {
                storagePermissionPrompted = true
                AlertDialog.Builder(this)
                    .setTitle(R.string.storage_location)
                    .setMessage(
                        GamepadBridge.tr(
                            this,
                            "当前尚未授予“所有文件访问权限”，游戏与存档会暂时存放在应用专属目录。\n\n授予权限后将自动启用公共目录：${AppStorage.sharedStorageDirectory().absolutePath}",
                            "ストレージ権限がまだ許可されていないため、現在はアプリ専用フォルダに保存されます。\n\n許可すると共有フォルダ（${AppStorage.sharedStorageDirectory().absolutePath}）が有効になります。",
                            "All-files storage access is not granted yet, so games and saves are temporarily stored in app-private storage.\n\nGrant access to use the shared folder: ${AppStorage.sharedStorageDirectory().absolutePath}"
                        )
                    )
                    .setPositiveButton(GamepadBridge.tr(this, "去授权", "許可する", "Grant Access")) { _, _ ->
                        requestSharedStorageAccess()
                    }
                    .setNegativeButton(GamepadBridge.tr(this, "改用应用专属目录", "アプリ専用に変更", "Use App-Private")) { _, _ ->
                        AppSettings.setPublicStorage(this, false)
                        ErrorReportKit.markExistingCrashesSeen(this)
                    }
                    .setNeutralButton(R.string.cancel, null)
                    .show()
                    .also { UiKit.tintAlertDialog(it, UiKit.primaryColor(this)) }
            }
            return
        }
        if (migrationCheckedForCurrentMode) return
        if (AppStorage.isMigrationInProgress() || InstallManager.isInstalling() || GameCatalog.isGameProcessRunning(this)) return
        if (!AppStorage.tryBeginMigration()) return
        val appCtx = applicationContext
        try {
            Thread({
                var checkSucceeded = false
                val hasDataToMigrate = try {
                    AppStorage.ensurePublicDirectories(appCtx)
                    val res = AppStorage.hasPrivateDataToMigrate(appCtx)
                    checkSucceeded = true
                    res
                } catch (_: Throwable) {
                    false
                }
                if (!hasDataToMigrate) {
                    if (checkSucceeded && lastCheckedStorageModeKey == modeKey) {
                        migrationCheckedForCurrentMode = true
                    }
                    AppStorage.endMigration()
                    return@Thread
                }
                runOnUiThread {
                    if (isFinishing || isDestroyed || InstallManager.isInstalling() || GameCatalog.isGameProcessRunning(this)) {
                        AppStorage.endMigration()
                        return@runOnUiThread
                    }
                    val dlg = trackDialog(
                        InstallManager.showIndefiniteDialog(
                            this,
                            getString(R.string.storage_location),
                            GamepadBridge.tr(
                                this,
                                "正在将游戏与存档迁移至公共目录 EushullyHub…",
                                "ゲームとセーブデータを共有フォルダ EushullyHub へ移行中…",
                                "Migrating games and saves to EushullyHub shared folder..."
                            ),
                            UiKit.primaryColor(this)
                        )
                    )
                    migrationProgressDialog = dlg
                    try {
                        Thread({
                            var moved = 0
                            try {
                                moved = AppStorage.migratePrivateToPublic(appCtx)
                                runCatching { ErrorReportKit.markExistingCrashesSeen(appCtx) }
                                if (lastCheckedStorageModeKey == modeKey) {
                                    migrationCheckedForCurrentMode = true
                                }
                            } catch (_: Throwable) {
                            } finally {
                                AppStorage.endMigration()
                                runOnUiThread {
                                    if (migrationProgressDialog === dlg) {
                                        migrationProgressDialog = null
                                    }
                                    try { if (dlg.isShowing) dlg.dismiss() } catch (_: Throwable) {}
                                    if (!isFinishing && !isDestroyed) {
                                        reloadGames()
                                        if (moved > 0) {
                                            Toast.makeText(
                                                this,
                                                GamepadBridge.tr(
                                                    this,
                                                    "已迁移至公共目录：${AppStorage.sharedStorageDirectory().absolutePath}",
                                                    "共有フォルダへ移行しました：${AppStorage.sharedStorageDirectory().absolutePath}",
                                                    "Migrated to shared folder: ${AppStorage.sharedStorageDirectory().absolutePath}"
                                                ),
                                                Toast.LENGTH_LONG
                                            ).show()
                                        }
                                    }
                                }
                            }
                        }, "EushullyStorageMigration").apply { isDaemon = true }.start()
                    } catch (_: Throwable) {
                        AppStorage.endMigration()
                        if (migrationProgressDialog === dlg) {
                            migrationProgressDialog = null
                        }
                        try { if (dlg.isShowing) dlg.dismiss() } catch (_: Throwable) {}
                    }
                }
            }, "EushullyMigrationCheck").apply { isDaemon = true }.start()
        } catch (_: Throwable) {
            AppStorage.endMigration()
        }
    }

    override fun onPause() {
        InstallManager.removeListener(installListener)
        dismissProgressDialog()
        super.onPause()
    }

    override fun onDestroy() {
        scanGeneration.incrementAndGet()
        scanExecutor.shutdownNow()
        unregisterSearchBackCallback()
        dismissProgressDialog()
        try { if (migrationProgressDialog?.isShowing == true) migrationProgressDialog?.dismiss() } catch (_: Throwable) {}
        migrationProgressDialog = null
        dismissTrackedDialogs()
        super.onDestroy()
    }

    override fun onCreateOptionsMenu(menu: Menu): Boolean {
        menuInflater.inflate(R.menu.launcher_menu, menu)
        return true
    }

    override fun onOptionsItemSelected(item: MenuItem): Boolean {
        return when (item.itemId) {
            R.id.action_search -> {
                if (searchBar.visibility == View.VISIBLE) {
                    closeSearchBar()
                } else {
                    openSearchBar()
                }
                true
            }
            R.id.action_settings -> {
                startActivity(Intent(this, SettingsActivity::class.java))
                true
            }
            else -> super.onOptionsItemSelected(item)
        }
    }

    private fun openSearchBar() {
        searchBar.visibility = View.VISIBLE
        searchInput.requestFocus()
        registerSearchBackCallback()
        val imm = getSystemService(INPUT_METHOD_SERVICE) as? InputMethodManager
        imm?.showSoftInput(searchInput, InputMethodManager.SHOW_IMPLICIT)
    }

    private fun closeSearchBar() {
        searchInput.setText("")
        searchBar.visibility = View.GONE
        hideSoftKeyboard()
        unregisterSearchBackCallback()
        applyFilter("")
    }

    private fun hideSoftKeyboard() {
        val imm = getSystemService(INPUT_METHOD_SERVICE) as? InputMethodManager
        imm?.hideSoftInputFromWindow(searchInput.windowToken, 0)
    }

    private fun registerSearchBackCallback() {
        if (Build.VERSION.SDK_INT >= 33 && searchBackCallback == null) {
            val cb = OnBackInvokedCallback { closeSearchBar() }
            onBackInvokedDispatcher.registerOnBackInvokedCallback(OnBackInvokedDispatcher.PRIORITY_DEFAULT, cb)
            searchBackCallback = cb
        }
    }

    private fun unregisterSearchBackCallback() {
        if (Build.VERSION.SDK_INT >= 33) {
            val cb = searchBackCallback as? OnBackInvokedCallback ?: return
            try { onBackInvokedDispatcher.unregisterOnBackInvokedCallback(cb) } catch (_: Throwable) {}
            searchBackCallback = null
        }
    }

    @Deprecated("Deprecated in Java")
    @Suppress("DEPRECATION")
    override fun onBackPressed() {
        if (searchBar.visibility == View.VISIBLE) {
            closeSearchBar()
        } else {
            super.onBackPressed()
        }
    }

    private fun reloadGames() {
        cachedRunningGameId = AppSettings.getRunningGameId(this)
        val gen = scanGeneration.incrementAndGet()
        val appCtx = applicationContext
        try {
            scanExecutor.execute {
                val scanned = runCatching {
                    val lctx = AppSettings.wrapThemeContext(appCtx)
                    GameList.scanAll(lctx)
                }.getOrElse { emptyList() }
                runOnUiThread {
                    if (isFinishing || isDestroyed || scanGeneration.get() != gen) return@runOnUiThread
                    val currentFavs = AppSettings.getFavoriteGameIds(this)
                    val changed = !hasLoadedGames || scanned != allGames || currentFavs != lastRenderedFavoriteIds
                    hasLoadedGames = true
                    allGames = scanned
                    if (changed) {
                        applyFilter(searchInput.text?.toString().orEmpty())
                    } else {
                        adapter.notifyDataSetChanged()
                    }
                }
            }
        } catch (_: RejectedExecutionException) {
        }
    }

    private fun applyFilter(query: String) {
        val q = query.trim().lowercase()
        val filtered = if (q.isEmpty()) {
            allGames
        } else {
            allGames.filter { g ->
                val transLabel = getString(
                    if (GameCatalog.hasChineseTranslation(this, g)) R.string.game_translation_cn
                    else R.string.game_translation_raw
                ).lowercase()
                g.descriptor.titleZh.lowercase().contains(q) ||
                    g.descriptor.titleJa.lowercase().contains(q) ||
                    g.descriptor.titleEn.lowercase().contains(q) ||
                    g.descriptor.id.lowercase().contains(q) ||
                    transLabel.contains(q)
            }
        }
        displayItems = buildDisplayItems(filtered)
        val showEmpty = displayItems.isEmpty() && (hasLoadedGames || q.isNotEmpty())
        searchEmpty.visibility = if (showEmpty) View.VISIBLE else View.GONE
        listView.visibility = if (showEmpty) View.GONE else View.VISIBLE
        adapter.notifyDataSetChanged()
    }

    private fun buildDisplayItems(filtered: List<InstalledGame>): List<AdapterItem> {
        val favoriteIds = AppSettings.getFavoriteGameIds(this)
        lastRenderedFavoriteIds = favoriteIds
        if (filtered.isEmpty()) return emptyList()
        if (favoriteIds.isEmpty()) {
            return filtered.map { AdapterItem.GameRow(it) }
        }
        val (favGames, otherGames) = filtered.partition { it.descriptor.id in favoriteIds }
        if (favGames.isEmpty()) {
            return filtered.map { AdapterItem.GameRow(it) }
        }
        val built = ArrayList<AdapterItem>(filtered.size + 2)
        built.add(AdapterItem.SectionHeader(R.string.launcher_section_favorites, favGames.size, isFavorites = true))
        for (game in favGames) {
            built.add(AdapterItem.GameRow(game))
        }
        if (otherGames.isNotEmpty()) {
            built.add(AdapterItem.SectionHeader(R.string.launcher_section_all_games, otherGames.size, isFavorites = false))
            for (game in otherGames) {
                built.add(AdapterItem.GameRow(game))
            }
        }
        return built
    }

    private fun renderInstallState(st: InstallState) {
        when (st) {
            is InstallState.Idle -> {
                lastInstallingStateKey = null
                activeInstallBanner.visibility = View.GONE
                dismissProgressDialog()
            }
            is InstallState.Installing -> {
                if (st.backgrounded) {
                    dismissProgressDialog()
                    val pctText = st.permille?.let { " · ${it / 10}%" } ?: ""
                    activeInstallBanner.text = "${getString(R.string.active_install_banner_text)}$pctText"
                    activeInstallBanner.visibility = View.VISIBLE
                } else {
                    activeInstallBanner.visibility = View.GONE
                    val accent = st.targetGameId?.let { GameCatalog.findById(it)?.accentColor } ?: UiKit.primaryColor(this)
                    progressDialog = InstallManager.bindProgressDialog(this, progressDialog, st, accent)
                }
                val stateKey = "installing:${st.targetGameId.orEmpty()}"
                if (lastInstallingStateKey != stateKey) {
                    lastInstallingStateKey = stateKey
                    adapter.notifyDataSetChanged()
                }
            }
            is InstallState.Succeeded -> {
                lastInstallingStateKey = null
                activeInstallBanner.visibility = View.GONE
                dismissProgressDialog()
                InstallManager.consumeTerminalState()
                reloadGames()
                Toast.makeText(this, st.message, Toast.LENGTH_LONG).show()
            }
            is InstallState.Cancelled -> {
                lastInstallingStateKey = null
                activeInstallBanner.visibility = View.GONE
                dismissProgressDialog()
                InstallManager.consumeTerminalState()
                adapter.notifyDataSetChanged()
                Toast.makeText(
                    this,
                    if (st.paused) R.string.online_download_paused_toast else R.string.install_cancelled_toast,
                    Toast.LENGTH_SHORT
                ).show()
            }
            is InstallState.Failed -> {
                lastInstallingStateKey = null
                activeInstallBanner.visibility = View.GONE
                dismissProgressDialog()
                InstallManager.consumeTerminalState()
                adapter.notifyDataSetChanged()
                if (st.passwordProtected) {
                    AlertDialog.Builder(this)
                        .setTitle(R.string.import_dialog_title)
                        .setMessage(st.errorMessage)
                        .setPositiveButton(R.string.ok, null)
                        .show()
                        .also { UiKit.tintAlertDialog(it, UiKit.primaryColor(this)) }
                } else {
                    Toast.makeText(this, getString(R.string.import_failed, st.errorMessage), Toast.LENGTH_LONG).show()
                }
            }
        }
    }

    private fun onActiveInstallBannerClick() {
        val targetId = InstallManager.activeGameId()
        if (!targetId.isNullOrBlank()) {
            startActivity(Intent(this, GameHubActivity::class.java).apply {
                putExtra(GameHubActivity.EXTRA_GAME_ID, targetId)
                putExtra(InstallForegroundService.EXTRA_RESTORE_INSTALL_DIALOG, true)
            })
        } else {
            InstallManager.restoreDialog()
        }
    }

    private fun dismissProgressDialog() {
        progressDialog?.let { if (it.isShowing) try { it.dismiss() } catch (_: Throwable) {} }
        progressDialog = null
    }

    private fun showImportDialog() {
        if (InstallManager.isInstalling()) {
            Toast.makeText(this, R.string.settings_clear_cache_busy_toast, Toast.LENGTH_SHORT).show()
            return
        }
        trackDialog(
            GameCatalog.showLocalGameImportDialog(
                activity = this,
                titleRes = R.string.import_dialog_title,
                archiveReqCode = REQ_IMPORT_ARCHIVE,
                dirReqCode = REQ_IMPORT_FOLDER,
                accentColor = UiKit.primaryColor(this),
                onLinkDirectPath = { startDirectPathLinkFlow() }
            )
        )
    }

    private fun startDirectPathLinkFlow() {
        LinkedPathUi.showLinkPathChooser(
            activity = this,
            treePickerReqCode = REQ_LINK_FOLDER,
            accentColor = UiKit.primaryColor(this),
            onPermissionRequested = { pendingLinkAfterStoragePermission = true },
            onManualPathSelected = { dir -> linkExternalDirectory(dir) },
            onTrackDialog = { trackDialog(it) }
        )
    }

    private fun linkExternalDirectory(dir: File) {
        GameList.linkDirectoryAsync(this, dir, targetGameId = null) { result ->
            if (isFinishing || isDestroyed) return@linkDirectoryAsync
            if (result.error == null) {
                reloadGames()
            }
            LinkedPathUi.showLinkResultFeedback(
                activity = this,
                result = result,
                accentColor = UiKit.primaryColor(this),
                onPermissionRequested = { pendingLinkAfterStoragePermission = true },
                onTrackDialog = { trackDialog(it) }
            )
        }
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        @Suppress("DEPRECATION")
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode == REQ_ONBOARDING) {
            reloadGames()
            return
        }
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
            when (requestCode) {
                REQ_IMPORT_ARCHIVE -> {
                    InstallForegroundService.requestNotificationPermissionIfNeeded(this)
                    InstallManager.startLocalArchiveImport(this, uri, targetGameId = null)
                }
                REQ_IMPORT_FOLDER -> {
                    InstallForegroundService.requestNotificationPermissionIfNeeded(this)
                    InstallManager.startLocalFolderImport(this, uri, targetGameId = null)
                }
                REQ_LINK_FOLDER -> {
                    pendingPostResumeAction = {
                        LinkedPathUi.handlePickedTreeUri(
                            activity = this,
                            uri = uri,
                            accentColor = UiKit.primaryColor(this),
                            onResolvedDir = { dir -> linkExternalDirectory(dir) },
                            onTrackDialog = { trackDialog(it) }
                        )
                    }
                }
            }
        }
    }

    private sealed class AdapterItem {
        data class SectionHeader(
            val titleRes: Int,
            val count: Int,
            val isFavorites: Boolean
        ) : AdapterItem()

        data class GameRow(val game: InstalledGame) : AdapterItem()
    }

    private class HeaderViewHolder(
        val container: View,
        val icon: ImageView,
        val title: TextView,
        val count: TextView
    )

    private class RowViewHolder(
        val card: View,
        val iconFrame: View,
        val icon: ImageView,
        val title: TextView,
        val badge: TextView,
        val translationBadge: TextView
    ) {
        var boundAccent: Int = 0
        var boundNight: Boolean? = null
        var boundIconKey: String? = null
        var boundChipTone: UiKit.Tone? = null
        var boundTranslationTone: UiKit.Tone? = null
    }

    private inner class GameCardAdapter : BaseAdapter() {
        private val viewTypeGame = 0
        private val viewTypeHeader = 1

        override fun getViewTypeCount(): Int = 2

        override fun getItemViewType(position: Int): Int = when (displayItems[position]) {
            is AdapterItem.GameRow -> viewTypeGame
            is AdapterItem.SectionHeader -> viewTypeHeader
        }

        override fun areAllItemsEnabled(): Boolean = false

        override fun isEnabled(position: Int): Boolean =
            displayItems.getOrNull(position) is AdapterItem.GameRow

        override fun getCount(): Int = displayItems.size

        override fun getItem(position: Int): Any = when (val item = displayItems[position]) {
            is AdapterItem.GameRow -> item.game
            is AdapterItem.SectionHeader -> getString(item.titleRes)
        }

        fun getGame(position: Int): InstalledGame? =
            (displayItems.getOrNull(position) as? AdapterItem.GameRow)?.game

        override fun getItemId(position: Int): Long = position.toLong()

        override fun getView(position: Int, convertView: View?, parent: ViewGroup): View {
            when (val item = displayItems[position]) {
                is AdapterItem.SectionHeader -> {
                    val view: View
                    val holder: HeaderViewHolder
                    if (convertView != null && convertView.tag is HeaderViewHolder) {
                        view = convertView
                        holder = view.tag as HeaderViewHolder
                    } else {
                        view = LayoutInflater.from(this@LauncherActivity)
                            .inflate(R.layout.launcher_section_header, parent, false)
                        holder = HeaderViewHolder(
                            container = view.findViewById(R.id.section_header_container),
                            icon = view.findViewById(R.id.section_header_icon),
                            title = view.findViewById(R.id.section_header_title),
                            count = view.findViewById(R.id.section_header_count)
                        )
                        view.tag = holder
                    }
                    holder.icon.visibility = if (item.isFavorites) View.VISIBLE else View.GONE
                    holder.title.setText(item.titleRes)
                    holder.title.setTextColor(UiKit.primaryColor(this@LauncherActivity))
                    holder.count.text = item.count.toString()
                    val sidePad = UiKit.dpInt(this@LauncherActivity, 4)
                    val topPad = UiKit.dpInt(this@LauncherActivity, if (item.isFavorites) 4 else 12)
                    holder.container.setPaddingRelative(sidePad, topPad, sidePad, 0)
                    return view
                }
                is AdapterItem.GameRow -> {
                    val view: View
                    val holder: RowViewHolder
                    if (convertView != null && convertView.tag is RowViewHolder) {
                        view = convertView
                        holder = view.tag as RowViewHolder
                    } else {
                        view = LayoutInflater.from(this@LauncherActivity)
                            .inflate(R.layout.launcher_item, parent, false)
                        holder = RowViewHolder(
                            card = view.findViewById(R.id.card_container),
                            iconFrame = view.findViewById(R.id.icon_frame),
                            icon = view.findViewById(R.id.icon),
                            title = view.findViewById(R.id.title),
                            badge = view.findViewById(R.id.status_badge),
                            translationBadge = view.findViewById(R.id.translation_badge)
                        )
                        view.tag = holder
                    }

                    val game = item.game
                    val desc = game.descriptor
                    val runningId = cachedRunningGameId
                    val isInstalling = InstallManager.isInstallingForGame(desc.id)
                    val isRunning = game.isInstalled && runningId == desc.id
                    val night = UiKit.isNight(this@LauncherActivity)

                    if (holder.boundAccent != desc.accentColor || holder.boundNight != night) {
                        holder.card.background = UiKit.accentCard(
                            this@LauncherActivity, desc.accentColor, R.dimen.ui_radius_card, clickable = true
                        )
                        holder.boundAccent = desc.accentColor
                    }

                    val iconKey = if (desc.iconRes != 0) {
                        "res:${desc.id}:${desc.iconRes}:${desc.iconFrameColor}"
                    } else {
                        "file:${desc.id}:${game.isInstalled}:${game.gameRoot?.absolutePath.orEmpty()}"
                    }
                    if (holder.boundIconKey != iconKey) {
                        UiKit.bindGameIcon(
                            frame = holder.iconFrame,
                            iconView = holder.icon,
                            desc = desc,
                            gameRoot = game.gameRoot,
                            installed = game.isInstalled,
                            radiusDp = 16f
                        )
                        holder.boundIconKey = iconKey
                    }

                    val titleText = desc.localizedTitle(this@LauncherActivity)
                    if (holder.title.text != titleText) {
                        holder.title.text = titleText
                    }

                    val (statusLabel, statusTone) = when {
                        isInstalling -> getString(R.string.game_status_installing) to UiKit.Tone.INFO
                        isRunning -> getString(R.string.game_status_running) to UiKit.Tone.SUCCESS
                        game.isInstalled -> getString(R.string.game_status_installed) to UiKit.Tone.SUCCESS
                        else -> getString(R.string.game_status_not_installed) to UiKit.Tone.NEUTRAL
                    }
                    if (holder.badge.text != statusLabel) {
                        holder.badge.text = statusLabel
                    }
                    if (holder.boundChipTone != statusTone || holder.boundNight != night) {
                        UiKit.styleChip(holder.badge, statusTone, dot = true)
                        holder.boundChipTone = statusTone
                    }

                    val hasChinese = GameCatalog.hasChineseTranslation(this@LauncherActivity, game)
                    val transLabel = getString(
                        if (hasChinese) R.string.game_translation_cn else R.string.game_translation_raw
                    )
                    val transTone = if (hasChinese) UiKit.Tone.PRIMARY else UiKit.Tone.WARNING
                    if (holder.translationBadge.text != transLabel) {
                        holder.translationBadge.text = transLabel
                    }
                    if (holder.boundTranslationTone != transTone || holder.boundNight != night) {
                        UiKit.styleChip(holder.translationBadge, transTone, dot = false)
                        holder.boundTranslationTone = transTone
                    }
                    holder.boundNight = night

                    return view
                }
            }
        }
    }
}
