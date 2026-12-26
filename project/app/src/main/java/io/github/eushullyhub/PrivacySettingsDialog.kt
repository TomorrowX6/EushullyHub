package io.github.eushullyhub

import android.app.Activity
import android.app.AlertDialog
import android.app.Dialog
import android.graphics.Typeface
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.widget.Button
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.Switch
import android.widget.TextView
import android.widget.Toast

/**
 * Popup dialog for Privacy Settings:
 * 1. Secure Screen (blank Recents card + block screenshots/recording)
 * 2. App Lock (3x3 pattern unlock on app launch / return from background)
 */
object PrivacySettingsDialog {

    private enum class PatternFlowMode {
        SETUP_FIRST,
        SETUP_CONFIRM,
        VERIFY_DISABLE,
        VERIFY_BEFORE_CHANGE
    }

    fun show(
        activity: Activity,
        onChanged: () -> Unit = {},
        onTrackDialog: (Dialog) -> Unit = {}
    ): AlertDialog? {
        if (activity.isFinishing || activity.isDestroyed) return null
        val accent = UiKit.primaryColor(activity)
        val padH = UiKit.dpInt(activity, 24)

        val root = LinearLayout(activity).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(0, UiKit.dpInt(activity, 6), 0, 0)
        }

        // Row 1: Secure Screen
        val secureSwitch = Switch(activity).apply {
            id = R.id.privacy_switch_secure_screen
            isChecked = PrivacyPreferences.isSecureScreenEnabled(activity)
            isClickable = false
            isFocusable = false
        }
        UiKit.tintSwitch(secureSwitch, accent)

        val secureCard = buildToggleRow(
            activity = activity,
            rowId = R.id.privacy_card_secure_screen,
            titleRes = R.string.privacy_secure_screen_title,
            subtitleRes = R.string.privacy_secure_screen_desc,
            switchView = secureSwitch
        )
        root.addView(secureCard, LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MATCH_PARENT,
            ViewGroup.LayoutParams.WRAP_CONTENT
        ))

        root.addView(View(activity).apply {
            setBackgroundColor(activity.getColor(R.color.ui_divider))
            layoutParams = LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, 1).apply {
                marginStart = padH
                marginEnd = padH
            }
        })

        // Row 2: App Lock (+ Change Pattern row when enabled)
        val appLockSwitch = Switch(activity).apply {
            id = R.id.privacy_switch_app_lock
            isChecked = PrivacyPreferences.isAppLockEnabled(activity)
            isClickable = false
            isFocusable = false
        }
        UiKit.tintSwitch(appLockSwitch, accent)

        val appLockHeaderRow = buildToggleRow(
            activity = activity,
            rowId = R.id.privacy_card_app_lock,
            titleRes = R.string.privacy_app_lock_title,
            subtitleRes = R.string.privacy_app_lock_desc,
            switchView = appLockSwitch
        )
        root.addView(appLockHeaderRow, LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MATCH_PARENT,
            ViewGroup.LayoutParams.WRAP_CONTENT
        ))

        val changePatternDivider = View(activity).apply {
            setBackgroundColor(activity.getColor(R.color.ui_divider))
            layoutParams = LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, 1).apply {
                marginStart = padH
                marginEnd = padH
            }
        }
        val changePatternRow = LinearLayout(activity).apply {
            id = R.id.privacy_row_change_pattern
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(padH, UiKit.dpInt(activity, 13), UiKit.dpInt(activity, 20), UiKit.dpInt(activity, 13))
            isClickable = true
            isFocusable = true
            setBackgroundResource(R.drawable.bg_row_action)
        }
        changePatternRow.addView(TextView(activity).apply {
            setText(R.string.privacy_change_pattern)
            textSize = 14f
            typeface = Typeface.create("sans-serif-medium", Typeface.NORMAL)
            setTextColor(UiKit.accentOnSurface(activity, accent))
            layoutParams = LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f)
        })
        changePatternRow.addView(ImageView(activity).apply {
            setImageResource(R.drawable.ic_chevron_right)
            setColorFilter(activity.getColor(R.color.ui_text_tertiary))
            layoutParams = LinearLayout.LayoutParams(
                UiKit.dpInt(activity, 18),
                UiKit.dpInt(activity, 18)
            )
        })
        root.addView(changePatternDivider)
        root.addView(changePatternRow, LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MATCH_PARENT,
            ViewGroup.LayoutParams.WRAP_CONTENT
        ))

        val dialog = AlertDialog.Builder(activity)
            .setTitle(R.string.privacy_settings_title)
            .setView(root)
            .setPositiveButton(R.string.privacy_close, null)
            .create()

        fun syncUi() {
            val secure = PrivacyPreferences.isSecureScreenEnabled(activity)
            val lock = PrivacyPreferences.isAppLockEnabled(activity)
            secureSwitch.isChecked = secure
            appLockSwitch.isChecked = lock
            val showChange = if (lock) View.VISIBLE else View.GONE
            changePatternDivider.visibility = showChange
            changePatternRow.visibility = showChange
            PrivacyPreferences.applySecureScreen(activity, dialog.window)
            onChanged()
        }

        secureCard.setOnClickListener {
            val next = !PrivacyPreferences.isSecureScreenEnabled(activity)
            PrivacyPreferences.setSecureScreenEnabled(activity, next)
            syncUi()
        }

        appLockHeaderRow.setOnClickListener {
            if (PrivacyPreferences.isAppLockEnabled(activity)) {
                showPatternDialog(
                    activity = activity,
                    initialMode = PatternFlowMode.VERIFY_DISABLE,
                    onSuccess = {
                        PrivacyPreferences.disableAppLock(activity)
                        PrivacySessionController.markUnlocked()
                        Toast.makeText(activity, R.string.privacy_app_lock_disabled_toast, Toast.LENGTH_SHORT).show()
                        syncUi()
                    },
                    onTrackDialog = onTrackDialog
                )
            } else {
                showPatternDialog(
                    activity = activity,
                    initialMode = PatternFlowMode.SETUP_FIRST,
                    onSuccess = {
                        PrivacySessionController.markUnlocked()
                        Toast.makeText(activity, R.string.privacy_app_lock_enabled_toast, Toast.LENGTH_SHORT).show()
                        syncUi()
                    },
                    onTrackDialog = onTrackDialog
                )
            }
        }

        changePatternRow.setOnClickListener {
            if (!PrivacyPreferences.isAppLockEnabled(activity)) return@setOnClickListener
            showPatternDialog(
                activity = activity,
                initialMode = PatternFlowMode.VERIFY_BEFORE_CHANGE,
                onSuccess = {
                    PrivacySessionController.markUnlocked()
                    Toast.makeText(activity, R.string.privacy_pattern_updated_toast, Toast.LENGTH_SHORT).show()
                    syncUi()
                },
                onTrackDialog = onTrackDialog
            )
        }

        syncUi()
        dialog.show()
        PrivacyPreferences.applySecureScreen(activity, dialog.window)
        onTrackDialog(dialog)
        return dialog
    }

    private fun buildToggleRow(
        activity: Activity,
        rowId: Int,
        titleRes: Int,
        subtitleRes: Int,
        switchView: Switch
    ): LinearLayout {
        val padH = UiKit.dpInt(activity, 24)
        return LinearLayout(activity).apply {
            id = rowId
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(padH, UiKit.dpInt(activity, 14), UiKit.dpInt(activity, 20), UiKit.dpInt(activity, 14))
            isClickable = true
            isFocusable = true
            setBackgroundResource(R.drawable.bg_row_action)

            val textCol = LinearLayout(activity).apply {
                orientation = LinearLayout.VERTICAL
                layoutParams = LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f).apply {
                    marginEnd = UiKit.dpInt(activity, 12)
                }
            }
            textCol.addView(TextView(activity).apply {
                setText(titleRes)
                textSize = 15.5f
                typeface = Typeface.create("sans-serif-medium", Typeface.NORMAL)
                setTextColor(activity.getColor(R.color.ui_text_primary))
            })
            textCol.addView(TextView(activity).apply {
                setText(subtitleRes)
                textSize = 12.5f
                setTextColor(activity.getColor(R.color.ui_text_secondary))
                layoutParams = LinearLayout.LayoutParams(
                    ViewGroup.LayoutParams.MATCH_PARENT,
                    ViewGroup.LayoutParams.WRAP_CONTENT
                ).apply { topMargin = UiKit.dpInt(activity, 3) }
            })
            addView(textCol)
            addView(switchView)
        }
    }

    private fun showPatternDialog(
        activity: Activity,
        initialMode: PatternFlowMode,
        onSuccess: () -> Unit,
        onTrackDialog: (Dialog) -> Unit
    ) {
        if (activity.isFinishing || activity.isDestroyed) return
        var mode = initialMode
        var firstPattern: List<Int>? = null
        val accent = UiKit.primaryColor(activity)
        val accentFg = UiKit.accentOnSurface(activity, accent)
        val dangerFg = activity.getColor(R.color.tone_danger_fg)
        val secondaryFg = activity.getColor(R.color.ui_text_secondary)

        val container = LinearLayout(activity).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER_HORIZONTAL
            setPadding(
                UiKit.dpInt(activity, 20),
                UiKit.dpInt(activity, 16),
                UiKit.dpInt(activity, 20),
                UiKit.dpInt(activity, 8)
            )
        }

        val titleView = TextView(activity).apply {
            id = R.id.privacy_pattern_title
            textSize = 17f
            typeface = Typeface.create("sans-serif-medium", Typeface.NORMAL)
            setTextColor(activity.getColor(R.color.ui_text_primary))
            gravity = Gravity.CENTER
        }
        val hintView = TextView(activity).apply {
            id = R.id.privacy_pattern_hint
            textSize = 13f
            setTextColor(secondaryFg)
            gravity = Gravity.CENTER
            layoutParams = LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.WRAP_CONTENT
            ).apply {
                topMargin = UiKit.dpInt(activity, 6)
                bottomMargin = UiKit.dpInt(activity, 10)
            }
        }

        val patternView = PatternLockView(activity).apply {
            id = R.id.privacy_pattern_view
            setAccentColor(accentFg)
            layoutParams = LinearLayout.LayoutParams(
                UiKit.dpInt(activity, 252),
                UiKit.dpInt(activity, 252)
            )
        }

        val redrawBtn = Button(activity, null, android.R.attr.borderlessButtonStyle).apply {
            id = R.id.privacy_pattern_redraw
            setText(R.string.privacy_pattern_redraw)
            setTextColor(accentFg)
            visibility = View.GONE
            layoutParams = LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.WRAP_CONTENT,
                ViewGroup.LayoutParams.WRAP_CONTENT
            ).apply { topMargin = UiKit.dpInt(activity, 4) }
        }

        container.addView(titleView)
        container.addView(hintView)
        container.addView(patternView)
        container.addView(redrawBtn)

        val dlg = AlertDialog.Builder(activity)
            .setView(container)
            .setNegativeButton(R.string.cancel, null)
            .create()

        fun refreshPrompt(errorText: String? = null) {
            when (mode) {
                PatternFlowMode.SETUP_FIRST -> {
                    titleView.setText(R.string.privacy_pattern_draw_title)
                    hintView.text = errorText ?: activity.getString(R.string.privacy_pattern_min_dots)
                    redrawBtn.visibility = View.GONE
                }
                PatternFlowMode.SETUP_CONFIRM -> {
                    titleView.setText(R.string.privacy_pattern_confirm_title)
                    hintView.text = errorText ?: activity.getString(R.string.privacy_pattern_confirm_hint)
                    redrawBtn.visibility = View.VISIBLE
                }
                PatternFlowMode.VERIFY_DISABLE, PatternFlowMode.VERIFY_BEFORE_CHANGE -> {
                    titleView.setText(R.string.privacy_pattern_verify_title)
                    hintView.text = errorText ?: activity.getString(R.string.privacy_pattern_verify_hint)
                    redrawBtn.visibility = View.GONE
                }
            }
            hintView.setTextColor(if (errorText != null) dangerFg else secondaryFg)
        }

        redrawBtn.setOnClickListener {
            firstPattern = null
            mode = PatternFlowMode.SETUP_FIRST
            patternView.clearPattern()
            refreshPrompt()
        }

        patternView.listener = object : PatternLockView.Listener {
            override fun onPatternStart() {
                refreshPrompt()
            }

            override fun onPatternComplete(pattern: List<Int>) {
                if (pattern.size < PrivacyPreferences.MIN_PATTERN_LENGTH) {
                    patternView.showError()
                    refreshPrompt(activity.getString(R.string.privacy_pattern_too_short))
                    return
                }
                when (mode) {
                    PatternFlowMode.SETUP_FIRST -> {
                        firstPattern = pattern
                        mode = PatternFlowMode.SETUP_CONFIRM
                        patternView.clearPattern()
                        refreshPrompt()
                    }
                    PatternFlowMode.SETUP_CONFIRM -> {
                        if (pattern == firstPattern) {
                            if (PrivacyPreferences.savePatternAndEnable(activity, pattern)) {
                                dlg.dismiss()
                                onSuccess()
                            } else {
                                patternView.showError()
                                refreshPrompt(activity.getString(R.string.privacy_pattern_too_short))
                            }
                        } else {
                            patternView.showError()
                            refreshPrompt(activity.getString(R.string.privacy_pattern_mismatch))
                        }
                    }
                    PatternFlowMode.VERIFY_DISABLE -> {
                        if (PrivacyPreferences.verifyPattern(activity, pattern)) {
                            dlg.dismiss()
                            onSuccess()
                        } else {
                            patternView.showError()
                            refreshPrompt(activity.getString(R.string.privacy_pattern_wrong))
                        }
                    }
                    PatternFlowMode.VERIFY_BEFORE_CHANGE -> {
                        if (PrivacyPreferences.verifyPattern(activity, pattern)) {
                            firstPattern = null
                            mode = PatternFlowMode.SETUP_FIRST
                            patternView.clearPattern()
                            refreshPrompt()
                        } else {
                            patternView.showError()
                            refreshPrompt(activity.getString(R.string.privacy_pattern_wrong))
                        }
                    }
                }
            }
        }

        refreshPrompt()
        dlg.show()
        // Always prevent screenshotting the pattern drawing dialog
        PrivacyPreferences.setWindowSecure(dlg.window, true)
        onTrackDialog(dlg)
    }
}
