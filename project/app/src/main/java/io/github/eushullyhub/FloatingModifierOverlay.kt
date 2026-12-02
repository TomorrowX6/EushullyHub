package io.github.eushullyhub

import android.app.Activity
import android.app.AlertDialog
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.text.InputType
import android.util.TypedValue
import android.view.ContextThemeWrapper
import android.view.Gravity
import android.view.MotionEvent
import android.view.View
import android.view.ViewGroup
import android.widget.Button
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.SeekBar
import android.widget.TextView
import android.widget.Toast
import java.util.Locale
import java.util.concurrent.Executors
import java.util.concurrent.RejectedExecutionException
import java.util.concurrent.atomic.AtomicBoolean
import kotlin.math.abs

/**
 * AliceHub-styled draggable in-game floating button (app icon + live accented speed badge)
 * plus optional standalone draggable CTRL fast-forward pill and Material-themed quick menu.
 */
class FloatingModifierOverlay(
    private val activity: EushullyActivity,
    private val gameId: String,
    private val onToggleCtrlSkip: (Boolean) -> Unit,
    private val onSpeedChanged: (Int) -> Unit,
    private val onOpenGamepadConfig: () -> Unit,
    private val onRightClick: () -> Unit,
    private val onReturnToTitle: () -> Unit,
    private val onExitGame: () -> Unit
) {
    private var rootOverlay: FrameLayout? = null
    private var floatingBtn: View? = null
    private var speedBadge: TextView? = null
    private var speedBadgeBg: GradientDrawable? = null
    private var ctrlBtn: TextView? = null
    private var ctrlBg: GradientDrawable? = null
    private var ctrlLatched: Boolean = false
    private val trackedDialogs = mutableListOf<android.app.Dialog>()
    private val ioExecutor = Executors.newSingleThreadExecutor { r ->
        Thread(r, "FloatingModifierIO").apply { isDaemon = true }
    }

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

    private fun gameAccent(): Int = GameCatalog.descriptorFor(activity, gameId).accentColor

    private fun themedContext(): ContextThemeWrapper = ContextThemeWrapper(
        AppSettings.wrapThemeContext(activity),
        AppSettings.resolveThemeRes(activity)
    )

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

    private fun trackDialog(dlg: android.app.Dialog) {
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
        rootOverlay = null
    }

    fun syncVisibility() {
        floatingBtn?.visibility = if (AppSettings.isFloatingModifierEnabled(activity)) View.VISIBLE else View.GONE
        ctrlBtn?.visibility = if (AppSettings.isCtrlOverlayEnabled(activity)) View.VISIBLE else View.GONE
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

    private fun attachDraggableClick(target: View, onClick: () -> Unit) {
        var downRawX = 0f
        var downRawY = 0f
        var startLeft = 0
        var startTop = 0
        var dragging = false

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
                    val dx = (event.rawX - downRawX).toInt()
                    val dy = (event.rawY - downRawY).toInt()
                    if (abs(dx) > dp(6) || abs(dy) > dp(6)) dragging = true
                    if (dragging) {
                        val parentW = rootOverlay?.width ?: activity.resources.displayMetrics.widthPixels
                        val parentH = rootOverlay?.height ?: activity.resources.displayMetrics.heightPixels
                        params.leftMargin = (startLeft + dx).coerceIn(0, (parentW - v.width).coerceAtLeast(0))
                        params.topMargin = (startTop + dy).coerceIn(0, (parentH - v.height).coerceAtLeast(0))
                        v.layoutParams = params
                    }
                    true
                }
                MotionEvent.ACTION_UP -> {
                    v.alpha = 0.82f
                    if (!dragging) onClick()
                    true
                }
                MotionEvent.ACTION_CANCEL -> {
                    v.alpha = 0.82f
                    dragging = false
                    true
                }
                else -> false
            }
        }
    }

    private fun showMainMenuDialog() {
        if (activity.isFinishing || activity.isDestroyed) return
        val desc = GameCatalog.descriptorFor(activity, gameId)
        val curSpeed = AppSettings.formatGameSpeed(AppSettings.getGameSpeedPercent(activity, gameId))
        val items = arrayOf(
            "${activity.getString(R.string.ingame_speed)} · $curSpeed",
            "${activity.getString(R.string.ingame_ctrl_skip)} · ${if (ctrlLatched) "ON" else "OFF"}",
            activity.getString(R.string.ingame_modifier),
            activity.getString(R.string.ingame_gamepad),
            activity.getString(R.string.ingame_right_click),
            activity.getString(R.string.ingame_return_title),
            activity.getString(R.string.ingame_exit)
        )
        dialogBuilder()
            .setTitle("${desc.localizedTitle(activity)} · ${activity.getString(R.string.ingame_menu_title)}")
            .setItems(items) { _, which ->
                when (which) {
                    0 -> showSpeedSliderDialog()
                    1 -> {
                        val next = !ctrlLatched
                        setCtrlLatched(next)
                        onToggleCtrlSkip(next)
                    }
                    2 -> showLiveModifierDialog()
                    3 -> onOpenGamepadConfig()
                    4 -> onRightClick()
                    5 -> onReturnToTitle()
                    6 -> onExitGame()
                }
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
    }

    private fun showSpeedSliderDialog() {
        val ctx = themedContext()
        val accent = gameAccent()
        var selectedPct = AppSettings.getGameSpeedPercent(activity, gameId)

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

        dialogBuilder()
            .setTitle(R.string.ingame_speed)
            .setView(box)
            .setPositiveButton(R.string.ok) { _, _ ->
                AppSettings.setGameSpeedPercent(activity, gameId, selectedPct)
                refreshSpeedBadge(selectedPct)
                onSpeedChanged(selectedPct)
            }
            .setNeutralButton("1.0x") { _, _ ->
                AppSettings.setGameSpeedPercent(activity, gameId, 100)
                refreshSpeedBadge(100)
                onSpeedChanged(100)
            }
            .show()
    }

    private fun showLiveModifierDialog() {
        if (activity.isFinishing || activity.isDestroyed) return
        val ctx = themedContext()
        val accent = gameAccent()
        val presets = GameCatalog.findById(gameId)?.modifierPresets.orEmpty()

        val scroll = ScrollView(ctx)
        val box = LinearLayout(ctx).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(18), dp(12), dp(18), dp(12))
        }
        scroll.addView(box)

        val dialogDismissed = AtomicBoolean(false)
        var dialogRef: AlertDialog? = null
        val presetBindings = ArrayList<Triple<Int, String, TextView>>(presets.size)

        fun isDialogAlive(): Boolean =
            !dialogDismissed.get() && !activity.isFinishing && !activity.isDestroyed && dialogRef?.isShowing == true

        fun refreshPresetLabelsOnIo(writtenAddr: Int? = null, fallbackValue: Long? = null): Long? {
            var writtenReadBack: Long? = null
            val updates = ArrayList<Pair<TextView, String>>(presetBindings.size)
            for ((addr, prefix, label) in presetBindings) {
                if (dialogDismissed.get() || ioExecutor.isShutdown || activity.isFinishing || activity.isDestroyed) {
                    break
                }
                val curVal = runCatching { EushullyBridge.nativeReadGlobalInt(addr) }.getOrDefault(Long.MIN_VALUE)
                if (writtenAddr != null && addr == writtenAddr && curVal != Long.MIN_VALUE) {
                    writtenReadBack = curVal
                }
                val valueText = if (curVal == Long.MIN_VALUE) "?" else curVal.toString()
                updates.add(label to "$prefix = $valueText")
            }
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
                    }
                }
            }
            return writtenReadBack ?: fallbackValue
        }

        for (preset in presets) {
            val prefix = "${preset.label(activity)}  [0x${preset.address.toString(16).uppercase(Locale.ROOT)}]"
            val label = TextView(ctx).apply {
                text = "$prefix = ..."
                textSize = 13f
                typeface = Typeface.DEFAULT_BOLD
                setTextColor(ctx.getColor(R.color.ui_text_primary))
            }
            presetBindings.add(Triple(preset.address, prefix, label))
            val row = LinearLayout(ctx).apply {
                orientation = LinearLayout.HORIZONTAL
                setPadding(0, dp(5), 0, dp(12))
            }
            for (qv in preset.quickValues) {
                val b = Button(ctx).apply {
                    text = qv.toString()
                    textSize = 12f
                    isAllCaps = false
                    UiKit.styleTonalAccentButton(this, accent)
                    setOnClickListener { view ->
                        view.isEnabled = false
                        val targetAddr = preset.address
                        val submitted = runVmIo {
                            val ok = runCatching {
                                EushullyBridge.nativeWriteGlobalInt(targetAddr, qv)
                            }.getOrDefault(false)
                            val displayVal = if (ok) (refreshPresetLabelsOnIo(targetAddr, qv) ?: qv) else qv
                            activity.runOnUiThread {
                                view.isEnabled = true
                                if (!activity.isFinishing && !activity.isDestroyed) {
                                    Toast.makeText(
                                        activity,
                                        if (ok) "OK: $displayVal" else "Write failed",
                                        Toast.LENGTH_SHORT
                                    ).show()
                                }
                            }
                        }
                        if (!submitted) view.isEnabled = true
                    }
                }
                row.addView(b, LinearLayout.LayoutParams(0, dp(38), 1f).apply { marginEnd = dp(6) })
            }
            box.addView(label)
            box.addView(row)
        }

        val customTitle = TextView(ctx).apply {
            text = tr("自定义全局变量 (Hex/Dec 地址)", "カスタム変数 (Hex/Dec)", "Custom Global Variable (Hex/Dec)")
            typeface = Typeface.DEFAULT_BOLD
            textSize = 13.5f
            setTextColor(ctx.getColor(R.color.ui_text_primary))
            setPadding(0, dp(6), 0, dp(4))
        }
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
                view.isEnabled = false
                val submitted = runVmIo {
                    val ok = runCatching { EushullyBridge.nativeWriteGlobalInt(addr, v) }.getOrDefault(false)
                    val displayVal = if (ok) (refreshPresetLabelsOnIo(addr, v) ?: v) else v
                    activity.runOnUiThread {
                        view.isEnabled = true
                        if (!activity.isFinishing && !activity.isDestroyed) {
                            Toast.makeText(activity, if (ok) "OK: $displayVal" else "Write failed", Toast.LENGTH_SHORT).show()
                        }
                    }
                }
                if (!submitted) view.isEnabled = true
            }
        }
        btnRow.addView(btnRead, LinearLayout.LayoutParams(0, dp(40), 1f).apply { marginEnd = dp(8) })
        btnRow.addView(btnWrite, LinearLayout.LayoutParams(0, dp(40), 1f))

        box.addView(customTitle)
        box.addView(addrInput)
        box.addView(valInput)
        box.addView(btnRow)

        val dlg = dialogBuilder()
            .setTitle(R.string.ingame_modifier)
            .setView(scroll)
            .setPositiveButton(R.string.ok, null)
            .show()
        dialogRef = dlg
        dlg.setOnDismissListener { dialogDismissed.set(true) }

        if (presetBindings.isNotEmpty()) {
            runVmIo {
                refreshPresetLabelsOnIo()
            }
        }
    }

    private fun parseAddr(s: String): Int? {
        val t = s.trim()
        return if (t.startsWith("0x", ignoreCase = true)) t.substring(2).toIntOrNull(16) else t.toIntOrNull()
    }
}
