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
import android.view.WindowManager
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
import java.util.concurrent.atomic.AtomicInteger
import java.util.concurrent.atomic.AtomicReference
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
        showDialogSafely(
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
                writeAndRefresh(addr, v, view, refreshParty = charSpec != null)
            }
        }
        btnRow.addView(btnRead, LinearLayout.LayoutParams(0, dp(40), 1f).apply { marginEnd = dp(8) })
        btnRow.addView(btnWrite, LinearLayout.LayoutParams(0, dp(40), 1f))

        box.addView(customTitle)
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

    private fun parseAddr(s: String): Int? {
        val t = s.trim()
        return if (t.startsWith("0x", ignoreCase = true)) t.substring(2).toIntOrNull(16) else t.toIntOrNull()
    }
}
