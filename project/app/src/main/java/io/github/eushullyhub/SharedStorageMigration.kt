package io.github.eushullyhub

import android.app.Activity
import android.app.AlertDialog
import android.os.Handler
import android.os.Looper
import android.util.Log
import android.widget.ProgressBar
import android.widget.TextView
import java.text.NumberFormat
import java.util.concurrent.atomic.AtomicReference

internal object SharedStorageMigration {
    private class Session {
        val latest = AtomicReference<AppStorage.MigrationProgress?>()
        @Volatile
        var displayed: AppStorage.MigrationProgress? = null
        val dialogs = mutableMapOf<Activity, ProgressDialog>()
    }

    private class ProgressDialog(activity: Activity, val onComplete: () -> Unit) {
        private val content = activity.layoutInflater.inflate(R.layout.storage_migration_progress, null)
        private val progress = content.findViewById<ProgressBar>(R.id.migration_progress)
        private val item = content.findViewById<TextView>(R.id.migration_item)
        private val percent = content.findViewById<TextView>(R.id.migration_percent)
        private val format = NumberFormat.getPercentInstance(activity.resources.configuration.locales[0])
        val dialog = AlertDialog.Builder(activity)
            .setTitle(R.string.manual_storage_title)
            .setView(UiKit.dialogContent(activity, content))
            .setCancelable(false)
            .show()
            .also { dlg ->
                if (CustomPalette.activeTokens(activity) != null) {
                    CustomPalette.applyToDialog(dlg)
                } else {
                    UiKit.tintAlertDialog(dlg, UiKit.primaryColor(activity))
                }
                HighRefreshRate.apply(dlg)
            }

        fun update(status: AppStorage.MigrationProgress?) {
            val value = status?.percent ?: 0
            progress.progress = value
            percent.text = format.format(value / 100.0)
            if (status != null) item.text = status.itemName
        }
    }

    private val handler = Handler(Looper.getMainLooper())
    @Volatile
    private var running: Session? = null
    private var pendingManualResult: AppStorage.ManualResult? = null

    fun isRunning(): Boolean = running != null

    fun attach(activity: Activity, onComplete: () -> Unit): Boolean {
        val session = running ?: return false
        if (activity.isFinishing || activity.isDestroyed) return false
        val dialog = session.dialogs[activity] ?: try {
            ProgressDialog(activity, onComplete).also { session.dialogs[activity] = it }
        } catch (e: Throwable) {
            Log.w("SharedStorageMigration", "Could not show migration progress dialog", e)
            return true
        }
        dialog.update(session.displayed)
        return true
    }

    fun detach(activity: Activity) {
        val binding = running?.dialogs?.remove(activity) ?: return
        val dlg = binding.dialog
        if (!activity.isDestroyed && dlg.isShowing) {
            try {
                dlg.dismiss()
            } catch (_: Throwable) {
            }
        }
    }

    fun showPendingResult(activity: Activity) {
        pendingManualResult?.let { pending ->
            if (showManualResultDialog(activity, pending)) {
                pendingManualResult = null
            }
        }
    }

    private fun showManualResultDialog(host: Activity, manualResult: AppStorage.ManualResult): Boolean {
        if (host.isFinishing || host.isDestroyed) return false
        return try {
            val message = host.getString(manualResult.message, manualResult.detail)
            AlertDialog.Builder(host)
                .setTitle(R.string.manual_storage_title)
                .setMessage(message)
                .setPositiveButton(R.string.ok, null)
                .show().also { dlg ->
                    if (CustomPalette.activeTokens(host) != null) {
                        CustomPalette.applyToDialog(dlg)
                    } else {
                        UiKit.tintAlertDialog(dlg, UiKit.primaryColor(host))
                    }
                    (host as? ThemedActivity)?.trackHostedDialog(dlg)
                    HighRefreshRate.apply(dlg)
                }
            true
        } catch (e: Throwable) {
            Log.w("SharedStorageMigration", "Could not show manual migration result dialog", e)
            false
        }
    }

    fun startManual(
        activity: Activity,
        toPublic: Boolean,
        onFinished: () -> Unit,
        onComplete: () -> Unit
    ): Boolean {
        if (attach(activity, onComplete)) return true
        if (!AppStorage.tryBeginMigration()) return false
        val session = Session()
        pendingManualResult = null
        running = session
        attach(activity, onComplete)
        val context = activity.applicationContext
        Thread({
            val manualOutcome = try {
                val update: (AppStorage.MigrationProgress) -> Unit = { status ->
                    if (session.latest.getAndSet(status) == null) handler.post {
                        session.latest.getAndSet(null)?.let { current ->
                            session.displayed = current
                            val snapshot = session.dialogs.entries.toList()
                            for ((host, binding) in snapshot) {
                                if (!host.isFinishing && !host.isDestroyed) {
                                    binding.update(current)
                                }
                            }
                        }
                    }
                }
                AppStorage.migrateManually(context, toPublic, update)
            } catch (e: Exception) {
                Log.w("SharedStorageMigration", "Could not complete manual storage migration", e)
                AppStorage.ManualResult(R.string.manual_storage_failed)
            } finally {
                AppStorage.endMigration()
            }
            runCatching { ErrorReportKit.markExistingCrashesSeen(context) }
            handler.post {
                running = null
                onFinished()
                var resultShown = false
                val snapshot = session.dialogs.entries.toList()
                session.dialogs.clear()
                for ((host, binding) in snapshot) {
                    if (!host.isFinishing && !host.isDestroyed && binding.dialog.isShowing) {
                        try {
                            binding.dialog.dismiss()
                        } catch (_: Throwable) {
                        }
                    }
                    if (host.isFinishing || host.isDestroyed) continue
                    if (!resultShown) {
                        resultShown = showManualResultDialog(host, manualOutcome)
                    }
                    binding.onComplete()
                }
                if (!resultShown) {
                    pendingManualResult = manualOutcome
                }
            }
        }, "EushullyHub storage migration").start()
        return true
    }

    internal fun resetForTesting() {
        running = null
        pendingManualResult = null
    }
}
