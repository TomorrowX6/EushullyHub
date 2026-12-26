package io.github.eushullyhub

import android.app.Activity
import android.app.AlertDialog
import android.content.Context
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.text.Editable
import android.text.InputType
import android.text.TextUtils
import android.text.TextWatcher
import android.util.TypedValue
import android.view.Gravity
import android.view.HapticFeedbackConstants
import android.view.KeyEvent
import android.view.MotionEvent
import android.view.View
import android.view.ViewGroup
import android.view.WindowManager
import android.widget.AdapterView
import android.widget.ArrayAdapter
import android.widget.Button
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.HorizontalScrollView
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.SeekBar
import android.widget.TextView
import android.widget.Toast
import org.json.JSONArray
import java.util.Locale
import java.util.concurrent.Executors
import java.util.concurrent.RejectedExecutionException
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.atomic.AtomicInteger
import java.util.concurrent.atomic.AtomicReference
import kotlin.math.abs

/**
 * Draggable in-game floating button (app icon + live accented speed badge)
 * plus optional standalone draggable CTRL fast-forward pill and Material-themed quick menu.
 */
class FloatingModifierOverlay @JvmOverloads constructor(
    private val activity: Activity,
    private val gameId: String = GameCatalog.ID_BG0,
    private val onToggleCtrlSkip: (Boolean) -> Unit = {},
    private val onSpeedChanged: (Int) -> Unit = {},
    private val onOpenGamepadConfig: () -> Unit = {},
    private val onRightClick: () -> Unit = {},
    private val onReturnToTitle: () -> Unit = {},
    private val onExitGame: () -> Unit = {},
    private val onCaptureScreenshot: () -> Unit = {},
    private val onQuickCloseGame: () -> Unit = {}
) {
    companion object {
        private const val MAX_JNI_BATCH = 16384
        private const val MAX_ITEM_ROWS = 120
        private const val MAX_SCAN_PREVIEW = 60
        private const val WAREHOUSE_SAFETY_FREE_SLOTS = 10
        private const val DEFAULT_SCAN_INT_LIMIT = 0x400000
    }

    private var rootOverlay: FrameLayout? = null
    private var floatingBtn: View? = null
    private var speedBadge: TextView? = null
    private var speedBadgeBg: GradientDrawable? = null
    private var ctrlBtn: TextView? = null
    private var ctrlBg: GradientDrawable? = null
    private var cameraBtn: ImageView? = null
    private var ctrlLatched: Boolean = false
    private val trackedDialogs = mutableListOf<android.app.Dialog>()
    private val ioExecutor = Executors.newSingleThreadExecutor { r ->
        Thread(r, "FloatingModifierIO").apply { isDaemon = true }
    }

    // Persisted global scanner state across closing/reopening dialogs during the same game session
    private var scannerHasActiveScan: Boolean = false
    private var scannerLastQuery: String = ""
    private var scannerSavedLimit: Int = 0
    private var scannerTotalMatches: Int = 0
    private var scannerPreviewAddrs: IntArray = IntArray(0)
    private var scannerPreviewSnapVals: LongArray = LongArray(0)
    private var scannerPreviewLiveVals: LongArray = LongArray(0)

    private fun runVmIo(task: () -> Unit): Boolean {
        if (ioExecutor.isShutdown) return false
        return try {
            ioExecutor.execute(task)
            true
        } catch (_: RejectedExecutionException) {
            false
        }
    }

    private fun tr(zh: String, ja: String, en: String): String =
        GamepadBridge.tr(activity, zh, ja, en)

    private fun dp(v: Int): Int = UiKit.dpInt(activity, v)

    private val cachedDescriptor: GameDescriptor = GameCatalog.descriptorFor(activity, gameId)
    private val accentColor: Int = cachedDescriptor.accentColor

    private fun gameAccent(): Int = accentColor

    private fun themedContext(): Context = AppSettings.wrapDialogContext(activity)

    private fun dialogBuilder(): AlertDialog.Builder {
        val accent = gameAccent()
        return object : AlertDialog.Builder(themedContext()) {
            override fun create(): AlertDialog {
                val dlg = super.create()
                trackDialog(dlg)
                return dlg
            }

            override fun show(): AlertDialog {
                val dlg = super.show()
                UiKit.tintAlertDialog(dlg, accent)
                trackDialog(dlg)
                return dlg
            }
        }
    }

    private fun showDialogSafely(builder: AlertDialog.Builder): AlertDialog? {
        if (activity.isFinishing || activity.isDestroyed) return null
        val accent = gameAccent()
        return try {
            val dlg = builder.create()
            dlg.show()
            UiKit.tintAlertDialog(dlg, accent)
            trackDialog(dlg)
            dlg
        } catch (_: WindowManager.BadTokenException) {
            null
        }
    }

    private fun trackDialog(dlg: android.app.Dialog) {
        HighRefreshRate.apply(dlg)
        trackedDialogs.removeAll { !it.isShowing }
        if (!trackedDialogs.contains(dlg)) trackedDialogs.add(dlg)
    }

    fun attach(parent: FrameLayout) {
        val container = FrameLayout(activity).apply {
            isClickable = false
            isFocusable = false
        }
        rootOverlay = container

        val btn = buildFloatingButton()
        floatingBtn = btn
        container.addView(btn)

        val ctrl = buildCtrlButton()
        ctrlBtn = ctrl
        container.addView(ctrl)

        val cam = buildCameraButton()
        cameraBtn = cam
        container.addView(cam)

        parent.addView(
            container,
            FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT)
        )
        syncVisibility()
        refreshSpeedBadge()
        setCtrlLatched(false)
    }

    fun detach() {
        ioExecutor.shutdownNow()
        val copy = trackedDialogs.toList()
        trackedDialogs.clear()
        for (dlg in copy) {
            try { if (!activity.isDestroyed && dlg.isShowing) dlg.dismiss() } catch (_: Throwable) {}
        }
        GamepadConfigDialog.dismissForContext(activity)
        speedBadge = null
        speedBadgeBg = null
        floatingBtn = null
        ctrlBtn = null
        ctrlBg = null
        cameraBtn = null
        rootOverlay = null
        scannerHasActiveScan = false
        scannerLastQuery = ""
        scannerSavedLimit = 0
        scannerTotalMatches = 0
        scannerPreviewAddrs = IntArray(0)
        scannerPreviewSnapVals = LongArray(0)
        scannerPreviewLiveVals = LongArray(0)
    }

    fun syncVisibility() {
        floatingBtn?.visibility = if (AppSettings.isFloatingModifierEnabled(activity)) View.VISIBLE else View.GONE
        ctrlBtn?.visibility = if (AppSettings.isCtrlOverlayEnabled(activity)) View.VISIBLE else View.GONE
        cameraBtn?.visibility = if (AppSettings.isScreenshotOverlayEnabled(activity)) View.VISIBLE else View.GONE
    }

    fun setCtrlLatched(latched: Boolean) {
        ctrlLatched = latched
        val v = ctrlBtn ?: return
        val accent = gameAccent()
        v.setTextColor(if (latched) UiKit.contrastOn(accent) else Color.WHITE)
        val bg = ctrlBg ?: GradientDrawable().apply {
            cornerRadius = dp(18).toFloat()
        }.also {
            ctrlBg = it
            v.background = it
        }
        bg.setColor(if (latched) accent else 0x88000000.toInt())
        bg.setStroke(dp(1), if (latched) 0xAAFFFFFF.toInt() else 0x55FFFFFF)
    }

    fun refreshSpeedBadge(previewPct: Int? = null) {
        val badge = speedBadge ?: return
        val pct = AppSettings.clampGameSpeedPercent(
            previewPct ?: AppSettings.getGameSpeedPercent(activity, gameId)
        )
        if (pct == AppSettings.DEFAULT_GAME_SPEED_PCT) {
            badge.visibility = View.GONE
            return
        }
        val accent = gameAccent()
        badge.text = AppSettings.formatGameSpeed(pct, compact = true)
        badge.setTextColor(UiKit.contrastOn(accent))
        val bg = speedBadgeBg ?: GradientDrawable().apply {
            cornerRadius = dp(8).toFloat()
            setStroke(dp(1).coerceAtLeast(1), 0xAA000000.toInt())
        }.also {
            speedBadgeBg = it
            badge.background = it
        }
        bg.setColor(accent)
        badge.visibility = View.VISIBLE
    }

    fun openMainMenu() {
        showMainMenuDialog()
    }

    private fun buildFloatingButton(): View {
        val sizePx = dp(40)
        val padPx = dp(6)
        val wrapper = FrameLayout(activity).apply {
            alpha = 0.82f
            clipChildren = false
            clipToPadding = false
            contentDescription = tr("悬浮窗修改器", "改造", "Modifier")
        }

        val iconView = ImageView(activity).apply {
            setImageResource(R.drawable.ic_launcher)
            scaleType = ImageView.ScaleType.FIT_CENTER
            setPadding(padPx, padPx, padPx, padPx)
            background = GradientDrawable().apply {
                cornerRadius = dp(20).toFloat()
                setColor(0x88000000.toInt())
                setStroke(dp(1), 0x55FFFFFF)
            }
            layoutParams = FrameLayout.LayoutParams(sizePx, sizePx, Gravity.TOP or Gravity.CENTER_HORIZONTAL)
        }
        wrapper.addView(iconView)

        val badge = TextView(activity).apply {
            setTextSize(TypedValue.COMPLEX_UNIT_DIP, 9.5f)
            typeface = Typeface.DEFAULT_BOLD
            gravity = Gravity.CENTER
            includeFontPadding = false
            setPadding(dp(5), dp(1), dp(5), dp(1))
            visibility = View.GONE
            layoutParams = FrameLayout.LayoutParams(
                FrameLayout.LayoutParams.WRAP_CONTENT,
                FrameLayout.LayoutParams.WRAP_CONTENT,
                Gravity.TOP or Gravity.CENTER_HORIZONTAL
            ).apply { topMargin = dp(30) }
        }
        speedBadge = badge
        wrapper.addView(badge)

        wrapper.layoutParams = FrameLayout.LayoutParams(
            FrameLayout.LayoutParams.WRAP_CONTENT,
            FrameLayout.LayoutParams.WRAP_CONTENT,
            Gravity.TOP or Gravity.START
        ).apply {
            leftMargin = dp(12)
            topMargin = dp(12)
        }

        attachDraggableClick(wrapper) { showMainMenuDialog() }
        return wrapper
    }

    private fun buildCtrlButton(): TextView {
        val btn = TextView(activity).apply {
            text = "CTRL"
            setTextSize(TypedValue.COMPLEX_UNIT_DIP, 11.5f)
            typeface = Typeface.DEFAULT_BOLD
            gravity = Gravity.CENTER
            setTextColor(Color.WHITE)
            alpha = 0.80f
            setPadding(dp(12), dp(7), dp(12), dp(7))
            layoutParams = FrameLayout.LayoutParams(
                FrameLayout.LayoutParams.WRAP_CONTENT,
                FrameLayout.LayoutParams.WRAP_CONTENT,
                Gravity.TOP or Gravity.START
            ).apply {
                leftMargin = dp(62)
                topMargin = dp(14)
            }
        }
        attachDraggableClick(btn) {
            val next = !ctrlLatched
            setCtrlLatched(next)
            onToggleCtrlSkip(next)
        }
        return btn
    }

    private fun buildCameraButton(): ImageView {
        val sizePx = dp(38)
        val padPx = dp(8)
        val btn = ImageView(activity).apply {
            setImageResource(R.drawable.ic_camera)
            scaleType = ImageView.ScaleType.FIT_CENTER
            setPadding(padPx, padPx, padPx, padPx)
            alpha = 0.80f
            contentDescription = tr("一键纯净截图", "ワンタップクリーンショット", "One-Tap Clean Screenshot")
            background = GradientDrawable().apply {
                cornerRadius = dp(19).toFloat()
                setColor(0x88000000.toInt())
                setStroke(dp(1), 0x55FFFFFF)
            }
            layoutParams = FrameLayout.LayoutParams(
                sizePx,
                sizePx,
                Gravity.TOP or Gravity.START
            ).apply {
                leftMargin = dp(126)
                topMargin = dp(12)
            }
        }
        attachDraggableClick(btn) { onCaptureScreenshot() }
        return btn
    }

    private fun attachDraggableClick(target: View, onClick: () -> Unit) {
        val touchSlopPx = dp(6)
        var downRawX = 0f
        var downRawY = 0f
        var startLeft = 0
        var startTop = 0
        var dragging = false

        fun commitDragPosition(v: View, params: FrameLayout.LayoutParams) {
            val parentW = rootOverlay?.width ?: activity.resources.displayMetrics.widthPixels
            val parentH = rootOverlay?.height ?: activity.resources.displayMetrics.heightPixels
            params.leftMargin = (startLeft + v.translationX).toInt().coerceIn(0, (parentW - v.width).coerceAtLeast(0))
            params.topMargin = (startTop + v.translationY).toInt().coerceIn(0, (parentH - v.height).coerceAtLeast(0))
            v.translationX = 0f
            v.translationY = 0f
            v.layoutParams = params
        }

        target.setOnTouchListener { v, event ->
            val params = v.layoutParams as FrameLayout.LayoutParams
            when (event.actionMasked) {
                MotionEvent.ACTION_DOWN -> {
                    downRawX = event.rawX
                    downRawY = event.rawY
                    startLeft = params.leftMargin
                    startTop = params.topMargin
                    dragging = false
                    v.alpha = 1.0f
                    true
                }
                MotionEvent.ACTION_MOVE -> {
                    val dx = event.rawX - downRawX
                    val dy = event.rawY - downRawY
                    if (!dragging && (abs(dx) > touchSlopPx || abs(dy) > touchSlopPx)) {
                        dragging = true
                    }
                    if (dragging) {
                        val parentW = rootOverlay?.width ?: activity.resources.displayMetrics.widthPixels
                        val parentH = rootOverlay?.height ?: activity.resources.displayMetrics.heightPixels
                        val maxLeft = (parentW - v.width).coerceAtLeast(0).toFloat()
                        val maxTop = (parentH - v.height).coerceAtLeast(0).toFloat()
                        val clampedLeft = (startLeft + dx).coerceIn(0f, maxLeft)
                        val clampedTop = (startTop + dy).coerceIn(0f, maxTop)
                        v.translationX = clampedLeft - startLeft
                        v.translationY = clampedTop - startTop
                    }
                    true
                }
                MotionEvent.ACTION_UP -> {
                    v.alpha = 0.82f
                    if (dragging) {
                        commitDragPosition(v, params)
                    } else {
                        onClick()
                    }
                    dragging = false
                    true
                }
                MotionEvent.ACTION_CANCEL -> {
                    v.alpha = 0.82f
                    if (dragging) {
                        commitDragPosition(v, params)
                    }
                    dragging = false
                    true
                }
                else -> false
            }
        }
    }

    private fun showMainMenuDialog() {
        if (activity.isFinishing || activity.isDestroyed) return
        val desc = cachedDescriptor
        val curSpeed = AppSettings.formatGameSpeed(AppSettings.getGameSpeedPercent(activity, gameId))
        val euAct = activity as? EushullyActivity
        val aiCfg = euAct?.currentAiTranslateEffectiveConfig()
            ?: AiTranslateConfig.load(activity).effectiveForGame(activity, gameId)
        val aiModeShort = if (aiCfg.isInjectMode) {
            tr("注入", "注入", "Inject")
        } else {
            tr("浮窗", "字幕", "Overlay")
        }
        val aiItemLabel = if (aiCfg.enabled) {
            tr("AI 翻译 · 开（$aiModeShort）", "AI 翻訳 · ON（$aiModeShort）", "AI Translate · ON ($aiModeShort)")
        } else {
            tr("AI 翻译 · 关", "AI 翻訳 · OFF", "AI Translate · OFF")
        }
        val aiItemAction: () -> Unit = {
            val updated = euAct?.toggleAiTranslateEnabled()
            val enabledNow = updated?.enabled == true
            val msg = when {
                enabledNow && !updated!!.isReadyToTranslate() ->
                    activity.getString(R.string.ai_translate_overlay_need_setup)
                enabledNow ->
                    tr("AI 翻译已开启（$aiModeShort）", "AI 翻訳 ON（$aiModeShort）", "AI Translate ON ($aiModeShort)")
                else ->
                    tr("AI 翻译已关闭", "AI 翻訳 OFF", "AI Translate OFF")
            }
            val duration = if (enabledNow && updated?.isReadyToTranslate() == false) {
                Toast.LENGTH_LONG
            } else {
                Toast.LENGTH_SHORT
            }
            Toast.makeText(activity, msg, duration).show()
        }

        val showOverlayControls = euAct?.isAiOverlayActive() ?: (aiCfg.enabled && !aiCfg.isInjectMode)
        val transparentLabel = if (euAct?.isAiOverlayTransparent() ?: aiCfg.overlayTransparent) {
            tr("译文透明模式（仅译文）· 开", "透明字幕モード（訳文のみ）· ON", "Transparent Subtitle · ON")
        } else {
            tr("译文透明模式（仅译文）· 关", "透明字幕モード（訳文のみ）· OFF", "Transparent Subtitle · OFF")
        }
        val transparentAction: () -> Unit = {
            val updated = euAct?.toggleAiOverlayTransparent()
            val onNow = updated?.overlayTransparent == true
            Toast.makeText(
                activity,
                if (onNow) tr("已开启透明模式（仅显示译文）", "透明モードON（訳文のみ表示）", "Transparent mode ON")
                else tr("已关闭透明模式（恢复控制栏）", "透明モードOFF（ツールバー表示）", "Transparent mode OFF"),
                Toast.LENGTH_SHORT
            ).show()
        }
        val lockLabel = if (euAct?.isAiOverlayLocked() ?: aiCfg.overlayLocked) {
            tr("译文位置锁定 · 开", "字幕位置ロック · ON", "Subtitle Position Lock · ON")
        } else {
            tr("译文位置锁定 · 关", "字幕位置ロック · OFF", "Subtitle Position Lock · OFF")
        }
        val lockAction: () -> Unit = {
            val updated = euAct?.toggleAiOverlayLocked()
            val lockedNow = updated?.overlayLocked == true
            Toast.makeText(
                activity,
                if (lockedNow) activity.getString(R.string.ai_translate_locked_toast)
                else activity.getString(R.string.ai_translate_unlocked_toast),
                Toast.LENGTH_SHORT
            ).show()
        }

        val keepScreenOn = GameScreenOn.isEnabled(activity)
        val keepScreenOnLabel = if (keepScreenOn) {
            tr("屏幕常亮 · 开", "画面点灯 · ON", "Keep Screen On · ON")
        } else {
            tr("屏幕常亮 · 关", "画面点灯 · OFF", "Keep Screen On · OFF")
        }
        val shotOverlayEnabled = AppSettings.isScreenshotOverlayEnabled(activity)
        val shotOverlayLabel = if (shotOverlayEnabled) {
            tr("纯净截图悬浮窗 · 开", "スクショ浮遊ボタン · ON", "Screenshot Overlay · ON")
        } else {
            tr("纯净截图悬浮窗 · 关", "スクショ浮遊ボタン · OFF", "Screenshot Overlay · OFF")
        }

        val menuEntries = mutableListOf<OverlayMenuItem>(
            OverlayMenuItem("speed", "${activity.getString(R.string.ingame_speed)} · $curSpeed") {
                showSpeedSliderDialog()
            },
            OverlayMenuItem("audio", tr("独立混音器", "オーディオミキサー", "Audio Mixer")) {
                showAudioMixerDialog()
            },
            OverlayMenuItem("modifier", activity.getString(R.string.ingame_modifier)) {
                showLiveModifierDialog()
            },
            OverlayMenuItem("quick_restart", tr("快速重启游戏…", "ゲームをリスタート…", "Quick Restart Game…")) {
                showDialogSafely(
                    dialogBuilder()
                        .setTitle(R.string.game_reset_title)
                        .setMessage(R.string.game_reset_message)
                        .setPositiveButton(R.string.ok) { _, _ ->
                            setCtrlLatched(false)
                            onToggleCtrlSkip(false)
                            onReturnToTitle()
                        }
                        .setNegativeButton(R.string.cancel, null)
                )
            },
            OverlayMenuItem("quick_close", tr("快速关闭游戏", "ゲームを強制終了", "Quick Close Game")) {
                confirmQuickCloseGame()
            },
            OverlayMenuItem("ctrl_skip", "${activity.getString(R.string.ingame_ctrl_skip)} · ${if (ctrlLatched) "ON" else "OFF"}") {
                val next = !ctrlLatched
                setCtrlLatched(next)
                onToggleCtrlSkip(next)
            },
            OverlayMenuItem("ai_translate", aiItemLabel, aiItemAction)
        )
        if (showOverlayControls || aiCfg.overlayTransparent) {
            menuEntries.add(OverlayMenuItem("ai_transparent", transparentLabel, transparentAction))
        }
        if (showOverlayControls || aiCfg.overlayLocked) {
            menuEntries.add(OverlayMenuItem("ai_lock", lockLabel, lockAction))
        }
        menuEntries.addAll(
            listOf(
                OverlayMenuItem("screenshot", tr("一键纯净截图", "ワンタップクリーンショット", "One-Tap Clean Screenshot")) {
                    activity.window?.decorView?.postDelayed({ onCaptureScreenshot() }, 120L) ?: onCaptureScreenshot()
                },
                OverlayMenuItem("screenshot_overlay", shotOverlayLabel) { toggleScreenshotOverlay() },
                OverlayMenuItem("keep_screen_on", keepScreenOnLabel) { toggleKeepScreenOn() },
                OverlayMenuItem("gamepad", activity.getString(R.string.ingame_gamepad)) { onOpenGamepadConfig() },
                OverlayMenuItem("right_click", activity.getString(R.string.ingame_right_click)) { onRightClick() },
                OverlayMenuItem("touch_guide", activity.getString(R.string.settings_touch_guide)) {
                    TouchControlsGuide.showDialog(
                        activity = activity,
                        accentColor = desc.accentColor,
                        onDialogCreated = ::trackDialog
                    )
                },
                OverlayMenuItem("exit_game", activity.getString(R.string.ingame_exit)) { onExitGame() }
            )
        )

        showReorderableMenuDialog(
            titleText = "${desc.localizedTitle(activity)} · ${activity.getString(R.string.ingame_menu_title)}",
            defaultEntries = menuEntries
        )
    }

    private data class OverlayMenuItem(
        val id: String,
        val label: String,
        val action: () -> Unit
    ) {
        override fun toString(): String = label
    }

    private fun showReorderableMenuDialog(
        titleText: String,
        defaultEntries: List<OverlayMenuItem>
    ) {
        if (activity.isFinishing || activity.isDestroyed) return
        val ctx = themedContext()
        val accent = gameAccent()
        val entries = AppSettings.applyFloatingMenuOrder(
            defaultEntries,
            AppSettings.getFloatingMenuOrder(activity)
        ) { it.id }.toMutableList()

        var reorderMode = false
        var draggingPos = -1
        var hintShown = false

        fun persistCurrentOrder() {
            val merged = AppSettings.mergeFloatingMenuOrder(
                AppSettings.getFloatingMenuOrder(activity),
                entries.map { it.id }
            )
            AppSettings.setFloatingMenuOrder(activity, merged)
        }

        lateinit var adapter: ArrayAdapter<OverlayMenuItem>

        fun moveEntry(from: Int, to: Int): Boolean {
            if (from == to || from !in entries.indices || to !in entries.indices) return false
            val moved = entries.removeAt(from)
            entries.add(to, moved)
            persistCurrentOrder()
            adapter.notifyDataSetChanged()
            return true
        }

        val highlightColor = (accent and 0x00FFFFFF) or 0x24000000
        val textPrimary = UiKit.themeColor(ctx, android.R.attr.textColorPrimary, android.R.color.primary_text_dark)
        val textSecondary = UiKit.themeColor(ctx, android.R.attr.textColorSecondary, android.R.color.secondary_text_dark)

        adapter = object : ArrayAdapter<OverlayMenuItem>(ctx, 0, entries) {
            override fun getView(position: Int, convertView: View?, parent: ViewGroup): View {
                val row = (convertView as? LinearLayout) ?: LinearLayout(ctx).apply {
                    orientation = LinearLayout.HORIZONTAL
                    gravity = Gravity.CENTER_VERTICAL
                    minimumHeight = dp(48)
                    val handle = TextView(ctx).apply {
                        tag = "handle"
                        text = "≡"
                        setTextSize(TypedValue.COMPLEX_UNIT_SP, 20f)
                        gravity = Gravity.CENTER
                        layoutParams = LinearLayout.LayoutParams(dp(34), dp(44))
                    }
                    val labelView = TextView(ctx).apply {
                        tag = "label"
                        setTextSize(TypedValue.COMPLEX_UNIT_SP, 16f)
                        maxLines = 2
                        ellipsize = TextUtils.TruncateAt.END
                        layoutParams = LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f).apply {
                            topMargin = dp(10)
                            bottomMargin = dp(10)
                        }
                    }
                    val upBtn = TextView(ctx).apply {
                        tag = "up"
                        text = "↑"
                        setTextSize(TypedValue.COMPLEX_UNIT_SP, 15f)
                        gravity = Gravity.CENTER
                        isFocusable = false
                        isFocusableInTouchMode = false
                        layoutParams = LinearLayout.LayoutParams(dp(36), dp(36)).apply {
                            marginStart = dp(4)
                        }
                    }
                    val downBtn = TextView(ctx).apply {
                        tag = "down"
                        text = "↓"
                        setTextSize(TypedValue.COMPLEX_UNIT_SP, 15f)
                        gravity = Gravity.CENTER
                        isFocusable = false
                        isFocusableInTouchMode = false
                        layoutParams = LinearLayout.LayoutParams(dp(36), dp(36)).apply {
                            marginStart = dp(4)
                        }
                    }
                    addView(handle)
                    addView(labelView)
                    addView(upBtn)
                    addView(downBtn)
                }

                val item = entries.getOrNull(position) ?: return row
                val handle = row.findViewWithTag<TextView>("handle")
                val labelView = row.findViewWithTag<TextView>("label")
                val upBtn = row.findViewWithTag<TextView>("up")
                val downBtn = row.findViewWithTag<TextView>("down")

                val padH = if (reorderMode) dp(12) else dp(24)
                row.setPadding(padH, 0, padH, 0)
                row.setBackgroundColor(if (reorderMode && position == draggingPos) highlightColor else 0x00000000)

                labelView.text = item.label
                labelView.setTextColor(textPrimary)

                handle.visibility = if (reorderMode) View.VISIBLE else View.GONE
                handle.setTextColor(if (position == draggingPos) accent else textSecondary)
                handle.setOnTouchListener { v, ev ->
                    if (!reorderMode) return@setOnTouchListener false
                    if (ev.actionMasked == MotionEvent.ACTION_DOWN) {
                        draggingPos = position
                        v.performHapticFeedback(HapticFeedbackConstants.LONG_PRESS)
                        adapter.notifyDataSetChanged()
                        return@setOnTouchListener false
                    }
                    false
                }

                val btnBg = GradientDrawable().apply {
                    shape = GradientDrawable.OVAL
                    setColor((accent and 0x00FFFFFF) or 0x1F000000)
                }
                val canMoveUp = position > 0
                upBtn.visibility = if (reorderMode) View.VISIBLE else View.GONE
                upBtn.setTextColor(accent)
                upBtn.background = btnBg
                upBtn.isEnabled = canMoveUp
                upBtn.alpha = if (canMoveUp) 1.0f else 0.32f
                upBtn.setOnClickListener {
                    if (reorderMode) {
                        draggingPos = -1
                        moveEntry(position, position - 1)
                    }
                }

                val canMoveDown = position < entries.size - 1
                downBtn.visibility = if (reorderMode) View.VISIBLE else View.GONE
                downBtn.setTextColor(accent)
                downBtn.background = btnBg.constantState?.newDrawable()?.mutate() ?: btnBg
                downBtn.isEnabled = canMoveDown
                downBtn.alpha = if (canMoveDown) 1.0f else 0.32f
                downBtn.setOnClickListener {
                    if (reorderMode) {
                        draggingPos = -1
                        moveEntry(position, position + 1)
                    }
                }

                return row
            }
        }

        val dlg = showDialogSafely(
            dialogBuilder()
                .setTitle(titleText)
                .setAdapter(adapter, null)
                .setPositiveButton(tr("完成", "完了", "Done"), null)
                .setNeutralButton(tr("恢复默认", "初期順に戻す", "Reset"), null)
                .setNegativeButton(R.string.cancel, null)
        ) ?: return

        fun refreshDialogChrome() {
            dlg.setTitle(
                if (reorderMode) {
                    tr("自定义菜单排序（拖动或点箭头）", "メニュー並替（ドラッグ／矢印）", "Reorder Menu (Drag or Arrows)")
                } else {
                    titleText
                }
            )
            dlg.getButton(AlertDialog.BUTTON_POSITIVE)?.visibility = if (reorderMode) View.VISIBLE else View.GONE
            dlg.getButton(AlertDialog.BUTTON_NEUTRAL)?.visibility = if (reorderMode) View.VISIBLE else View.GONE
        }

        refreshDialogChrome()

        dlg.getButton(AlertDialog.BUTTON_POSITIVE)?.setOnClickListener {
            reorderMode = false
            draggingPos = -1
            refreshDialogChrome()
            adapter.notifyDataSetChanged()
        }
        dlg.setOnKeyListener { _, keyCode, event ->
            if (keyCode == KeyEvent.KEYCODE_BACK && reorderMode) {
                if (event.action == KeyEvent.ACTION_UP) {
                    reorderMode = false
                    draggingPos = -1
                    refreshDialogChrome()
                    adapter.notifyDataSetChanged()
                }
                true
            } else {
                false
            }
        }
        dlg.getButton(AlertDialog.BUTTON_NEUTRAL)?.setOnClickListener {
            AppSettings.clearFloatingMenuOrder(activity)
            entries.clear()
            entries.addAll(defaultEntries)
            draggingPos = -1
            adapter.notifyDataSetChanged()
            Toast.makeText(
                activity,
                tr("已恢复默认排序", "初期順に戻しました", "Reset to default order"),
                Toast.LENGTH_SHORT
            ).show()
        }

        val listView = dlg.listView
        listView?.setOnItemClickListener { _, _, position, _ ->
            if (reorderMode) return@setOnItemClickListener
            val item = entries.getOrNull(position) ?: return@setOnItemClickListener
            dlg.dismiss()
            item.action()
        }
        listView?.setOnItemLongClickListener { _, view, position, _ ->
            if (position !in entries.indices) return@setOnItemLongClickListener false
            val entering = !reorderMode
            reorderMode = true
            draggingPos = position
            listView.requestDisallowInterceptTouchEvent(true)
            view?.performHapticFeedback(HapticFeedbackConstants.LONG_PRESS)
            refreshDialogChrome()
            adapter.notifyDataSetChanged()
            if (entering && !hintShown) {
                hintShown = true
                Toast.makeText(
                    activity,
                    tr("已进入排序模式：上下拖动或点击箭头调整顺序", "並替モード：ドラッグまたは矢印で移動", "Reorder mode: drag or tap arrows"),
                    Toast.LENGTH_SHORT
                ).show()
            }
            true
        }
        listView?.setOnTouchListener { _, ev ->
            if (draggingPos < 0) return@setOnTouchListener false
            when (ev.actionMasked) {
                MotionEvent.ACTION_DOWN -> {
                    listView.requestDisallowInterceptTouchEvent(true)
                    true
                }
                MotionEvent.ACTION_MOVE -> {
                    val x = ev.x.toInt().coerceIn(0, maxOf(0, listView.width - 1))
                    val y = ev.y.toInt().coerceIn(0, maxOf(0, listView.height - 1))
                    val target = listView.pointToPosition(x, y)
                    if (target != AdapterView.INVALID_POSITION && target != draggingPos && target in entries.indices) {
                        if (moveEntry(draggingPos, target)) {
                            draggingPos = target
                        }
                    }
                    val edgeZone = dp(36)
                    if (ev.y < edgeZone) {
                        listView.smoothScrollBy(-dp(18), 60)
                    } else if (ev.y > listView.height - edgeZone) {
                        listView.smoothScrollBy(dp(18), 60)
                    }
                    true
                }
                MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                    listView.requestDisallowInterceptTouchEvent(false)
                    draggingPos = -1
                    adapter.notifyDataSetChanged()
                    true
                }
                else -> false
            }
        }
    }

    private fun showAudioMixerDialog() {
        if (activity.isFinishing || activity.isDestroyed) return
        val initial = AudioMixerDialog.load(activity, gameId)
        AudioMixerDialog.show(
            activity = activity,
            accentColor = gameAccent(),
            initialConfig = initial,
            isLiveSession = true,
            dialogBuilder = { dialogBuilder() },
            onLivePreview = { cfg -> AudioMixerDialog.applyToNative(cfg) },
            onSave = { cfg, isReset ->
                val saved = if (isReset) {
                    AudioMixerDialog.reset(activity, gameId)
                } else {
                    AudioMixerDialog.save(activity, gameId, cfg)
                }
                AudioMixerDialog.applyToNative(saved)
                Toast.makeText(
                    activity,
                    if (isReset) {
                        tr("混音器已恢复默认", "ミキサーを標準に戻しました", "Audio mixer reset to defaults")
                    } else {
                        tr("混音器设置已保存", "ミキサー設定を保存しました", "Audio mixer saved")
                    },
                    Toast.LENGTH_SHORT
                ).show()
            }
        )
    }

    private fun toggleScreenshotOverlay() {
        val next = !AppSettings.isScreenshotOverlayEnabled(activity)
        AppSettings.setScreenshotOverlayEnabled(activity, next)
        syncVisibility()
        Toast.makeText(
            activity,
            if (next) {
                tr("纯净截图悬浮窗已开启", "スクショ浮遊ボタンを表示しました", "Screenshot Overlay ON")
            } else {
                tr("纯净截图悬浮窗已关闭", "スクショ浮遊ボタンを非表示にしました", "Screenshot Overlay OFF")
            },
            Toast.LENGTH_SHORT
        ).show()
    }

    private fun toggleKeepScreenOn() {
        val saved = DeveloperConfig.update(activity) { current ->
            current.copy(keepScreenOn = !current.keepScreenOn)
        }
        activity.window?.let { GameScreenOn.apply(it, saved.keepScreenOn) }
        Toast.makeText(
            activity,
            if (saved.keepScreenOn) {
                tr("已开启屏幕常亮", "画面を常時点灯にしました", "Screen will stay on")
            } else {
                tr("已关闭屏幕常亮", "画面の常時点灯をオフにしました", "Screen may turn off")
            },
            Toast.LENGTH_SHORT
        ).show()
    }

    private fun confirmQuickCloseGame() {
        showDialogSafely(
            dialogBuilder()
                .setTitle(tr("快速关闭游戏", "ゲームを強制終了", "Quick Close Game"))
                .setMessage(
                    tr(
                        "将立即结束当前游戏进程并返回启动页。未保存的进度将会丢失，确定继续？",
                        "実行中のゲームプロセスを即座に終了します。未保存の進行状況は失われます。続行しますか？",
                        "Immediately terminate the running game process and return to the hub. Unsaved progress will be lost. Continue?"
                    )
                )
                .setPositiveButton(tr("立即关闭", "終了する", "Close Now")) { _, _ ->
                    onQuickCloseGame()
                }
                .setNegativeButton(R.string.cancel, null)
        )
    }

    private fun showSpeedSliderDialog() {
        if (activity.isFinishing || activity.isDestroyed) return
        val ctx = themedContext()
        val accent = gameAccent()
        val initialPct = AppSettings.getGameSpeedPercent(activity, gameId)
        var selectedPct = initialPct
        var committed = false

        val box = LinearLayout(ctx).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(22), dp(14), dp(22), dp(6))
        }
        val valueTv = TextView(ctx).apply {
            text = AppSettings.formatGameSpeed(selectedPct)
            textSize = 22f
            setTypeface(null, Typeface.BOLD)
            gravity = Gravity.CENTER_HORIZONTAL
            setTextColor(ctx.getColor(R.color.ui_text_primary))
        }
        val seek = SeekBar(ctx).apply {
            max = 30 // 50%..800% step 25%
            progress = ((selectedPct - 50) / 25).coerceIn(0, 30)
            UiKit.tintSeekBar(this, accent)
            setOnSeekBarChangeListener(object : SeekBar.OnSeekBarChangeListener {
                override fun onProgressChanged(sb: SeekBar?, progress: Int, fromUser: Boolean) {
                    selectedPct = 50 + progress * 25
                    valueTv.text = AppSettings.formatGameSpeed(selectedPct)
                    refreshSpeedBadge(selectedPct)
                    onSpeedChanged(selectedPct)
                }
                override fun onStartTrackingTouch(sb: SeekBar?) {}
                override fun onStopTrackingTouch(sb: SeekBar?) {}
            })
        }
        val presetRow = LinearLayout(ctx).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER
            setPadding(0, dp(10), 0, 0)
        }
        for (preset in intArrayOf(50, 100, 150, 200, 400)) {
            val btn = Button(ctx).apply {
                text = AppSettings.formatGameSpeed(preset, compact = true)
                textSize = 12f
                isAllCaps = false
                UiKit.styleTonalAccentButton(this, accent)
                setOnClickListener {
                    selectedPct = preset
                    seek.progress = ((preset - 50) / 25).coerceIn(0, 30)
                    valueTv.text = AppSettings.formatGameSpeed(selectedPct)
                    refreshSpeedBadge(selectedPct)
                    onSpeedChanged(selectedPct)
                }
            }
            presetRow.addView(btn, LinearLayout.LayoutParams(0, dp(38), 1f).apply { marginEnd = dp(4) })
        }

        box.addView(valueTv)
        box.addView(seek)
        box.addView(presetRow)

        showDialogSafely(
            dialogBuilder()
                .setTitle(R.string.ingame_speed)
                .setView(box)
                .setPositiveButton(R.string.ok) { _, _ ->
                    committed = true
                    AppSettings.setGameSpeedPercent(activity, gameId, selectedPct)
                    refreshSpeedBadge(selectedPct)
                    onSpeedChanged(selectedPct)
                }
                .setNeutralButton("1.0x") { _, _ ->
                    committed = true
                    AppSettings.setGameSpeedPercent(activity, gameId, 100)
                    refreshSpeedBadge(100)
                    onSpeedChanged(100)
                }
                .setNegativeButton(R.string.cancel, null)
                .setOnDismissListener {
                    if (!committed) {
                        refreshSpeedBadge(initialPct)
                        onSpeedChanged(initialPct)
                    }
                }
        )
    }

    private data class LiveCharacterOption(
        val id: Int,
        val displayName: String,
        val isActive: Boolean,
        val isRecruited: Boolean,
        val level: Long?,
        val orderIndex: Int
    )

    private class StatRowBinding(
        val labelPrefix: (Int) -> String,
        val addressFor: (Int) -> Int,
        val labelView: TextView,
        @Volatile var lastValue: Long = Long.MIN_VALUE
    )

    private fun showExactValueDialog(
        title: String,
        currentValue: Long,
        onConfirm: (Long) -> Unit
    ) {
        if (activity.isFinishing || activity.isDestroyed) return
        val ctx = themedContext()
        val box = LinearLayout(ctx).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(20), dp(10), dp(20), dp(4))
        }
        val input = EditText(ctx).apply {
            inputType = InputType.TYPE_CLASS_NUMBER or InputType.TYPE_NUMBER_FLAG_SIGNED
            setTextColor(ctx.getColor(R.color.ui_text_primary))
            if (currentValue != Long.MIN_VALUE) {
                setText(currentValue.toString())
                setSelection(text.length)
            }
            hint = tr("输入目标整数值", "変更後の整数値を入力", "Enter target integer")
        }
        box.addView(input)
        showDialogSafely(
            dialogBuilder()
                .setTitle(title)
                .setView(box)
                .setPositiveButton(R.string.ok) { _, _ ->
                    val v = input.text.toString().trim().toLongOrNull()
                    if (v != null) {
                        onConfirm(v)
                    } else {
                        Toast.makeText(
                            activity,
                            tr("请输入有效整数", "有効な整数を入力してください", "Enter a valid integer"),
                            Toast.LENGTH_SHORT
                        ).show()
                    }
                }
                .setNegativeButton(R.string.cancel, null)
        )
    }

    private fun showLiveModifierDialog() {
        if (activity.isFinishing || activity.isDestroyed) return
        val ctx = themedContext()
        val accent = gameAccent()
        val allPresets = GameCatalog.findById(gameId)?.modifierPresets.orEmpty()
        val charSpec = PartyModifierCatalog.findByGameId(gameId)
        val itemSpec = ItemModifierCatalog.specFor(gameId)
        val globalPresets = if (charSpec != null) {
            allPresets.filterNot { charSpec.coversAddress(it.address) }
        } else {
            allPresets
        }

        val scroll = ScrollView(ctx)
        val box = LinearLayout(ctx).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(18), dp(12), dp(18), dp(12))
        }
        scroll.addView(box)

        val dialogDismissed = AtomicBoolean(false)
        var dialogRef: AlertDialog? = null
        val globalBindings = ArrayList<StatRowBinding>(globalPresets.size)
        val charStatBindings = ArrayList<StatRowBinding>(charSpec?.stats?.size ?: 0)
        var addrInputRef: EditText? = null
        var valInputRef: EditText? = null

        val selectedCharId = AtomicInteger(charSpec?.characters?.firstOrNull()?.id ?: (charSpec?.minCharId ?: 0))
        val userSelectedChar = AtomicBoolean(false)
        val liveOptions = AtomicReference<List<LiveCharacterOption>>(
            charSpec?.characters?.mapIndexed { idx, c ->
                LiveCharacterOption(c.id, c.name(activity), false, false, null, idx)
            }.orEmpty()
        )
        var charPickerButton: Button? = null

        fun isDialogAlive(): Boolean =
            !dialogDismissed.get() && !activity.isFinishing && !activity.isDestroyed && dialogRef?.isShowing == true

        fun formatOptionLabel(opt: LiveCharacterOption): String {
            val sb = StringBuilder(opt.displayName)
            if (opt.isActive) {
                sb.append(" ").append(tr("★在队", "★PT中", "★Party"))
            } else if (opt.isRecruited) {
                sb.append(" ").append(tr("已加入", "加入済", "Joined"))
            }
            if (opt.level != null && opt.level > 0) {
                sb.append(" Lv.").append(opt.level)
            }
            return sb.toString()
        }

        fun updateCharPickerButtonUi() {
            val btn = charPickerButton ?: return
            val curId = selectedCharId.get()
            val opt = liveOptions.get().firstOrNull { it.id == curId }
            val text = if (opt != null) {
                "${formatOptionLabel(opt)}  ▾"
            } else {
                "#${curId}  ▾"
            }
            btn.text = text
        }

        fun scanPartyOptionsOnIo(): List<LiveCharacterOption> {
            val spec = charSpec ?: return emptyList()
            val namedById = spec.characters.associateBy { it.id }
            val ids = LinkedHashSet<Int>(spec.characters.size + 16)
            for (c in spec.characters) ids.add(c.id)
            if (spec.flagBase != 0 && spec.recruitedMask != 0 && (spec.maxCharId - spec.minCharId) <= 128) {
                for (id in spec.minCharId..spec.maxCharId) {
                    if (dialogDismissed.get() || ioExecutor.isShutdown) break
                    if (ids.contains(id)) continue
                    val flags = runCatching { EushullyBridge.nativeReadGlobalInt(spec.flagBase + id) }
                        .getOrDefault(Long.MIN_VALUE)
                    if (flags != Long.MIN_VALUE && (flags and spec.recruitedMask.toLong()) != 0L) {
                        ids.add(id)
                    }
                }
            }
            val result = ArrayList<LiveCharacterOption>(ids.size)
            var order = 0
            for (id in ids) {
                if (dialogDismissed.get() || ioExecutor.isShutdown) break
                val named = namedById[id]
                val displayName = named?.name(activity) ?: "#$id"
                var isActive = false
                var isRecruited = false
                if (spec.flagBase != 0) {
                    val flags = runCatching { EushullyBridge.nativeReadGlobalInt(spec.flagBase + id) }
                        .getOrDefault(Long.MIN_VALUE)
                    if (flags != Long.MIN_VALUE) {
                        if (spec.activeMask != 0) {
                            isActive = (flags and spec.activeMask.toLong()) == spec.activeValue.toLong()
                        }
                        if (spec.recruitedMask != 0) {
                            isRecruited = (flags and spec.recruitedMask.toLong()) != 0L
                        }
                    }
                }
                val lv = if (spec.levelBase != 0) {
                    val raw = runCatching { EushullyBridge.nativeReadGlobalInt(spec.levelBase + id) }
                        .getOrDefault(Long.MIN_VALUE)
                    if (raw != Long.MIN_VALUE && raw > 0) raw else null
                } else null
                result.add(LiveCharacterOption(id, displayName, isActive, isRecruited, lv, order++))
            }
            return result.sortedWith(
                compareBy<LiveCharacterOption>(
                    { if (it.isActive) 0 else if (it.isRecruited) 1 else if ((it.level ?: 0L) > 0L) 2 else 3 },
                    { it.orderIndex }
                )
            )
        }

        fun refreshAllLabelsOnIo(
            writtenAddr: Int? = null,
            fallbackValue: Long? = null,
            rescanParty: Boolean = false
        ): Long? {
            if (rescanParty && charSpec != null) {
                val scanned = scanPartyOptionsOnIo()
                if (scanned.isNotEmpty()) {
                    liveOptions.set(scanned)
                    activity.runOnUiThread {
                        if (isDialogAlive()) updateCharPickerButtonUi()
                    }
                }
            }
            val curCharId = selectedCharId.get()
            var writtenReadBack: Long? = null
            val updates = ArrayList<Pair<TextView, String>>(globalBindings.size + charStatBindings.size)

            fun readBinding(binding: StatRowBinding) {
                if (dialogDismissed.get() || ioExecutor.isShutdown || activity.isFinishing || activity.isDestroyed) {
                    return
                }
                val addr = binding.addressFor(curCharId)
                val curVal = runCatching { EushullyBridge.nativeReadGlobalInt(addr) }.getOrDefault(Long.MIN_VALUE)
                binding.lastValue = curVal
                if (writtenAddr != null && addr == writtenAddr && curVal != Long.MIN_VALUE) {
                    writtenReadBack = curVal
                }
                val valueText = if (curVal == Long.MIN_VALUE) "?" else curVal.toString()
                updates.add(binding.labelView to "${binding.labelPrefix(curCharId)} = $valueText")
            }

            for (binding in globalBindings) readBinding(binding)
            for (binding in charStatBindings) readBinding(binding)

            if (writtenAddr != null && writtenReadBack == null &&
                !dialogDismissed.get() && !ioExecutor.isShutdown && !activity.isFinishing && !activity.isDestroyed
            ) {
                val curVal = runCatching { EushullyBridge.nativeReadGlobalInt(writtenAddr) }.getOrDefault(Long.MIN_VALUE)
                writtenReadBack = if (curVal != Long.MIN_VALUE) curVal else fallbackValue
            }
            if (updates.isNotEmpty()) {
                activity.runOnUiThread {
                    if (isDialogAlive()) {
                        for ((label, text) in updates) {
                            label.text = text
                        }
                        if (charSpec != null) updateCharPickerButtonUi()
                    }
                }
            }
            return writtenReadBack ?: fallbackValue
        }

        fun writeAndRefresh(targetAddr: Int, newValue: Long, triggerView: View? = null, refreshParty: Boolean = false) {
            triggerView?.isEnabled = false
            val submitted = runVmIo {
                val ok = runCatching {
                    EushullyBridge.nativeWriteGlobalInt(targetAddr, newValue)
                }.getOrDefault(false)
                val displayVal = if (ok) {
                    refreshAllLabelsOnIo(targetAddr, newValue, rescanParty = refreshParty) ?: newValue
                } else {
                    newValue
                }
                activity.runOnUiThread {
                    triggerView?.isEnabled = true
                    if (!activity.isFinishing && !activity.isDestroyed) {
                        Toast.makeText(
                            activity,
                            if (ok) "OK: $displayVal" else "Write failed",
                            Toast.LENGTH_SHORT
                        ).show()
                    }
                }
            }
            if (!submitted) triggerView?.isEnabled = true
        }

        fun addSectionHeader(title: String, topPadDp: Int) {
            val tv = TextView(ctx).apply {
                text = title
                textSize = 13.5f
                typeface = Typeface.DEFAULT_BOLD
                setTextColor(accent)
                setPadding(0, dp(topPadDp), 0, dp(6))
            }
            box.addView(tv)
        }

        fun addStatControlRow(
            binding: StatRowBinding,
            quickValues: LongArray,
            editDialogTitle: () -> String,
            isLevelRow: Boolean = false
        ) {
            val row = LinearLayout(ctx).apply {
                orientation = LinearLayout.HORIZONTAL
                setPadding(0, dp(5), 0, dp(11))
            }
            for (qv in quickValues) {
                val b = Button(ctx).apply {
                    text = qv.toString()
                    textSize = 12f
                    isAllCaps = false
                    UiKit.styleTonalAccentButton(this, accent)
                    setOnClickListener { view ->
                        writeAndRefresh(binding.addressFor(selectedCharId.get()), qv, view, refreshParty = isLevelRow)
                    }
                }
                row.addView(b, LinearLayout.LayoutParams(0, dp(38), 1f).apply { marginEnd = dp(5) })
            }
            val editBtn = Button(ctx).apply {
                text = "✎"
                textSize = 13f
                isAllCaps = false
                setPadding(0, 0, 0, 0)
                UiKit.styleTonalAccentButton(this, accent)
                contentDescription = tr("输入自定义数值", "カスタム値を入力", "Custom value")
                setOnClickListener {
                    val curId = selectedCharId.get()
                    showExactValueDialog(editDialogTitle(), binding.lastValue) { exact ->
                        writeAndRefresh(binding.addressFor(curId), exact, refreshParty = isLevelRow)
                    }
                }
            }
            row.addView(editBtn, LinearLayout.LayoutParams(dp(42), dp(38)))
            box.addView(binding.labelView)
            box.addView(row)
        }

        val onScannerPickAddress: (Int, Long) -> Unit = { addr, value ->
            activity.runOnUiThread {
                if (isDialogAlive()) {
                    addrInputRef?.setText("0x${addr.toString(16).uppercase(Locale.ROOT)}")
                    valInputRef?.setText(value.toString())
                }
            }
        }

        val onExternalWrite: () -> Unit = {
            if (!dialogDismissed.get() && (globalBindings.isNotEmpty() || charStatBindings.isNotEmpty())) {
                runVmIo { refreshAllLabelsOnIo() }
            }
        }

        // Top action row: Materials/Items modifier (19 inventory games) + Global Value Scanner (all 23 games)
        val topActionRow = LinearLayout(ctx).apply {
            orientation = LinearLayout.HORIZONTAL
            setPadding(0, 0, 0, dp(10))
        }
        if (itemSpec != null) {
            val itemBtn = compactButton(
                ctx,
                tr("材料 / 道具修改", "素材・アイテム改造", "Materials & Items"),
                accent,
                primary = true,
                textSizeSp = 13f,
                padHDp = 10
            ).apply {
                setOnClickListener { showItemModifierDialog(itemSpec, onExternalWrite) }
            }
            topActionRow.addView(itemBtn, LinearLayout.LayoutParams(0, dp(40), 1f).apply { marginEnd = dp(8) })
        }
        val scanTopBtn = compactButton(
            ctx,
            tr("数值搜索器", "数値検索", "Value Scanner"),
            accent,
            primary = itemSpec == null,
            textSizeSp = 13f,
            padHDp = 10
        ).apply {
            setOnClickListener { showGlobalScannerDialog(onScannerPickAddress, onExternalWrite) }
        }
        topActionRow.addView(scanTopBtn, LinearLayout.LayoutParams(0, dp(40), 1f))
        box.addView(topActionRow)

        if (globalPresets.isNotEmpty()) {
            if (charSpec != null) {
                addSectionHeader(tr("全局 / 队伍数值", "全体・パーティ", "Global & Party"), topPadDp = 0)
            }
            for (preset in globalPresets) {
                val addrHex = preset.address.toString(16).uppercase(Locale.ROOT)
                val prefix = "${preset.label(activity)}  [0x$addrHex]"
                val label = TextView(ctx).apply {
                    text = "$prefix = ..."
                    textSize = 13f
                    typeface = Typeface.DEFAULT_BOLD
                    setTextColor(ctx.getColor(R.color.ui_text_primary))
                }
                val binding = StatRowBinding(
                    labelPrefix = { prefix },
                    addressFor = { preset.address },
                    labelView = label
                )
                globalBindings.add(binding)
                addStatControlRow(binding, preset.quickValues, { preset.label(activity) })
            }
        }

        if (charSpec != null) {
            addSectionHeader(
                tr("队伍角色修改", "パーティ・キャラ改造", "Party / Character Modifier"),
                topPadDp = if (globalPresets.isNotEmpty()) 8 else 0
            )

            fun selectCharacter(newId: Int) {
                val clamped = newId.coerceIn(charSpec.minCharId, charSpec.maxCharId)
                userSelectedChar.set(true)
                selectedCharId.set(clamped)
                updateCharPickerButtonUi()
                for (binding in charStatBindings) {
                    binding.lastValue = Long.MIN_VALUE
                    binding.labelView.text = "${binding.labelPrefix(clamped)} = ..."
                }
                runVmIo { refreshAllLabelsOnIo() }
            }

            val selectorRow = LinearLayout(ctx).apply {
                orientation = LinearLayout.HORIZONTAL
                gravity = Gravity.CENTER_VERTICAL
                setPadding(0, dp(2), 0, dp(10))
            }
            val prevBtn = Button(ctx).apply {
                text = "◀"
                textSize = 13f
                isAllCaps = false
                setPadding(0, 0, 0, 0)
                UiKit.styleTonalAccentButton(this, accent)
                setOnClickListener {
                    val opts = liveOptions.get()
                    if (opts.isEmpty()) return@setOnClickListener
                    val idx = opts.indexOfFirst { it.id == selectedCharId.get() }
                    val prevIdx = if (idx <= 0) opts.lastIndex else idx - 1
                    selectCharacter(opts[prevIdx].id)
                }
            }
            val pickerBtn = Button(ctx).apply {
                textSize = 13f
                typeface = Typeface.DEFAULT_BOLD
                isAllCaps = false
                background = UiKit.accentButtonBackground(ctx, accent, 10f)
                setTextColor(UiKit.contrastOn(accent))
                setOnClickListener {
                    val opts = liveOptions.get()
                    if (opts.isEmpty()) return@setOnClickListener
                    val labels = opts.map { opt -> "${formatOptionLabel(opt)}  (#${opt.id})" }.toTypedArray()
                    val checked = opts.indexOfFirst { it.id == selectedCharId.get() }.coerceAtLeast(0)
                    showDialogSafely(
                        dialogBuilder()
                            .setTitle(tr("选择要修改的角色", "改造するキャラを選択", "Select Character"))
                            .setSingleChoiceItems(labels, checked) { pickerDlg, which ->
                                pickerDlg.dismiss()
                                if (which in opts.indices) selectCharacter(opts[which].id)
                            }
                            .setNegativeButton(R.string.cancel, null)
                    )
                }
            }
            charPickerButton = pickerBtn
            updateCharPickerButtonUi()

            val nextBtn = Button(ctx).apply {
                text = "▶"
                textSize = 13f
                isAllCaps = false
                setPadding(0, 0, 0, 0)
                UiKit.styleTonalAccentButton(this, accent)
                setOnClickListener {
                    val opts = liveOptions.get()
                    if (opts.isEmpty()) return@setOnClickListener
                    val idx = opts.indexOfFirst { it.id == selectedCharId.get() }
                    val nextIdx = if (idx < 0 || idx >= opts.lastIndex) 0 else idx + 1
                    selectCharacter(opts[nextIdx].id)
                }
            }
            val customIdBtn = Button(ctx).apply {
                text = "#ID"
                textSize = 11.5f
                isAllCaps = false
                setPadding(dp(4), 0, dp(4), 0)
                UiKit.styleTonalAccentButton(this, accent)
                setOnClickListener {
                    showExactValueDialog(
                        tr(
                            "输入角色编号 (${charSpec.minCharId}–${charSpec.maxCharId})",
                            "キャラID (${charSpec.minCharId}–${charSpec.maxCharId})",
                            "Character ID (${charSpec.minCharId}–${charSpec.maxCharId})"
                        ),
                        selectedCharId.get().toLong()
                    ) { entered ->
                        val clamped = entered.coerceIn(charSpec.minCharId.toLong(), charSpec.maxCharId.toLong()).toInt()
                        selectCharacter(clamped)
                    }
                }
            }
            selectorRow.addView(prevBtn, LinearLayout.LayoutParams(dp(40), dp(40)).apply { marginEnd = dp(5) })
            selectorRow.addView(pickerBtn, LinearLayout.LayoutParams(0, dp(40), 1f).apply { marginEnd = dp(5) })
            selectorRow.addView(nextBtn, LinearLayout.LayoutParams(dp(40), dp(40)).apply { marginEnd = dp(5) })
            selectorRow.addView(customIdBtn, LinearLayout.LayoutParams(dp(46), dp(40)))
            box.addView(selectorRow)

            for (stat in charSpec.stats) {
                val statName = stat.label(activity)
                val label = TextView(ctx).apply {
                    val initialAddr = stat.addressFor(selectedCharId.get()).toString(16).uppercase(Locale.ROOT)
                    text = "$statName  [0x$initialAddr] = ..."
                    textSize = 13f
                    typeface = Typeface.DEFAULT_BOLD
                    setTextColor(ctx.getColor(R.color.ui_text_primary))
                }
                val binding = StatRowBinding(
                    labelPrefix = { cid ->
                        val hex = stat.addressFor(cid).toString(16).uppercase(Locale.ROOT)
                        "$statName  [0x$hex]"
                    },
                    addressFor = { cid -> stat.addressFor(cid) },
                    labelView = label
                )
                charStatBindings.add(binding)
                val isLv = charSpec.levelBase != 0 && stat.baseAddress == charSpec.levelBase && stat.stride == 1
                addStatControlRow(
                    binding,
                    stat.quickValues,
                    {
                        val curId = selectedCharId.get()
                        val optName = liveOptions.get().firstOrNull { it.id == curId }?.displayName ?: "#$curId"
                        "$optName · $statName"
                    },
                    isLevelRow = isLv
                )
            }
        }

        val customHeaderRow = LinearLayout(ctx).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(0, dp(8), 0, dp(4))
        }
        val customTitle = TextView(ctx).apply {
            text = tr("自定义全局变量 (Hex/Dec 地址)", "カスタム変数 (Hex/Dec)", "Custom Global Variable (Hex/Dec)")
            typeface = Typeface.DEFAULT_BOLD
            textSize = 13.5f
            setTextColor(ctx.getColor(R.color.ui_text_primary))
        }
        val scanShortcutBtn = compactButton(
            ctx,
            tr("搜索地址", "アドレス検索", "Scan Addr"),
            accent,
            primary = false,
            textSizeSp = 11.5f,
            padHDp = 10
        ).apply {
            setOnClickListener { showGlobalScannerDialog(onScannerPickAddress, onExternalWrite) }
        }
        customHeaderRow.addView(
            customTitle,
            LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f).apply { marginEnd = dp(8) }
        )
        customHeaderRow.addView(scanShortcutBtn, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(32)))
        val addrInput = EditText(ctx).apply {
            hint = "0x8B48F"
            inputType = InputType.TYPE_CLASS_TEXT
            setTextColor(ctx.getColor(R.color.ui_text_primary))
        }
        val valInput = EditText(ctx).apply {
            hint = tr("数值 (整数)", "値 (整数)", "Value (integer)")
            inputType = InputType.TYPE_CLASS_NUMBER or InputType.TYPE_NUMBER_FLAG_SIGNED
            setTextColor(ctx.getColor(R.color.ui_text_primary))
        }
        addrInputRef = addrInput
        valInputRef = valInput
        val btnRow = LinearLayout(ctx).apply {
            orientation = LinearLayout.HORIZONTAL
            setPadding(0, dp(6), 0, 0)
        }
        val btnRead = Button(ctx).apply {
            text = tr("读取", "読込", "Read")
            isAllCaps = false
            UiKit.styleTonalAccentButton(this, accent)
            setOnClickListener { view ->
                val addr = parseAddr(addrInput.text.toString()) ?: return@setOnClickListener
                view.isEnabled = false
                val submitted = runVmIo {
                    val v = runCatching { EushullyBridge.nativeReadGlobalInt(addr) }.getOrDefault(Long.MIN_VALUE)
                    activity.runOnUiThread {
                        view.isEnabled = true
                        if (isDialogAlive() && v != Long.MIN_VALUE) {
                            valInput.setText(v.toString())
                        }
                    }
                }
                if (!submitted) view.isEnabled = true
            }
        }
        val btnWrite = Button(ctx).apply {
            text = tr("写入", "書込", "Write")
            isAllCaps = false
            background = UiKit.accentButtonBackground(ctx, accent, 12f)
            setTextColor(UiKit.contrastOn(accent))
            setOnClickListener { view ->
                val addr = parseAddr(addrInput.text.toString()) ?: return@setOnClickListener
                val v = valInput.text.toString().trim().toLongOrNull() ?: return@setOnClickListener
                writeAndRefresh(addr, v, view, refreshParty = charSpec != null)
            }
        }
        btnRow.addView(btnRead, LinearLayout.LayoutParams(0, dp(40), 1f).apply { marginEnd = dp(8) })
        btnRow.addView(btnWrite, LinearLayout.LayoutParams(0, dp(40), 1f))

        box.addView(customHeaderRow)
        box.addView(addrInput)
        box.addView(valInput)
        box.addView(btnRow)

        val dlg = showDialogSafely(
            dialogBuilder()
                .setTitle(R.string.ingame_modifier)
                .setView(scroll)
                .setPositiveButton(R.string.ok, null)
        ) ?: return
        dialogRef = dlg
        dlg.setOnDismissListener { dialogDismissed.set(true) }

        if (globalBindings.isNotEmpty() || charStatBindings.isNotEmpty()) {
            runVmIo {
                if (charSpec != null) {
                    val scanned = scanPartyOptionsOnIo()
                    if (scanned.isNotEmpty()) {
                        liveOptions.set(scanned)
                        if (!userSelectedChar.get()) {
                            selectedCharId.set(scanned.first().id)
                        }
                    }
                }
                refreshAllLabelsOnIo()
            }
        }
    }

    private enum class ItemFilterTab {
        MATERIAL,
        CONSUMABLE,
        EQUIPMENT,
        ALL
    }

    private data class LiveItemEntry(
        val id: Int,
        val name: String,
        val cat: Int,
        val aux: Int,
        val aux2: Int,
        val bucket: ItemBucket,
        val cap: Int,
        val stock: Long,
        val weaponDeckCount: Int = 0,
        val actionDeckCount: Int = 0
    )

    private data class BankSnapshot(
        val bank: ItemBankSpec,
        val faction: Int,
        val effStockBase: Int,
        val items: List<LiveItemEntry>,
        val warehouseFreeSlots: Int = 0,
        val warehouseTotalSlots: Int = 0,
        val weaponDeckFree: Int = 0,
        val actionDeckFree: Int = 0,
        val deckTotalSlots: Int = 0,
        val loadFailed: Boolean = false
    )

    private fun compactButton(
        ctx: Context,
        label: String,
        accent: Int,
        primary: Boolean = false,
        textSizeSp: Float = 12f,
        padHDp: Int = 8
    ): Button = Button(ctx).apply {
        text = label
        textSize = textSizeSp
        isAllCaps = false
        maxLines = 1
        ellipsize = TextUtils.TruncateAt.END
        minWidth = 0
        minimumWidth = 0
        minHeight = 0
        minimumHeight = 0
        setPadding(dp(padHDp), dp(4), dp(padHDp), dp(4))
        if (primary) {
            typeface = Typeface.DEFAULT_BOLD
            background = UiKit.accentButtonBackground(ctx, accent, 10f)
            setTextColor(UiKit.contrastOn(accent))
        } else {
            UiKit.styleTonalAccentButton(this, accent)
        }
    }

    private fun styleFilterChip(btn: Button, selected: Boolean, accent: Int, enabled: Boolean = true) {
        btn.isEnabled = enabled
        if (selected && enabled) {
            btn.typeface = Typeface.DEFAULT_BOLD
            btn.background = UiKit.accentButtonBackground(btn.context, accent, 16f)
            btn.setTextColor(UiKit.contrastOn(accent))
        } else {
            btn.typeface = Typeface.DEFAULT
            UiKit.styleTonalAccentButton(btn, accent)
        }
    }

    private fun formatHexAddr(addr: Int): String {
        val raw = addr.toString(16).uppercase(Locale.ROOT)
        return "0x" + if (raw.length < 6) raw.padStart(6, '0') else raw
    }

    private fun readGlobalIntBatchSafe(addrs: IntArray): LongArray? {
        if (addrs.isEmpty()) return LongArray(0)
        if (addrs.size <= MAX_JNI_BATCH) {
            return runCatching { EushullyBridge.nativeReadGlobalIntBatch(addrs) }.getOrNull()
        }
        val out = LongArray(addrs.size)
        var offset = 0
        while (offset < addrs.size) {
            val len = minOf(MAX_JNI_BATCH, addrs.size - offset)
            val slice = addrs.copyOfRange(offset, offset + len)
            val res = runCatching { EushullyBridge.nativeReadGlobalIntBatch(slice) }.getOrNull() ?: return null
            if (res.size < len) return null
            System.arraycopy(res, 0, out, offset, len)
            offset += len
        }
        return out
    }

    private fun writeGlobalIntBatchSafe(addrs: IntArray, values: LongArray): Int {
        val n = minOf(addrs.size, values.size)
        if (n <= 0) return 0
        if (n <= MAX_JNI_BATCH) {
            return runCatching { EushullyBridge.nativeWriteGlobalIntBatch(addrs, values) }.getOrDefault(-1)
        }
        var totalWritten = 0
        var offset = 0
        while (offset < n) {
            val len = minOf(MAX_JNI_BATCH, n - offset)
            val aSlice = addrs.copyOfRange(offset, offset + len)
            val vSlice = values.copyOfRange(offset, offset + len)
            val w = runCatching { EushullyBridge.nativeWriteGlobalIntBatch(aSlice, vSlice) }.getOrDefault(-1)
            if (w < 0) return if (totalWritten > 0) totalWritten else -1
            totalWritten += w
            offset += len
        }
        return totalWritten
    }

    private fun resolveFactionOnIo(bank: ItemBankSpec): Int {
        if (bank.factionAddr < 0) return 0
        val raw = runCatching { EushullyBridge.nativeReadGlobalInt(bank.factionAddr) }.getOrDefault(Long.MIN_VALUE)
        return if (raw in 1L..99L) raw.toInt() else bank.defaultFaction
    }

    private fun effectiveStockBase(bank: ItemBankSpec, faction: Int): Int = when (bank.storageMode) {
        ItemStorageMode.FACTION_2D,
        ItemStorageMode.RESOURCES_7,
        ItemStorageMode.CARD_DECK_UNLOCK -> bank.stockBase + faction * bank.factionStride
        else -> bank.stockBase
    }

    private fun parseItemsJson(
        bank: ItemBankSpec,
        json: String,
        overrideStock: Map<Int, Int>? = null,
        weaponCounts: Map<Int, Int>? = null,
        actionCounts: Map<Int, Int>? = null
    ): List<LiveItemEntry> {
        val arr = runCatching { JSONArray(json) }.getOrNull() ?: return emptyList()
        val out = ArrayList<LiveItemEntry>(arr.length())
        for (i in 0 until arr.length()) {
            val row = arr.optJSONArray(i) ?: continue
            if (row.length() < 6) continue
            val id = row.optInt(0, -1)
            val name = row.optString(1, "").trim()
            if (id < bank.minId || id > bank.maxId || name.isEmpty()) continue
            val cat = row.optLong(2, 0L).toInt()
            val aux = row.optLong(3, 0L).toInt()
            val aux2 = row.optLong(4, 0L).toInt()
            val bucket = bank.classify(id, cat, aux, aux2)
            if (bucket == ItemBucket.EXCLUDE) continue
            val cap = bank.capForItem(id, cat, aux, aux2).coerceAtLeast(1)
            val stock = overrideStock?.get(id)?.toLong() ?: row.optLong(5, 0L)
            out.add(
                LiveItemEntry(
                    id = id,
                    name = name,
                    cat = cat,
                    aux = aux,
                    aux2 = aux2,
                    bucket = bucket,
                    cap = cap,
                    stock = stock,
                    weaponDeckCount = weaponCounts?.get(id) ?: 0,
                    actionDeckCount = actionCounts?.get(id) ?: 0
                )
            )
        }
        return out
    }

    private fun loadBankSnapshotOnIo(bank: ItemBankSpec): BankSnapshot {
        val faction = resolveFactionOnIo(bank)
        val effStockBase = effectiveStockBase(bank, faction)

        return when (bank.storageMode) {
            ItemStorageMode.RESOURCES_7 -> {
                val entries = bank.fixedEntries
                val addrs = IntArray(entries.size) { effStockBase + entries[it].id }
                val vals = readGlobalIntBatchSafe(addrs)
                if (vals == null) {
                    BankSnapshot(bank, faction, effStockBase, emptyList(), loadFailed = true)
                } else {
                    val items = entries.mapIndexed { idx, entry ->
                        val bucket = bank.classify(entry.id, 0, 0, 0)
                        val cap = bank.capForItem(entry.id, 0, 0, 0).coerceAtLeast(1)
                        LiveItemEntry(
                            id = entry.id,
                            name = entry.name(activity),
                            cat = 0,
                            aux = 0,
                            aux2 = 0,
                            bucket = bucket,
                            cap = cap,
                            stock = vals.getOrElse(idx) { 0L }
                        )
                    }.filter { it.bucket != ItemBucket.EXCLUDE }
                    BankSnapshot(bank, faction, effStockBase, items)
                }
            }

            ItemStorageMode.SLOT_WAREHOUSE -> {
                val json = runCatching {
                    EushullyBridge.nativeQueryItemsJson(
                        bank.nameBase, bank.nameStride, bank.nameOffset,
                        -1, bank.catBase, bank.auxBase, bank.aux2Base,
                        bank.minId, bank.maxId
                    )
                }.getOrNull()
                val slotAddrs = IntArray(bank.slotCount) { bank.stockBase + it }
                val slotVals = readGlobalIntBatchSafe(slotAddrs)
                if (json == null || slotVals == null) {
                    BankSnapshot(
                        bank, faction, effStockBase, emptyList(),
                        warehouseFreeSlots = 0,
                        warehouseTotalSlots = bank.slotCount,
                        loadFailed = true
                    )
                } else {
                    val countById = HashMap<Int, Int>()
                    var freeSlots = 0
                    for (v in slotVals) {
                        val iid = v.toInt()
                        if (iid == 0) {
                            freeSlots++
                        } else if (iid > 0) {
                            countById[iid] = (countById[iid] ?: 0) + 1
                        }
                    }
                    val items = parseItemsJson(bank, json, overrideStock = countById)
                    BankSnapshot(
                        bank = bank,
                        faction = faction,
                        effStockBase = effStockBase,
                        items = items,
                        warehouseFreeSlots = freeSlots,
                        warehouseTotalSlots = bank.slotCount
                    )
                }
            }

            ItemStorageMode.CARD_DECK_UNLOCK -> {
                val json = runCatching {
                    EushullyBridge.nativeQueryItemsJson(
                        bank.nameBase, bank.nameStride, bank.nameOffset,
                        effStockBase, bank.catBase, bank.auxBase, bank.aux2Base,
                        bank.minId, bank.maxId
                    )
                }.getOrNull()
                val deckCount = bank.deckSlotCount.coerceAtLeast(0)
                val hasWpn = bank.weaponDeckBase >= 0 && deckCount > 0
                val hasAct = bank.actionDeckBase >= 0 && deckCount > 0
                val totalDeckAddrs = (if (hasWpn) deckCount else 0) + (if (hasAct) deckCount else 0)
                val weaponCounts = HashMap<Int, Int>()
                val actionCounts = HashMap<Int, Int>()
                var weaponFree = 0
                var actionFree = 0
                if (totalDeckAddrs > 0) {
                    val deckAddrs = IntArray(totalDeckAddrs)
                    var pos = 0
                    if (hasWpn) {
                        for (i in 0 until deckCount) deckAddrs[pos++] = bank.weaponDeckBase + i
                    }
                    if (hasAct) {
                        for (i in 0 until deckCount) deckAddrs[pos++] = bank.actionDeckBase + i
                    }
                    val deckVals = readGlobalIntBatchSafe(deckAddrs)
                    if (deckVals != null) {
                        var cursor = 0
                        if (hasWpn) {
                            for (i in 0 until deckCount) {
                                val cid = deckVals.getOrElse(cursor++) { 0L }.toInt()
                                if (cid == 0) weaponFree++ else if (cid > 0) weaponCounts[cid] = (weaponCounts[cid] ?: 0) + 1
                            }
                        }
                        if (hasAct) {
                            for (i in 0 until deckCount) {
                                val cid = deckVals.getOrElse(cursor++) { 0L }.toInt()
                                if (cid == 0) actionFree++ else if (cid > 0) actionCounts[cid] = (actionCounts[cid] ?: 0) + 1
                            }
                        }
                    }
                }
                if (json == null) {
                    BankSnapshot(
                        bank, faction, effStockBase, emptyList(),
                        weaponDeckFree = weaponFree,
                        actionDeckFree = actionFree,
                        deckTotalSlots = deckCount,
                        loadFailed = true
                    )
                } else {
                    val items = parseItemsJson(bank, json, weaponCounts = weaponCounts, actionCounts = actionCounts)
                    BankSnapshot(
                        bank = bank,
                        faction = faction,
                        effStockBase = effStockBase,
                        items = items,
                        weaponDeckFree = weaponFree,
                        actionDeckFree = actionFree,
                        deckTotalSlots = deckCount
                    )
                }
            }

            ItemStorageMode.DIRECT_1D,
            ItemStorageMode.FACTION_2D -> {
                val json = runCatching {
                    EushullyBridge.nativeQueryItemsJson(
                        bank.nameBase, bank.nameStride, bank.nameOffset,
                        effStockBase, bank.catBase, bank.auxBase, bank.aux2Base,
                        bank.minId, bank.maxId
                    )
                }.getOrNull()
                if (json == null) {
                    BankSnapshot(bank, faction, effStockBase, emptyList(), loadFailed = true)
                } else {
                    BankSnapshot(bank, faction, effStockBase, parseItemsJson(bank, json))
                }
            }
        }
    }

    private fun showItemModifierDialog(
        itemSpec: GameItemModifierSpec,
        onModified: (() -> Unit)? = null
    ) {
        if (activity.isFinishing || activity.isDestroyed) return
        if (itemSpec.banks.isEmpty()) return
        val ctx = themedContext()
        val accent = gameAccent()

        val scroll = ScrollView(ctx)
        val box = LinearLayout(ctx).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(14), dp(8), dp(14), dp(10))
        }
        scroll.addView(box)

        val dialogDismissed = AtomicBoolean(false)
        val writeBusy = AtomicBoolean(false)
        val loadGen = AtomicInteger(0)
        var dialogRef: AlertDialog? = null

        var selectedBankIdx = 0
        var activeFilter = ItemFilterTab.MATERIAL
        var userPickedFilter = false
        var currentSnapshot: BankSnapshot? = null

        fun isDialogAlive(): Boolean =
            !dialogDismissed.get() && !activity.isFinishing && !activity.isDestroyed && dialogRef?.isShowing == true

        fun toast(msg: String) {
            if (!activity.isFinishing && !activity.isDestroyed) {
                Toast.makeText(activity, msg, Toast.LENGTH_SHORT).show()
            }
        }

        // 1. Multi-bank switcher chips (when banks.size > 1)
        val bankButtons = ArrayList<Button>(itemSpec.banks.size)
        if (itemSpec.banks.size > 1) {
            val bankScroll = HorizontalScrollView(ctx).apply {
                isHorizontalScrollBarEnabled = false
                setPadding(0, 0, 0, dp(6))
            }
            val bankRow = LinearLayout(ctx).apply {
                orientation = LinearLayout.HORIZONTAL
            }
            bankScroll.addView(bankRow)
            for ((idx, bank) in itemSpec.banks.withIndex()) {
                val btn = compactButton(ctx, bank.label(activity), accent, primary = idx == 0, textSizeSp = 12f, padHDp = 12)
                bankButtons.add(btn)
                bankRow.addView(btn, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(34)).apply {
                    if (idx > 0) marginStart = dp(6)
                })
            }
            box.addView(bankScroll)
        }

        // 2. Category filter chips
        val filterScroll = HorizontalScrollView(ctx).apply {
            isHorizontalScrollBarEnabled = false
            setPadding(0, 0, 0, dp(6))
        }
        val filterRow = LinearLayout(ctx).apply {
            orientation = LinearLayout.HORIZONTAL
        }
        filterScroll.addView(filterRow)
        val filterOrder = listOf(
            ItemFilterTab.MATERIAL,
            ItemFilterTab.CONSUMABLE,
            ItemFilterTab.EQUIPMENT,
            ItemFilterTab.ALL
        )
        val filterButtons = LinkedHashMap<ItemFilterTab, Button>(4)
        for ((idx, tab) in filterOrder.withIndex()) {
            val baseLabel = when (tab) {
                ItemFilterTab.MATERIAL -> tr("材料", "素材", "Materials")
                ItemFilterTab.CONSUMABLE -> tr("消耗", "消費", "Consumables")
                ItemFilterTab.EQUIPMENT -> tr("装备", "装備", "Equipment")
                ItemFilterTab.ALL -> tr("全部", "すべて", "All")
            }
            val btn = compactButton(ctx, baseLabel, accent, primary = tab == activeFilter, textSizeSp = 11.5f, padHDp = 10)
            filterButtons[tab] = btn
            filterRow.addView(btn, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(32)).apply {
                if (idx > 0) marginStart = dp(6)
            })
        }
        box.addView(filterScroll)

        // 3. One-tap bulk action row (rebuilt per active snapshot)
        val bulkRow = LinearLayout(ctx).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(0, 0, 0, dp(6))
        }
        box.addView(bulkRow)

        // 4. Live search row
        val searchRow = LinearLayout(ctx).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(0, 0, 0, dp(4))
        }
        val searchInput = EditText(ctx).apply {
            hint = tr("搜索道具名称或 #ID…", "アイテム名または #ID で検索…", "Search by name or #ID…")
            isSingleLine = true
            textSize = 13.5f
            setTextColor(ctx.getColor(R.color.ui_text_primary))
            setHintTextColor(ctx.getColor(R.color.ui_text_tertiary))
        }
        val clearSearchBtn = compactButton(ctx, "✕", accent, primary = false, textSizeSp = 12f, padHDp = 8).apply {
            visibility = View.GONE
            setOnClickListener { searchInput.setText("") }
        }
        searchRow.addView(searchInput, LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f))
        searchRow.addView(clearSearchBtn, LinearLayout.LayoutParams(dp(34), dp(34)).apply { marginStart = dp(6) })
        box.addView(searchRow)

        // 5. Status line
        val statusTv = TextView(ctx).apply {
            text = tr("正在读取道具表…", "アイテム情報を読み込み中…", "Loading items…")
            textSize = 11.5f
            setTextColor(ctx.getColor(R.color.ui_text_secondary))
            setPadding(0, dp(2), 0, dp(6))
        }
        box.addView(statusTv)

        // 6. Scrollable list container (capped at MAX_ITEM_ROWS = 120 rendered rows)
        val listContainer = LinearLayout(ctx).apply {
            orientation = LinearLayout.VERTICAL
        }
        box.addView(listContainer)

        lateinit var renderFilteredList: () -> Unit
        lateinit var reloadActiveBank: (Boolean) -> Unit

        class DirectItemRowBinding(
            var item: LiveItemEntry,
            val metaTv: TextView,
            val accentText: Int,
            val secondaryText: Int
        )

        val directRowBindings = HashMap<Int, DirectItemRowBinding>()

        fun formatDirectMeta(entry: LiveItemEntry): String {
            val sb = StringBuilder("#${entry.id}  ·  ${entry.stock} / ${entry.cap}")
            if (entry.bucket == ItemBucket.KEY) sb.append("  [").append(tr("重要", "重要", "KEY")).append("]")
            return sb.toString()
        }

        fun updateBankChipStyles() {
            for ((idx, btn) in bankButtons.withIndex()) {
                styleFilterChip(btn, selected = idx == selectedBankIdx, accent = accent, enabled = true)
            }
        }

        fun updateFilterChipLabelsAndStyles(snap: BankSnapshot?) {
            val items = snap?.items.orEmpty()
            val matCnt = items.count { it.bucket == ItemBucket.MATERIAL }
            val conCnt = items.count { it.bucket == ItemBucket.CONSUMABLE }
            val eqCnt = items.count { it.bucket == ItemBucket.EQUIPMENT }
            val allCnt = items.size

            val counts = mapOf(
                ItemFilterTab.MATERIAL to matCnt,
                ItemFilterTab.CONSUMABLE to conCnt,
                ItemFilterTab.EQUIPMENT to eqCnt,
                ItemFilterTab.ALL to allCnt
            )
            for (tab in filterOrder) {
                val btn = filterButtons[tab] ?: continue
                val cnt = counts[tab] ?: 0
                val base = when (tab) {
                    ItemFilterTab.MATERIAL -> tr("材料", "素材", "Materials")
                    ItemFilterTab.CONSUMABLE -> tr("消耗", "消費", "Consumables")
                    ItemFilterTab.EQUIPMENT -> tr("装备", "装備", "Equipment")
                    ItemFilterTab.ALL -> tr("全部", "すべて", "All")
                }
                btn.text = if (snap != null) "$base ($cnt)" else base
                val enabled = tab == ItemFilterTab.ALL || cnt > 0
                styleFilterChip(btn, selected = tab == activeFilter, accent = accent, enabled = enabled)
            }
        }

        fun runBulkDirectMax(snap: BankSnapshot, targetBucket: ItemBucket, triggerView: View) {
            if (targetBucket == ItemBucket.KEY || targetBucket == ItemBucket.EXCLUDE) return
            val targets = snap.items.filter { it.bucket == targetBucket }
            if (targets.isEmpty()) return
            if (!writeBusy.compareAndSet(false, true)) return
            triggerView.isEnabled = false
            val bank = snap.bank
            val gen = loadGen.get()
            val submitted = runVmIo {
                val faction = resolveFactionOnIo(bank)
                val effStockBase = effectiveStockBase(bank, faction)
                val multiplier = 1 +
                    (if (bank.obtainedBase >= 0) 1 else 0) +
                    (if (bank.bookBase >= 0) 1 else 0)
                val addrs = IntArray(targets.size * multiplier)
                val vals = LongArray(targets.size * multiplier)
                var pos = 0
                for (item in targets) {
                    addrs[pos] = effStockBase + item.id
                    vals[pos] = item.cap.toLong()
                    pos++
                    if (bank.obtainedBase >= 0) {
                        addrs[pos] = bank.obtainedBase + item.id
                        vals[pos] = 1L
                        pos++
                    }
                    if (bank.bookBase >= 0) {
                        addrs[pos] = bank.bookBase + item.id
                        vals[pos] = 1L
                        pos++
                    }
                }
                val written = writeGlobalIntBatchSafe(addrs, vals)
                val refreshed = if (written >= 0 && !dialogDismissed.get()) loadBankSnapshotOnIo(bank) else null
                activity.runOnUiThread {
                    writeBusy.set(false)
                    triggerView.isEnabled = true
                    if (written >= 0) {
                        onModified?.invoke()
                        if (isDialogAlive() && gen == loadGen.get() && refreshed != null) {
                            currentSnapshot = refreshed
                            updateFilterChipLabelsAndStyles(refreshed)
                            renderFilteredList()
                        }
                        val msg = if (targetBucket == ItemBucket.MATERIAL) {
                            tr("已将 ${targets.size} 种材料设为满额", "${targets.size} 種の素材を最大にしました", "Maxed ${targets.size} materials")
                        } else {
                            tr("已将 ${targets.size} 种消耗品设为满额", "${targets.size} 種の消費アイテムを最大にしました", "Maxed ${targets.size} consumables")
                        }
                        toast(msg)
                    } else {
                        toast(tr("批量写入失败", "一括書込に失敗しました", "Batch write failed"))
                    }
                }
            }
            if (!submitted) {
                writeBusy.set(false)
                triggerView.isEnabled = true
            }
        }

        fun runSingleDirectWrite(bank: ItemBankSpec, item: LiveItemEntry, newValue: Long, triggerView: View? = null) {
            if (!writeBusy.compareAndSet(false, true)) return
            triggerView?.isEnabled = false
            val gen = loadGen.get()
            val submitted = runVmIo {
                val faction = resolveFactionOnIo(bank)
                val effStockBase = effectiveStockBase(bank, faction)
                val markFlags = newValue > 0L
                val count = 1 +
                    (if (markFlags && bank.obtainedBase >= 0) 1 else 0) +
                    (if (markFlags && bank.bookBase >= 0) 1 else 0)
                val addrs = IntArray(count)
                val vals = LongArray(count)
                var pos = 0
                addrs[pos] = effStockBase + item.id
                vals[pos] = newValue
                pos++
                if (markFlags && bank.obtainedBase >= 0) {
                    addrs[pos] = bank.obtainedBase + item.id
                    vals[pos] = 1L
                    pos++
                }
                if (markFlags && bank.bookBase >= 0) {
                    addrs[pos] = bank.bookBase + item.id
                    vals[pos] = 1L
                }
                val written = writeGlobalIntBatchSafe(addrs, vals)
                val readBack = if (written >= 0 && !dialogDismissed.get()) {
                    val rb = runCatching { EushullyBridge.nativeReadGlobalInt(effStockBase + item.id) }
                        .getOrDefault(Long.MIN_VALUE)
                    if (rb != Long.MIN_VALUE) rb else newValue
                } else {
                    newValue
                }
                activity.runOnUiThread {
                    writeBusy.set(false)
                    triggerView?.isEnabled = true
                    if (written >= 0) {
                        onModified?.invoke()
                        if (isDialogAlive() && gen == loadGen.get()) {
                            val snap = currentSnapshot
                            if (snap != null && snap.bank === bank && snap.faction == faction) {
                                val updatedItem = item.copy(stock = readBack)
                                val updatedItems = snap.items.map {
                                    if (it.id == item.id) updatedItem else it
                                }
                                currentSnapshot = snap.copy(items = updatedItems)
                                directRowBindings[item.id]?.let { binding ->
                                    binding.item = updatedItem
                                    binding.metaTv.text = formatDirectMeta(updatedItem)
                                    binding.metaTv.setTextColor(
                                        if (updatedItem.stock > 0L) binding.accentText else binding.secondaryText
                                    )
                                }
                            } else {
                                reloadActiveBank(true)
                            }
                        }
                        toast("${item.name} → $newValue")
                    } else {
                        toast(tr("写入失败", "書込に失敗しました", "Write failed"))
                    }
                }
            }
            if (!submitted) {
                writeBusy.set(false)
                triggerView?.isEnabled = true
            }
        }

        fun runWarehouseAddSingle(bank: ItemBankSpec, item: LiveItemEntry, addCount: Int, triggerView: View) {
            if (addCount <= 0) return
            if (!writeBusy.compareAndSet(false, true)) return
            triggerView.isEnabled = false
            val gen = loadGen.get()
            val submitted = runVmIo {
                val slotAddrs = IntArray(bank.slotCount) { bank.stockBase + it }
                val slotVals = readGlobalIntBatchSafe(slotAddrs)
                if (slotVals == null) {
                    activity.runOnUiThread {
                        writeBusy.set(false)
                        triggerView.isEnabled = true
                        toast(tr("读取仓库失败", "倉庫の読込に失敗しました", "Failed to read warehouse"))
                    }
                    return@runVmIo
                }
                val emptySlots = ArrayList<Int>(addCount)
                for (s in slotVals.indices) {
                    if (slotVals[s] == 0L) {
                        emptySlots.add(s)
                        if (emptySlots.size >= addCount) break
                    }
                }
                if (emptySlots.isEmpty()) {
                    activity.runOnUiThread {
                        writeBusy.set(false)
                        triggerView.isEnabled = true
                        toast(tr("仓库已满，无空位可写入", "倉庫に空きスロットがありません", "Warehouse is full"))
                    }
                    return@runVmIo
                }
                val defaultDur = if (bank.defaultDurBase >= 0) {
                    val d = runCatching { EushullyBridge.nativeReadGlobalInt(bank.defaultDurBase + item.id * 6 + 5) }
                        .getOrDefault(Long.MIN_VALUE)
                    if (d == Long.MIN_VALUE) 0L else d
                } else 0L

                val perSlot = 1 +
                    (if (bank.slotRankBase >= 0) 1 else 0) +
                    (if (bank.slotFlagBase >= 0) 1 else 0) +
                    (if (bank.slotDurBase >= 0) 1 else 0)
                val extraObt = if (bank.obtainedBase >= 0) 1 else 0
                val addrs = IntArray(emptySlots.size * perSlot + extraObt)
                val vals = LongArray(addrs.size)
                var pos = 0
                for (slotIdx in emptySlots) {
                    addrs[pos] = bank.stockBase + slotIdx
                    vals[pos] = item.id.toLong()
                    pos++
                    if (bank.slotRankBase >= 0) {
                        addrs[pos] = bank.slotRankBase + slotIdx
                        vals[pos] = 5L
                        pos++
                    }
                    if (bank.slotFlagBase >= 0) {
                        addrs[pos] = bank.slotFlagBase + slotIdx
                        vals[pos] = 0L
                        pos++
                    }
                    if (bank.slotDurBase >= 0) {
                        addrs[pos] = bank.slotDurBase + slotIdx
                        vals[pos] = defaultDur
                        pos++
                    }
                }
                if (bank.obtainedBase >= 0) {
                    addrs[pos] = bank.obtainedBase + item.id * 6 + 5
                    vals[pos] = 1L
                }
                val written = writeGlobalIntBatchSafe(addrs, vals)
                val refreshed = if (written >= 0 && !dialogDismissed.get()) loadBankSnapshotOnIo(bank) else null
                activity.runOnUiThread {
                    writeBusy.set(false)
                    triggerView.isEnabled = true
                    if (written >= 0) {
                        onModified?.invoke()
                        if (isDialogAlive() && gen == loadGen.get() && refreshed != null) {
                            currentSnapshot = refreshed
                            updateFilterChipLabelsAndStyles(refreshed)
                            renderFilteredList()
                        }
                        toast(
                            tr(
                                "已加入 ${emptySlots.size} 个 ${item.name} (Rank 5)",
                                "${item.name} (Rank 5) を ${emptySlots.size} 個追加しました",
                                "Added ${emptySlots.size} × ${item.name} (Rank 5)"
                            )
                        )
                    } else {
                        toast(tr("写入失败", "書込に失敗しました", "Write failed"))
                    }
                }
            }
            if (!submitted) {
                writeBusy.set(false)
                triggerView.isEnabled = true
            }
        }

        fun runWarehouseBulkMaterials(snap: BankSnapshot, triggerView: View) {
            val materials = snap.items.filter { it.bucket == ItemBucket.MATERIAL }
            if (materials.isEmpty()) return
            if (!writeBusy.compareAndSet(false, true)) return
            triggerView.isEnabled = false
            val bank = snap.bank
            val gen = loadGen.get()
            val submitted = runVmIo {
                val slotAddrs = IntArray(bank.slotCount) { bank.stockBase + it }
                val slotVals = readGlobalIntBatchSafe(slotAddrs)
                if (slotVals == null) {
                    activity.runOnUiThread {
                        writeBusy.set(false)
                        triggerView.isEnabled = true
                        toast(tr("读取仓库失败", "倉庫の読込に失敗しました", "Failed to read warehouse"))
                    }
                    return@runVmIo
                }
                val emptySlots = ArrayList<Int>()
                val liveCounts = HashMap<Int, Int>()
                for (s in slotVals.indices) {
                    val iid = slotVals[s].toInt()
                    if (iid == 0) {
                        emptySlots.add(s)
                    } else if (iid > 0) {
                        liveCounts[iid] = (liveCounts[iid] ?: 0) + 1
                    }
                }
                val usableSlots = (emptySlots.size - WAREHOUSE_SAFETY_FREE_SLOTS).coerceAtLeast(0)
                if (usableSlots <= 0) {
                    activity.runOnUiThread {
                        writeBusy.set(false)
                        triggerView.isEnabled = true
                        toast(
                            tr(
                                "仓库空位仅剩 ${emptySlots.size}/${bank.slotCount}，已安全停止",
                                "倉庫の空きが ${emptySlots.size}/${bank.slotCount} のため安全に中止しました",
                                "Only ${emptySlots.size}/${bank.slotCount} free slots left; stopped safely"
                            )
                        )
                    }
                    return@runVmIo
                }
                // Prioritize materials with lowest current count (0 first), never overwriting occupied slots
                val ordered = materials.sortedWith(compareBy<LiveItemEntry>({ liveCounts[it.id] ?: 0 }, { it.id }))
                val selected = ordered.take(usableSlots)
                val durVals = if (bank.defaultDurBase >= 0) {
                    val durAddrs = IntArray(selected.size) { bank.defaultDurBase + selected[it].id * 6 + 5 }
                    readGlobalIntBatchSafe(durAddrs)
                } else null

                val perItem = 1 +
                    (if (bank.slotRankBase >= 0) 1 else 0) +
                    (if (bank.slotFlagBase >= 0) 1 else 0) +
                    (if (bank.slotDurBase >= 0) 1 else 0) +
                    (if (bank.obtainedBase >= 0) 1 else 0)
                val addrs = IntArray(selected.size * perItem)
                val vals = LongArray(addrs.size)
                var pos = 0
                for ((idx, item) in selected.withIndex()) {
                    val slotIdx = emptySlots[idx]
                    val dur = durVals?.getOrElse(idx) { 0L } ?: 0L
                    addrs[pos] = bank.stockBase + slotIdx
                    vals[pos] = item.id.toLong()
                    pos++
                    if (bank.slotRankBase >= 0) {
                        addrs[pos] = bank.slotRankBase + slotIdx
                        vals[pos] = 5L
                        pos++
                    }
                    if (bank.slotFlagBase >= 0) {
                        addrs[pos] = bank.slotFlagBase + slotIdx
                        vals[pos] = 0L
                        pos++
                    }
                    if (bank.slotDurBase >= 0) {
                        addrs[pos] = bank.slotDurBase + slotIdx
                        vals[pos] = dur
                        pos++
                    }
                    if (bank.obtainedBase >= 0) {
                        addrs[pos] = bank.obtainedBase + item.id * 6 + 5
                        vals[pos] = 1L
                        pos++
                    }
                }
                val written = writeGlobalIntBatchSafe(addrs, vals)
                val refreshed = if (written >= 0 && !dialogDismissed.get()) loadBankSnapshotOnIo(bank) else null
                activity.runOnUiThread {
                    writeBusy.set(false)
                    triggerView.isEnabled = true
                    if (written >= 0) {
                        onModified?.invoke()
                        if (isDialogAlive() && gen == loadGen.get() && refreshed != null) {
                            currentSnapshot = refreshed
                            updateFilterChipLabelsAndStyles(refreshed)
                            renderFilteredList()
                        }
                        val remainFree = (emptySlots.size - selected.size).coerceAtLeast(0)
                        toast(
                            tr(
                                "已向空位加入 ${selected.size} 种材料 (Rank 5)，剩余空位 $remainFree/${bank.slotCount}",
                                "${selected.size} 種の素材 (Rank 5) を追加（空き $remainFree/${bank.slotCount}）",
                                "Added ${selected.size} materials (R5); $remainFree/${bank.slotCount} free"
                            )
                        )
                    } else {
                        toast(tr("批量写入失败", "一括書込に失敗しました", "Batch write failed"))
                    }
                }
            }
            if (!submitted) {
                writeBusy.set(false)
                triggerView.isEnabled = true
            }
        }

        fun runCardUnlockAll(snap: BankSnapshot, triggerView: View) {
            // Never include KEY or EXCLUDE cards in bulk unlock
            val targets = snap.items.filter { it.bucket != ItemBucket.KEY && it.bucket != ItemBucket.EXCLUDE }
            if (targets.isEmpty()) return
            if (!writeBusy.compareAndSet(false, true)) return
            triggerView.isEnabled = false
            val bank = snap.bank
            val gen = loadGen.get()
            val submitted = runVmIo {
                val faction = resolveFactionOnIo(bank)
                val effStockBase = effectiveStockBase(bank, faction)
                val addrs = IntArray(targets.size) { effStockBase + targets[it].id }
                val vals = LongArray(targets.size) { 1L }
                val written = writeGlobalIntBatchSafe(addrs, vals)
                val refreshed = if (written >= 0 && !dialogDismissed.get()) loadBankSnapshotOnIo(bank) else null
                activity.runOnUiThread {
                    writeBusy.set(false)
                    triggerView.isEnabled = true
                    if (written >= 0) {
                        onModified?.invoke()
                        if (isDialogAlive() && gen == loadGen.get() && refreshed != null) {
                            currentSnapshot = refreshed
                            updateFilterChipLabelsAndStyles(refreshed)
                            renderFilteredList()
                        }
                        toast(
                            tr(
                                "已解锁 ${targets.size} 张非剧情卡牌",
                                "非イベントカード ${targets.size} 枚を解放しました",
                                "Unlocked ${targets.size} non-key cards"
                            )
                        )
                    } else {
                        toast(tr("批量解锁失败", "一括解放に失敗しました", "Bulk unlock failed"))
                    }
                }
            }
            if (!submitted) {
                writeBusy.set(false)
                triggerView.isEnabled = true
            }
        }

        fun runCardUnlockSingle(bank: ItemBankSpec, item: LiveItemEntry, triggerView: View) {
            if (!writeBusy.compareAndSet(false, true)) return
            triggerView.isEnabled = false
            val gen = loadGen.get()
            val submitted = runVmIo {
                val faction = resolveFactionOnIo(bank)
                val effStockBase = effectiveStockBase(bank, faction)
                val written = writeGlobalIntBatchSafe(intArrayOf(effStockBase + item.id), longArrayOf(1L))
                val refreshed = if (written >= 0 && !dialogDismissed.get()) loadBankSnapshotOnIo(bank) else null
                activity.runOnUiThread {
                    writeBusy.set(false)
                    triggerView.isEnabled = true
                    if (written >= 0) {
                        onModified?.invoke()
                        if (isDialogAlive() && gen == loadGen.get() && refreshed != null) {
                            currentSnapshot = refreshed
                            updateFilterChipLabelsAndStyles(refreshed)
                            renderFilteredList()
                        }
                        toast(tr("已解锁 ${item.name}", "${item.name} を解放しました", "Unlocked ${item.name}"))
                    } else {
                        toast(tr("解锁失败", "解放に失敗しました", "Unlock failed"))
                    }
                }
            }
            if (!submitted) {
                writeBusy.set(false)
                triggerView.isEnabled = true
            }
        }

        fun runCardAddToDeck(bank: ItemBankSpec, item: LiveItemEntry, weaponDeck: Boolean, triggerView: View) {
            val deckBase = if (weaponDeck) bank.weaponDeckBase else bank.actionDeckBase
            val deckSlots = bank.deckSlotCount
            if (deckBase < 0 || deckSlots <= 0) return
            if (!writeBusy.compareAndSet(false, true)) return
            triggerView.isEnabled = false
            val gen = loadGen.get()
            val deckLabel = if (weaponDeck) tr("武装卡组", "武装デッキ", "Weapon Deck") else tr("行动卡组", "行動デッキ", "Action Deck")
            val submitted = runVmIo {
                val slotAddrs = IntArray(deckSlots) { deckBase + it }
                val slotVals = readGlobalIntBatchSafe(slotAddrs)
                if (slotVals == null) {
                    activity.runOnUiThread {
                        writeBusy.set(false)
                        triggerView.isEnabled = true
                        toast(tr("读取卡组失败", "デッキの読込に失敗しました", "Failed to read deck"))
                    }
                    return@runVmIo
                }
                val emptyIdx = slotVals.indexOfFirst { it == 0L }
                if (emptyIdx < 0) {
                    activity.runOnUiThread {
                        writeBusy.set(false)
                        triggerView.isEnabled = true
                        toast(tr("${deckLabel}已满 ($deckSlots/$deckSlots)", "${deckLabel}に空きがありません", "$deckLabel is full"))
                    }
                    return@runVmIo
                }
                val faction = resolveFactionOnIo(bank)
                val effStockBase = effectiveStockBase(bank, faction)
                val written = writeGlobalIntBatchSafe(
                    intArrayOf(deckBase + emptyIdx, effStockBase + item.id),
                    longArrayOf(item.id.toLong(), 1L)
                )
                val refreshed = if (written >= 0 && !dialogDismissed.get()) loadBankSnapshotOnIo(bank) else null
                activity.runOnUiThread {
                    writeBusy.set(false)
                    triggerView.isEnabled = true
                    if (written >= 0) {
                        onModified?.invoke()
                        if (isDialogAlive() && gen == loadGen.get() && refreshed != null) {
                            currentSnapshot = refreshed
                            updateFilterChipLabelsAndStyles(refreshed)
                            renderFilteredList()
                        }
                        toast(
                            tr(
                                "已将 ${item.name} 加入$deckLabel (#${emptyIdx + 1})",
                                "${item.name} を${deckLabel} (#${emptyIdx + 1}) に追加しました",
                                "Added ${item.name} to $deckLabel (#${emptyIdx + 1})"
                            )
                        )
                    } else {
                        toast(tr("加入卡组失败", "デッキ追加に失敗しました", "Failed to add card"))
                    }
                }
            }
            if (!submitted) {
                writeBusy.set(false)
                triggerView.isEnabled = true
            }
        }

        fun rebuildBulkBar(snap: BankSnapshot?) {
            bulkRow.removeAllViews()
            val bank = snap?.bank ?: itemSpec.banks[selectedBankIdx]
            val items = snap?.items.orEmpty()
            val hasMaterials = items.any { it.bucket == ItemBucket.MATERIAL }
            val hasConsumables = items.any { it.bucket == ItemBucket.CONSUMABLE }
            val hasNonKeyCards = items.any { it.bucket != ItemBucket.KEY && it.bucket != ItemBucket.EXCLUDE }

            when (bank.storageMode) {
                ItemStorageMode.DIRECT_1D,
                ItemStorageMode.FACTION_2D,
                ItemStorageMode.RESOURCES_7 -> {
                    if (hasMaterials && snap != null) {
                        val b = compactButton(
                            ctx,
                            tr("全部材料满额", "全素材を最大", "Max Materials"),
                            accent,
                            primary = true,
                            textSizeSp = 12f,
                            padHDp = 8
                        ).apply {
                            setOnClickListener { view -> runBulkDirectMax(snap, ItemBucket.MATERIAL, view) }
                        }
                        bulkRow.addView(b, LinearLayout.LayoutParams(0, dp(36), 1f).apply { marginEnd = dp(6) })
                    }
                    if (hasConsumables && snap != null) {
                        val b = compactButton(
                            ctx,
                            tr("全部消耗品满额", "全消費品最大", "Max Consumables"),
                            accent,
                            primary = !hasMaterials,
                            textSizeSp = 12f,
                            padHDp = 8
                        ).apply {
                            setOnClickListener { view -> runBulkDirectMax(snap, ItemBucket.CONSUMABLE, view) }
                        }
                        bulkRow.addView(b, LinearLayout.LayoutParams(0, dp(36), 1f).apply { marginEnd = dp(6) })
                    }
                }

                ItemStorageMode.SLOT_WAREHOUSE -> {
                    if (hasMaterials && snap != null) {
                        val b = compactButton(
                            ctx,
                            tr("常见材料各+1 (Rank 5)", "素材各+1 (Rank 5)", "All Materials +1 (R5)"),
                            accent,
                            primary = true,
                            textSizeSp = 12f,
                            padHDp = 8
                        ).apply {
                            setOnClickListener { view -> runWarehouseBulkMaterials(snap, view) }
                        }
                        bulkRow.addView(b, LinearLayout.LayoutParams(0, dp(36), 1f).apply { marginEnd = dp(6) })
                    }
                }

                ItemStorageMode.CARD_DECK_UNLOCK -> {
                    if (hasNonKeyCards && snap != null) {
                        val b = compactButton(
                            ctx,
                            tr("解锁全部非剧情卡牌", "非イベントカード全解放", "Unlock Non-Key Cards"),
                            accent,
                            primary = true,
                            textSizeSp = 12f,
                            padHDp = 8
                        ).apply {
                            setOnClickListener { view -> runCardUnlockAll(snap, view) }
                        }
                        bulkRow.addView(b, LinearLayout.LayoutParams(0, dp(36), 1f).apply { marginEnd = dp(6) })
                    }
                }
            }

            if (bulkRow.childCount == 0) {
                val spacer = View(ctx)
                bulkRow.addView(spacer, LinearLayout.LayoutParams(0, dp(1), 1f))
            }
            val refreshBtn = compactButton(ctx, "↻", accent, primary = false, textSizeSp = 14f, padHDp = 8).apply {
                contentDescription = tr("刷新", "更新", "Refresh")
                setOnClickListener { reloadActiveBank(true) }
            }
            bulkRow.addView(refreshBtn, LinearLayout.LayoutParams(dp(36), dp(36)))
        }

        renderFilteredList = {
            val snap = currentSnapshot
            directRowBindings.clear()
            listContainer.removeAllViews()
            rebuildBulkBar(snap)

            if (snap == null) {
                statusTv.text = tr("正在读取道具表…", "アイテム情報を読み込み中…", "Loading items…")
            } else if (snap.items.isEmpty()) {
                statusTv.text = if (snap.loadFailed) {
                    tr("读取失败，请确认游戏已进入可操作状态后重试", "読込に失敗しました。ゲーム開始後に再試行してください", "Read failed — retry once in-game")
                } else {
                    tr("暂未读取到道具数据（请先进入游戏或读档后再打开）", "アイテムデータがありません（ゲーム開始・ロード後に開いてください）", "No item data loaded yet (start or load a game first)")
                }
                val retryBtn = compactButton(ctx, tr("重新读取", "再読込", "Retry"), accent, primary = false, textSizeSp = 12f, padHDp = 14).apply {
                    setOnClickListener { reloadActiveBank(true) }
                }
                listContainer.addView(retryBtn, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(36)).apply {
                    topMargin = dp(4)
                })
            } else {
                val rawQuery = searchInput.text.toString().trim()
                val queryLower = rawQuery.lowercase(Locale.ROOT)
                val queryIdStr = if (queryLower.startsWith("#")) queryLower.substring(1) else queryLower

                fun matchesQuery(item: LiveItemEntry): Boolean {
                    if (queryLower.isEmpty()) return true
                    if (item.name.lowercase(Locale.ROOT).contains(queryLower)) return true
                    val idStr = item.id.toString()
                    return idStr == queryIdStr || "#$idStr".contains(queryLower)
                }

                fun matchesTab(item: LiveItemEntry, tab: ItemFilterTab): Boolean = when (tab) {
                    ItemFilterTab.MATERIAL -> item.bucket == ItemBucket.MATERIAL
                    ItemFilterTab.CONSUMABLE -> item.bucket == ItemBucket.CONSUMABLE
                    ItemFilterTab.EQUIPMENT -> item.bucket == ItemBucket.EQUIPMENT
                    ItemFilterTab.ALL -> item.bucket != ItemBucket.EXCLUDE
                }

                val matched = snap.items.filter { matchesTab(it, activeFilter) && matchesQuery(it) }
                val shownCount = minOf(matched.size, MAX_ITEM_ROWS)
                val bank = snap.bank

                statusTv.text = when (bank.storageMode) {
                    ItemStorageMode.SLOT_WAREHOUSE -> tr(
                        "仓库空位：${snap.warehouseFreeSlots}/${snap.warehouseTotalSlots} · 匹配 ${matched.size} 项（显示 $shownCount）",
                        "倉庫空き：${snap.warehouseFreeSlots}/${snap.warehouseTotalSlots} · 一致 ${matched.size} 件（表示 $shownCount）",
                        "Warehouse free: ${snap.warehouseFreeSlots}/${snap.warehouseTotalSlots} · ${matched.size} matched"
                    )
                    ItemStorageMode.CARD_DECK_UNLOCK -> tr(
                        "势力 #${snap.faction} · 武装空位 ${snap.weaponDeckFree}/${snap.deckTotalSlots} · 行动空位 ${snap.actionDeckFree}/${snap.deckTotalSlots} · ${matched.size} 项",
                        "勢力 #${snap.faction} · 武装空き ${snap.weaponDeckFree}/${snap.deckTotalSlots} · 行動空き ${snap.actionDeckFree}/${snap.deckTotalSlots} · ${matched.size} 件",
                        "Faction #${snap.faction} · Wpn free ${snap.weaponDeckFree}/${snap.deckTotalSlots} · Act free ${snap.actionDeckFree}/${snap.deckTotalSlots} · ${matched.size}"
                    )
                    ItemStorageMode.FACTION_2D,
                    ItemStorageMode.RESOURCES_7 -> tr(
                        "势力 #${snap.faction} · 匹配 ${matched.size} 项（共 ${snap.items.size} 项）",
                        "勢力 #${snap.faction} · 一致 ${matched.size} 件（全 ${snap.items.size} 件）",
                        "Faction #${snap.faction} · ${matched.size} matched (${snap.items.size} total)"
                    )
                    ItemStorageMode.DIRECT_1D -> tr(
                        "匹配 ${matched.size} 项（共 ${snap.items.size} 项）",
                        "一致 ${matched.size} 件（全 ${snap.items.size} 件）",
                        "${matched.size} matched (${snap.items.size} total)"
                    )
                }

                if (matched.isEmpty()) {
                    val allMatches = if (activeFilter != ItemFilterTab.ALL && queryLower.isNotEmpty()) {
                        snap.items.count { matchesQuery(it) }
                    } else 0
                    if (allMatches > 0) {
                        val switchBtn = compactButton(
                            ctx,
                            tr(
                                "当前分类无匹配，「全部」中有 $allMatches 项（点此切换）",
                                "この分類に一致なし。「すべて」に $allMatches 件あります（切替）",
                                "No matches here — $allMatches in All (tap to switch)"
                            ),
                            accent,
                            primary = false,
                            textSizeSp = 12f,
                            padHDp = 10
                        ).apply {
                            setOnClickListener {
                                userPickedFilter = true
                                activeFilter = ItemFilterTab.ALL
                                updateFilterChipLabelsAndStyles(snap)
                                renderFilteredList()
                            }
                        }
                        listContainer.addView(switchBtn, LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, dp(38)).apply {
                            topMargin = dp(4)
                        })
                    } else {
                        val emptyTv = TextView(ctx).apply {
                            text = tr("没有匹配的道具", "一致するアイテムがありません", "No matching items")
                            textSize = 12.5f
                            setTextColor(ctx.getColor(R.color.ui_text_tertiary))
                            setPadding(0, dp(10), 0, dp(10))
                        }
                        listContainer.addView(emptyTv)
                    }
                } else {
                    val dividerColor = ctx.getColor(R.color.ui_divider)
                    val primaryText = ctx.getColor(R.color.ui_text_primary)
                    val secondaryText = ctx.getColor(R.color.ui_text_secondary)
                    val accentText = UiKit.accentOnSurface(ctx, accent)

                    for (i in 0 until shownCount) {
                        val item = matched[i]
                        if (i > 0) {
                            listContainer.addView(View(ctx).apply { setBackgroundColor(dividerColor) }, LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, dp(1).coerceAtLeast(1)))
                        }
                        val row = LinearLayout(ctx).apply {
                            orientation = LinearLayout.HORIZONTAL
                            gravity = Gravity.CENTER_VERTICAL
                            setPadding(0, dp(6), 0, dp(6))
                        }
                        val leftCol = LinearLayout(ctx).apply {
                            orientation = LinearLayout.VERTICAL
                            setPadding(0, 0, dp(6), 0)
                        }
                        val nameTv = TextView(ctx).apply {
                            text = item.name
                            textSize = 13f
                            typeface = Typeface.DEFAULT_BOLD
                            setTextColor(primaryText)
                            maxLines = 2
                            ellipsize = TextUtils.TruncateAt.END
                        }
                        val metaStr = when (bank.storageMode) {
                            ItemStorageMode.SLOT_WAREHOUSE ->
                                "#${item.id}  ·  ${tr("仓库", "倉庫", "Stock")}: ${item.stock}"
                            ItemStorageMode.CARD_DECK_UNLOCK -> {
                                val sb = StringBuilder("#${item.id}  ·  ")
                                sb.append(if (item.stock > 0L) tr("已解锁", "解放済", "Unlocked") else tr("未解锁", "未解放", "Locked"))
                                if (item.weaponDeckCount > 0) sb.append(" · ").append(tr("武装", "武装", "Wpn")).append("×").append(item.weaponDeckCount)
                                if (item.actionDeckCount > 0) sb.append(" · ").append(tr("行动", "行動", "Act")).append("×").append(item.actionDeckCount)
                                if (item.bucket == ItemBucket.KEY) sb.append("  [").append(tr("剧情", "重要", "KEY")).append("]")
                                sb.toString()
                            }
                            else -> formatDirectMeta(item)
                        }
                        val metaTv = TextView(ctx).apply {
                            text = metaStr
                            textSize = 11.5f
                            setTextColor(if (item.stock > 0L) accentText else secondaryText)
                        }
                        leftCol.addView(nameTv)
                        leftCol.addView(metaTv)
                        row.addView(leftCol, LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f))

                        val btnCluster = LinearLayout(ctx).apply {
                            orientation = LinearLayout.HORIZONTAL
                            gravity = Gravity.CENTER_VERTICAL
                        }
                        when (bank.storageMode) {
                            ItemStorageMode.SLOT_WAREHOUSE -> {
                                val b1 = compactButton(ctx, "+1", accent, primary = false, textSizeSp = 11.5f, padHDp = 8).apply {
                                    setOnClickListener { v -> runWarehouseAddSingle(bank, item, 1, v) }
                                }
                                val b5 = compactButton(ctx, "+5", accent, primary = false, textSizeSp = 11.5f, padHDp = 8).apply {
                                    setOnClickListener { v -> runWarehouseAddSingle(bank, item, 5, v) }
                                }
                                btnCluster.addView(b1, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(32)).apply { marginEnd = dp(4) })
                                btnCluster.addView(b5, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(32)))
                            }

                            ItemStorageMode.CARD_DECK_UNLOCK -> {
                                val unlocked = item.stock > 0L
                                val bUnlock = compactButton(
                                    ctx,
                                    if (unlocked) tr("已解锁", "済", "Done") else tr("解锁", "解放", "Unlock"),
                                    accent,
                                    primary = !unlocked,
                                    textSizeSp = 11f,
                                    padHDp = 7
                                ).apply {
                                    isEnabled = !unlocked
                                    setOnClickListener { v -> runCardUnlockSingle(bank, item, v) }
                                }
                                btnCluster.addView(bUnlock, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(32)))
                                if (bank.weaponDeckBase >= 0 && bank.deckSlotCount > 0) {
                                    val bWpn = compactButton(ctx, tr("+武装", "+武装", "+Wpn"), accent, primary = false, textSizeSp = 11f, padHDp = 6).apply {
                                        setOnClickListener { v -> runCardAddToDeck(bank, item, weaponDeck = true, v) }
                                    }
                                    btnCluster.addView(bWpn, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(32)).apply { marginStart = dp(4) })
                                }
                                if (bank.actionDeckBase >= 0 && bank.deckSlotCount > 0) {
                                    val bAct = compactButton(ctx, tr("+行动", "+行動", "+Act"), accent, primary = false, textSizeSp = 11f, padHDp = 6).apply {
                                        setOnClickListener { v -> runCardAddToDeck(bank, item, weaponDeck = false, v) }
                                    }
                                    btnCluster.addView(bAct, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(32)).apply { marginStart = dp(4) })
                                }
                            }

                            else -> {
                                val rowBinding = DirectItemRowBinding(item, metaTv, accentText, secondaryText)
                                directRowBindings[item.id] = rowBinding
                                if (item.cap <= 1) {
                                    val bOne = compactButton(ctx, "+1", accent, primary = false, textSizeSp = 11.5f, padHDp = 8).apply {
                                        setOnClickListener { v -> runSingleDirectWrite(bank, rowBinding.item, 1L, v) }
                                    }
                                    val bEdit = compactButton(ctx, tr("改", "変", "Set"), accent, primary = false, textSizeSp = 11.5f, padHDp = 8).apply {
                                        setOnClickListener {
                                            val cur = rowBinding.item
                                            showExactValueDialog("${cur.name} (#${cur.id})", cur.stock) { exact ->
                                                runSingleDirectWrite(bank, cur, exact)
                                            }
                                        }
                                    }
                                    btnCluster.addView(bOne, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(32)).apply { marginEnd = dp(4) })
                                    btnCluster.addView(bEdit, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(32)))
                                } else {
                                    val step = if (bank.storageMode == ItemStorageMode.RESOURCES_7) 1000L else 10L
                                    val bPlus = compactButton(ctx, "+$step", accent, primary = false, textSizeSp = 11.5f, padHDp = 7).apply {
                                        setOnClickListener { v ->
                                            val cur = rowBinding.item
                                            val next = (cur.stock + step).coerceAtMost(cur.cap.toLong())
                                            runSingleDirectWrite(bank, cur, next, v)
                                        }
                                    }
                                    val bMax = compactButton(ctx, tr("满额", "最大", "Max"), accent, primary = false, textSizeSp = 11.5f, padHDp = 7).apply {
                                        setOnClickListener { v ->
                                            val cur = rowBinding.item
                                            runSingleDirectWrite(bank, cur, cur.cap.toLong(), v)
                                        }
                                    }
                                    val bEdit = compactButton(ctx, tr("改", "変", "Set"), accent, primary = false, textSizeSp = 11.5f, padHDp = 7).apply {
                                        setOnClickListener {
                                            val cur = rowBinding.item
                                            showExactValueDialog("${cur.name} (#${cur.id})", cur.stock) { exact ->
                                                runSingleDirectWrite(bank, cur, exact)
                                            }
                                        }
                                    }
                                    btnCluster.addView(bPlus, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(32)).apply { marginEnd = dp(4) })
                                    btnCluster.addView(bMax, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(32)).apply { marginEnd = dp(4) })
                                    btnCluster.addView(bEdit, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(32)))
                                }
                            }
                        }
                        row.addView(btnCluster, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT))
                        listContainer.addView(row)
                    }

                    if (matched.size > MAX_ITEM_ROWS) {
                        val moreTv = TextView(ctx).apply {
                            text = tr(
                                "仅显示前 $MAX_ITEM_ROWS 项（共 ${matched.size} 项），请输入关键词或 #ID 筛选",
                                "先頭 $MAX_ITEM_ROWS 件のみ表示（全 ${matched.size} 件）。検索欄で絞り込んでください",
                                "Showing first $MAX_ITEM_ROWS of ${matched.size} items — search to filter"
                            )
                            textSize = 11.5f
                            gravity = Gravity.CENTER
                            setTextColor(ctx.getColor(R.color.ui_text_secondary))
                            setPadding(dp(4), dp(10), dp(4), dp(4))
                        }
                        listContainer.addView(moreTv)
                    }
                }
            }
        }

        reloadActiveBank = { keepFilter ->
            val gen = loadGen.incrementAndGet()
            val bank = itemSpec.banks[selectedBankIdx]
            currentSnapshot = null
            if (!keepFilter) userPickedFilter = false
            updateBankChipStyles()
            updateFilterChipLabelsAndStyles(null)
            renderFilteredList()
            runVmIo {
                val snap = loadBankSnapshotOnIo(bank)
                activity.runOnUiThread {
                    if (!isDialogAlive() || gen != loadGen.get()) return@runOnUiThread
                    currentSnapshot = snap
                    if (!userPickedFilter) {
                        val hasMaterials = snap.items.any { it.bucket == ItemBucket.MATERIAL }
                        activeFilter = if (hasMaterials) ItemFilterTab.MATERIAL else ItemFilterTab.ALL
                    }
                    updateFilterChipLabelsAndStyles(snap)
                    renderFilteredList()
                }
            }
        }

        // Bind bank chip listeners
        for ((idx, btn) in bankButtons.withIndex()) {
            btn.setOnClickListener {
                if (selectedBankIdx == idx) return@setOnClickListener
                selectedBankIdx = idx
                searchInput.setText("")
                reloadActiveBank(false)
            }
        }

        // Bind category filter chip listeners
        for (tab in filterOrder) {
            filterButtons[tab]?.setOnClickListener {
                userPickedFilter = true
                activeFilter = tab
                updateFilterChipLabelsAndStyles(currentSnapshot)
                renderFilteredList()
            }
        }

        // Debounced live search
        val debouncedRender = Runnable {
            if (isDialogAlive()) renderFilteredList()
        }
        searchInput.addTextChangedListener(object : TextWatcher {
            override fun beforeTextChanged(s: CharSequence?, start: Int, count: Int, after: Int) {}
            override fun onTextChanged(s: CharSequence?, start: Int, before: Int, count: Int) {}
            override fun afterTextChanged(s: Editable?) {
                clearSearchBtn.visibility = if (s.isNullOrEmpty()) View.GONE else View.VISIBLE
                searchInput.removeCallbacks(debouncedRender)
                searchInput.postDelayed(debouncedRender, 70L)
            }
        })

        val title = if (itemSpec.banks.size == 1) {
            itemSpec.banks[0].label(activity)
        } else {
            tr("材料 / 道具修改", "素材・アイテム改造", "Materials & Items")
        }
        val dlg = showDialogSafely(
            dialogBuilder()
                .setTitle(title)
                .setView(scroll)
                .setPositiveButton(R.string.ok, null)
        ) ?: return
        dialogRef = dlg
        dlg.setOnDismissListener {
            dialogDismissed.set(true)
            searchInput.removeCallbacks(debouncedRender)
        }

        reloadActiveBank(false)
    }

    private fun showGlobalScannerDialog(
        onPickAddress: ((Int, Long) -> Unit)? = null,
        onModified: (() -> Unit)? = null
    ) {
        if (activity.isFinishing || activity.isDestroyed) return
        val ctx = themedContext()
        val accent = gameAccent()

        val scroll = ScrollView(ctx)
        val box = LinearLayout(ctx).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(14), dp(8), dp(14), dp(10))
        }
        scroll.addView(box)

        val dialogDismissed = AtomicBoolean(false)
        val scanBusy = AtomicBoolean(false)
        var dialogRef: AlertDialog? = null

        fun isDialogAlive(): Boolean =
            !dialogDismissed.get() && !activity.isFinishing && !activity.isDestroyed && dialogRef?.isShowing == true

        fun toast(msg: String) {
            if (!activity.isFinishing && !activity.isDestroyed) {
                Toast.makeText(activity, msg, Toast.LENGTH_SHORT).show()
            }
        }

        val valueInput = EditText(ctx).apply {
            inputType = InputType.TYPE_CLASS_NUMBER or InputType.TYPE_NUMBER_FLAG_SIGNED
            hint = tr("输入当前数值，如材料数量、金币等", "現在の数値を入力（素材数・所持金など）", "Enter current value (e.g. item count, gold)")
            isSingleLine = true
            textSize = 14f
            setTextColor(ctx.getColor(R.color.ui_text_primary))
            setHintTextColor(ctx.getColor(R.color.ui_text_tertiary))
            if (scannerLastQuery.isNotEmpty()) {
                setText(scannerLastQuery)
                setSelection(text.length)
            }
            addTextChangedListener(object : TextWatcher {
                override fun beforeTextChanged(s: CharSequence?, start: Int, count: Int, after: Int) {}
                override fun onTextChanged(s: CharSequence?, start: Int, before: Int, count: Int) {}
                override fun afterTextChanged(s: Editable?) {
                    scannerLastQuery = s?.toString()?.trim().orEmpty()
                }
            })
        }
        box.addView(valueInput)

        // Row 1: First Scan / Next Exact / Reset
        val row1 = LinearLayout(ctx).apply {
            orientation = LinearLayout.HORIZONTAL
            setPadding(0, dp(6), 0, 0)
        }
        val btnFirst = compactButton(ctx, tr("首次搜索", "初回検索", "First Scan"), accent, primary = true, textSizeSp = 12.5f, padHDp = 8)
        val btnNextExact = compactButton(ctx, tr("再次筛选", "再検索", "Next Scan"), accent, primary = false, textSizeSp = 12.5f, padHDp = 8)
        val btnReset = compactButton(ctx, tr("重置", "リセット", "Reset"), accent, primary = false, textSizeSp = 12.5f, padHDp = 8)
        row1.addView(btnFirst, LinearLayout.LayoutParams(0, dp(38), 1.15f).apply { marginEnd = dp(6) })
        row1.addView(btnNextExact, LinearLayout.LayoutParams(0, dp(38), 1.15f).apply { marginEnd = dp(6) })
        row1.addView(btnReset, LinearLayout.LayoutParams(0, dp(38), 0.75f))
        box.addView(row1)

        // Row 2: Increased / Decreased / Changed / Unchanged / Refresh
        val row2 = LinearLayout(ctx).apply {
            orientation = LinearLayout.HORIZONTAL
            setPadding(0, dp(6), 0, 0)
        }
        val btnInc = compactButton(ctx, tr("已增加", "増加", "Inc"), accent, primary = false, textSizeSp = 11.5f, padHDp = 3)
        val btnDec = compactButton(ctx, tr("已减少", "減少", "Dec"), accent, primary = false, textSizeSp = 11.5f, padHDp = 3)
        val btnChg = compactButton(ctx, tr("有变化", "変化", "Chg"), accent, primary = false, textSizeSp = 11.5f, padHDp = 3)
        val btnUnchg = compactButton(ctx, tr("未变化", "不変", "Same"), accent, primary = false, textSizeSp = 11.5f, padHDp = 3)
        val btnRefresh = compactButton(ctx, tr("刷新", "更新", "Sync"), accent, primary = false, textSizeSp = 11.5f, padHDp = 3)
        val row2Buttons = listOf(btnInc, btnDec, btnChg, btnUnchg, btnRefresh)
        for ((idx, b) in row2Buttons.withIndex()) {
            row2.addView(b, LinearLayout.LayoutParams(0, dp(34), 1f).apply {
                if (idx < row2Buttons.lastIndex) marginEnd = dp(4)
            })
        }
        box.addView(row2)

        val statusTv = TextView(ctx).apply {
            textSize = 11.5f
            setTextColor(ctx.getColor(R.color.ui_text_secondary))
            setPadding(0, dp(8), 0, dp(6))
        }
        box.addView(statusTv)

        val resultsContainer = LinearLayout(ctx).apply {
            orientation = LinearLayout.VERTICAL
        }
        box.addView(resultsContainer)

        fun rangeLabel(): String {
            val limit = if (scannerSavedLimit > 0) scannerSavedLimit else DEFAULT_SCAN_INT_LIMIT
            val maxHex = (limit - 1).coerceAtLeast(0).toString(16).uppercase(Locale.ROOT)
            return "0x0–0x$maxHex"
        }

        lateinit var renderScannerUi: () -> Unit

        fun updateControlEnableState() {
            val busy = scanBusy.get()
            val canRefine = !busy && scannerHasActiveScan && scannerTotalMatches > 0
            btnFirst.isEnabled = !busy
            btnNextExact.isEnabled = canRefine
            btnReset.isEnabled = !busy && (scannerHasActiveScan || scannerPreviewAddrs.isNotEmpty())
            for (b in row2Buttons) b.isEnabled = canRefine
        }

        fun writeScannedAddr(addr: Int, newValue: Long) {
            if (!scanBusy.compareAndSet(false, true)) return
            updateControlEnableState()
            val curAddrs = scannerPreviewAddrs
            val submitted = runVmIo {
                val ok = runCatching { EushullyBridge.nativeWriteGlobalInt(addr, newValue) }.getOrDefault(false)
                var readBack = newValue
                var refreshedLive: LongArray? = null
                if (ok) {
                    val rb = runCatching { EushullyBridge.nativeReadGlobalInt(addr) }.getOrDefault(Long.MIN_VALUE)
                    if (rb != Long.MIN_VALUE) readBack = rb
                    if (curAddrs.isNotEmpty()) {
                        val live = readGlobalIntBatchSafe(curAddrs)
                        if (live != null && live.size == curAddrs.size) {
                            refreshedLive = live
                        }
                    }
                }
                activity.runOnUiThread {
                    scanBusy.set(false)
                    if (ok) {
                        if (refreshedLive != null && curAddrs === scannerPreviewAddrs) {
                            scannerPreviewLiveVals = refreshedLive
                        }
                        onPickAddress?.invoke(addr, readBack)
                        onModified?.invoke()
                        toast("OK: ${formatHexAddr(addr)} = $readBack")
                    } else {
                        toast(tr("写入失败", "書込に失敗しました", "Write failed"))
                    }
                    if (isDialogAlive()) renderScannerUi()
                }
            }
            if (!submitted) {
                scanBusy.set(false)
                updateControlEnableState()
            }
        }

        renderScannerUi = {
            updateControlEnableState()
            val rangeStr = rangeLabel()
            resultsContainer.removeAllViews()

            if (!scannerHasActiveScan) {
                statusTv.text = tr(
                    "未开始搜索（保存区 $rangeStr）。首次搜索后可关闭弹窗去游戏内增减数值，再回来筛选。",
                    "未検索（セーブ領域 $rangeStr）。検索後にゲーム内で数値を変えてから絞り込んでください。",
                    "Idle (saved $rangeStr). Scan, change the value in-game, then reopen to narrow down."
                )
            } else {
                val shown = scannerPreviewAddrs.size
                val baseStatus = tr(
                    "当前匹配 $scannerTotalMatches 个地址（保存区 $rangeStr）",
                    "一致：$scannerTotalMatches 件（セーブ領域 $rangeStr）",
                    "Matched $scannerTotalMatches addresses (saved $rangeStr)"
                )
                statusTv.text = if (scannerTotalMatches > shown) {
                    "$baseStatus · ${tr("显示前 $shown 项", "先頭 $shown 件表示", "first $shown shown")}"
                } else {
                    baseStatus
                }

                if (shown == 0) {
                    val emptyTv = TextView(ctx).apply {
                        text = tr("没有匹配的地址，请点击「重置」重新搜索", "一致するアドレスがありません。リセットして再検索してください", "No matching addresses — tap Reset to start over")
                        textSize = 12.5f
                        setTextColor(ctx.getColor(R.color.ui_text_tertiary))
                        setPadding(0, dp(8), 0, dp(8))
                    }
                    resultsContainer.addView(emptyTv)
                } else {
                    val dividerColor = ctx.getColor(R.color.ui_divider)
                    val primaryText = ctx.getColor(R.color.ui_text_primary)
                    val accentText = UiKit.accentOnSurface(ctx, accent)

                    for (i in 0 until shown) {
                        val addr = scannerPreviewAddrs[i]
                        val snapVal = scannerPreviewSnapVals.getOrElse(i) { 0L }
                        val liveVal = scannerPreviewLiveVals.getOrElse(i) { snapVal }
                        if (i > 0) {
                            resultsContainer.addView(
                                View(ctx).apply { setBackgroundColor(dividerColor) },
                                LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, dp(1).coerceAtLeast(1))
                            )
                        }
                        val row = LinearLayout(ctx).apply {
                            orientation = LinearLayout.HORIZONTAL
                            gravity = Gravity.CENTER_VERTICAL
                            setPadding(dp(6), dp(9), dp(6), dp(9))
                            isClickable = true
                            isFocusable = true
                            background = android.graphics.drawable.RippleDrawable(
                                android.content.res.ColorStateList.valueOf(ctx.getColor(R.color.ui_ripple)),
                                null,
                                GradientDrawable().apply { setColor(Color.WHITE) }
                            )
                            setOnClickListener {
                                onPickAddress?.invoke(addr, liveVal)
                                showExactValueDialog(formatHexAddr(addr), liveVal) { newVal ->
                                    writeScannedAddr(addr, newVal)
                                }
                            }
                        }
                        val addrText = if (liveVal != snapVal) {
                            "${formatHexAddr(addr)}  =  $liveVal  (← $snapVal)"
                        } else {
                            "${formatHexAddr(addr)}  =  $liveVal"
                        }
                        val tvAddr = TextView(ctx).apply {
                            text = addrText
                            typeface = Typeface.MONOSPACE
                            textSize = 13f
                            setTextColor(primaryText)
                        }
                        val tvEdit = TextView(ctx).apply {
                            text = tr("修改 ✎", "変更 ✎", "Edit ✎")
                            textSize = 11.5f
                            typeface = Typeface.DEFAULT_BOLD
                            setTextColor(accentText)
                        }
                        row.addView(tvAddr, LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f))
                        row.addView(tvEdit, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT))
                        resultsContainer.addView(row)
                    }
                }
            }
        }

        fun executeScan(mode: Int, requiresInput: Boolean) {
            var targetVal = 0L
            if (requiresInput) {
                val parsed = valueInput.text.toString().trim().toLongOrNull()
                if (parsed == null) {
                    toast(tr("请输入有效整数", "有効な整数を入力してください", "Enter a valid integer"))
                    return
                }
                targetVal = parsed
            }
            if (!scanBusy.compareAndSet(false, true)) return
            updateControlEnableState()
            statusTv.text = tr("正在扫描全局内存…", "グローバル変数を検索中…", "Scanning global memory…")

            val submitted = runVmIo {
                val limit = runCatching { EushullyBridge.nativeGetSavedIntLimit() }.getOrDefault(0)

                if (mode == EushullyBridge.OME_SCAN_RESET) {
                    runCatching { EushullyBridge.nativeScanGlobalInts(EushullyBridge.OME_SCAN_RESET, 0L, 0, null, null, 0) }
                    activity.runOnUiThread {
                        if (limit > 0) scannerSavedLimit = limit
                        scannerHasActiveScan = false
                        scannerTotalMatches = 0
                        scannerPreviewAddrs = IntArray(0)
                        scannerPreviewSnapVals = LongArray(0)
                        scannerPreviewLiveVals = LongArray(0)
                        scanBusy.set(false)
                        if (isDialogAlive()) renderScannerUi()
                    }
                    return@runVmIo
                }

                val outAddrs = IntArray(MAX_SCAN_PREVIEW)
                val outVals = LongArray(MAX_SCAN_PREVIEW)
                val total = runCatching {
                    EushullyBridge.nativeScanGlobalInts(mode, targetVal, 0, outAddrs, outVals, MAX_SCAN_PREVIEW)
                }.getOrDefault(-1)

                activity.runOnUiThread {
                    if (limit > 0) scannerSavedLimit = limit
                    scanBusy.set(false)
                    if (total < 0) {
                        toast(tr("扫描失败，请稍后重试", "検索に失敗しました", "Scan failed, please retry"))
                    } else {
                        val copyN = minOf(total, MAX_SCAN_PREVIEW)
                        scannerHasActiveScan = true
                        scannerTotalMatches = total
                        scannerPreviewAddrs = outAddrs.copyOf(copyN)
                        scannerPreviewSnapVals = outVals.copyOf(copyN)
                        scannerPreviewLiveVals = outVals.copyOf(copyN)
                    }
                    if (isDialogAlive()) renderScannerUi()
                }
            }
            if (!submitted) {
                scanBusy.set(false)
                updateControlEnableState()
            }
        }

        btnFirst.setOnClickListener { executeScan(EushullyBridge.OME_SCAN_FIRST_EXACT, requiresInput = true) }
        btnNextExact.setOnClickListener { executeScan(EushullyBridge.OME_SCAN_NEXT_EXACT, requiresInput = true) }
        btnReset.setOnClickListener { executeScan(EushullyBridge.OME_SCAN_RESET, requiresInput = false) }
        btnInc.setOnClickListener { executeScan(EushullyBridge.OME_SCAN_NEXT_INCREASED, requiresInput = false) }
        btnDec.setOnClickListener { executeScan(EushullyBridge.OME_SCAN_NEXT_DECREASED, requiresInput = false) }
        btnChg.setOnClickListener { executeScan(EushullyBridge.OME_SCAN_NEXT_CHANGED, requiresInput = false) }
        btnUnchg.setOnClickListener { executeScan(EushullyBridge.OME_SCAN_NEXT_UNCHANGED, requiresInput = false) }
        btnRefresh.setOnClickListener { executeScan(EushullyBridge.OME_SCAN_REFRESH, requiresInput = false) }

        val dlg = showDialogSafely(
            dialogBuilder()
                .setTitle(tr("全局数值搜索器", "グローバル変数検索", "Global Value Scanner"))
                .setView(scroll)
                .setPositiveButton(R.string.ok, null)
        ) ?: return
        dialogRef = dlg
        dlg.setOnDismissListener { dialogDismissed.set(true) }

        renderScannerUi()

        // Fetch saved-int range and live preview values (without overwriting native _scanPrevVals!)
        val initHasScan = scannerHasActiveScan
        val initAddrs = scannerPreviewAddrs
        runVmIo {
            val limit = runCatching { EushullyBridge.nativeGetSavedIntLimit() }.getOrDefault(0)
            val live = if (initHasScan && initAddrs.isNotEmpty()) {
                readGlobalIntBatchSafe(initAddrs)?.takeIf { it.size == initAddrs.size }
            } else null
            activity.runOnUiThread {
                if (limit > 0) scannerSavedLimit = limit
                if (live != null && initAddrs === scannerPreviewAddrs) {
                    scannerPreviewLiveVals = live
                }
                if (isDialogAlive()) renderScannerUi()
            }
        }
    }

    private fun parseAddr(s: String): Int? {
        val t = s.trim()
        return if (t.startsWith("0x", ignoreCase = true)) t.substring(2).toIntOrNull(16) else t.toIntOrNull()
    }
}
