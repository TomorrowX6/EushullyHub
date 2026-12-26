package io.github.eushullyhub

import android.app.Activity
import android.app.AlertDialog
import android.app.Application
import android.app.Dialog
import android.content.Intent
import android.os.Bundle
import kotlinx.coroutines.CoroutineScope
import java.io.File

internal object WebDavSettingsDialog {

    fun show(
        activity: Activity,
        @Suppress("UNUSED_PARAMETER") scope: CoroutineScope,
        @Suppress("UNUSED_PARAMETER") onConfigChanged: () -> Unit,
        @Suppress("UNUSED_PARAMETER") onTrackDialog: (Dialog) -> Unit
    ) {
        if (activity.isFinishing || activity.isDestroyed) return
        activity.startActivity(Intent(activity, SaveSyncSettingsActivity::class.java))
    }

    fun formatSummary(activity: Activity, summary: WebDavSaveSync.Summary): String {
        if (summary.pulled == 0 && summary.pushed == 0 && summary.conflicts == 0) {
            return activity.getString(R.string.webdav_sync_up_to_date)
        }
        return if (summary.conflicts > 0) {
            activity.getString(
                R.string.webdav_sync_result_conflicts,
                summary.pulled,
                summary.pushed,
                summary.conflicts
            )
        } else {
            activity.getString(R.string.webdav_sync_result, summary.pulled, summary.pushed)
        }
    }

    /**
     * Runs a quick pre-launch two-way save sync for [saveDir] with a minimalist cancellable
     * progress dialog ("Skip" launches immediately). Never blocks offline play.
     */
    fun syncBeforeLaunch(
        activity: Activity,
        saveDir: File,
        onReady: () -> Unit
    ) {
        if (activity.isFinishing || activity.isDestroyed) {
            return
        }
        val summary = WebDavSaveSync.loadConfigSummary(activity)
        if (!summary.isAutoSyncActive || !summary.shouldSyncGame(saveDir.name)) {
            if (!activity.isFinishing && !activity.isDestroyed) {
                onReady()
            }
            return
        }
        val cached = WebDavSaveSync.peekCachedConfig(activity)
        if (cached != null) {
            syncBeforeLaunchWithConfig(activity, saveDir, cached, onReady)
            return
        }
        WebDavSaveSync.loadConfigAsync(activity) { config ->
            if (activity.isFinishing || activity.isDestroyed) return@loadConfigAsync
            syncBeforeLaunchWithConfig(activity, saveDir, config, onReady)
        }
    }

    private fun syncBeforeLaunchWithConfig(
        activity: Activity,
        saveDir: File,
        config: WebDavConfig,
        onReady: () -> Unit
    ) {
        if (!config.isAutoSyncActive || !config.shouldSyncGame(saveDir.name)) {
            if (!activity.isFinishing && !activity.isDestroyed) {
                onReady()
            }
            return
        }
        if (activity.isFinishing || activity.isDestroyed) {
            return
        }
        val cancelHandle = WebDavCancelHandle()
        var launched = false
        var lifecycleCallbacks: Application.ActivityLifecycleCallbacks? = null
        val app = activity.application

        fun unregisterLifecycle() {
            val cb = lifecycleCallbacks ?: return
            lifecycleCallbacks = null
            try {
                app?.unregisterActivityLifecycleCallbacks(cb)
            } catch (_: Throwable) {
            }
        }

        fun proceed() {
            if (launched) return
            launched = true
            unregisterLifecycle()
            if (activity.isFinishing || activity.isDestroyed) return
            onReady()
        }

        val dlg = AlertDialog.Builder(activity)
            .setMessage(R.string.webdav_syncing)
            .setNegativeButton(R.string.webdav_skip_launch_sync) { _, _ ->
                cancelHandle.cancel()
                proceed()
            }
            .setCancelable(true)
            .setOnCancelListener {
                cancelHandle.cancel()
                proceed()
            }
            .create()

        if (app != null) {
            val cb = object : Application.ActivityLifecycleCallbacks {
                override fun onActivityCreated(a: Activity, savedInstanceState: Bundle?) {}
                override fun onActivityStarted(a: Activity) {}
                override fun onActivityResumed(a: Activity) {}
                override fun onActivityPaused(a: Activity) {}
                override fun onActivityStopped(a: Activity) {}
                override fun onActivitySaveInstanceState(a: Activity, outState: Bundle) {}
                override fun onActivityDestroyed(a: Activity) {
                    if (a !== activity) return
                    launched = true
                    cancelHandle.cancel()
                    unregisterLifecycle()
                    try {
                        if (dlg.isShowing) dlg.dismiss()
                    } catch (_: Throwable) {
                    }
                }
            }
            lifecycleCallbacks = cb
            app.registerActivityLifecycleCallbacks(cb)
        }

        dlg.show()
        UiKit.tintAlertDialog(dlg, UiKit.primaryColor(activity))
        CustomPalette.applyToDialog(dlg)

        val appCtx = activity.applicationContext
        Thread({
            try {
                WebDavSaveSync.syncGame(
                    context = appCtx,
                    saveDir = saveDir,
                    mode = WebDavSaveSync.Mode.TWO_WAY,
                    configOverride = config,
                    cancelHandle = cancelHandle
                )
            } catch (_: Throwable) {
            } finally {
                activity.runOnUiThread {
                    if (!activity.isFinishing && !activity.isDestroyed && dlg.isShowing) {
                        try {
                            dlg.dismiss()
                        } catch (_: Throwable) {
                        }
                    }
                    proceed()
                }
            }
        }, "EushullyHub-PreLaunchSync").start()
    }
}
