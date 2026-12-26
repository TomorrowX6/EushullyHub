package io.github.eushullyhub

import android.graphics.Typeface
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.Gravity
import android.view.ViewGroup
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.TextView
import android.window.OnBackInvokedCallback
import android.window.OnBackInvokedDispatcher

/**
 * Full-screen 3x3 pattern unlock activity shown on cold launch and return from background
 * whenever App Lock is enabled. Always sets FLAG_SECURE and cannot be dismissed via Back.
 */
class AppLockActivity : ThemedActivity() {

    private lateinit var patternView: PatternLockView
    private lateinit var hintView: TextView
    private val mainHandler = Handler(Looper.getMainLooper())
    private var backInvokedCallback: Any? = null

    private val cooldownTicker = object : Runnable {
        override fun run() {
            updateCooldownState()
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        actionBar?.hide()
        PrivacyPreferences.setWindowSecure(window, true)

        if (!PrivacyPreferences.isAppLockEnabled(this)) {
            PrivacySessionController.markUnlocked()
            finish()
            return
        }

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            val cb = OnBackInvokedCallback { moveTaskToBack(true) }
            backInvokedCallback = cb
            onBackInvokedDispatcher.registerOnBackInvokedCallback(
                OnBackInvokedDispatcher.PRIORITY_DEFAULT,
                cb
            )
        }

        val accent = UiKit.primaryColor(this)
        val accentFg = UiKit.accentOnSurface(this, accent)
        val secondaryFg = getColor(R.color.ui_text_secondary)
        val dangerFg = getColor(R.color.tone_danger_fg)

        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER
            setBackgroundColor(getColor(R.color.ui_bg))
            val pad = UiKit.dpInt(this@AppLockActivity, 24)
            setPadding(pad, pad, pad, pad)
        }

        val icon = ImageView(this).apply {
            setImageDrawable(UiKit.tonalIcon(this@AppLockActivity, R.drawable.ic_privacy_lock, accent))
            layoutParams = LinearLayout.LayoutParams(
                UiKit.dpInt(this@AppLockActivity, 56),
                UiKit.dpInt(this@AppLockActivity, 56)
            ).apply { bottomMargin = UiKit.dpInt(this@AppLockActivity, 16) }
        }
        val titleText = TextView(this).apply {
            id = R.id.privacy_pattern_title
            setText(R.string.privacy_lock_screen_title)
            textSize = 20f
            typeface = Typeface.create("sans-serif-medium", Typeface.NORMAL)
            setTextColor(getColor(R.color.ui_text_primary))
            gravity = Gravity.CENTER
        }
        hintView = TextView(this).apply {
            id = R.id.privacy_pattern_hint
            setText(R.string.privacy_lock_screen_subtitle)
            textSize = 13.5f
            setTextColor(secondaryFg)
            gravity = Gravity.CENTER
            layoutParams = LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.WRAP_CONTENT
            ).apply {
                topMargin = UiKit.dpInt(this@AppLockActivity, 8)
                bottomMargin = UiKit.dpInt(this@AppLockActivity, 24)
            }
        }
        patternView = PatternLockView(this).apply {
            id = R.id.privacy_pattern_view
            setAccentColor(accentFg)
            layoutParams = LinearLayout.LayoutParams(
                UiKit.dpInt(this@AppLockActivity, 276),
                UiKit.dpInt(this@AppLockActivity, 276)
            )
            listener = object : PatternLockView.Listener {
                override fun onPatternStart() {
                    if (PrivacySessionController.remainingCooldownSeconds() <= 0) {
                        hintView.setText(R.string.privacy_lock_screen_subtitle)
                        hintView.setTextColor(secondaryFg)
                    }
                }

                override fun onPatternComplete(pattern: List<Int>) {
                    if (PrivacySessionController.remainingCooldownSeconds() > 0) {
                        patternView.clearPattern()
                        return
                    }
                    if (pattern.size < PrivacyPreferences.MIN_PATTERN_LENGTH) {
                        patternView.showError()
                        hintView.setText(R.string.privacy_pattern_too_short)
                        hintView.setTextColor(dangerFg)
                        return
                    }
                    if (PrivacyPreferences.verifyPattern(this@AppLockActivity, pattern)) {
                        PrivacySessionController.markUnlocked()
                        finish()
                        @Suppress("DEPRECATION")
                        overridePendingTransition(0, android.R.anim.fade_out)
                    } else {
                        patternView.showError()
                        val cooldown = PrivacySessionController.recordFailedAttempt()
                        if (cooldown > 0) {
                            updateCooldownState()
                        } else {
                            hintView.setText(R.string.privacy_pattern_wrong)
                            hintView.setTextColor(dangerFg)
                        }
                    }
                }
            }
        }

        root.addView(icon)
        root.addView(titleText)
        root.addView(hintView)
        root.addView(patternView)
        setContentView(root)
        updateCooldownState()
    }

    override fun onResume() {
        super.onResume()
        PrivacyPreferences.setWindowSecure(window, true)
        updateCooldownState()
    }

    override fun onPause() {
        mainHandler.removeCallbacks(cooldownTicker)
        super.onPause()
    }

    override fun onDestroy() {
        mainHandler.removeCallbacks(cooldownTicker)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            (backInvokedCallback as? OnBackInvokedCallback)?.let {
                try {
                    onBackInvokedDispatcher.unregisterOnBackInvokedCallback(it)
                } catch (_: Throwable) {
                }
            }
            backInvokedCallback = null
        }
        super.onDestroy()
    }

    @Deprecated("Deprecated in Java")
    override fun onBackPressed() {
        moveTaskToBack(true)
    }

    private fun updateCooldownState() {
        mainHandler.removeCallbacks(cooldownTicker)
        val remaining = PrivacySessionController.remainingCooldownSeconds()
        if (remaining > 0) {
            patternView.setInputEnabled(false)
            hintView.text = getString(R.string.privacy_pattern_cooldown, remaining)
            hintView.setTextColor(getColor(R.color.tone_danger_fg))
            mainHandler.postDelayed(cooldownTicker, 500L)
        } else {
            patternView.setInputEnabled(true)
            if (hintView.text.isNullOrEmpty() || hintView.currentTextColor == getColor(R.color.tone_danger_fg)) {
                hintView.setText(R.string.privacy_lock_screen_subtitle)
                hintView.setTextColor(getColor(R.color.ui_text_secondary))
            }
        }
    }
}
