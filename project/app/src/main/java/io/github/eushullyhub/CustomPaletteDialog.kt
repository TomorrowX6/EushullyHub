package io.github.eushullyhub

import android.app.Activity
import android.app.AlertDialog
import android.content.Context
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.LinearGradient
import android.graphics.Paint
import android.graphics.RectF
import android.graphics.Shader
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.text.Editable
import android.text.InputFilter
import android.text.InputType
import android.text.TextWatcher
import android.view.Gravity
import android.view.MotionEvent
import android.view.View
import android.view.ViewGroup
import android.widget.EditText
import android.widget.HorizontalScrollView
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import kotlin.math.min

/**
 * Interactive Material-styled custom color palette picker dialog:
 * 2D Saturation/Value panel, rainbow Hue slider, curated quick-pick color dots,
 * live Hex (#RRGGBB) input, and live tri-tone light/dark palette preview.
 */
object CustomPaletteDialog {
    private val QUICK_SEEDS = intArrayOf(
        0xFFD84374.toInt(), // Rose
        0xFFC62828.toInt(), // Crimson
        0xFFE65100.toInt(), // Coral Orange
        0xFFB87300.toInt(), // Honey Gold
        0xFF2E7D32.toInt(), // Emerald
        0xFF00838F.toInt(), // Deep Teal
        0xFF1565C0.toInt(), // Cobalt Blue
        0xFF7B1FA2.toInt(), // Royal Orchid
    )

    fun show(
        activity: Activity,
        initialColor: Int,
        onApply: (Int) -> Unit,
    ): AlertDialog {
        val hsv = FloatArray(3)
        Color.colorToHSV(CustomPalette.sanitizeSeed(initialColor), hsv)
        var currentHue = hsv[0]
        var currentSat = hsv[1].coerceIn(0f, 1f)
        var currentVal = hsv[2].coerceIn(0f, 1f)
        var selectedColor = CustomPalette.sanitizeSeed(initialColor)
        var updatingHex = false
        var dialogRef: AlertDialog? = null

        val dp = { v: Int -> UiKit.dpInt(activity, v) }
        val night = UiKit.isNight(activity)
        val textPrimary = activity.getColor(R.color.ui_text_primary)
        val textSecondary = activity.getColor(R.color.ui_text_secondary)
        val outlineColor = activity.getColor(R.color.ui_outline)

        val root = LinearLayout(activity).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(20), dp(10), dp(20), dp(6))
        }

        // 1. Live tri-tone preview header card
        val previewCard = LinearLayout(activity).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(dp(12), dp(10), dp(12), dp(10))
        }
        val previewSwatch = ImageView(activity).apply {
            importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_NO
        }
        previewCard.addView(previewSwatch, LinearLayout.LayoutParams(dp(54), dp(54)))

        val previewInfo = LinearLayout(activity).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(12), 0, 0, 0)
        }
        val previewHexText = TextView(activity).apply {
            textSize = 16f
            typeface = Typeface.MONOSPACE
            setTypeface(Typeface.MONOSPACE, Typeface.BOLD)
            setTextColor(textPrimary)
        }
        previewInfo.addView(previewHexText)

        val pillRow = LinearLayout(activity).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
        }
        fun makePreviewPill(labelRes: Int): TextView = TextView(activity).apply {
            text = activity.getString(labelRes)
            textSize = 11f
            setTypeface(null, Typeface.BOLD)
            setPadding(dp(8), dp(3), dp(8), dp(3))
        }
        val pillPrimary = makePreviewPill(R.string.custom_palette_preview_primary)
        val pillTonal = makePreviewPill(R.string.custom_palette_preview_container)
        val pillCanvas = makePreviewPill(R.string.custom_palette_preview_surface)
        pillRow.addView(pillPrimary, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT).apply {
            marginEnd = dp(6)
        })
        pillRow.addView(pillTonal, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT).apply {
            marginEnd = dp(6)
        })
        pillRow.addView(pillCanvas)
        val pillScroller = HorizontalScrollView(activity).apply {
            isHorizontalScrollBarEnabled = false
            overScrollMode = View.OVER_SCROLL_NEVER
            addView(pillRow)
        }
        previewInfo.addView(
            pillScroller,
            LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT).apply {
                topMargin = dp(6)
            }
        )
        previewCard.addView(
            previewInfo,
            LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f)
        )
        root.addView(
            previewCard,
            LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT).apply {
                bottomMargin = dp(12)
            }
        )

        // 2. Interactive 2D Saturation / Value panel
        lateinit var satValPanel: SatValPanelView
        lateinit var hueBar: HueBarView
        lateinit var hexInput: EditText
        val quickDots = ArrayList<QuickSeedDotView>(QUICK_SEEDS.size)

        fun refreshPreview(syncHexInput: Boolean) {
            val tokens = CustomPalette.derive(selectedColor, night)
            previewCard.background = GradientDrawable().apply {
                cornerRadius = UiKit.dp(activity, 14f)
                setColor(tokens.bg)
                setStroke(dp(1).coerceAtLeast(1), outlineColor)
            }
            previewSwatch.setImageDrawable(
                UiKit.paletteSwatchDrawable(
                    context = activity,
                    primary = tokens.primary,
                    onPrimary = tokens.onPrimary,
                    tonalBg = tokens.tonePrimaryBg,
                    canvasBg = tokens.bg,
                    selected = true,
                )
            )
            val hex = CustomPalette.formatHex(selectedColor)
            previewHexText.text = hex

            pillPrimary.setTextColor(tokens.onPrimary)
            pillPrimary.background = GradientDrawable().apply {
                cornerRadius = UiKit.dp(activity, 100f)
                setColor(tokens.primary)
            }
            pillTonal.setTextColor(tokens.tonePrimaryFg)
            pillTonal.background = GradientDrawable().apply {
                cornerRadius = UiKit.dp(activity, 100f)
                setColor(tokens.tonePrimaryBg)
            }
            pillCanvas.setTextColor(textSecondary)
            pillCanvas.background = GradientDrawable().apply {
                cornerRadius = UiKit.dp(activity, 100f)
                setColor(tokens.surface)
                setStroke(dp(1).coerceAtLeast(1), outlineColor)
            }

            for (dot in quickDots) {
                dot.setRingSelected(dot.seedColor == selectedColor, tokens.primary)
            }
            if (syncHexInput) {
                updatingHex = true
                hexInput.setText(hex)
                hexInput.setSelection(hex.length)
                updatingHex = false
            }
            dialogRef?.let { UiKit.tintAlertDialog(it, tokens.primary) }
        }

        satValPanel = SatValPanelView(activity).apply {
            setHsv(currentHue, currentSat, currentVal)
            onSatValChanged = { s, v ->
                currentSat = s
                currentVal = v
                selectedColor = Color.HSVToColor(floatArrayOf(currentHue, currentSat, currentVal))
                refreshPreview(syncHexInput = true)
            }
        }
        root.addView(
            satValPanel,
            LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, dp(156)).apply {
                bottomMargin = dp(12)
            }
        )

        // 3. Interactive Rainbow Hue slider
        hueBar = HueBarView(activity).apply {
            setHue(currentHue)
            onHueChanged = { h ->
                currentHue = h
                satValPanel.setHsv(currentHue, currentSat, currentVal)
                selectedColor = Color.HSVToColor(floatArrayOf(currentHue, currentSat, currentVal))
                refreshPreview(syncHexInput = true)
            }
        }
        root.addView(
            hueBar,
            LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, dp(28)).apply {
                bottomMargin = dp(12)
            }
        )

        // 4. Quick curated seed dots (equal-weight slots so dots never clip on narrow dialogs)
        val quickRow = LinearLayout(activity).apply {
            id = R.id.custom_palette_quick_row
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            weightSum = QUICK_SEEDS.size.toFloat()
        }
        for (seed in QUICK_SEEDS) {
            val dot = QuickSeedDotView(activity, seed, outlineColor).apply {
                isClickable = true
                isFocusable = true
                contentDescription = CustomPalette.formatHex(seed)
                setOnClickListener {
                    val picked = FloatArray(3)
                    Color.colorToHSV(seed, picked)
                    currentHue = picked[0]
                    currentSat = picked[1]
                    currentVal = picked[2]
                    selectedColor = seed
                    hueBar.setHue(currentHue)
                    satValPanel.setHsv(currentHue, currentSat, currentVal)
                    refreshPreview(syncHexInput = true)
                }
            }
            quickDots.add(dot)
            quickRow.addView(dot, LinearLayout.LayoutParams(0, dp(32), 1f))
        }
        root.addView(
            quickRow,
            LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT).apply {
                bottomMargin = dp(12)
            }
        )

        // 5. Hex color input row (#RRGGBB)
        val hexRow = LinearLayout(activity).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
        }
        val hexLabel = TextView(activity).apply {
            text = activity.getString(R.string.custom_palette_hex_label)
            textSize = 13.5f
            setTextColor(textSecondary)
        }
        hexRow.addView(
            hexLabel,
            LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT).apply {
                marginEnd = dp(10)
            }
        )
        hexInput = EditText(activity).apply {
            id = R.id.custom_palette_hex_input
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS or InputType.TYPE_TEXT_FLAG_CAP_CHARACTERS
            typeface = Typeface.MONOSPACE
            textSize = 14.5f
            hint = "#D84374"
            setTextColor(textPrimary)
            setSingleLine(true)
            filters = arrayOf(InputFilter.LengthFilter(7))
            addTextChangedListener(object : TextWatcher {
                override fun beforeTextChanged(s: CharSequence?, start: Int, count: Int, after: Int) {}
                override fun onTextChanged(s: CharSequence?, start: Int, before: Int, count: Int) {}
                override fun afterTextChanged(s: Editable?) {
                    if (updatingHex) return
                    val parsed = CustomPalette.parseHex(s?.toString()) ?: return
                    selectedColor = parsed
                    val parsedHsv = FloatArray(3)
                    Color.colorToHSV(parsed, parsedHsv)
                    currentHue = parsedHsv[0]
                    currentSat = parsedHsv[1]
                    currentVal = parsedHsv[2]
                    hueBar.setHue(currentHue)
                    satValPanel.setHsv(currentHue, currentSat, currentVal)
                    refreshPreview(syncHexInput = false)
                }
            })
        }
        hexRow.addView(hexInput, LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f))
        root.addView(hexRow, LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT))

        refreshPreview(syncHexInput = true)

        val scroller = ScrollView(activity).apply {
            isFillViewport = false
            addView(root)
        }

        val dlg = AlertDialog.Builder(activity)
            .setTitle(R.string.custom_palette_title)
            .setView(scroller)
            .setPositiveButton(R.string.custom_palette_apply) { d, _ ->
                d.dismiss()
                onApply(selectedColor)
            }
            .setNegativeButton(R.string.cancel, null)
            .show()

        dialogRef = dlg
        CustomPalette.applyToDialog(dlg)
        val initialTokens = CustomPalette.derive(selectedColor, night)
        UiKit.tintAlertDialog(dlg, initialTokens.primary)
        return dlg
    }

    private class SatValPanelView(context: Context) : View(context) {
        private val radius = UiKit.dp(context, 14f)
        private val thumbRadius = UiKit.dp(context, 9f)
        private val satPaint = Paint(Paint.ANTI_ALIAS_FLAG)
        private val valPaint = Paint(Paint.ANTI_ALIAS_FLAG)
        private val borderPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            style = Paint.Style.STROKE
            strokeWidth = UiKit.dp(context, 1f).coerceAtLeast(1f)
            color = context.getColor(R.color.ui_outline)
        }
        private val thumbOuterPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            style = Paint.Style.STROKE
            strokeWidth = UiKit.dp(context, 2.5f)
            color = Color.WHITE
        }
        private val thumbInnerPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            style = Paint.Style.STROKE
            strokeWidth = UiKit.dp(context, 1.2f)
            color = 0x99000000.toInt()
        }
        private val thumbFillPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            style = Paint.Style.FILL
        }
        private val rect = RectF()

        private var hue = 0f
        private var sat = 1f
        private var value = 1f
        var onSatValChanged: ((Float, Float) -> Unit)? = null

        fun setHsv(h: Float, s: Float, v: Float) {
            hue = h.coerceIn(0f, 360f)
            sat = s.coerceIn(0f, 1f)
            value = v.coerceIn(0f, 1f)
            rebuildShaders()
            invalidate()
        }

        override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
            super.onSizeChanged(w, h, oldw, oldh)
            rect.set(0f, 0f, w.toFloat(), h.toFloat())
            rebuildShaders()
        }

        private fun rebuildShaders() {
            if (rect.width() <= 0f || rect.height() <= 0f) return
            val pureHue = Color.HSVToColor(floatArrayOf(hue, 1f, 1f))
            satPaint.shader = LinearGradient(
                0f, 0f, rect.width(), 0f,
                Color.WHITE, pureHue, Shader.TileMode.CLAMP
            )
            valPaint.shader = LinearGradient(
                0f, 0f, 0f, rect.height(),
                Color.TRANSPARENT, Color.BLACK, Shader.TileMode.CLAMP
            )
        }

        override fun onDraw(canvas: Canvas) {
            if (rect.width() <= 0f || rect.height() <= 0f) return
            canvas.drawRoundRect(rect, radius, radius, satPaint)
            canvas.drawRoundRect(rect, radius, radius, valPaint)
            canvas.drawRoundRect(rect, radius, radius, borderPaint)

            val thumbMargin = thumbRadius + UiKit.dp(context, 2.5f)
            val tx = (sat * rect.width()).coerceIn(thumbMargin, (rect.width() - thumbMargin).coerceAtLeast(thumbMargin))
            val ty = ((1f - value) * rect.height()).coerceIn(thumbMargin, (rect.height() - thumbMargin).coerceAtLeast(thumbMargin))
            thumbFillPaint.color = Color.HSVToColor(floatArrayOf(hue, sat, value))
            canvas.drawCircle(tx, ty, thumbRadius - UiKit.dp(context, 1.5f), thumbFillPaint)
            canvas.drawCircle(tx, ty, thumbRadius, thumbOuterPaint)
            canvas.drawCircle(tx, ty, thumbRadius + UiKit.dp(context, 1.4f), thumbInnerPaint)
        }

        override fun onTouchEvent(event: MotionEvent): Boolean {
            when (event.actionMasked) {
                MotionEvent.ACTION_DOWN, MotionEvent.ACTION_MOVE -> {
                    parent?.requestDisallowInterceptTouchEvent(true)
                    if (width > 0 && height > 0) {
                        sat = (event.x / width.toFloat()).coerceIn(0f, 1f)
                        value = (1f - event.y / height.toFloat()).coerceIn(0f, 1f)
                        invalidate()
                        onSatValChanged?.invoke(sat, value)
                    }
                    return true
                }
                MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                    parent?.requestDisallowInterceptTouchEvent(false)
                    return true
                }
            }
            return super.onTouchEvent(event)
        }
    }

    private class HueBarView(context: Context) : View(context) {
        private val spectrumColors = intArrayOf(
            Color.RED, Color.YELLOW, Color.GREEN, Color.CYAN, Color.BLUE, Color.MAGENTA, Color.RED
        )
        private val barPaint = Paint(Paint.ANTI_ALIAS_FLAG)
        private val borderPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            style = Paint.Style.STROKE
            strokeWidth = UiKit.dp(context, 1f).coerceAtLeast(1f)
            color = context.getColor(R.color.ui_outline)
        }
        private val thumbFillPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.FILL }
        private val thumbStrokePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            style = Paint.Style.STROKE
            strokeWidth = UiKit.dp(context, 2.5f)
            color = Color.WHITE
        }
        private val thumbShadowPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            style = Paint.Style.STROKE
            strokeWidth = UiKit.dp(context, 1.2f)
            color = 0x80000000.toInt()
        }
        private val rect = RectF()
        private var hue = 0f
        var onHueChanged: ((Float) -> Unit)? = null

        fun setHue(h: Float) {
            hue = h.coerceIn(0f, 360f)
            invalidate()
        }

        override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
            super.onSizeChanged(w, h, oldw, oldh)
            val padY = h * 0.18f
            rect.set(h * 0.5f, padY, (w - h * 0.5f).coerceAtLeast(h * 0.5f + 1f), h - padY)
            barPaint.shader = LinearGradient(
                rect.left, 0f, rect.right, 0f,
                spectrumColors, null, Shader.TileMode.CLAMP
            )
        }

        override fun onDraw(canvas: Canvas) {
            if (width <= 0 || height <= 0) return
            val barRadius = rect.height() / 2f
            canvas.drawRoundRect(rect, barRadius, barRadius, barPaint)
            canvas.drawRoundRect(rect, barRadius, barRadius, borderPaint)

            val fraction = (hue / 360f).coerceIn(0f, 1f)
            val cx = rect.left + fraction * rect.width()
            val cy = height * 0.5f
            val r = (height * 0.42f).coerceAtLeast(UiKit.dp(context, 8f))
            thumbFillPaint.color = Color.HSVToColor(floatArrayOf(hue, 1f, 1f))
            canvas.drawCircle(cx, cy, r, thumbFillPaint)
            canvas.drawCircle(cx, cy, r, thumbStrokePaint)
            canvas.drawCircle(cx, cy, r + UiKit.dp(context, 1.3f), thumbShadowPaint)
        }

        override fun onTouchEvent(event: MotionEvent): Boolean {
            when (event.actionMasked) {
                MotionEvent.ACTION_DOWN, MotionEvent.ACTION_MOVE -> {
                    parent?.requestDisallowInterceptTouchEvent(true)
                    if (rect.width() > 0f) {
                        val frac = ((event.x - rect.left) / rect.width()).coerceIn(0f, 1f)
                        hue = frac * 360f
                        invalidate()
                        onHueChanged?.invoke(hue)
                    }
                    return true
                }
                MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                    parent?.requestDisallowInterceptTouchEvent(false)
                    return true
                }
            }
            return super.onTouchEvent(event)
        }
    }

    private class QuickSeedDotView(
        context: Context,
        val seedColor: Int,
        outlineColor: Int,
    ) : View(context) {
        private val gap = UiKit.dp(context, 2.5f)
        private val maxRadius = UiKit.dp(context, 12.5f)
        private val ringStrokeWidth = UiKit.dp(context, 2f)
        private val fillPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            style = Paint.Style.FILL
            color = seedColor
        }
        private val strokePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            style = Paint.Style.STROKE
            strokeWidth = UiKit.dp(context, 1f).coerceAtLeast(1f)
            color = outlineColor
        }
        private val selectedRingPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            style = Paint.Style.STROKE
            strokeWidth = ringStrokeWidth
            color = seedColor
        }
        private var ringSelected = false

        fun setRingSelected(selected: Boolean, ringColor: Int) {
            if (ringSelected == selected && selectedRingPaint.color == ringColor) return
            ringSelected = selected
            selectedRingPaint.color = ringColor
            invalidate()
        }

        override fun onDraw(canvas: Canvas) {
            if (width <= 0 || height <= 0) return
            val cx = width * 0.5f
            val cy = height * 0.5f
            val outerRadius = (min(width, height) * 0.5f - gap).coerceAtMost(maxRadius)
            if (outerRadius <= 1f) return
            if (ringSelected) {
                val ringRadius = (outerRadius - ringStrokeWidth * 0.5f).coerceAtLeast(1f)
                val innerRadius = (outerRadius - ringStrokeWidth - UiKit.dp(context, 2f)).coerceAtLeast(1f)
                canvas.drawCircle(cx, cy, ringRadius, selectedRingPaint)
                canvas.drawCircle(cx, cy, innerRadius, fillPaint)
            } else {
                canvas.drawCircle(cx, cy, outerRadius, fillPaint)
                canvas.drawCircle(cx, cy, outerRadius - strokePaint.strokeWidth * 0.5f, strokePaint)
            }
        }
    }
}
