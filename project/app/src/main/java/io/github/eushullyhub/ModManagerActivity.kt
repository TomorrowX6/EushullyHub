package io.github.eushullyhub

import android.app.AlertDialog
import android.app.Dialog
import android.content.ActivityNotFoundException
import android.content.Intent
import android.content.res.ColorStateList
import android.net.Uri
import android.os.Bundle
import android.os.StatFs
import android.os.SystemClock
import android.view.LayoutInflater
import android.view.MenuItem
import android.view.View
import android.view.ViewGroup
import android.widget.BaseAdapter
import android.widget.Button
import android.widget.ListView
import android.widget.ProgressBar
import android.widget.TextView
import android.widget.Toast
import java.io.File
import java.io.IOException
import java.util.Locale
import java.util.concurrent.Executors
import java.util.concurrent.RejectedExecutionException
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.atomic.AtomicInteger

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
        private const val PRESERVE_CN_MARKER = ".preserve_cn_marker"
        private const val CN_MARKER = "cn_patch.marker"
        private const val STATE_RUNNING = 0
        private const val STATE_CANCELLED = 1
        private const val STATE_APPLYING = 2
        private const val PATCH_SPACE_MARGIN_BYTES = 64L * 1024L * 1024L
        private const val APPLY_SPACE_MARGIN_BYTES = 32L * 1024L * 1024L
        private val PAYLOAD_DIR_NAMES = setOf("mai", "bgm", "voice", "se", "movie", "data", "script", "cg")
    }

    private enum class ApplyResult { APPLIED, WIN_ONLY, LEGACY_BUNDLED_CN, UNMANAGED_MAI_CN }

    private data class BackupFileItem(
        val file: File,
        val relativePath: String,
        val sizeBytes: Long
    )

    private data class ModSnapshot(
        val gameRoot: File?,
        val backedUpFiles: List<BackupFileItem>,
        val addedCount: Int,
        val hasMai: Boolean,
        val hasCnMarker: Boolean,
        val hasCnInstalled: Boolean,
        val isLegacyBundled: Boolean,
        val isUnmanagedMai: Boolean
    )

    private lateinit var gameId: String
    private lateinit var descriptor: GameDescriptor
    private var gameRoot: File? = null
    private lateinit var listView: ListView
    private lateinit var titleView: TextView
    private lateinit var summaryView: TextView
    private lateinit var emptyView: TextView
    private var backedUpFiles: List<BackupFileItem> = emptyList()
    private var latestSnapshot: ModSnapshot? = null
    private lateinit var adapter: BackupAdapter
    private val ioExecutor = Executors.newSingleThreadExecutor { r ->
        Thread(r, "ModManagerIO").apply { isDaemon = true }
    }
    private val refreshGeneration = AtomicInteger(0)
    @Volatile
    private var activeCancelFlag: AtomicBoolean? = null
    private var activeProgressDialog: Dialog? = null

    override fun activeGameAccentColor(): Int =
        if (::descriptor.isInitialized) descriptor.accentColor else UiKit.primaryColor(this)

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_mod_manager)
        actionBar?.setDisplayHomeAsUpEnabled(true)

        gameId = intent.getStringExtra(GameHubActivity.EXTRA_GAME_ID) ?: GameCatalog.ID_BG0
        descriptor = GameCatalog.descriptorFor(this, gameId)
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
        val cdnBase = if (descriptor.hasOnlineChinesePack) OnlineInstaller.cdnUrlForGame(gameId) else null
        if (cdnBase != null) {
            btnUpdate.setText(R.string.mod_mgr_btn_install_online_cn)
            btnUpdate.setOnClickListener { onOnlineCnPatchClicked(cdnBase) }
            btnLocal.visibility = View.VISIBLE
            UiKit.styleTonalAccentButton(btnLocal, accent)
            btnLocal.setOnClickListener { pickPatchArchive() }
        } else {
            btnLocal.visibility = View.GONE
            (btnUpdate.layoutParams as? android.view.ViewGroup.MarginLayoutParams)?.marginEnd = 0
            btnUpdate.setOnClickListener { pickPatchArchive() }
        }
        UiKit.styleTonalAccentButton(btnDir, accent)
        UiKit.styleWhiteDangerButton(btnRestore)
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
        refreshGeneration.incrementAndGet()
        activeCancelFlag?.set(true)
        activeCancelFlag = null
        try { if (activeProgressDialog?.isShowing == true) activeProgressDialog?.dismiss() } catch (_: Throwable) {}
        activeProgressDialog = null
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

    private fun isBackupMetadataFile(bdir: File, file: File): Boolean {
        if (file.parentFile != bdir) return false
        return file.name == ADDED_MANIFEST ||
            file.name == PRESERVE_CN_MARKER ||
            file.name == "$ADDED_MANIFEST.tmp" ||
            file.name == "$PRESERVE_CN_MARKER.tmp"
    }

    private fun listBackedUpFiles(bdir: File?): List<File> {
        if (bdir == null || !bdir.isDirectory) return emptyList()
        return bdir.walkTopDown()
            .filter { it.isFile && !isBackupMetadataFile(bdir, it) }
            .sortedBy { it.name }
            .toList()
    }

    private fun refresh() {
        titleView.text = descriptor.localizedTitle(this)
        val gen = refreshGeneration.incrementAndGet()
        val appCtx = applicationContext
        val currentRoot = gameRoot
        try {
            ioExecutor.execute {
                val snapshot = runCatching {
                    val root = currentRoot ?: GameList.findInstalledById(AppSettings.wrapThemeContext(appCtx), gameId)?.gameRoot
                    val bdir = root?.let { File(it, BACKUP_DIR_NAME) }
                    val rawBackups = listBackedUpFiles(bdir)
                    val items = rawBackups.map { f ->
                        val rel = if (bdir != null) f.relativeTo(bdir).path else f.name
                        BackupFileItem(f, rel, f.length())
                    }
                    val added = readAddedManifest(bdir)
                    val hasMai = root?.let { GameList.detectMaiPatch(it) } == true
                    val hasCnMarker = root?.let { File(it, CN_MARKER).isFile } == true
                    val hasCnInstalled = root?.let { GameList.detectChinesePatchHint(it, hasMai) } == true
                    val isLegacyBundled = if (root != null && !hasMai && hasCnMarker) {
                        val preserve = bdir != null && File(bdir, PRESERVE_CN_MARKER).isFile
                        preserve || (rawBackups.isEmpty() && added.isEmpty())
                    } else {
                        false
                    }
                    val isUnmanagedMai = if (root != null && hasMai) {
                        added.none {
                            val low = it.lowercase(Locale.ROOT)
                            low == "word.mai" || low.endsWith("/word.mai") || low.startsWith("mai/sc/")
                        }
                    } else {
                        false
                    }
                    ModSnapshot(
                        gameRoot = root,
                        backedUpFiles = items,
                        addedCount = added.size,
                        hasMai = hasMai,
                        hasCnMarker = hasCnMarker,
                        hasCnInstalled = hasCnInstalled,
                        isLegacyBundled = isLegacyBundled,
                        isUnmanagedMai = isUnmanagedMai
                    )
                }.getOrNull() ?: return@execute

                runOnUiThread {
                    if (isFinishing || isDestroyed || refreshGeneration.get() != gen) return@runOnUiThread
                    gameRoot = snapshot.gameRoot
                    latestSnapshot = snapshot
                    backedUpFiles = snapshot.backedUpFiles
                    val totalTouched = snapshot.backedUpFiles.size + snapshot.addedCount
                    summaryView.text = when {
                        snapshot.hasCnInstalled -> getString(R.string.mod_mgr_status_cn_installed)
                        totalTouched > 0 -> getString(R.string.mod_mgr_status_files, totalTouched)
                        else -> getString(R.string.mod_mgr_status_none)
                    }
                    if (snapshot.backedUpFiles.isEmpty()) {
                        val emptyText = if (snapshot.hasCnInstalled) {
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
            }
        } catch (_: RejectedExecutionException) {
        }
    }

    private fun isLegacyBundledNonMaiCn(root: File): Boolean {
        if (GameList.detectMaiPatch(root) || !File(root, CN_MARKER).isFile) return false
        val bdir = File(root, BACKUP_DIR_NAME)
        if (File(bdir, PRESERVE_CN_MARKER).isFile) return true
        val hasBackups = listBackedUpFiles(bdir).isNotEmpty()
        val hasAdded = readAddedManifest(bdir).isNotEmpty()
        return !hasBackups && !hasAdded
    }

    private fun isUnmanagedMaiCn(root: File): Boolean {
        if (!GameList.detectMaiPatch(root)) return false
        val bdir = File(root, BACKUP_DIR_NAME)
        val added = readAddedManifest(bdir)
        return added.none {
            val low = it.lowercase(Locale.ROOT)
            low == "word.mai" || low.endsWith("/word.mai") || low.startsWith("mai/sc/")
        }
    }

    private fun showLegacyBundledCnDialog() {
        AlertDialog.Builder(this)
            .setTitle(R.string.mod_mgr_activity_title)
            .setMessage(R.string.mod_mgr_legacy_bundled_cn_hint)
            .setPositiveButton(R.string.ok, null)
            .show()
            .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
    }

    private fun showUnmanagedMaiCnDialog() {
        AlertDialog.Builder(this)
            .setTitle(R.string.mod_mgr_activity_title)
            .setMessage(R.string.mod_mgr_unmanaged_mai_cn_hint)
            .setPositiveButton(R.string.ok, null)
            .show()
            .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
    }

    private fun isThisGameRunning(): Boolean =
        GameCatalog.isGameProcessRunning(this) && AppSettings.getRunningGameId(this) == gameId

    private fun blockIfGameRunning(): Boolean {
        if (!isThisGameRunning()) return false
        val name = descriptor.localizedTitle(this)
        AlertDialog.Builder(this)
            .setTitle(R.string.mod_mgr_activity_title)
            .setMessage(
                GamepadBridge.tr(
                    this,
                    "《$name》正在后台运行，请先退出游戏后再安装或卸载补丁。",
                    "「$name」が実行中です。パッチのインストール・アンインストール前にゲームを終了してください。",
                    "\"$name\" is currently running. Please exit the game before installing or uninstalling patches."
                )
            )
            .setPositiveButton(R.string.ok, null)
            .show()
            .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
        return true
    }

    private fun ensureSpaceAvailable(dir: File, neededBytes: Long) {
        val target = if (dir.exists()) dir else (dir.parentFile ?: dir)
        val avail = StatFs(target.absolutePath).availableBytes
        if (avail < neededBytes) {
            throw IOException(
                GamepadBridge.tr(
                    this,
                    "存储空间不足：需要约 ${OnlineInstaller.formatSize(neededBytes)}，当前可用 ${OnlineInstaller.formatSize(avail)}",
                    "空き容量が不足しています：約 ${OnlineInstaller.formatSize(neededBytes)} 必要（空き ${OnlineInstaller.formatSize(avail)}）",
                    "Insufficient storage: need ~${OnlineInstaller.formatSize(neededBytes)}, available ${OnlineInstaller.formatSize(avail)}"
                )
            )
        }
    }

    private fun pickPatchArchive() {
        if (activeCancelFlag != null) return
        if (blockIfGameRunning()) return
        val intent = Intent(Intent.ACTION_OPEN_DOCUMENT).apply {
            addCategory(Intent.CATEGORY_OPENABLE)
            type = "*/*"
            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
        }
        try {
            @Suppress("DEPRECATION")
            startActivityForResult(intent, REQ_PICK_PATCH)
        } catch (_: ActivityNotFoundException) {
            Toast.makeText(this, R.string.picker_unavailable, Toast.LENGTH_SHORT).show()
        }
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

    private fun safeDismissActiveProgress(dlg: Dialog) {
        if (activeProgressDialog === dlg) {
            activeProgressDialog = null
        }
        try {
            if (dlg.isShowing) dlg.dismiss()
        } catch (_: Throwable) {
        }
    }

    private fun onOnlineCnPatchClicked(cdnBase: String) {
        if (gameRoot == null) return
        if (blockIfGameRunning()) return
        val snap = latestSnapshot
        if (snap?.isLegacyBundled == true) {
            showLegacyBundledCnDialog()
            return
        }
        if (snap?.isUnmanagedMai == true) {
            showUnmanagedMaiCnDialog()
            return
        }
        if (!AppSettings.isOnlineInstallEnabled(this)) {
            AlertDialog.Builder(this)
                .setTitle(R.string.online_disclaimer_title)
                .setMessage(buildOnlineDisclaimerText())
                .setPositiveButton(R.string.online_disclaimer_agree) { _, _ ->
                    AppSettings.setOnlineInstallEnabled(this, true)
                    installOnlineCnPatch(cdnBase)
                }
                .setNegativeButton(R.string.cancel, null)
                .show()
                .applyOnlineDisclaimerTypography()
                .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
            return
        }
        installOnlineCnPatch(cdnBase)
    }

    private fun installOnlineCnPatch(cdnBase: String) {
        val root = gameRoot ?: return
        if (activeCancelFlag != null) return
        if (blockIfGameRunning()) return
        val cancelled = AtomicBoolean(false)
        val opState = AtomicInteger(STATE_RUNNING)
        activeCancelFlag = cancelled

        val onColor = UiKit.accentOnSurface(this, descriptor.accentColor)
        val dlg = Dialog(this).apply {
            setContentView(R.layout.progress_dialog)
            setTitle(R.string.mod_mgr_activity_title)
            setCancelable(false)
            setCanceledOnTouchOutside(false)
            findViewById<TextView>(R.id.text)?.text = getString(R.string.mod_mgr_online_fetching)
            findViewById<ProgressBar>(R.id.progress_bar)?.apply {
                visibility = View.VISIBLE
                isIndeterminate = true
                indeterminateTintList = ColorStateList.valueOf(onColor)
                progressTintList = ColorStateList.valueOf(onColor)
            }
            findViewById<View>(R.id.btn_bg_install)?.visibility = View.GONE
            findViewById<View>(R.id.btn_pause_install)?.visibility = View.GONE
            findViewById<Button>(R.id.btn_cancel_install)?.apply {
                visibility = View.VISIBLE
                setOnClickListener {
                    if (opState.compareAndSet(STATE_RUNNING, STATE_CANCELLED)) {
                        cancelled.set(true)
                        isEnabled = false
                    }
                }
            }
        }
        activeProgressDialog = dlg
        if (!isFinishing && !isDestroyed) dlg.show()

        val textView = dlg.findViewById<TextView>(R.id.text)
        val bar = dlg.findViewById<ProgressBar>(R.id.progress_bar)
        val cancelBtn = dlg.findViewById<Button>(R.id.btn_cancel_install)
        val appCtx = applicationContext
        val readOnlyMsg = getString(R.string.linked_path_read_only_error)
        var lastUiUpdateMs = 0L

        ioExecutor.execute {
            val cacheDir = AppStorage.cacheDir(appCtx)
            val stage = File(cacheDir, "online_patch_${System.currentTimeMillis()}")
            try {
                if (LinkedGameStorage.isLinkedPath(appCtx, root) && !LinkedGameStorage.isDirectoryWritable(root)) {
                    throw IOException(readOnlyMsg)
                }
                val manifest = OnlineInstaller.fetchManifest(cdnBase)
                if (cancelled.get()) throw InstallCancelledException()
                val cnEntries = OnlineInstaller.findOnlineCnPatchEntries(manifest)
                if (cnEntries.isEmpty()) {
                    runOnUiThread {
                        safeDismissActiveProgress(dlg)
                        if (!isFinishing && !isDestroyed) {
                            Toast.makeText(this, R.string.mod_mgr_online_not_found, Toast.LENGTH_LONG).show()
                        }
                    }
                    return@execute
                }
                val archiveTotalBytes = cnEntries.sumOf { it.size.coerceAtLeast(0L) }
                val preflightNeeded = archiveTotalBytes * 2L + PATCH_SPACE_MARGIN_BYTES
                ensureSpaceAvailable(cacheDir, preflightNeeded)
                ensureSpaceAvailable(root, preflightNeeded)

                val zipDir = File(stage, ".zips").apply { mkdirs() }
                val extractDir = File(stage, "payload").apply { mkdirs() }
                for (entry in cnEntries) {
                    if (cancelled.get()) throw InstallCancelledException()
                    val destZip = File(zipDir, entry.path.substringAfterLast('/'))
                    OnlineInstaller.downloadAndVerifyPatchZip(
                        cdnBase = cdnBase,
                        entry = entry,
                        destZip = destZip,
                        cancelled = cancelled
                    ) { done, total, phase ->
                        val now = SystemClock.elapsedRealtime()
                        if (phase == "download" && now - lastUiUpdateMs < 150L && done < total) return@downloadAndVerifyPatchZip
                        lastUiUpdateMs = now
                        runOnUiThread {
                            if (isFinishing || isDestroyed || !dlg.isShowing) return@runOnUiThread
                            if (phase == "verify") {
                                bar?.isIndeterminate = true
                                textView?.text = getString(R.string.mod_mgr_online_verifying)
                            } else {
                                bar?.isIndeterminate = false
                                bar?.progress = if (total > 0L) ((done * 1000L) / total).toInt().coerceIn(0, 1000) else 0
                                textView?.text = getString(
                                    R.string.mod_mgr_online_downloading,
                                    OnlineInstaller.formatSize(done),
                                    OnlineInstaller.formatSize(total)
                                )
                            }
                        }
                    }
                    runOnUiThread {
                        if (isFinishing || isDestroyed || !dlg.isShowing) return@runOnUiThread
                        bar?.isIndeterminate = true
                        textView?.text = getString(R.string.mod_mgr_online_applying)
                    }
                    OnlineInstaller.extractVerifiedZip(destZip, extractDir, cancelled)
                    destZip.delete()
                }
                if (cancelled.get() || !opState.compareAndSet(STATE_RUNNING, STATE_APPLYING)) {
                    throw InstallCancelledException()
                }
                runOnUiThread {
                    if (!isFinishing && !isDestroyed && dlg.isShowing) {
                        cancelBtn?.isEnabled = false
                    }
                }
                val applyResult = applyStagedPatchDir(extractDir, root, isOnlineCnPatch = true)
                stage.deleteRecursively()
                runOnUiThread {
                    safeDismissActiveProgress(dlg)
                    if (!isFinishing && !isDestroyed) {
                        when (applyResult) {
                            ApplyResult.WIN_ONLY -> {
                                AlertDialog.Builder(this)
                                    .setTitle(R.string.mod_mgr_activity_title)
                                    .setMessage(R.string.mod_mgr_win_only_error)
                                    .setPositiveButton(R.string.ok, null)
                                    .show()
                                    .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
                            }
                            ApplyResult.LEGACY_BUNDLED_CN -> showLegacyBundledCnDialog()
                            ApplyResult.UNMANAGED_MAI_CN -> showUnmanagedMaiCnDialog()
                            ApplyResult.APPLIED -> {
                                refresh()
                                Toast.makeText(this, R.string.mod_mgr_applied_toast, Toast.LENGTH_SHORT).show()
                            }
                        }
                    }
                }
            } catch (_: InstallCancelledException) {
                stage.deleteRecursively()
                runOnUiThread {
                    safeDismissActiveProgress(dlg)
                    if (!isFinishing && !isDestroyed) {
                        Toast.makeText(this, R.string.install_cancelled_toast, Toast.LENGTH_SHORT).show()
                    }
                }
            } catch (e: Exception) {
                stage.deleteRecursively()
                runOnUiThread {
                    safeDismissActiveProgress(dlg)
                    if (!isFinishing && !isDestroyed) {
                        refresh()
                        Toast.makeText(this, getString(R.string.import_failed, e.message ?: "unknown"), Toast.LENGTH_LONG).show()
                    }
                }
            } finally {
                if (activeCancelFlag === cancelled) {
                    activeCancelFlag = null
                }
            }
        }
    }

    private fun installPatchArchive(uri: Uri) {
        val root = gameRoot ?: return
        if (activeCancelFlag != null) return
        if (blockIfGameRunning()) return
        val cancelled = AtomicBoolean(false)
        val opState = AtomicInteger(STATE_RUNNING)
        activeCancelFlag = cancelled

        val onColor = UiKit.accentOnSurface(this, descriptor.accentColor)
        val progress = Dialog(this).apply {
            setContentView(R.layout.progress_dialog)
            setTitle(R.string.mod_mgr_activity_title)
            setCancelable(false)
            setCanceledOnTouchOutside(false)
            findViewById<TextView>(R.id.text)?.text = getString(R.string.import_extracting)
            findViewById<ProgressBar>(R.id.progress_bar)?.apply {
                visibility = View.VISIBLE
                isIndeterminate = true
                indeterminateTintList = ColorStateList.valueOf(onColor)
                progressTintList = ColorStateList.valueOf(onColor)
            }
            findViewById<View>(R.id.btn_bg_install)?.visibility = View.GONE
            findViewById<View>(R.id.btn_pause_install)?.visibility = View.GONE
            findViewById<Button>(R.id.btn_cancel_install)?.apply {
                visibility = View.VISIBLE
                setOnClickListener {
                    if (opState.compareAndSet(STATE_RUNNING, STATE_CANCELLED)) {
                        cancelled.set(true)
                        isEnabled = false
                    }
                }
            }
        }
        val textView = progress.findViewById<TextView>(R.id.text)
        val cancelBtn = progress.findViewById<Button>(R.id.btn_cancel_install)
        val appCtx = applicationContext
        val readOnlyMsg = getString(R.string.linked_path_read_only_error)
        activeProgressDialog = progress
        if (!isFinishing && !isDestroyed) progress.show()

        ioExecutor.execute {
            val cacheDir = AppStorage.cacheDir(appCtx)
            val stage = File(cacheDir, "patch_${System.currentTimeMillis()}")
            try {
                if (LinkedGameStorage.isLinkedPath(appCtx, root) && !LinkedGameStorage.isDirectoryWritable(root)) {
                    throw IOException(readOnlyMsg)
                }
                val archiveSize = ArchiveExtractor.querySafSizeBytes(this, uri).coerceAtLeast(0L)
                val preflightNeeded = if (archiveSize > 0L) {
                    archiveSize * 2L + PATCH_SPACE_MARGIN_BYTES
                } else {
                    PATCH_SPACE_MARGIN_BYTES
                }
                ensureSpaceAvailable(cacheDir, preflightNeeded)
                ensureSpaceAvailable(root, preflightNeeded)

                val res = ArchiveExtractor.extractUriToDirectory(
                    context = this,
                    uri = uri,
                    destDir = stage,
                    isCancelled = { cancelled.get() }
                )
                if (res.passwordProtected) {
                    stage.deleteRecursively()
                    runOnUiThread {
                        safeDismissActiveProgress(progress)
                        if (!isFinishing && !isDestroyed) {
                            Toast.makeText(this, R.string.import_encrypted_hint, Toast.LENGTH_LONG).show()
                        }
                    }
                    return@execute
                }
                if (cancelled.get() || !opState.compareAndSet(STATE_RUNNING, STATE_APPLYING)) {
                    throw InstallCancelledException()
                }
                runOnUiThread {
                    if (!isFinishing && !isDestroyed && progress.isShowing) {
                        cancelBtn?.isEnabled = false
                        textView?.text = getString(R.string.mod_mgr_online_applying)
                    }
                }
                val applyResult = applyStagedPatchDir(stage, root)
                stage.deleteRecursively()
                runOnUiThread {
                    safeDismissActiveProgress(progress)
                    if (!isFinishing && !isDestroyed) {
                        when (applyResult) {
                            ApplyResult.WIN_ONLY -> {
                                AlertDialog.Builder(this)
                                    .setTitle(R.string.mod_mgr_activity_title)
                                    .setMessage(R.string.mod_mgr_win_only_error)
                                    .setPositiveButton(R.string.ok, null)
                                    .show()
                                    .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
                            }
                            ApplyResult.LEGACY_BUNDLED_CN -> showLegacyBundledCnDialog()
                            ApplyResult.UNMANAGED_MAI_CN -> showUnmanagedMaiCnDialog()
                            ApplyResult.APPLIED -> {
                                refresh()
                                Toast.makeText(this, R.string.mod_mgr_applied_toast, Toast.LENGTH_SHORT).show()
                            }
                        }
                    }
                }
            } catch (_: InstallCancelledException) {
                stage.deleteRecursively()
                runOnUiThread {
                    safeDismissActiveProgress(progress)
                    if (!isFinishing && !isDestroyed) {
                        Toast.makeText(this, R.string.install_cancelled_toast, Toast.LENGTH_SHORT).show()
                    }
                }
            } catch (e: Exception) {
                stage.deleteRecursively()
                runOnUiThread {
                    safeDismissActiveProgress(progress)
                    if (!isFinishing && !isDestroyed) {
                        refresh()
                        Toast.makeText(this, getString(R.string.import_failed, e.message ?: "unknown"), Toast.LENGTH_LONG).show()
                    }
                }
            } finally {
                if (activeCancelFlag === cancelled) {
                    activeCancelFlag = null
                }
            }
        }
    }

    private fun applyStagedPatchDir(stage: File, root: File, isOnlineCnPatch: Boolean = false): ApplyResult {
        val payloadRoot = unwrapPatchDir(stage, root)
        var hasMaiPatch = GameList.detectMaiPatch(payloadRoot)
        var hasCnMarkerFile = false
        var hasBinOrAgf = false
        var hasWinHookOnly = false
        val patchFiles = payloadRoot.walkTopDown().filter { it.isFile }.toList()
        for (f in patchFiles) {
            val low = f.name.lowercase(Locale.ROOT)
            if (low == "word.mai") hasMaiPatch = true
            if (low == CN_MARKER) hasCnMarkerFile = true
            if (low.endsWith(".bin") || low.endsWith(".agf") || low.endsWith(".alf") || low.endsWith(".aai")) hasBinOrAgf = true
            if (low.endsWith(".exe") || low.endsWith(".dll")) hasWinHookOnly = true
        }
        if (hasWinHookOnly && !hasBinOrAgf && !hasMaiPatch) {
            return ApplyResult.WIN_ONLY
        }
        val patchLooksGbk = !hasMaiPatch && (isOnlineCnPatch || hasCnMarkerFile || GameList.sampleLooksGbk(payloadRoot))
        val wasLegacyBundled = isLegacyBundledNonMaiCn(root)
        if (wasLegacyBundled && (hasMaiPatch || patchLooksGbk)) {
            return ApplyResult.LEGACY_BUNDLED_CN
        }
        if (isUnmanagedMaiCn(root) && (hasMaiPatch || patchLooksGbk)) {
            return ApplyResult.UNMANAGED_MAI_CN
        }
        val bdir = File(root, BACKUP_DIR_NAME)
        if (bdir.exists() && !bdir.isDirectory) {
            throw IOException("Backup path is not a directory: ${bdir.absolutePath}")
        }
        if (!bdir.isDirectory && !bdir.mkdirs()) {
            throw IOException("Cannot create backup directory: ${bdir.absolutePath}")
        }
        val canonRoot = root.canonicalFile
        val canonPrefix = canonRoot.path + File.separator
        val rootResolver = ArchiveExtractor.CaseInsensitivePathResolver(canonRoot)
        val backupResolver = ArchiveExtractor.CaseInsensitivePathResolver(bdir)
        val addedSet = readAddedManifest(bdir).toMutableSet()
        val addedLowerSet = addedSet.map { it.lowercase(Locale.ROOT) }.toMutableSet()

        data class PlannedPatchOp(
            val src: File,
            val actualRel: String,
            val dst: File,
            val existingVariants: List<File>
        )
        val plannedByDst = LinkedHashMap<String, PlannedPatchOp>(patchFiles.size)
        for (src in patchFiles) {
            val low = src.name.lowercase(Locale.ROOT)
            if ((hasMaiPatch || hasBinOrAgf) && (low.endsWith(".exe") || low.endsWith(".dll"))) continue
            val rawRel = ArchiveExtractor.sanitizeRelPath(src.relativeTo(payloadRoot).path) ?: continue
            val variants = rootResolver.findCaseVariants(rawRel)
            // Select destination using CaseInsensitivePathResolver (matching native EngineSession's lowercase
            // directory precedence such as `mai/img` over `mai/IMG`), while keeping `variants` strictly for
            // backing up and cleaning up all case-colliding copies across sibling directories.
            val resolvedDst = rootResolver.resolveFile(rawRelPath = rawRel, createParentDirs = false) ?: continue
            val dst = resolvedDst.canonicalFile
            if (!dst.path.startsWith(canonPrefix)) continue
            val actualRel = dst.relativeTo(canonRoot).path.replace('\\', '/')
            val actualRelLow = actualRel.lowercase(Locale.ROOT)
            val exactBak = File(bdir, actualRel)
            if (!dst.exists() && !exactBak.exists() && actualRel !in addedSet &&
                (variants.isNotEmpty() || (backupResolver.findExistingFile(actualRel) == null && actualRelLow !in addedLowerSet))
            ) {
                addedSet.add(actualRel)
                addedLowerSet.add(actualRelLow)
            }
            plannedByDst[dst.path] = PlannedPatchOp(src, actualRel, dst, variants)
        }
        val plannedOps = plannedByDst.values.toList()
        if (patchLooksGbk && !File(root, CN_MARKER).exists() && CN_MARKER !in addedLowerSet) {
            addedSet.add(CN_MARKER)
            addedLowerSet.add(CN_MARKER)
        }

        // Exact pre-flight disk space check for ALL existing case-variant backups + copied patch payload.
        var backupBytes = 0L
        var copyBytes = 0L
        val countedBackupPaths = HashSet<String>()
        for (op in plannedOps) {
            copyBytes += op.src.length()
            for (variant in op.existingVariants) {
                val variantRel = variant.relativeTo(canonRoot).path.replace('\\', '/')
                val variantLow = variant.name.lowercase(Locale.ROOT)
                val exactBak = File(bdir, variantRel)
                if (variant.isFile &&
                    !exactBak.exists() &&
                    variantRel !in addedSet &&
                    variantLow != CN_MARKER &&
                    countedBackupPaths.add(variant.path)
                ) {
                    backupBytes += variant.length()
                }
            }
        }
        ensureSpaceAvailable(root, backupBytes + copyBytes + APPLY_SPACE_MARGIN_BYTES)

        // Write-ahead metadata: atomically persist added-files manifest (and legacy marker flag)
        // before mutating any game file so uninstall/restore can recover even after a mid-copy failure.
        if (wasLegacyBundled && !File(bdir, PRESERVE_CN_MARKER).isFile) {
            writeFileAtomically(File(bdir, PRESERVE_CN_MARKER), "1\n")
        }
        if (addedSet.isNotEmpty()) {
            writeFileAtomically(File(bdir, ADDED_MANIFEST), addedSet.sorted().joinToString("\n") + "\n")
        }

        for (op in plannedOps) {
            val src = op.src
            val dst = op.dst
            val existedBefore = dst.exists()
            // Back up EVERY existing case variant under its exact original spelling BEFORE deleting siblings.
            for (variant in op.existingVariants) {
                if (!variant.isFile) continue
                val variantRel = variant.relativeTo(canonRoot).path.replace('\\', '/')
                val variantLow = variant.name.lowercase(Locale.ROOT)
                val bak = File(bdir, variantRel)
                if (!bak.exists() && variantRel !in addedSet && variantLow != CN_MARKER) {
                    bak.parentFile?.mkdirs()
                    try {
                        variant.copyTo(bak, overwrite = false, bufferSize = 256 * 1024)
                    } catch (e: Throwable) {
                        runCatching { bak.delete() }
                        throw e
                    }
                }
            }
            dst.parentFile?.mkdirs()
            // Remove case-colliding siblings only AFTER every variant has been safely backed up above.
            for (variant in op.existingVariants) {
                if (variant.path != dst.path && variant.isFile) {
                    variant.delete()
                }
            }
            if (existedBefore || !src.renameTo(dst)) {
                src.copyTo(dst, overwrite = true, bufferSize = 256 * 1024)
                src.delete()
            }
        }
        if (hasMaiPatch) {
            File(root, CN_MARKER).delete()
            AppSettings.setGameCodePage(this, gameId, 0)
        } else if (patchLooksGbk) {
            writeFileAtomically(File(root, CN_MARKER), "applied=${System.currentTimeMillis()}\n")
            AppSettings.setGameCodePage(this, gameId, 0)
        } else if (hasBinOrAgf) {
            AppSettings.setGameCodePage(this, gameId, 0)
        }
        return ApplyResult.APPLIED
    }

    private fun writeFileAtomically(target: File, content: String) {
        val parent = target.parentFile ?: throw java.io.IOException("Missing parent for ${target.absolutePath}")
        parent.mkdirs()
        val tmp = File(parent, "${target.name}.tmp")
        try {
            tmp.writeText(content)
            if (!tmp.renameTo(target)) {
                tmp.copyTo(target, overwrite = true, bufferSize = 256 * 1024)
                tmp.delete()
            }
        } catch (t: Throwable) {
            runCatching { tmp.delete() }
            throw t
        }
    }

    private fun isPreservedPayloadDir(dir: File, gameRoot: File): Boolean {
        val name = dir.name.lowercase(Locale.ROOT)
        if (name == "mai") return true
        val children = dir.listFiles() ?: return false
        val wrapsRootContent = children.any { child ->
            (child.isDirectory && child.name.equals("mai", ignoreCase = true)) ||
                (child.isFile && child.name.lowercase(Locale.ROOT).let {
                    it == "sys5ini.bin" || it == "sys4ini.bin" || it == "sys3ini.bin" || it == CN_MARKER ||
                        it.endsWith(".alf") || it.endsWith(".aai")
                })
        }
        if (wrapsRootContent) return false
        return name in PAYLOAD_DIR_NAMES &&
            gameRoot.listFiles()?.any { it.isDirectory && it.name.equals(dir.name, ignoreCase = true) } == true
    }

    private fun unwrapPatchDir(dir: File, gameRoot: File): File {
        var cur = dir
        repeat(3) {
            val kids = cur.listFiles() ?: return cur
            if (kids.size == 1 && kids[0].isDirectory && !isPreservedPayloadDir(kids[0], gameRoot)) {
                cur = kids[0]
            } else {
                return cur
            }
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
        if (activeCancelFlag != null) return
        if (blockIfGameRunning()) return
        val root = gameRoot ?: return
        val bdir = backupDir() ?: return
        val snap = latestSnapshot ?: return
        val hasRestoreRecords = snap.backedUpFiles.isNotEmpty() || snap.addedCount > 0
        if (!hasRestoreRecords && !snap.hasMai) {
            if (snap.hasCnMarker) {
                AlertDialog.Builder(this)
                    .setTitle(R.string.mod_mgr_restore_backup)
                    .setMessage(R.string.mod_mgr_legacy_bundled_cn_hint)
                    .setPositiveButton(R.string.ok, null)
                    .show()
                    .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
            } else {
                Toast.makeText(this, R.string.mod_mgr_no_backup_toast, Toast.LENGTH_SHORT).show()
            }
            return
        }
        AlertDialog.Builder(this)
            .setTitle(R.string.mod_mgr_restore_backup)
            .setMessage(R.string.mod_mgr_restore_confirm)
            .setPositiveButton(R.string.confirm) { _, _ ->
                if (activeCancelFlag != null || blockIfGameRunning()) return@setPositiveButton
                val opLock = AtomicBoolean(false)
                activeCancelFlag = opLock
                val appCtx = applicationContext
                val readOnlyMsg = getString(R.string.linked_path_read_only_error)
                val progress = InstallManager.showIndefiniteDialog(
                    this,
                    getString(R.string.mod_mgr_restore_backup),
                    GamepadBridge.tr(this, "正在还原原始文件…", "元のファイルを復元中…", "Restoring original files..."),
                    descriptor.accentColor
                )
                activeProgressDialog = progress
                ioExecutor.execute {
                    try {
                        if (LinkedGameStorage.isLinkedPath(appCtx, root) && !LinkedGameStorage.isDirectoryWritable(root)) {
                            throw IOException(readOnlyMsg)
                        }
                        val canonRoot = root.canonicalFile
                        val canonPrefix = canonRoot.path + File.separator
                        val rootResolver = ArchiveExtractor.CaseInsensitivePathResolver(canonRoot)
                        val backupsToRestore = listBackedUpFiles(bdir)
                        val addedToRemove = readAddedManifest(bdir)
                        val hasMaiNow = GameList.detectMaiPatch(root)
                        val restoredPaths = HashSet<String>()
                        val restoredPathsLower = HashSet<String>()
                        backupsToRestore.forEach { bak ->
                            val rel = ArchiveExtractor.sanitizeRelPath(bak.relativeTo(bdir).path) ?: return@forEach
                            val dst = File(canonRoot, rel).canonicalFile
                            if (!dst.path.startsWith(canonPrefix)) return@forEach
                            dst.parentFile?.mkdirs()
                            bak.copyTo(dst, overwrite = true, bufferSize = 256 * 1024)
                            restoredPaths.add(dst.path)
                            restoredPathsLower.add(dst.path.lowercase(Locale.ROOT))
                        }
                        addedToRemove.forEach { rawRel ->
                            val rel = ArchiveExtractor.sanitizeRelPath(rawRel) ?: return@forEach
                            val exact = File(canonRoot, rel).canonicalFile
                            val target = if (exact.isFile) exact else (rootResolver.findExistingFile(rel)?.canonicalFile ?: exact)
                            val protectedByRestore = target.path in restoredPaths ||
                                (!exact.isFile && target.path.lowercase(Locale.ROOT) in restoredPathsLower)
                            if (target.path.startsWith(canonPrefix) &&
                                !protectedByRestore &&
                                target.isFile
                            ) {
                                target.delete()
                                var p = target.parentFile
                                while (p != null && p != canonRoot && p.path.startsWith(canonPrefix)) {
                                    if (p.list()?.isEmpty() == true) {
                                        p.delete()
                                        p = p.parentFile
                                    } else {
                                        break
                                    }
                                }
                            }
                        }
                        val maiDir = root.listFiles()?.firstOrNull { it.isDirectory && it.name.equals("mai", ignoreCase = true) }
                        if (maiDir != null) {
                            maiDir.walkBottomUp().forEach { f ->
                                if (f.isDirectory && (f.list()?.isEmpty() == true)) f.delete()
                            }
                            if (backupsToRestore.isEmpty() && addedToRemove.isEmpty() && hasMaiNow) {
                                maiDir.deleteRecursively()
                            }
                        }
                        val preserveLegacyMarker = File(bdir, PRESERVE_CN_MARKER).isFile
                        bdir.deleteRecursively()
                        if (!preserveLegacyMarker) {
                            File(root, CN_MARKER).delete()
                        }
                        AppSettings.setGameCodePage(this, gameId, 0)
                        runOnUiThread {
                            safeDismissActiveProgress(progress)
                            if (!isFinishing && !isDestroyed) {
                                refresh()
                                Toast.makeText(this, R.string.mod_mgr_restored_toast, Toast.LENGTH_SHORT).show()
                            }
                        }
                    } catch (e: Exception) {
                        runOnUiThread {
                            safeDismissActiveProgress(progress)
                            if (!isFinishing && !isDestroyed) {
                                refresh()
                                Toast.makeText(this, getString(R.string.import_failed, e.message ?: "unknown"), Toast.LENGTH_LONG).show()
                            }
                        }
                    } finally {
                        if (activeCancelFlag === opLock) {
                            activeCancelFlag = null
                        }
                    }
                }
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
            .also { UiKit.tintAlertDialog(it, descriptor.accentColor) }
    }

    private class BackupViewHolder(
        val title: TextView,
        val meta: TextView
    )

    private inner class BackupAdapter : BaseAdapter() {
        private val backupTagLabel: String by lazy { getString(R.string.mod_mgr_tag_backup) }

        override fun getCount(): Int = backedUpFiles.size
        override fun getItem(position: Int): BackupFileItem = backedUpFiles[position]
        override fun getItemId(position: Int): Long = position.toLong()

        override fun getView(position: Int, convertView: View?, parent: ViewGroup): View {
            val view: View
            val holder: BackupViewHolder
            if (convertView != null && convertView.tag is BackupViewHolder) {
                view = convertView
                holder = view.tag as BackupViewHolder
            } else {
                view = LayoutInflater.from(this@ModManagerActivity)
                    .inflate(R.layout.list_item_entry, parent, false)
                val chip1 = view.findViewById<TextView>(R.id.chip1)
                chip1.visibility = View.VISIBLE
                chip1.text = backupTagLabel
                UiKit.styleChip(chip1, UiKit.Tone.WARNING)
                view.findViewById<View>(R.id.chip2)?.visibility = View.GONE
                view.findViewById<View>(R.id.chip3)?.visibility = View.GONE
                holder = BackupViewHolder(
                    title = view.findViewById(R.id.title),
                    meta = view.findViewById(R.id.meta)
                )
                view.tag = holder
            }
            val item = getItem(position)
            holder.title.text = item.relativePath
            holder.meta.text = OnlineInstaller.formatSize(item.sizeBytes)
            return view
        }
    }
}
