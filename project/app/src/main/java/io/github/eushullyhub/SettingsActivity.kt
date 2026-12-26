package io.github.eushullyhub

import android.app.AlertDialog
import android.app.Dialog
import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.content.res.ColorStateList
import android.content.res.Configuration
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.ColorDrawable
import android.graphics.drawable.GradientDrawable
import android.graphics.drawable.RippleDrawable
import android.net.Uri
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.text.SpannableStringBuilder
import android.text.Spanned
import android.text.TextUtils
import android.text.style.ForegroundColorSpan
import android.text.style.StyleSpan
import android.view.Gravity
import android.view.KeyEvent
import android.view.MenuItem
import android.view.MotionEvent
import android.view.View
import android.view.ViewGroup
import android.view.ViewTreeObserver
import android.view.Window
import android.view.WindowManager
import android.view.animation.AccelerateInterpolator
import android.view.animation.DecelerateInterpolator
import android.widget.Button
import android.widget.FrameLayout
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.RadioGroup
import android.widget.SeekBar
import android.widget.Switch
import android.widget.TextView
import android.widget.Toast
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import java.io.File
import java.util.concurrent.Executors
import java.util.concurrent.RejectedExecutionException

class SettingsActivity : ThemedActivity() {

    private companion object {
        const val RECENT_SHARED_REPORT_PROTECT_MS = 3_600_000L
        const val SETTINGS_LINK_DIR_REQ = 41
        const val STATE_MANUAL_PERMISSION = "manual_storage_permission"
        const val STATE_PENDING_LINK_PERMISSION = "STATE_PENDING_LINK_PERMISSION"
        const val STATE_PENDING_PUBLIC_DIR_PERMISSION = "STATE_PENDING_PUBLIC_DIR_PERMISSION"
    }

    private data class CacheScanResult(
        val routineTargets: List<File>,
        val routineBytes: Long,
        val resumableTargets: List<File>,
        val resumableBytes: Long
    ) {
        val totalBytes: Long get() = routineBytes + resumableBytes
    }

    private data class PalettePreview(
        val primary: Int,
        val onPrimary: Int,
        val tonalBg: Int,
        val canvasBg: Int
    )

    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate)
    private val ioExecutor = Executors.newSingleThreadExecutor { r ->
        Thread(r, "SettingsIO").apply { isDaemon = true }
    }
    private val mainHandler = Handler(Looper.getMainLooper())
    private var clearingCache: Boolean = false
    private var migrationProgressDialog: Dialog? = null
    private var skipNextResumeRefresh: Boolean = false
    private var pendingManualMigration: Boolean = false
    private var pendingLinkAfterStoragePermission: Boolean = false
    private var pendingPublicStorageDirectoryAfterPermission: Boolean = false
    private var pendingPostResumeAction: (() -> Unit)? = null
    private var pendingGameStopRunnable: Runnable? = null
    private val trackedDialogs = mutableListOf<Dialog>()

    private fun <T : Dialog> trackDialog(dlg: T, applyCustomTheme: Boolean = true): T {
        HighRefreshRate.apply(dlg)
        if (applyCustomTheme) {
            if (CustomPalette.activeTokens(this) != null) {
                CustomPalette.applyToDialog(dlg)
            } else if (dlg is AlertDialog) {
                UiKit.tintAlertDialog(dlg, UiKit.primaryColor(this))
            }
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
        pendingManualMigration = savedInstanceState?.getBoolean(STATE_MANUAL_PERMISSION) == true
        pendingLinkAfterStoragePermission = savedInstanceState?.getBoolean(STATE_PENDING_LINK_PERMISSION) == true
        pendingPublicStorageDirectoryAfterPermission =
            savedInstanceState?.getBoolean(STATE_PENDING_PUBLIC_DIR_PERMISSION) == true
        setContentView(R.layout.activity_settings)
        HighRefreshRate.preferSmoothScrolling(findViewById(R.id.settings_scroll_view))
        actionBar?.setDisplayHomeAsUpEnabled(true)

        findViewById<View>(R.id.settings_appearance_card).clipToOutline = true
        findViewById<View>(R.id.settings_storage_card).clipToOutline = true
        findViewById<View>(R.id.settings_controls_card).clipToOutline = true
        findViewById<View>(R.id.settings_about_card).clipToOutline = true

        val accent = UiKit.primaryColor(this)
        findViewById<ImageView>(R.id.icon_settings_theme)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_theme, accent))
        findViewById<ImageView>(R.id.icon_settings_palette)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_palette, accent))
        findViewById<ImageView>(R.id.icon_settings_language)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_language, accent))
        findViewById<ImageView>(R.id.icon_settings_game_sort)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_sort, accent))
        findViewById<ImageView>(R.id.icon_settings_privacy)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_privacy_lock, accent))
        findViewById<ImageView>(R.id.icon_settings_online)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_cloud_download, accent))
        findViewById<ImageView>(R.id.icon_settings_updates)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_download, accent))
        findViewById<ImageView>(R.id.icon_settings_check_update_now)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_refresh, accent))
        findViewById<ImageView>(R.id.icon_settings_download_concurrency)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_download_concurrency, accent))
        findViewById<ImageView>(R.id.icon_settings_keep_screen_on)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_keep_screen_on, accent))
        findViewById<ImageView>(R.id.icon_settings_touch_guide)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_touch_guide, accent))
        findViewById<ImageView>(R.id.icon_settings_gamepad)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_gamepad, accent))
        findViewById<ImageView>(R.id.icon_settings_clear_cache)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_clear_cache, accent))
        findViewById<ImageView>(R.id.icon_settings_storage)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_folder_open, accent))
        findViewById<ImageView>(R.id.icon_settings_linked_paths)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_folder_open, accent))
        findViewById<ImageView>(R.id.icon_settings_webdav)
            .setImageDrawable(UiKit.tonalIcon(this, R.drawable.ic_cloud_sync, accent))

        UiKit.tintSwitch(findViewById(R.id.switch_online_install), accent)
        UiKit.tintSwitch(findViewById(R.id.switch_updates), accent)
        UiKit.tintSwitch(findViewById(R.id.switch_settings_keep_screen_on), accent)

        val btnErrorLog = findViewById<Button>(R.id.btn_settings_error_log)
        val btnDeveloper = findViewById<Button>(R.id.btn_settings_developer)
        val btnAbout = findViewById<Button>(R.id.btn_settings_about)
        UiKit.styleActionRow(btnErrorLog, R.drawable.ic_error_report, accent)
        UiKit.styleActionRow(btnDeveloper, R.drawable.ic_developer_mode, accent)
        UiKit.styleActionRow(btnAbout, R.drawable.ic_info, accent)

        findViewById<View>(R.id.row_settings_theme).setOnClickListener { showThemeDialog() }
        findViewById<View>(R.id.row_settings_palette).setOnClickListener { clickedView ->
            showCustomPaletteDialog(clickedView)
        }
        findViewById<View>(R.id.row_settings_language).setOnClickListener { showLanguageDialog() }
        findViewById<View>(R.id.row_settings_game_sort).setOnClickListener { showGameSortDialog() }
        findViewById<View>(R.id.row_settings_privacy).setOnClickListener {
            PrivacySettingsDialog.show(
                activity = this,
                onChanged = { refreshPrivacyLabel() },
                onTrackDialog = { trackDialog(it) }
            )
        }
        findViewById<View>(R.id.row_settings_online_install).setOnClickListener { onOnlineInstallClicked() }
        findViewById<View>(R.id.row_settings_updates).setOnClickListener {
            AppSettings.setUpdateCheckEnabled(this, !AppSettings.isUpdateCheckEnabled(this))
            refreshUpdateSwitch()
        }
        findViewById<View>(R.id.row_settings_check_update_now).setOnClickListener {
            val cached = AppUpdater.getAvailableRelease()
            if (cached != null) {
                AppUpdater.showUpdateDialog(this, cached)
            } else {
                AppUpdater.checkManually(this, onFinished = {
                    refreshUpdateNowLabel()
                })
            }
        }
        findViewById<View>(R.id.row_settings_download_concurrency).setOnClickListener { showDownloadConcurrencyDialog() }
        findViewById<View>(R.id.row_settings_keep_screen_on).setOnClickListener {
            val saved = DeveloperConfig.update(this) { current -> current.copy(keepScreenOn = !current.keepScreenOn) }
            findViewById<Switch>(R.id.switch_settings_keep_screen_on).isChecked = saved.keepScreenOn
        }
        findViewById<View>(R.id.row_settings_touch_guide).setOnClickListener {
            TouchControlsGuide.showDialog(
                activity = this,
                accentColor = UiKit.primaryColor(this),
                onDialogCreated = { trackDialog(it) }
            )
        }
        findViewById<View>(R.id.row_settings_gamepad).setOnClickListener {
            startActivity(Intent(this, GamepadSettingsActivity::class.java))
        }
        findViewById<View>(R.id.row_settings_clear_cache).setOnClickListener { onClearCacheClicked() }
        findViewById<View>(R.id.row_settings_storage).setOnClickListener { showStorageLocationDialog() }
        findViewById<View>(R.id.row_settings_linked_paths).setOnClickListener { showLinkedPathsManagerDialog() }
        findViewById<View>(R.id.row_settings_webdav).setOnClickListener {
            startActivity(Intent(this, SaveSyncSettingsActivity::class.java))
        }
        btnErrorLog.setOnClickListener {
            ErrorReportKit.showLatestOrEmpty(this)
        }
        btnDeveloper.setOnClickListener {
            startActivity(Intent(this, DeveloperSettingsActivity::class.java))
        }
        btnAbout.setOnClickListener {
            startActivity(Intent(this, AboutActivity::class.java))
        }

        refreshSettingsUi(rebuildPalette = true, refreshCache = true)
        skipNextResumeRefresh = true
    }

    override fun onSaveInstanceState(outState: Bundle) {
        super.onSaveInstanceState(outState)
        outState.putBoolean(STATE_MANUAL_PERMISSION, pendingManualMigration)
        outState.putBoolean(STATE_PENDING_LINK_PERMISSION, pendingLinkAfterStoragePermission)
        outState.putBoolean(STATE_PENDING_PUBLIC_DIR_PERMISSION, pendingPublicStorageDirectoryAfterPermission)
    }

    override fun onResume() {
        super.onResume()
        if (skipNextResumeRefresh) {
            skipNextResumeRefresh = false
        } else {
            refreshSettingsUi(rebuildPalette = false, refreshCache = true)
        }
        if (pendingPublicStorageDirectoryAfterPermission && AppStorage.hasPermission(this)) {
            pendingPublicStorageDirectoryAfterPermission = false
            refreshStorageLabel()
            showPublicStorageDirectoryDialog()
            return
        }
        if (!SharedStorageMigration.attach(this, ::refreshStorageLabel)) {
            SharedStorageMigration.showPendingResult(this)
            maybeMigrateToPublicStorage()
        }
        AppUpdater.resumePendingInstall(this)
        pendingPostResumeAction?.let { action ->
            pendingPostResumeAction = null
            action()
        }
    }

    override fun onPause() {
        SharedStorageMigration.detach(this)
        super.onPause()
    }

    override fun onRequestPermissionsResult(code: Int, permissions: Array<out String>, grantResults: IntArray) {
        super.onRequestPermissionsResult(code, permissions, grantResults)
        if (code == STORAGE_PERMISSION_REQUEST) {
            if (pendingManualMigration) {
                pendingManualMigration = false
                refreshStorageLabel()
                if (AppStorage.hasPermission(this)) {
                    showManualStorageMigration()
                } else {
                    Toast.makeText(this, R.string.manual_storage_unavailable, Toast.LENGTH_LONG).show()
                }
            } else if (pendingLinkAfterStoragePermission) {
                pendingLinkAfterStoragePermission = false
                refreshStorageLabel()
                if (AppStorage.hasPermission(this)) {
                    pendingPostResumeAction = { startDirectPathLinkFlow() }
                }
            } else if (pendingPublicStorageDirectoryAfterPermission) {
                pendingPublicStorageDirectoryAfterPermission = false
                refreshStorageLabel()
                if (AppStorage.hasPermission(this)) {
                    pendingPostResumeAction = { showPublicStorageDirectoryDialog() }
                }
            } else {
                refreshStorageLabel()
                maybeMigrateToPublicStorage(markSeenIfNoMigration = true)
            }
        }
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        @Suppress("DEPRECATION")
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode == STORAGE_PERMISSION_REQUEST) {
            if (pendingManualMigration) {
                pendingManualMigration = false
                refreshStorageLabel()
                if (AppStorage.hasPermission(this)) {
                    showManualStorageMigration()
                } else {
                    Toast.makeText(this, R.string.manual_storage_unavailable, Toast.LENGTH_LONG).show()
                }
            } else if (pendingLinkAfterStoragePermission) {
                pendingLinkAfterStoragePermission = false
                refreshStorageLabel()
                if (AppStorage.hasPermission(this)) {
                    pendingPostResumeAction = { startDirectPathLinkFlow() }
                }
            } else if (pendingPublicStorageDirectoryAfterPermission) {
                pendingPublicStorageDirectoryAfterPermission = false
                refreshStorageLabel()
                if (AppStorage.hasPermission(this)) {
                    pendingPostResumeAction = { showPublicStorageDirectoryDialog() }
                }
            } else {
                refreshStorageLabel()
                maybeMigrateToPublicStorage(markSeenIfNoMigration = true)
            }
            return
        }
        if (requestCode == SETTINGS_LINK_DIR_REQ && resultCode == RESULT_OK) {
            val uri = data?.data ?: return
            pendingPostResumeAction = {
                LinkedPathUi.handlePickedTreeUri(
                    activity = this,
                    uri = uri,
                    accentColor = UiKit.primaryColor(this),
                    onResolvedDir = { dir -> linkExternalDirectory(dir) },
                    onTrackDialog = { trackDialog(it) }
                )
            }
            return
        }
        if (requestCode == PublicStorageDirectoryUi.REQUEST_CODE && resultCode == RESULT_OK) {
            val uri = data?.data ?: return
            pendingPostResumeAction = {
                PublicStorageDirectoryUi.handlePickedTreeUri(
                    activity = this,
                    uri = uri,
                    onTrackDialog = { trackDialog(it) },
                    onApplied = {
                        AppSettings.setPublicStorage(this, true)
                        refreshStorageLabel()
                        maybeMigrateToPublicStorage(markSeenIfNoMigration = true)
                    }
                )
            }
        }
    }

    override fun onDestroy() {
        pendingGameStopRunnable?.let { mainHandler.removeCallbacks(it) }
        pendingGameStopRunnable = null
        SharedStorageMigration.detach(this)
        try { if (migrationProgressDialog?.isShowing == true) migrationProgressDialog?.dismiss() } catch (_: Throwable) {}
        migrationProgressDialog = null
        dismissTrackedDialogs()
        scope.cancel()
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

    private fun refreshStorageLabel() {
        val label = when {
            !AppSettings.prefersPublicStorage(this) -> R.string.storage_location_private
            !AppStorage.hasPermission(this) -> R.string.storage_location_pending
            else -> R.string.storage_location_public
        }
        findViewById<TextView>(R.id.value_settings_storage)?.setText(label)
        findViewById<TextView>(R.id.subtitle_settings_storage)?.text = AppStorage.activeDisplayPath(this)
    }

    private fun refreshLinkedPathsLabel() {
        val count = LinkedGameStorage.getEntries(this).size
        val valueTv = findViewById<TextView>(R.id.value_settings_linked_paths) ?: return
        valueTv.text = if (count == 0) {
            getString(R.string.settings_linked_paths_none)
        } else {
            getString(R.string.settings_linked_paths_count, count)
        }
    }

    private fun startDirectPathLinkFlow() {
        LinkedPathUi.showLinkPathChooser(
            activity = this,
            treePickerReqCode = SETTINGS_LINK_DIR_REQ,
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
                refreshLinkedPathsLabel()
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

    private fun showLinkedPathsManagerDialog() {
        val entries = LinkedGameStorage.getEntries(this)
        if (entries.isEmpty()) {
            trackDialog(
                AlertDialog.Builder(this)
                    .setTitle(R.string.settings_linked_paths)
                    .setMessage(R.string.linked_paths_manager_empty)
                    .setPositiveButton(R.string.linked_paths_add_btn) { _, _ ->
                        startDirectPathLinkFlow()
                    }
                    .setNegativeButton(R.string.cancel, null)
                    .show()
            )
            return
        }

        val labels = Array(entries.size) { idx ->
            val e = entries[idx]
            val typeTag = getString(
                if (e.type == LinkedEntryType.LIBRARY) R.string.linked_path_type_library
                else R.string.linked_path_type_game
            )
            val mounted = File(e.path).isDirectory
            val prefix = if (mounted) {
                "[$typeTag]"
            } else {
                "[$typeTag · ${getString(R.string.linked_path_unmounted)}]"
            }
            "$prefix ${e.path}"
        }
        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(R.string.settings_linked_paths)
                .setItems(labels) { _, which ->
                    val target = entries.getOrNull(which) ?: return@setItems
                    confirmRemoveLinkedPathEntry(target)
                }
                .setPositiveButton(R.string.linked_paths_add_btn) { _, _ ->
                    startDirectPathLinkFlow()
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        )
    }

    private fun confirmRemoveLinkedPathEntry(entry: LinkedPathEntry) {
        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(R.string.linked_path_remove_confirm_title)
                .setMessage(getString(R.string.linked_path_remove_confirm_msg, entry.path))
                .setPositiveButton(R.string.ok) { _, _ ->
                    GameList.removeLinkedEntryAsync(this, entry.path, entry.type) { _ ->
                        if (isFinishing || isDestroyed) return@removeLinkedEntryAsync
                        refreshLinkedPathsLabel()
                        Toast.makeText(this, R.string.unlink_game_done_toast, Toast.LENGTH_SHORT).show()
                    }
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        )
    }

    private fun showStorageLocationDialog() {
        var dialog: AlertDialog? = null
        val options = createStorageOptions(
            AppSettings.prefersPublicStorage(this),
            onEditPublicDirectory = {
                dialog?.dismiss()
                showPublicStorageDirectoryDialog()
            }
        )
        options.findViewById<RadioGroup>(R.id.storage_options).apply {
            background = null
            setPadding(0, 0, 0, 0)
        }
        options.findViewById<TextView>(R.id.storage_option_public).setText(R.string.storage_option_shared_directory)
        options.findViewById<TextView>(R.id.storage_option_private).setText(R.string.storage_option_app_directory)
        val shown = AlertDialog.Builder(this)
            .setTitle(R.string.storage_location)
            .setNeutralButton(R.string.manual_storage_title) { _, _ -> showManualStorageMigration() }
            .setView(UiKit.dialogContent(this, options))
            .setNegativeButton(R.string.cancel, null)
            .setPositiveButton(R.string.ok) { _, _ ->
                val selected = options.findViewById<RadioGroup>(R.id.storage_options).checkedRadioButtonId
                val usePublic = selected == R.id.storage_option_public
                AppSettings.setPublicStorage(this, usePublic)
                refreshStorageLabel()
                if (usePublic) {
                    if (!requestSharedStorageAccess()) {
                        maybeMigrateToPublicStorage(markSeenIfNoMigration = true)
                    }
                } else {
                    ErrorReportKit.markExistingCrashesSeen(this)
                }
            }
            .create()
        dialog = shown
        shown.show()
        trackDialog(shown)
    }

    private fun ensureGameNotRunningForStorage(onProceed: () -> Unit) {
        if (isFinishing || isDestroyed) return
        if (!GameCatalog.isGameProcessRunning(this)) {
            onProceed()
            return
        }
        val dlg = AlertDialog.Builder(this)
            .setTitle(GamepadBridge.tr(this, "游戏正在运行", "ゲームが実行中です", "Game Is Running"))
            .setMessage(
                GamepadBridge.tr(
                    this,
                    "请先结束后台游戏再执行此操作。",
                    "バックグラウンドのゲームを終了して続行しますか？",
                    "Close the background game and continue?"
                )
            )
            .setPositiveButton(
                GamepadBridge.tr(this, "结束并继续", "終了して続行", "Close & Continue")
            ) { _, _ ->
                pendingGameStopRunnable?.let { mainHandler.removeCallbacks(it) }
                pendingGameStopRunnable = null
                GameCatalog.killGameProcess(this)
                AppSettings.clearRunningGameIdSync(this)
                var attempts = 0
                val poll = object : Runnable {
                    override fun run() {
                        if (isFinishing || isDestroyed) {
                            pendingGameStopRunnable = null
                            return
                        }
                        if (!GameCatalog.isGameProcessRunning(this@SettingsActivity)) {
                            pendingGameStopRunnable = null
                            onProceed()
                        } else if (attempts >= 18) {
                            pendingGameStopRunnable = null
                            Toast.makeText(this@SettingsActivity, R.string.public_storage_directory_busy, Toast.LENGTH_LONG).show()
                        } else {
                            attempts++
                            mainHandler.postDelayed(this, 80L)
                        }
                    }
                }
                pendingGameStopRunnable = poll
                mainHandler.postDelayed(poll, 80L)
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
        trackDialog(dlg)
    }

    private fun showManualStorageMigration() {
        if (isFinishing || isDestroyed) return
        if (PublicStorageDirectoryUi.isStorageRelocationBusyIgnoringGameProcess() || clearingCache) {
            Toast.makeText(this, R.string.public_storage_directory_busy, Toast.LENGTH_LONG).show()
            return
        }
        if (!AppStorage.hasPermission(this)) {
            pendingManualMigration = requestSharedStorageAccess()
            return
        }
        val directions = arrayOf(
            getString(R.string.manual_storage_to_public),
            getString(R.string.manual_storage_to_private)
        )
        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(R.string.manual_storage_title)
                .setItems(directions) { _, which ->
                    if (isFinishing || isDestroyed) return@setItems
                    val shared = AppStorage.sharedStoragePath(this)
                    val message = getString(
                        R.string.manual_storage_confirm,
                        shared,
                        AppStorage.privateGamesPath(this),
                        AppStorage.privateSavesPath(this)
                    )
                    trackDialog(
                        AlertDialog.Builder(this)
                            .setTitle(directions[which])
                            .setMessage(message)
                            .setNegativeButton(R.string.cancel, null)
                            .setPositiveButton(R.string.manual_storage_start) { _, _ ->
                                ensureGameNotRunningForStorage {
                                    if (isFinishing || isDestroyed) return@ensureGameNotRunningForStorage
                                    if (shared != AppStorage.sharedStoragePath(this) || !AppStorage.hasPermission(this)) {
                                        Toast.makeText(this, R.string.manual_storage_unavailable, Toast.LENGTH_LONG).show()
                                    } else if (clearingCache || PublicStorageDirectoryUi.isStorageRelocationBusy(this) ||
                                        !LauncherActivity.startVerifiedStorageMigration(
                                            this,
                                            manualToPublic = which == 0,
                                            onComplete = ::refreshStorageLabel
                                        )
                                    ) {
                                        Toast.makeText(this, R.string.public_storage_directory_busy, Toast.LENGTH_LONG).show()
                                    }
                                }
                            }
                            .show()
                    )
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        )
    }

    private fun showPublicStorageDirectoryDialog() {
        if (isFinishing || isDestroyed) return
        if (!AppStorage.hasPermission(this)) {
            pendingPublicStorageDirectoryAfterPermission = true
            if (!requestSharedStorageAccess()) {
                pendingPublicStorageDirectoryAfterPermission = false
            }
            return
        }
        PublicStorageDirectoryUi.showOptions(
            activity = this,
            onTrackDialog = { trackDialog(it) },
            onApplied = {
                AppSettings.setPublicStorage(this, true)
                refreshStorageLabel()
                maybeMigrateToPublicStorage(markSeenIfNoMigration = true)
            }
        )
    }

    private fun maybeMigrateToPublicStorage(markSeenIfNoMigration: Boolean = false) {
        if (AppStorage.isMigrationInProgress() || InstallManager.isInstalling() || GameCatalog.isGameProcessRunning(this)) return
        if (!AppSettings.prefersPublicStorage(this) || !AppStorage.hasPermission(this)) return
        if (!AppStorage.tryBeginMigration()) return
        val appCtx = applicationContext
        try {
            ioExecutor.execute {
                val shouldMigrate = try {
                    if (AppStorage.publicRoot(appCtx) == null) {
                        false
                    } else {
                        AppStorage.ensurePublicDirectories(appCtx)
                        val hasData = AppStorage.hasPrivateDataToMigrate(appCtx)
                        if (!hasData && markSeenIfNoMigration) {
                            ErrorReportKit.markExistingCrashesSeen(appCtx)
                        }
                        hasData
                    }
                } catch (_: Throwable) {
                    false
                }
                if (!shouldMigrate) {
                    AppStorage.endMigration()
                    return@execute
                }
                mainHandler.post {
                    if (isFinishing || isDestroyed || InstallManager.isInstalling() || GameCatalog.isGameProcessRunning(this)) {
                        AppStorage.endMigration()
                        return@post
                    }
                    val progress = trackDialog(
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
                    migrationProgressDialog = progress
                    try {
                        ioExecutor.execute {
                            var moved = 0
                            try {
                                moved = AppStorage.migratePrivateToPublic(appCtx)
                                runCatching { ErrorReportKit.markExistingCrashesSeen(appCtx) }
                            } catch (_: Throwable) {
                            } finally {
                                AppStorage.endMigration()
                                mainHandler.post {
                                    if (migrationProgressDialog === progress) {
                                        migrationProgressDialog = null
                                    }
                                    try { if (progress.isShowing) progress.dismiss() } catch (_: Throwable) {}
                                    if (!isFinishing && !isDestroyed) {
                                        refreshStorageLabel()
                                        if (moved > 0) {
                                            Toast.makeText(
                                                this,
                                                GamepadBridge.tr(
                                                    this,
                                                    "已迁移至公共目录：${AppStorage.sharedStorageDirectory(this).absolutePath}",
                                                    "共有フォルダへ移行しました：${AppStorage.sharedStorageDirectory(this).absolutePath}",
                                                    "Migrated to shared folder: ${AppStorage.sharedStorageDirectory(this).absolutePath}"
                                                ),
                                                Toast.LENGTH_LONG
                                            ).show()
                                        }
                                    }
                                }
                            }
                        }
                    } catch (_: Throwable) {
                        AppStorage.endMigration()
                        if (migrationProgressDialog === progress) {
                            migrationProgressDialog = null
                        }
                        try { if (progress.isShowing) progress.dismiss() } catch (_: Throwable) {}
                    }
                }
            }
        } catch (_: Throwable) {
            AppStorage.endMigration()
        }
    }

    private fun showQqGroupDialog() {
        val qqNumber = "383917628"
        val dm = resources.displayMetrics
        val sheetWidth = if (dm.widthPixels > UiKit.dpInt(this, 520)) {
            UiKit.dpInt(this, 440)
        } else {
            ViewGroup.LayoutParams.MATCH_PARENT
        }
        val qrWidth = (dm.widthPixels - UiKit.dpInt(this, 64))
            .coerceIn(UiKit.dpInt(this, 220), UiKit.dpInt(this, 310))
        val qrMaxHeight = (dm.heightPixels * 0.62f).toInt()
        val accent = UiKit.primaryColor(this)

        val dialog = Dialog(this)
        dialog.requestWindowFeature(Window.FEATURE_NO_TITLE)

        val scrim = View(this).apply {
            setBackgroundColor(0x8A000000.toInt())
            alpha = 0f
        }

        val handleView = View(this).apply {
            background = GradientDrawable().apply {
                cornerRadius = UiKit.dp(this@SettingsActivity, 2f)
                setColor(UiKit.withAlpha(getColor(R.color.ui_text_tertiary), 0x66))
            }
        }

        val qrBitmap = BitmapFactory.decodeResource(
            resources,
            R.drawable.qq_group_qr,
            BitmapFactory.Options().apply {
                inScaled = false
                inPreferredConfig = Bitmap.Config.ARGB_8888
            }
        )
        val qrView = ImageView(this).apply {
            if (qrBitmap != null) {
                setImageBitmap(qrBitmap)
            } else {
                setImageResource(R.drawable.qq_group_qr)
            }
            adjustViewBounds = true
            maxHeight = qrMaxHeight
            scaleType = ImageView.ScaleType.FIT_CENTER
            background = GradientDrawable().apply {
                cornerRadius = UiKit.dp(this@SettingsActivity, 16f)
                setColor(Color.WHITE)
            }
            clipToOutline = true
        }

        val copyBtn = Button(this).apply {
            text = GamepadBridge.tr(
                this@SettingsActivity,
                "复制 QQ 群号：$qqNumber",
                "QQ 番号をコピー：$qqNumber",
                "Copy QQ Group: $qqNumber"
            )
            isAllCaps = false
            background = UiKit.accentButtonBackground(this@SettingsActivity, accent, 14f)
            setTextColor(UiKit.contrastOn(accent))
            setPadding(UiKit.dpInt(this@SettingsActivity, 20), UiKit.dpInt(this@SettingsActivity, 10), UiKit.dpInt(this@SettingsActivity, 20), UiKit.dpInt(this@SettingsActivity, 10))
            setOnClickListener {
                val cm = getSystemService(Context.CLIPBOARD_SERVICE) as? ClipboardManager
                cm?.setPrimaryClip(ClipData.newPlainText("QQ Group", qqNumber))
                Toast.makeText(
                    this@SettingsActivity,
                    GamepadBridge.tr(
                        this@SettingsActivity,
                        "已复制 QQ 群号：$qqNumber",
                        "QQ 番号をコピーしました：$qqNumber",
                        "Copied QQ Group: $qqNumber"
                    ),
                    Toast.LENGTH_SHORT
                ).show()
            }
        }

        val topRadius = UiKit.dp(this, 24f)
        val basePadH = UiKit.dpInt(this, 24)
        val basePadTop = UiKit.dpInt(this, 12)
        val basePadBottom = UiKit.dpInt(this, 28)

        val sheet = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER_HORIZONTAL
            setPadding(basePadH, basePadTop, basePadH, basePadBottom)
            elevation = UiKit.dp(this@SettingsActivity, 16f)
            background = GradientDrawable().apply {
                cornerRadii = floatArrayOf(topRadius, topRadius, topRadius, topRadius, 0f, 0f, 0f, 0f)
                setColor(UiKit.surfaceDialogColor(this@SettingsActivity))
            }
            isClickable = true

            addView(
                handleView,
                LinearLayout.LayoutParams(UiKit.dpInt(this@SettingsActivity, 36), UiKit.dpInt(this@SettingsActivity, 4)).apply {
                    bottomMargin = UiKit.dpInt(this@SettingsActivity, 16)
                }
            )
            addView(
                qrView,
                LinearLayout.LayoutParams(qrWidth, ViewGroup.LayoutParams.WRAP_CONTENT)
            )
            addView(
                copyBtn,
                LinearLayout.LayoutParams(qrWidth, ViewGroup.LayoutParams.WRAP_CONTENT).apply {
                    topMargin = UiKit.dpInt(this@SettingsActivity, 14)
                }
            )
        }

        val root = FrameLayout(this).apply {
            addView(scrim, FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT))
            addView(
                sheet,
                FrameLayout.LayoutParams(sheetWidth, ViewGroup.LayoutParams.WRAP_CONTENT, Gravity.BOTTOM or Gravity.CENTER_HORIZONTAL)
            )
            setOnApplyWindowInsetsListener { _, insets ->
                @Suppress("DEPRECATION")
                val bottomInset = insets.systemWindowInsetBottom.coerceAtLeast(0)
                sheet.setPadding(basePadH, basePadTop, basePadH, basePadBottom + bottomInset)
                insets
            }
        }

        var dismissing = false
        fun dismissSheet() {
            if (dismissing) return
            dismissing = true
            val targetY = sheet.height.toFloat().coerceAtLeast(UiKit.dp(this, 320f))
            scrim.animate().alpha(0f).setDuration(200L).start()
            sheet.animate()
                .translationY(targetY)
                .setDuration(200L)
                .setInterpolator(AccelerateInterpolator(1.6f))
                .withEndAction {
                    if (dialog.isShowing) dialog.dismiss()
                }
                .start()
        }

        scrim.setOnClickListener { dismissSheet() }

        var touchDownRawY = 0f
        sheet.setOnTouchListener { _, event ->
            when (event.actionMasked) {
                MotionEvent.ACTION_DOWN -> {
                    touchDownRawY = event.rawY
                    true
                }
                MotionEvent.ACTION_MOVE -> {
                    val dy = (event.rawY - touchDownRawY).coerceAtLeast(0f)
                    sheet.translationY = dy
                    val h = sheet.height.coerceAtLeast(1)
                    scrim.alpha = (1f - (dy / h) * 0.7f).coerceIn(0f, 1f)
                    true
                }
                MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                    val dy = (event.rawY - touchDownRawY).coerceAtLeast(0f)
                    val h = sheet.height.coerceAtLeast(1)
                    if (dy > h * 0.22f) {
                        dismissSheet()
                    } else {
                        sheet.animate().translationY(0f).setDuration(180L).setInterpolator(DecelerateInterpolator(2f)).start()
                        scrim.animate().alpha(1f).setDuration(180L).start()
                    }
                    true
                }
                else -> false
            }
        }

        dialog.setContentView(root)
        dialog.setCanceledOnTouchOutside(true)
        dialog.setOnKeyListener { _, keyCode, event ->
            if (keyCode == KeyEvent.KEYCODE_BACK && event.action == KeyEvent.ACTION_UP) {
                dismissSheet()
                true
            } else false
        }

        dialog.window?.apply {
            setBackgroundDrawable(ColorDrawable(Color.TRANSPARENT))
            clearFlags(WindowManager.LayoutParams.FLAG_DIM_BEHIND)
            setWindowAnimations(0)
            setLayout(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT)
            setGravity(Gravity.BOTTOM)
            navigationBarColor = UiKit.surfaceDialogColor(this@SettingsActivity)
        }

        sheet.viewTreeObserver.addOnPreDrawListener(object : ViewTreeObserver.OnPreDrawListener {
            override fun onPreDraw(): Boolean {
                sheet.viewTreeObserver.removeOnPreDrawListener(this)
                sheet.translationY = sheet.height.toFloat()
                scrim.animate().alpha(1f).setDuration(220L).start()
                sheet.animate().translationY(0f).setDuration(260L).setInterpolator(DecelerateInterpolator(2f)).start()
                return true
            }
        })

        dialog.show()
        trackDialog(dialog, applyCustomTheme = false)
    }

    private fun applyWebDavLabel(cfg: WebDavConfig) {
        val stateLabel = when {
            !cfg.isConfigured -> getString(R.string.webdav_status_off)
            !cfg.enabled -> getString(R.string.webdav_status_disabled)
            cfg.autoSync -> getString(R.string.webdav_status_auto)
            else -> getString(R.string.webdav_status_manual)
        }
        val label = if (cfg.isConfigured) "${cfg.protocol.displayName} · $stateLabel" else stateLabel
        findViewById<TextView>(R.id.value_settings_webdav)?.text = label
    }

    private fun refreshWebDavLabel() {
        applyWebDavLabel(WebDavSaveSync.loadConfigSummary(this))
    }

    private fun refreshPrivacyLabel() {
        val summary = PrivacyPreferences.formatSummary(this)
        findViewById<TextView>(R.id.value_settings_privacy)?.text = summary
        findViewById<View>(R.id.row_settings_privacy)?.contentDescription =
            getString(R.string.settings_privacy) + ", " + summary
    }

    private fun refreshUpdateNowLabel() {
        val tv = findViewById<TextView>(R.id.value_settings_check_update_now) ?: return
        val cached = AppUpdater.getAvailableRelease()
        if (cached != null) {
            tv.text = "${BuildConfig.VERSION_NAME} → ${cached.tag}"
            tv.setTextColor(UiKit.primaryColor(this))
        } else {
            tv.text = BuildConfig.VERSION_NAME
            tv.setTextColor(getColor(R.color.ui_text_secondary))
        }
    }

    private fun refreshThemeLabel() {
        val mode = AppSettings.getThemeMode(this)
        findViewById<TextView>(R.id.value_settings_theme).text = when (mode) {
            AppSettings.THEME_LIGHT -> getString(R.string.theme_light)
            AppSettings.THEME_DARK -> getString(R.string.theme_dark)
            else -> getString(R.string.theme_auto)
        }
    }

    private fun refreshGameSortLabel() {
        findViewById<TextView>(R.id.value_settings_game_sort).text =
            gameSortSummaryLabel(AppSettings.getGameSortMode(this))
    }

    private fun refreshOnlineInstallSwitch() {
        findViewById<Switch>(R.id.switch_online_install).isChecked =
            AppSettings.isOnlineInstallEnabled(this)
    }

    private fun refreshUpdateSwitch() {
        findViewById<Switch>(R.id.switch_updates).isChecked =
            AppSettings.isUpdateCheckEnabled(this)
    }

    private fun refreshDownloadConcurrencyLabel() {
        findViewById<TextView>(R.id.value_settings_download_concurrency).text =
            downloadConcurrencyLabel(AppSettings.getDownloadConcurrency(this))
    }

    private fun refreshSettingsUi(rebuildPalette: Boolean = false, refreshCache: Boolean = false) {
        findViewById<Switch>(R.id.switch_settings_keep_screen_on)?.isChecked =
            DeveloperConfig.load(this).keepScreenOn
        refreshThemeLabel()
        if (rebuildPalette) {
            val activePalette = AppSettings.getColorPalette(this)
            findViewById<TextView>(R.id.value_settings_palette)?.let { badge ->
                badge.text = colorPaletteLabel(activePalette)
                UiKit.styleChip(badge, UiKit.Tone.PRIMARY)
            }
            rebuildPaletteStrip(activePalette)
        }

        refreshGameSortLabel()
        refreshPrivacyLabel()

        val lang = AppSettings.getLanguageMode(this)
        findViewById<TextView>(R.id.value_settings_language).text = when (lang) {
            AppSettings.LANG_ZH -> getString(R.string.lang_zh)
            AppSettings.LANG_JA -> getString(R.string.lang_ja)
            AppSettings.LANG_EN -> getString(R.string.lang_en)
            else -> getString(R.string.lang_auto)
        }

        refreshOnlineInstallSwitch()
        refreshUpdateSwitch()
        refreshUpdateNowLabel()
        refreshStorageLabel()
        refreshLinkedPathsLabel()
        refreshWebDavLabel()
        refreshDownloadConcurrencyLabel()

        val gp = GamepadBridge.loadProfile(this, null)
        val connectedPads = GamepadBridge.queryConnectedControllers(this).size
        findViewById<TextView>(R.id.value_settings_gamepad)?.text = when {
            gp.physical.enabled && connectedPads > 0 ->
                GamepadBridge.tr(this, "已连 $connectedPads 手柄", "${connectedPads}台接続", "$connectedPads Connected")
            gp.virtual.enabled && gp.physical.enabled ->
                GamepadBridge.tr(this, "全开启", "すべてON", "All ON")
            gp.virtual.enabled ->
                GamepadBridge.tr(this, "虚拟开", "仮想ON", "Virtual ON")
            gp.physical.enabled ->
                GamepadBridge.tr(this, "实体开", "物理ON", "Physical ON")
            else ->
                GamepadBridge.tr(this, "已关闭", "OFF", "OFF")
        }

        if (refreshCache) {
            refreshCacheSizeAsync()
        }
    }

    private fun refreshCacheSizeAsync() {
        val appCtx = applicationContext
        ioExecutor.execute {
            val scan = scanCacheTargets(appCtx)
            mainHandler.post {
                if (!isFinishing && !isDestroyed) {
                    findViewById<TextView>(R.id.value_settings_clear_cache)?.text = formatCacheSize(scan.totalBytes)
                }
            }
        }
    }

    private fun onClearCacheClicked() {
        if (clearingCache) return
        if (InstallManager.isInstalling() || AppUpdater.isDownloading()) {
            Toast.makeText(this, R.string.settings_clear_cache_busy_toast, Toast.LENGTH_SHORT).show()
            return
        }
        val appCtx = applicationContext
        ioExecutor.execute {
            val scan = scanCacheTargets(appCtx)
            mainHandler.post {
                if (isFinishing || isDestroyed) return@post
                findViewById<TextView>(R.id.value_settings_clear_cache)?.text = formatCacheSize(scan.totalBytes)
                if (scan.totalBytes <= 0L) {
                    Toast.makeText(this, R.string.settings_clear_cache_empty_toast, Toast.LENGTH_SHORT).show()
                    return@post
                }
                if (scan.routineBytes > 0L && scan.resumableBytes <= 0L) {
                    val sizeLabel = formatCacheSize(scan.routineBytes)
                    trackDialog(
                        AlertDialog.Builder(this)
                            .setTitle(R.string.settings_clear_cache)
                            .setMessage(getString(R.string.settings_clear_cache_confirm_msg, sizeLabel))
                            .setPositiveButton(R.string.ok) { _, _ ->
                                performClearCache(includeResumable = false, expectedBytes = scan.routineBytes)
                            }
                            .setNegativeButton(R.string.cancel, null)
                            .show()
                    )
                } else if (scan.routineBytes > 0L && scan.resumableBytes > 0L) {
                    val routineLabel = formatCacheSize(scan.routineBytes)
                    val resumableLabel = formatCacheSize(scan.resumableBytes)
                    val msg = GamepadBridge.tr(
                        this,
                        "${getString(R.string.settings_clear_cache_confirm_msg, routineLabel)}\n\n已自动保留暂停的断点续传下载数据（$resumableLabel）。",
                        "${getString(R.string.settings_clear_cache_confirm_msg, routineLabel)}\n\n一時停止中のダウンロードデータ（$resumableLabel）は保持されます。",
                        "${getString(R.string.settings_clear_cache_confirm_msg, routineLabel)}\n\nPaused download progress ($resumableLabel) will be preserved."
                    )
                    val clearAllLabel = GamepadBridge.tr(this, "连同续传数据一起清除", "再開データも削除", "Also Clear Paused Data")
                    trackDialog(
                        AlertDialog.Builder(this)
                            .setTitle(R.string.settings_clear_cache)
                            .setMessage(msg)
                            .setPositiveButton(R.string.ok) { _, _ ->
                                performClearCache(includeResumable = false, expectedBytes = scan.routineBytes)
                            }
                            .setNeutralButton(clearAllLabel) { _, _ ->
                                confirmDiscardResumableDownloads(true, scan.resumableBytes, scan.totalBytes)
                            }
                            .setNegativeButton(R.string.cancel, null)
                            .show()
                    )
                } else {
                    confirmDiscardResumableDownloads(false, scan.resumableBytes, scan.resumableBytes)
                }
            }
        }
    }

    private fun confirmDiscardResumableDownloads(includeRoutine: Boolean, resumableBytes: Long, expectedTotalBytes: Long) {
        val resumableLabel = formatCacheSize(resumableBytes)
        val warnMsg = GamepadBridge.tr(
            this,
            "检测到 $resumableLabel 未完成的断点续传下载缓存。清除后下载进度将全部丢失，需要从头重新下载。确定要删除吗？",
            "一時停止中のダウンロードデータ（$resumableLabel）があります。削除すると進捗が失われ、最初から再ダウンロードが必要になります。削除しますか？",
            "Found $resumableLabel of paused download data. Deleting it will discard your download progress and require starting over. Delete anyway?"
        )
        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(R.string.settings_clear_cache)
                .setMessage(warnMsg)
                .setPositiveButton(R.string.ok) { _, _ ->
                    performClearCache(includeResumable = true, expectedBytes = expectedTotalBytes, includeRoutine = includeRoutine)
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        )
    }

    private fun performClearCache(includeResumable: Boolean, expectedBytes: Long, includeRoutine: Boolean = true) {
        if (clearingCache || InstallManager.isInstalling() || AppUpdater.isDownloading()) return
        clearingCache = true
        val appCtx = applicationContext
        ioExecutor.execute {
            val (beforeTotal, afterTotal) = try {
                val before = scanCacheTargets(appCtx)
                val toDelete = ArrayList<File>()
                if (includeRoutine) toDelete.addAll(before.routineTargets)
                if (includeResumable) toDelete.addAll(before.resumableTargets)
                for (target in toDelete) {
                    try {
                        if (target.isDirectory) target.deleteRecursively() else target.delete()
                    } catch (_: Throwable) {
                    }
                }
                val after = scanCacheTargets(appCtx)
                before.totalBytes to after.totalBytes
            } finally {
                clearingCache = false
            }
            mainHandler.post {
                if (!isFinishing && !isDestroyed) {
                    findViewById<TextView>(R.id.value_settings_clear_cache)?.text = formatCacheSize(afterTotal)
                    val freed = (beforeTotal - afterTotal).coerceAtLeast(0L)
                    val freedLabel = formatCacheSize(if (freed > 0L) freed else expectedBytes)
                    Toast.makeText(this, getString(R.string.settings_clear_cache_done_toast, freedLabel), Toast.LENGTH_SHORT).show()
                }
            }
        }
    }

    private fun formatCacheSize(bytes: Long): String =
        if (bytes <= 0L) "0 B" else OnlineInstaller.formatSize(bytes).ifEmpty { "0 B" }

    private fun collectCacheRootChildren(cacheRoot: File?, nowMs: Long, out: MutableSet<File>) {
        val children = cacheRoot?.listFiles() ?: return
        for (child in children) {
            if (child.isDirectory && child.name == UpdateApkProvider.UPDATES_DIR_NAME &&
                (AppUpdater.isDownloading() || AppUpdater.hasPendingInstall())
            ) {
                continue
            }
            if (child.isDirectory && child.name == "shared_reports") {
                val reports = child.listFiles().orEmpty()
                for (rep in reports) {
                    val modified = rep.lastModified()
                    if (modified <= 0L || nowMs - modified >= RECENT_SHARED_REPORT_PROTECT_MS) {
                        out.add(rep)
                    }
                }
            } else {
                out.add(child)
            }
        }
    }

    private fun scanCacheTargets(context: Context): CacheScanResult {
        val nowMs = System.currentTimeMillis()
        val routine = LinkedHashSet<File>()
        val resumable = LinkedHashSet<File>()
        val seenPaths = HashSet<String>()
        var routineSum = 0L
        var resumableSum = 0L

        val rawCacheChildren = LinkedHashSet<File>()
        collectCacheRootChildren(context.cacheDir, nowMs, rawCacheChildren)
        context.externalCacheDirs?.filterNotNull()?.forEach { dir ->
            collectCacheRootChildren(dir, nowMs, rawCacheChildren)
        }
        for (f in rawCacheChildren) {
            val key = runCatching { f.canonicalPath }.getOrElse { f.absolutePath }
            if (seenPaths.add(key)) {
                routine.add(f)
                routineSum += computeFileTreeBytes(f)
            }
        }
        for (root in AppStorage.gameRoots(context)) {
            root.listFiles()?.forEach { f ->
                val n = f.name
                if (n.startsWith(".staging_")) {
                    val key = runCatching { f.canonicalPath }.getOrElse { f.absolutePath }
                    if (seenPaths.add(key)) {
                        val bytes = computeFileTreeBytes(f)
                        if (bytes > 0L) {
                            resumable.add(f)
                            resumableSum += bytes
                        } else {
                            routine.add(f)
                        }
                    }
                } else if (n.startsWith(".import_") || n.endsWith(".tmp")) {
                    val key = runCatching { f.canonicalPath }.getOrElse { f.absolutePath }
                    if (seenPaths.add(key)) {
                        routine.add(f)
                        routineSum += computeFileTreeBytes(f)
                    }
                }
            }
        }

        return CacheScanResult(routine.toList(), routineSum, resumable.toList(), resumableSum)
    }

    private fun computeFileTreeBytes(file: File): Long {
        if (!file.exists()) return 0L
        if (file.isFile) return file.length().coerceAtLeast(0L)
        return file.listFiles()?.sumOf { computeFileTreeBytes(it) } ?: 0L
    }

    private fun gameSortSummaryLabel(mode: GameSortMode): String = getString(when (mode) {
        GameSortMode.CATALOG -> R.string.game_sort_catalog_short
        GameSortMode.NAME -> R.string.game_sort_name_short
        GameSortMode.RELEASE_DATE -> R.string.game_sort_release_date_short
    })

    private fun gameSortLabel(mode: GameSortMode): String = getString(when (mode) {
        GameSortMode.CATALOG -> R.string.game_sort_catalog
        GameSortMode.NAME -> R.string.game_sort_name
        GameSortMode.RELEASE_DATE -> R.string.game_sort_release_date
    })

    private fun showGameSortDialog() {
        val modes = GameSortMode.values()
        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(R.string.settings_game_sort)
                .setSingleChoiceItems(
                    modes.map { gameSortLabel(it) }.toTypedArray(),
                    modes.indexOf(AppSettings.getGameSortMode(this))
                ) { dlg, which ->
                    AppSettings.setGameSortMode(this, modes[which])
                    dlg.dismiss()
                    refreshGameSortLabel()
        refreshPrivacyLabel()
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        )
    }

    private fun colorPaletteLabel(palette: String): String = when (palette) {
        AppSettings.PALETTE_MONET -> getString(R.string.palette_monet)
        AppSettings.PALETTE_SAKURA -> getString(R.string.palette_sakura)
        AppSettings.PALETTE_OCEAN -> getString(R.string.palette_ocean)
        AppSettings.PALETTE_FOREST -> getString(R.string.palette_forest)
        AppSettings.PALETTE_AMBER -> getString(R.string.palette_amber)
        AppSettings.PALETTE_VIOLET -> getString(R.string.palette_violet)
        AppSettings.PALETTE_CUSTOM -> "${getString(R.string.palette_custom)} ${CustomPalette.formatHex(AppSettings.getCustomPaletteColor(this))}"
        else -> getString(R.string.palette_indigo)
    }

    private fun colorPaletteShortLabel(palette: String): String = getString(when (palette) {
        AppSettings.PALETTE_MONET -> R.string.palette_monet_short
        AppSettings.PALETTE_SAKURA -> R.string.palette_sakura_short
        AppSettings.PALETTE_OCEAN -> R.string.palette_ocean_short
        AppSettings.PALETTE_FOREST -> R.string.palette_forest_short
        AppSettings.PALETTE_AMBER -> R.string.palette_amber_short
        AppSettings.PALETTE_VIOLET -> R.string.palette_violet_short
        AppSettings.PALETTE_CUSTOM -> R.string.palette_custom_short
        else -> R.string.palette_indigo_short
    })

    private fun palettePreviewColors(palette: String): PalettePreview = when (palette) {
        AppSettings.PALETTE_MONET -> PalettePreview(
            getColor(R.color.monet_primary), getColor(R.color.monet_on_primary),
            getColor(R.color.monet_tone_primary_bg), getColor(R.color.monet_bg)
        )
        AppSettings.PALETTE_SAKURA -> PalettePreview(
            getColor(R.color.sakura_primary), getColor(R.color.sakura_on_primary),
            getColor(R.color.sakura_tone_primary_bg), getColor(R.color.sakura_bg)
        )
        AppSettings.PALETTE_OCEAN -> PalettePreview(
            getColor(R.color.ocean_primary), getColor(R.color.ocean_on_primary),
            getColor(R.color.ocean_tone_primary_bg), getColor(R.color.ocean_bg)
        )
        AppSettings.PALETTE_FOREST -> PalettePreview(
            getColor(R.color.forest_primary), getColor(R.color.forest_on_primary),
            getColor(R.color.forest_tone_primary_bg), getColor(R.color.forest_bg)
        )
        AppSettings.PALETTE_AMBER -> PalettePreview(
            getColor(R.color.amber_primary), getColor(R.color.amber_on_primary),
            getColor(R.color.amber_tone_primary_bg), getColor(R.color.amber_bg)
        )
        AppSettings.PALETTE_VIOLET -> PalettePreview(
            getColor(R.color.violet_primary), getColor(R.color.violet_on_primary),
            getColor(R.color.violet_tone_primary_bg), getColor(R.color.violet_bg)
        )
        AppSettings.PALETTE_CUSTOM -> {
            val tokens = CustomPalette.derive(AppSettings.getCustomPaletteColor(this), UiKit.isNight(this))
            PalettePreview(
                primary = tokens.primary,
                onPrimary = tokens.onPrimary,
                tonalBg = tokens.tonePrimaryBg,
                canvasBg = tokens.bg
            )
        }
        else -> PalettePreview(
            getColor(R.color.ui_primary), getColor(R.color.ui_on_primary),
            getColor(R.color.tone_primary_bg), getColor(R.color.ui_bg)
        )
    }

    private fun rebuildPaletteStrip(activePalette: String) {
        val strip = findViewById<LinearLayout>(R.id.settings_palette_strip) ?: return
        strip.removeAllViews()
        val swatchSize = UiKit.dpInt(this, 48)
        val itemWidth = UiKit.dpInt(this, 62)
        val itemGap = UiKit.dpInt(this, 4)
        val rippleColor = ColorStateList.valueOf(getColor(R.color.ui_ripple))
        val itemCorner = UiKit.dp(this, 14f)
        val accent = UiKit.primaryColor(this)
        val secondaryText = getColor(R.color.ui_text_secondary)

        val palettes = AppSettings.availableColorPalettes()
        palettes.forEachIndexed { idx, palette ->
            val selected = palette == activePalette
            val colors = palettePreviewColors(palette)
            val fullName = colorPaletteLabel(palette)
            val shortName = colorPaletteShortLabel(palette)

            val tile = LinearLayout(this).apply {
                orientation = LinearLayout.VERTICAL
                gravity = Gravity.CENTER_HORIZONTAL
                isClickable = true
                isFocusable = true
                isSelected = selected
                tag = palette
                contentDescription = fullName
                setPadding(UiKit.dpInt(this@SettingsActivity, 4), UiKit.dpInt(this@SettingsActivity, 6), UiKit.dpInt(this@SettingsActivity, 4), UiKit.dpInt(this@SettingsActivity, 6))
                val mask = GradientDrawable().apply {
                    cornerRadius = itemCorner
                    setColor(Color.WHITE)
                }
                background = RippleDrawable(rippleColor, null, mask)
                setOnClickListener { clickedView ->
                    if (palette == AppSettings.PALETTE_CUSTOM) {
                        showCustomPaletteDialog(clickedView)
                    } else if (palette != AppSettings.getColorPalette(this@SettingsActivity)) {
                        recreateWithThemeTransition(clickedView, circularReveal = true) {
                            AppSettings.setColorPalette(this@SettingsActivity, palette)
                        }
                    }
                }
            }

            val disc = ImageView(this).apply {
                importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_NO
                setImageDrawable(
                    UiKit.paletteSwatchDrawable(
                        context = this@SettingsActivity,
                        primary = colors.primary,
                        onPrimary = colors.onPrimary,
                        tonalBg = colors.tonalBg,
                        canvasBg = colors.canvasBg,
                        selected = selected
                    )
                )
            }
            tile.addView(disc, LinearLayout.LayoutParams(swatchSize, swatchSize))

            val label = TextView(this).apply {
                text = shortName
                textSize = 11.5f
                maxLines = 1
                ellipsize = TextUtils.TruncateAt.END
                gravity = Gravity.CENTER
                importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_NO
                setTypeface(null, if (selected) Typeface.BOLD else Typeface.NORMAL)
                setTextColor(if (selected) accent else secondaryText)
            }
            tile.addView(
                label,
                LinearLayout.LayoutParams(
                    ViewGroup.LayoutParams.MATCH_PARENT,
                    ViewGroup.LayoutParams.WRAP_CONTENT
                ).apply { topMargin = UiKit.dpInt(this@SettingsActivity, 5) }
            )

            strip.addView(
                tile,
                LinearLayout.LayoutParams(itemWidth, ViewGroup.LayoutParams.WRAP_CONTENT).apply {
                    if (idx < palettes.lastIndex) marginEnd = itemGap
                }
            )
        }
    }

    private fun showCustomPaletteDialog(anchorView: View? = null) {
        val initialSeed = if (AppSettings.getColorPalette(this) == AppSettings.PALETTE_CUSTOM) {
            AppSettings.getCustomPaletteColor(this)
        } else {
            UiKit.primaryColor(this)
        }
        trackDialog(
            CustomPaletteDialog.show(this, initialSeed) { pickedColor ->
                val currentPalette = AppSettings.getColorPalette(this)
                val currentSeed = AppSettings.getCustomPaletteColor(this)
                if (currentPalette != AppSettings.PALETTE_CUSTOM || pickedColor != currentSeed) {
                    val anchor = anchorView ?: findViewById(R.id.row_settings_palette)
                    recreateWithThemeTransition(anchor, circularReveal = true) {
                        AppSettings.setCustomPaletteColor(this, pickedColor)
                        AppSettings.setColorPalette(this, AppSettings.PALETTE_CUSTOM)
                    }
                }
            },
            applyCustomTheme = false
        )
    }

    private fun recreateWithThemeTransition(
        anchorView: View?,
        circularReveal: Boolean,
        beforeRecreate: (() -> Unit)? = null,
    ) {
        ThemeTransition.recreateAnimated(
            activity = this,
            anchorView = anchorView,
            circularReveal = circularReveal,
            beforeRecreate = beforeRecreate,
        )
    }

    private fun showThemeDialog() {
        val modes = intArrayOf(AppSettings.THEME_AUTO, AppSettings.THEME_LIGHT, AppSettings.THEME_DARK)
        val labels = arrayOf(getString(R.string.theme_auto), getString(R.string.theme_light), getString(R.string.theme_dark))
        val currentMode = AppSettings.getThemeMode(this)
        val checkedIdx = modes.indexOf(currentMode).coerceAtLeast(0)

        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(R.string.settings_theme)
                .setSingleChoiceItems(labels, checkedIdx) { dlg, which ->
                    val nextMode = modes.getOrElse(which) { AppSettings.THEME_AUTO }
                    dlg.dismiss()
                    if (nextMode != currentMode) {
                        val prevEffectiveBits = AppSettings.effectiveNightBits(currentMode)
                        val nextEffectiveBits = AppSettings.effectiveNightBits(nextMode)
                        if (prevEffectiveBits != nextEffectiveBits ||
                            nextEffectiveBits == Configuration.UI_MODE_NIGHT_UNDEFINED
                        ) {
                            recreateWithThemeTransition(findViewById(R.id.row_settings_theme), circularReveal = true) {
                                AppSettings.setThemeMode(this, nextMode)
                            }
                        } else {
                            AppSettings.setThemeMode(this, nextMode)
                            syncAppliedThemeMode(nextMode)
                            refreshThemeLabel()
                        }
                    }
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        )
    }

    private fun showLanguageDialog() {
        val codes = arrayOf(AppSettings.LANG_AUTO, AppSettings.LANG_ZH, AppSettings.LANG_JA, AppSettings.LANG_EN)
        val labels = arrayOf(getString(R.string.lang_auto), getString(R.string.lang_zh), getString(R.string.lang_ja), getString(R.string.lang_en))
        val currentLang = AppSettings.getLanguageMode(this)
        val checkedIdx = codes.indexOf(currentLang).coerceAtLeast(0)

        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(R.string.settings_language)
                .setSingleChoiceItems(labels, checkedIdx) { dlg, which ->
                    val nextLang = codes.getOrElse(which) { AppSettings.LANG_AUTO }
                    dlg.dismiss()
                    if (nextLang != currentLang) {
                        recreateWithThemeTransition(anchorView = null, circularReveal = false) {
                            AppSettings.setLanguageMode(this, nextLang)
                        }
                    }
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        )
    }

    private fun downloadConcurrencyLabel(count: Int): String =
        getString(R.string.download_concurrency_value, AppSettings.normalizeDownloadConcurrency(count))

    private fun showDownloadConcurrencyDialog() {
        val minVal = AppSettings.MIN_DOWNLOAD_CONCURRENCY
        val maxVal = AppSettings.MAX_DOWNLOAD_CONCURRENCY
        var selected = AppSettings.getDownloadConcurrency(this)
        val padH = UiKit.dpInt(this, 24)
        val padV = UiKit.dpInt(this, 14)

        val container = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(padH, padV, padH, padV / 2)
        }
        val valueView = TextView(this).apply {
            text = downloadConcurrencyLabel(selected)
            textSize = 20f
            setTypeface(null, Typeface.BOLD)
            gravity = Gravity.CENTER_HORIZONTAL
            setTextColor(getColor(R.color.ui_text_primary))
        }
        val seekBar = SeekBar(this).apply {
            max = maxVal - minVal
            progress = selected - minVal
            UiKit.tintSeekBar(this, UiKit.primaryColor(this@SettingsActivity))
            setOnSeekBarChangeListener(object : SeekBar.OnSeekBarChangeListener {
                override fun onProgressChanged(sb: SeekBar?, progress: Int, fromUser: Boolean) {
                    selected = AppSettings.normalizeDownloadConcurrency(minVal + progress)
                    valueView.text = downloadConcurrencyLabel(selected)
                }
                override fun onStartTrackingTouch(sb: SeekBar?) {}
                override fun onStopTrackingTouch(sb: SeekBar?) {}
            })
        }
        val ticksRow = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            setPadding(0, UiKit.dpInt(this@SettingsActivity, 2), 0, UiKit.dpInt(this@SettingsActivity, 10))
        }
        val tickColor = getColor(R.color.ui_text_tertiary)
        ticksRow.addView(TextView(this).apply {
            text = minVal.toString()
            textSize = 12f
            setTextColor(tickColor)
            layoutParams = LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f)
        })
        ticksRow.addView(TextView(this).apply {
            text = AppSettings.DEFAULT_DOWNLOAD_CONCURRENCY.toString()
            textSize = 12f
            gravity = Gravity.CENTER_HORIZONTAL
            setTextColor(tickColor)
            layoutParams = LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f)
        })
        ticksRow.addView(TextView(this).apply {
            text = maxVal.toString()
            textSize = 12f
            gravity = Gravity.END
            setTextColor(tickColor)
            layoutParams = LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f)
        })
        val summaryView = TextView(this).apply {
            text = getString(R.string.download_concurrency_summary)
            textSize = 13f
            setTextColor(getColor(R.color.ui_text_secondary))
        }
        container.addView(valueView, LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT).apply { bottomMargin = UiKit.dpInt(this@SettingsActivity, 10) })
        container.addView(seekBar, LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT))
        container.addView(ticksRow, LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT))
        container.addView(summaryView, LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT))

        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(R.string.settings_download_concurrency)
                .setView(container)
                .setPositiveButton(R.string.ok) { _, _ ->
                    AppSettings.setDownloadConcurrency(this, selected)
                    refreshDownloadConcurrencyLabel()
                }
                .setNeutralButton(R.string.download_concurrency_reset) { _, _ ->
                    AppSettings.setDownloadConcurrency(this, AppSettings.DEFAULT_DOWNLOAD_CONCURRENCY)
                    refreshDownloadConcurrencyLabel()
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
        )
    }

    private fun onOnlineInstallClicked() {
        val currentlyEnabled = AppSettings.isOnlineInstallEnabled(this)
        if (currentlyEnabled) {
            AppSettings.setOnlineInstallEnabled(this, false)
            refreshOnlineInstallSwitch()
            return
        }
        trackDialog(
            AlertDialog.Builder(this)
                .setTitle(R.string.online_disclaimer_title)
                .setMessage(buildOnlineDisclaimerText())
                .setPositiveButton(R.string.online_disclaimer_agree) { _, _ ->
                    AppSettings.setOnlineInstallEnabled(this, true)
                    refreshOnlineInstallSwitch()
                }
                .setNegativeButton(R.string.cancel) { _, _ -> refreshOnlineInstallSwitch() }
                .setOnCancelListener { refreshOnlineInstallSwitch() }
                .show()
                .applyOnlineDisclaimerTypography()
        )
    }
}

internal fun Context.buildOnlineDisclaimerText(): CharSequence {
    val raw = getString(R.string.online_disclaimer_msg)
    val lines = raw.split('\n')
    val sb = SpannableStringBuilder()
    val headingColor = getColor(R.color.ui_text_primary)
    for ((index, line) in lines.withIndex()) {
        if (index > 0) sb.append('\n')
        val start = sb.length
        sb.append(line)
        val end = sb.length
        if (line.startsWith("第") || line.startsWith("Article ")) {
            sb.setSpan(StyleSpan(Typeface.BOLD), start, end, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
            sb.setSpan(ForegroundColorSpan(headingColor), start, end, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
        }
    }
    return sb
}

internal fun AlertDialog.applyOnlineDisclaimerTypography(): AlertDialog = apply {
    findViewById<TextView>(android.R.id.message)?.apply {
        textSize = 13.5f
        setLineSpacing(0f, 1.28f)
    }
}
