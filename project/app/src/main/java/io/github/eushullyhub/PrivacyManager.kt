package io.github.eushullyhub

import android.app.Activity
import android.app.Application
import android.content.Context
import android.content.Intent
import android.os.Bundle
import android.os.SystemClock
import android.view.Window
import android.view.WindowManager
import java.io.File
import java.lang.ref.WeakReference
import java.security.MessageDigest
import java.security.SecureRandom

/**
 * Persistent preferences and cryptographic helpers for mobile privacy settings:
 * - Secure Screen (FLAG_SECURE: blank Recents preview + block screenshots/screen recording)
 * - 3x3 Pattern App Lock (salted SHA-256 pattern digest)
 */
object PrivacyPreferences {
    const val MIN_PATTERN_LENGTH = 4
    const val MAX_FAILED_ATTEMPTS = 5
    const val COOLDOWN_DURATION_MS = 30_000L

    private const val PREFS_NAME = "eushullyhub_privacy"
    private const val KEY_SECURE_SCREEN = "secure_screen"
    private const val KEY_APP_LOCK_ENABLED = "app_lock_enabled"
    private const val KEY_PATTERN_SALT = "pattern_salt"
    private const val KEY_PATTERN_HASH = "pattern_hash"
    private const val SECURE_SCREEN_MARKER = ".privacy_secure_screen"

    private fun prefs(context: Context) =
        context.applicationContext.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)

    private fun secureScreenMarkerFile(context: Context): File =
        File(context.applicationContext.filesDir, SECURE_SCREEN_MARKER)

    fun isSecureScreenEnabled(context: Context): Boolean {
        val marker = secureScreenMarkerFile(context)
        try {
            if (marker.isFile) {
                val raw = marker.readText(Charsets.UTF_8).trim()
                if (raw == "1") return true
                if (raw == "0") return false
            }
        } catch (_: Throwable) {
        }
        return prefs(context).getBoolean(KEY_SECURE_SCREEN, false)
    }

    fun setSecureScreenEnabled(context: Context, enabled: Boolean) {
        prefs(context).edit().putBoolean(KEY_SECURE_SCREEN, enabled).apply()
        try {
            val marker = secureScreenMarkerFile(context)
            marker.parentFile?.mkdirs()
            marker.writeText(if (enabled) "1" else "0", Charsets.UTF_8)
        } catch (_: Throwable) {
        }
        PrivacySessionController.refreshSecureScreenOnLiveActivities(context)
    }

    fun hasPattern(context: Context): Boolean {
        val p = prefs(context)
        return !p.getString(KEY_PATTERN_SALT, null).isNullOrEmpty() &&
            !p.getString(KEY_PATTERN_HASH, null).isNullOrEmpty()
    }

    fun isAppLockEnabled(context: Context): Boolean =
        prefs(context).getBoolean(KEY_APP_LOCK_ENABLED, false) && hasPattern(context)

    fun savePatternAndEnable(context: Context, pattern: List<Int>): Boolean {
        val normalized = normalizePattern(pattern)
        if (normalized.size < MIN_PATTERN_LENGTH) return false
        val salt = generateSaltHex()
        val digest = hashPattern(normalized, salt)
        prefs(context).edit()
            .putString(KEY_PATTERN_SALT, salt)
            .putString(KEY_PATTERN_HASH, digest)
            .putBoolean(KEY_APP_LOCK_ENABLED, true)
            .apply()
        return true
    }

    fun verifyPattern(context: Context, pattern: List<Int>): Boolean {
        val p = prefs(context)
        val salt = p.getString(KEY_PATTERN_SALT, null) ?: return false
        val expected = p.getString(KEY_PATTERN_HASH, null) ?: return false
        if (salt.isEmpty() || expected.isEmpty()) return false
        val normalized = normalizePattern(pattern)
        if (normalized.size < MIN_PATTERN_LENGTH) return false
        val actual = hashPattern(normalized, salt)
        return constantTimeEquals(expected, actual)
    }

    fun disableAppLock(context: Context) {
        prefs(context).edit()
            .putBoolean(KEY_APP_LOCK_ENABLED, false)
            .remove(KEY_PATTERN_SALT)
            .remove(KEY_PATTERN_HASH)
            .apply()
    }

    fun applySecureScreen(activity: Activity) {
        if (activity is AppLockActivity) {
            setWindowSecure(activity.window, true)
        } else {
            setWindowSecure(activity.window, isSecureScreenEnabled(activity))
        }
    }

    fun applySecureScreen(context: Context, window: Window?) {
        setWindowSecure(window, isSecureScreenEnabled(context))
    }

    fun setWindowSecure(window: Window?, secure: Boolean) {
        if (window == null) return
        if (secure) {
            window.addFlags(WindowManager.LayoutParams.FLAG_SECURE)
        } else {
            window.clearFlags(WindowManager.LayoutParams.FLAG_SECURE)
        }
    }

    fun formatSummary(context: Context): String {
        val secure = isSecureScreenEnabled(context)
        val lock = isAppLockEnabled(context)
        return when {
            secure && lock -> context.getString(
                R.string.privacy_summary_both,
                context.getString(R.string.privacy_secure_screen_title),
                context.getString(R.string.privacy_app_lock_title)
            )
            secure -> context.getString(R.string.privacy_secure_screen_title)
            lock -> context.getString(R.string.privacy_app_lock_title)
            else -> context.getString(R.string.privacy_status_off)
        }
    }

    /**
     * Returns the intermediate dot index between [from] and [to] on a 3x3 grid (0..8)
     * if they span straight across an unselected middle dot, or null otherwise.
     */
    fun intermediateDot(from: Int, to: Int): Int? {
        if (from !in 0..8 || to !in 0..8 || from == to) return null
        val r1 = from / 3
        val c1 = from % 3
        val r2 = to / 3
        val c2 = to % 3
        val dr = r2 - r1
        val dc = c2 - c1
        if (dr % 2 == 0 && dc % 2 == 0) {
            val midR = (r1 + r2) / 2
            val midC = (c1 + c2) / 2
            val mid = midR * 3 + midC
            if (mid != from && mid != to) return mid
        }
        return null
    }

    fun normalizePattern(dots: List<Int>): List<Int> {
        val out = ArrayList<Int>(dots.size)
        for (dot in dots) {
            if (dot !in 0..8 || out.contains(dot)) continue
            if (out.isNotEmpty()) {
                val mid = intermediateDot(out.last(), dot)
                if (mid != null && !out.contains(mid)) {
                    out.add(mid)
                }
            }
            out.add(dot)
        }
        return out
    }

    internal fun hashPattern(dots: List<Int>, saltHex: String): String {
        val payload = "$saltHex:${dots.joinToString("-")}"
        val md = MessageDigest.getInstance("SHA-256")
        val bytes = md.digest(payload.toByteArray(Charsets.UTF_8))
        return bytesToHex(bytes)
    }

    private fun generateSaltHex(): String {
        val bytes = ByteArray(16)
        SecureRandom().nextBytes(bytes)
        return bytesToHex(bytes)
    }

    private fun bytesToHex(bytes: ByteArray): String {
        val hex = CharArray(bytes.size * 2)
        val digits = "0123456789abcdef"
        for (i in bytes.indices) {
            val v = bytes[i].toInt() and 0xFF
            hex[i * 2] = digits[v ushr 4]
            hex[i * 2 + 1] = digits[v and 0x0F]
        }
        return String(hex)
    }

    private fun constantTimeEquals(a: String, b: String): Boolean {
        if (a.length != b.length) return false
        var diff = 0
        for (i in a.indices) {
            diff = diff or (a[i].code xor b[i].code)
        }
        return diff == 0
    }
}

/**
 * Tracks application foreground/background transitions and live Activity windows
 * to enforce FLAG_SECURE and trigger 3x3 pattern App Lock on cold launch and resume from background.
 */
object PrivacySessionController {
    private val liveActivities = ArrayList<WeakReference<Activity>>()
    private var installedApp: WeakReference<Application>? = null
    private var startedCount = 0
    private var configChangeInProgress = false
    private var needsUnlock = true
    private var failedAttempts = 0
    private var cooldownUntilElapsedMs = 0L

    fun install(app: Application) {
        if (installedApp?.get() === app) return
        installedApp = WeakReference(app)
        app.registerActivityLifecycleCallbacks(object : Application.ActivityLifecycleCallbacks {
            override fun onActivityCreated(activity: Activity, savedInstanceState: Bundle?) {
                trackActivity(activity)
                PrivacyPreferences.applySecureScreen(activity)
            }

            override fun onActivityStarted(activity: Activity) {
                if (!configChangeInProgress) {
                    startedCount += 1
                }
                configChangeInProgress = false
            }

            override fun onActivityResumed(activity: Activity) {
                PrivacyPreferences.applySecureScreen(activity)
                if (shouldLaunchLockScreen(activity)) {
                    val intent = Intent(activity, AppLockActivity::class.java).apply {
                        addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP)
                    }
                    activity.startActivity(intent)
                    @Suppress("DEPRECATION")
                    activity.overridePendingTransition(0, 0)
                }
            }

            override fun onActivityPaused(activity: Activity) {}

            override fun onActivityStopped(activity: Activity) {
                configChangeInProgress = activity.isChangingConfigurations
                if (!configChangeInProgress) {
                    startedCount = (startedCount - 1).coerceAtLeast(0)
                    if (startedCount == 0 && PrivacyPreferences.isAppLockEnabled(activity)) {
                        needsUnlock = true
                    }
                }
            }

            override fun onActivitySaveInstanceState(activity: Activity, outState: Bundle) {}

            override fun onActivityDestroyed(activity: Activity) {
                untrackActivity(activity)
            }
        })
    }

    fun shouldLaunchLockScreen(activity: Activity): Boolean {
        // AppLockActivity cannot lock itself, and EushullyActivity runs in the separate :game
        // process where main-process AppLockActivity.markUnlocked() would not clear :game state.
        if (activity is AppLockActivity || activity is EushullyActivity) return false
        if (!PrivacyPreferences.isAppLockEnabled(activity)) {
            needsUnlock = false
            return false
        }
        return needsUnlock
    }

    fun markUnlocked() {
        needsUnlock = false
        failedAttempts = 0
        cooldownUntilElapsedMs = 0L
    }

    fun markLocked() {
        needsUnlock = true
    }

    fun isLocked(context: Context): Boolean =
        PrivacyPreferences.isAppLockEnabled(context) && needsUnlock

    fun remainingCooldownSeconds(): Int {
        val remaining = cooldownUntilElapsedMs - SystemClock.elapsedRealtime()
        if (remaining <= 0L) return 0
        return ((remaining + 999L) / 1000L).toInt()
    }

    fun recordFailedAttempt(): Int {
        failedAttempts += 1
        if (failedAttempts >= PrivacyPreferences.MAX_FAILED_ATTEMPTS) {
            cooldownUntilElapsedMs = SystemClock.elapsedRealtime() + PrivacyPreferences.COOLDOWN_DURATION_MS
            failedAttempts = 0
        }
        return remainingCooldownSeconds()
    }

    fun refreshSecureScreenOnLiveActivities(context: Context) {
        val secure = PrivacyPreferences.isSecureScreenEnabled(context)
        val iterator = liveActivities.iterator()
        while (iterator.hasNext()) {
            val act = iterator.next().get()
            if (act == null || act.isDestroyed) {
                iterator.remove()
                continue
            }
            if (act is AppLockActivity) {
                PrivacyPreferences.setWindowSecure(act.window, true)
            } else {
                PrivacyPreferences.setWindowSecure(act.window, secure)
            }
        }
    }

    private fun trackActivity(activity: Activity) {
        liveActivities.removeAll { it.get() == null || it.get() === activity }
        liveActivities.add(WeakReference(activity))
    }

    private fun untrackActivity(activity: Activity) {
        liveActivities.removeAll { it.get() == null || it.get() === activity }
    }

    fun resetForTesting() {
        liveActivities.clear()
        startedCount = 0
        configChangeInProgress = false
        needsUnlock = true
        failedAttempts = 0
        cooldownUntilElapsedMs = 0L
    }
}

class EushullyHubApplication : Application() {
    override fun onCreate() {
        super.onCreate()
        PrivacySessionController.install(this)
    }
}
