package io.github.eushullyhub

import android.app.Activity
import android.app.Dialog
import android.content.Context
import android.content.res.ColorStateList
import android.net.Uri
import android.os.Handler
import android.os.Looper
import android.view.View
import android.widget.Button
import android.widget.ProgressBar
import android.widget.TextView
import android.widget.Toast
import java.io.File
import java.util.Locale
import java.util.concurrent.CopyOnWriteArraySet
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

sealed class InstallState {
    object Idle : InstallState()
    data class Installing(
        val targetGameId: String?,
        val title: String,
        val text: String,
        val permille: Int?,
        val cancellable: Boolean,
        val resumable: Boolean,
        val backgrounded: Boolean
    ) : InstallState()
    data class Succeeded(val targetGameId: String?, val message: String) : InstallState()
    data class Failed(val targetGameId: String?, val errorMessage: String, val passwordProtected: Boolean = false) : InstallState()
    data class Cancelled(val targetGameId: String?, val paused: Boolean) : InstallState()
}

/**
 * Singleton background installer coordinating OnlineInstaller, ArchiveExtractor,
 * InstallForegroundService notifications, LauncherActivity's banner, and GameHubActivity's
 * AliceHub-styled progress_dialog.xml dialog.
 */
object InstallManager {
    private val executor = Executors.newSingleThreadExecutor()
    private val mainHandler = Handler(Looper.getMainLooper())
    private val listeners = CopyOnWriteArraySet<(InstallState) -> Unit>()

    @Volatile
    var state: InstallState = InstallState.Idle
        private set

    private var activePaused: AtomicBoolean? = null
    private var activeCancelled: AtomicBoolean? = null

    fun addListener(listener: (InstallState) -> Unit) {
        listeners.add(listener)
    }

    fun removeListener(listener: (InstallState) -> Unit) {
        listeners.remove(listener)
    }

    fun isInstalling(): Boolean = state is InstallState.Installing

    fun isInstallingForGame(gameId: String): Boolean {
        val st = state as? InstallState.Installing ?: return false
        return st.targetGameId == gameId
    }

    fun activeGameId(): String? = (state as? InstallState.Installing)?.targetGameId

    fun moveToBackground(context: Context) {
        val cur = state as? InstallState.Installing ?: return
        if (!cur.backgrounded) {
            publish(cur.copy(backgrounded = true))
            Toast.makeText(context, R.string.install_background_toast, Toast.LENGTH_SHORT).show()
        }
    }

    fun restoreDialog() {
        val cur = state as? InstallState.Installing ?: return
        if (cur.backgrounded) {
            publish(cur.copy(backgrounded = false))
        }
    }

    fun pauseCurrent() {
        activePaused?.set(true)
    }

    fun cancelCurrent() {
        activeCancelled?.set(true)
    }

    fun consumeTerminalState() {
        if (state !is InstallState.Installing) {
            publish(InstallState.Idle)
        }
    }

    fun startOnlineInstall(context: Context, gameId: String) {
        if (state is InstallState.Installing) return
        val appCtx = context.applicationContext
        val lctx = AppSettings.wrapThemeContext(appCtx)
        val desc = GameCatalog.descriptorFor(lctx, gameId)
        val title = "${lctx.getString(R.string.notif_title_base_online)} · ${desc.localizedTitle(lctx)}"
        val initialText = lctx.getString(R.string.online_fetching_manifest)

        val paused = AtomicBoolean(false)
        val cancelled = AtomicBoolean(false)
        activePaused = paused
        activeCancelled = cancelled

        InstallForegroundService.pauseCallback = { paused.set(true) }
        InstallForegroundService.cancelCallback = { cancelled.set(true) }
        InstallForegroundService.startSession(
            context = appCtx,
            title = title,
            initialText = initialText,
            initialPermille = null,
            isCancellable = true,
            isResumable = true,
            targetGameId = gameId
        )

        publish(
            InstallState.Installing(
                targetGameId = gameId,
                title = title,
                text = initialText,
                permille = null,
                cancellable = true,
                resumable = true,
                backgrounded = false
            )
        )

        executor.execute {
            try {
                OnlineInstaller.installGame(appCtx, gameId, paused, cancelled) { p ->
                    val permille = if (p.totalBytes > 0L) {
                        ((p.doneBytes * 1000L) / p.totalBytes).toInt().coerceIn(0, 1000)
                    } else 0
                    val doneMb = p.doneBytes / (1024.0 * 1024.0)
                    val totalMb = p.totalBytes / (1024.0 * 1024.0)
                    val phaseLabel = when (p.phase) {
                        "verify" -> GamepadBridge.tr(lctx, "校验中", "検証中", "Verifying")
                        "extract" -> GamepadBridge.tr(lctx, "解压中", "展開中", "Extracting")
                        "skip" -> GamepadBridge.tr(lctx, "已校验跳过", "検証済スキップ", "Verified")
                        else -> OnlineInstaller.formatSpeed(p.speedBps)
                    }
                    val pct = permille / 10
                    val msg = String.format(
                        Locale.US,
                        "[%d/%d] %d%% · %s\n%.1f / %.1f MB · %s",
                        p.fileIndex, p.fileCount, pct, phaseLabel, doneMb, totalMb, p.currentFile
                    )
                    InstallForegroundService.updateProgress(
                        context = appCtx,
                        text = msg,
                        newPermille = permille,
                        isCancellable = true,
                        isResumable = true
                    )
                    val bg = (state as? InstallState.Installing)?.backgrounded == true
                    publish(
                        InstallState.Installing(
                            targetGameId = gameId,
                            title = title,
                            text = msg,
                            permille = permille,
                            cancellable = true,
                            resumable = true,
                            backgrounded = bg
                        )
                    )
                }
                val wasBackgrounded = (state as? InstallState.Installing)?.backgrounded == true
                InstallForegroundService.finishSessionSucceeded(appCtx, postResultNotification = wasBackgrounded || listeners.isEmpty())
                publish(InstallState.Succeeded(gameId, lctx.getString(R.string.install_done_toast)))
            } catch (_: InstallPausedException) {
                InstallForegroundService.finishSessionCancelled(appCtx)
                publish(InstallState.Cancelled(gameId, paused = true))
            } catch (_: InstallCancelledException) {
                InstallForegroundService.finishSessionCancelled(appCtx)
                publish(InstallState.Cancelled(gameId, paused = false))
            } catch (e: Exception) {
                val errMsg = e.message ?: "unknown"
                val wasBackgrounded = (state as? InstallState.Installing)?.backgrounded == true
                InstallForegroundService.finishSessionFailed(appCtx, errMsg, postResultNotification = wasBackgrounded || listeners.isEmpty())
                publish(InstallState.Failed(gameId, errMsg))
            } finally {
                activePaused = null
                activeCancelled = null
                InstallForegroundService.pauseCallback = null
                InstallForegroundService.cancelCallback = null
            }
        }
    }

    fun startLocalArchiveImport(context: Context, uri: Uri, targetGameId: String?) {
        if (state is InstallState.Installing) return
        val appCtx = context.applicationContext
        val lctx = AppSettings.wrapThemeContext(appCtx)
        val title = if (!targetGameId.isNullOrBlank()) {
            val desc = GameCatalog.descriptorFor(lctx, targetGameId)
            "${lctx.getString(R.string.notif_title_local_game)} · ${desc.localizedTitle(lctx)}"
        } else {
            lctx.getString(R.string.notif_title_local_game)
        }
        val initialText = lctx.getString(R.string.import_extracting)

        val cancelled = AtomicBoolean(false)
        activePaused = null
        activeCancelled = cancelled

        InstallForegroundService.pauseCallback = null
        InstallForegroundService.cancelCallback = { cancelled.set(true) }
        InstallForegroundService.startSession(
            context = appCtx,
            title = title,
            initialText = initialText,
            initialPermille = null,
            isCancellable = false,
            isResumable = false,
            targetGameId = targetGameId
        )

        publish(
            InstallState.Installing(
                targetGameId = targetGameId,
                title = title,
                text = initialText,
                permille = null,
                cancellable = false,
                resumable = false,
                backgrounded = false
            )
        )

        executor.execute {
            val gamesDir = AppStorage.gamesDir(appCtx)
            val staging = File(gamesDir, ".import_${System.currentTimeMillis()}")
            try {
                val res = ArchiveExtractor.extractUriToDirectory(appCtx, uri, staging) { bytes, files ->
                    val mb = bytes / (1024L * 1024L)
                    val msg = "${lctx.getString(R.string.import_extracting)} $files files (${mb} MB)"
                    InstallForegroundService.updateProgress(
                        context = appCtx,
                        text = msg,
                        newPermille = null,
                        isCancellable = false,
                        isResumable = false
                    )
                    val bg = (state as? InstallState.Installing)?.backgrounded == true
                    publish(
                        InstallState.Installing(
                            targetGameId = targetGameId,
                            title = title,
                            text = msg,
                            permille = null,
                            cancellable = false,
                            resumable = false,
                            backgrounded = bg
                        )
                    )
                }
                if (res.passwordProtected) {
                    staging.deleteRecursively()
                    InstallForegroundService.finishSessionFailed(appCtx, "Encrypted archive", postResultNotification = false)
                    publish(
                        InstallState.Failed(
                            targetGameId = targetGameId,
                            errorMessage = lctx.getString(R.string.import_encrypted_hint, gamesDir.absolutePath),
                            passwordProtected = true
                        )
                    )
                    return@execute
                }

                val destId: String
                if (!targetGameId.isNullOrBlank()) {
                    destId = targetGameId
                } else {
                    val found = GameList.findSys4GameRoot(staging, 3)
                    val matched = found?.let { GameCatalog.findByCatalog(it.second.revision, it.second.title) }
                    destId = matched?.id ?: "imported_${System.currentTimeMillis()}"
                }
                val finalDir = File(gamesDir, destId)
                if (finalDir.exists()) finalDir.deleteRecursively()
                if (!staging.renameTo(finalDir)) {
                    throw java.io.IOException("Failed to move extracted files to ${finalDir.name}")
                }
                val wasBackgrounded = (state as? InstallState.Installing)?.backgrounded == true
                InstallForegroundService.finishSessionSucceeded(appCtx, postResultNotification = wasBackgrounded || listeners.isEmpty())
                publish(InstallState.Succeeded(destId, lctx.getString(R.string.import_success)))
            } catch (e: Exception) {
                staging.deleteRecursively()
                val errMsg = e.message ?: "unknown"
                val wasBackgrounded = (state as? InstallState.Installing)?.backgrounded == true
                InstallForegroundService.finishSessionFailed(appCtx, errMsg, postResultNotification = wasBackgrounded || listeners.isEmpty())
                publish(InstallState.Failed(targetGameId, errMsg))
            } finally {
                activeCancelled = null
                InstallForegroundService.cancelCallback = null
            }
        }
    }

    private fun publish(newState: InstallState) {
        state = newState
        mainHandler.post {
            for (l in listeners) {
                try {
                    l(newState)
                } catch (_: Throwable) {
                }
            }
        }
    }

    /**
     * Builds or updates AliceHub's custom rounded `progress_dialog.xml` Dialog with
     * Background / Pause / Cancel action buttons and per-game accent tinting.
     */
    fun bindProgressDialog(
        activity: Activity,
        existing: Dialog?,
        st: InstallState.Installing,
        accentColor: Int
    ): Dialog {
        val dlg = existing ?: Dialog(activity).apply {
            setContentView(R.layout.progress_dialog)
            setCancelable(false)
            setCanceledOnTouchOutside(false)
            findViewById<Button>(R.id.btn_bg_install)?.setOnClickListener {
                moveToBackground(activity)
            }
            findViewById<Button>(R.id.btn_pause_install)?.setOnClickListener {
                pauseCurrent()
            }
            findViewById<Button>(R.id.btn_cancel_install)?.setOnClickListener {
                cancelCurrent()
            }
        }
        dlg.setTitle(st.title)
        dlg.findViewById<TextView>(R.id.text)?.text = st.text

        val onColor = UiKit.accentOnSurface(activity, accentColor)
        dlg.findViewById<Button>(R.id.btn_bg_install)?.setTextColor(onColor)
        dlg.findViewById<Button>(R.id.btn_pause_install)?.apply {
            visibility = if (st.cancellable && st.resumable) View.VISIBLE else View.GONE
            setTextColor(onColor)
        }
        dlg.findViewById<Button>(R.id.btn_cancel_install)?.apply {
            visibility = if (st.cancellable) View.VISIBLE else View.GONE
        }
        dlg.findViewById<ProgressBar>(R.id.progress_bar)?.apply {
            val p = st.permille
            if (p != null) {
                visibility = View.VISIBLE
                isIndeterminate = false
                max = 1000
                progress = p.coerceIn(0, 1000)
                progressTintList = ColorStateList.valueOf(onColor)
            } else {
                visibility = View.GONE
            }
        }
        if (!dlg.isShowing && !activity.isFinishing && !activity.isDestroyed) {
            dlg.show()
        }
        return dlg
    }

    /** Simple themed indefinite busy dialog using `progress_dialog.xml` (replaces deprecated ProgressDialog). */
    fun showIndefiniteDialog(activity: Activity, title: String, message: String, accentColor: Int? = null): Dialog {
        val dlg = Dialog(activity).apply {
            setContentView(R.layout.progress_dialog)
            setTitle(title)
            setCancelable(false)
            setCanceledOnTouchOutside(false)
            findViewById<TextView>(R.id.text)?.text = message
            findViewById<View>(R.id.action_bar)?.visibility = View.GONE
            findViewById<View>(R.id.progress_bar)?.visibility = View.GONE
            val onColor = UiKit.accentOnSurface(activity, accentColor ?: UiKit.primaryColor(activity))
            findViewById<ProgressBar>(R.id.progress_bar)?.indeterminateTintList = ColorStateList.valueOf(onColor)
        }
        dlg.show()
        return dlg
    }
}
