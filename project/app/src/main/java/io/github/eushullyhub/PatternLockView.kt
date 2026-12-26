package io.github.eushullyhub

import android.content.Context
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.Path
import android.util.AttributeSet
import android.view.HapticFeedbackConstants
import android.view.MotionEvent
import android.view.View
import kotlin.math.hypot
import kotlin.math.min

/**
 * Interactive 3x3 pattern lock grid (dots 0..8) with intermediate-dot auto-connection,
 * active ring glow, error flash state, and haptic feedback.
 */
class PatternLockView @JvmOverloads constructor(
    context: Context,
    attrs: AttributeSet? = null
) : View(context, attrs) {

    interface Listener {
        fun onPatternStart() {}
        fun onPatternComplete(pattern: List<Int>)
    }

    private val selectedDots = ArrayList<Int>(9)
    private val dotX = FloatArray(9)
    private val dotY = FloatArray(9)
    private var hitRadius = 0f
    private var dotRadius = 0f
    private var ringRadius = 0f

    private var touchX = 0f
    private var touchY = 0f
    private var drawing = false
    private var isError = false
    private var inputEnabled = true

    private var accentColor = UiKit.accentOnSurface(context, UiKit.primaryColor(context))
    private val errorColor = Color.parseColor("#D32F2F")
    private val idleDotColor = context.getColor(R.color.ui_text_tertiary)
    private val idleRingColor = Color.argb(
        38,
        Color.red(idleDotColor),
        Color.green(idleDotColor),
        Color.blue(idleDotColor)
    )

    private val dotPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.FILL }
    private val haloPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.FILL }
    private val ringPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE
        strokeWidth = UiKit.dpInt(context, 2).toFloat()
    }
    private val linePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE
        strokeCap = Paint.Cap.ROUND
        strokeJoin = Paint.Join.ROUND
        strokeWidth = UiKit.dpInt(context, 4).toFloat()
    }
    private val linePath = Path()

    private val clearErrorRunnable = Runnable {
        isError = false
        selectedDots.clear()
        drawing = false
        invalidate()
    }

    var listener: Listener? = null

    fun setAccentColor(color: Int) {
        accentColor = color
        invalidate()
    }

    fun setInputEnabled(enabled: Boolean) {
        inputEnabled = enabled
        alpha = if (enabled) 1f else 0.45f
        if (!enabled) {
            drawing = false
            invalidate()
        }
    }

    fun clearPattern() {
        removeCallbacks(clearErrorRunnable)
        isError = false
        selectedDots.clear()
        drawing = false
        invalidate()
    }

    fun showError(resetDelayMs: Long = 650L) {
        removeCallbacks(clearErrorRunnable)
        isError = true
        drawing = false
        invalidate()
        if (resetDelayMs > 0L) {
            postDelayed(clearErrorRunnable, resetDelayMs)
        }
    }

    /** Test helper to feed a pattern programmatically without touch coordinates. */
    fun simulatePattern(dots: List<Int>) {
        if (!inputEnabled) return
        clearPattern()
        listener?.onPatternStart()
        val normalized = PrivacyPreferences.normalizePattern(dots)
        selectedDots.addAll(normalized)
        invalidate()
        listener?.onPatternComplete(ArrayList(selectedDots))
    }

    override fun onMeasure(widthMeasureSpec: Int, heightMeasureSpec: Int) {
        val defaultSize = UiKit.dpInt(context, 260)
        val w = resolveSize(defaultSize, widthMeasureSpec)
        val h = resolveSize(defaultSize, heightMeasureSpec)
        val size = min(w, h)
        setMeasuredDimension(size, size)
    }

    override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
        super.onSizeChanged(w, h, oldw, oldh)
        val size = min(w - paddingLeft - paddingRight, h - paddingTop - paddingBottom).toFloat()
        val cell = size / 3f
        val startX = paddingLeft + (w - paddingLeft - paddingRight - size) / 2f
        val startY = paddingTop + (h - paddingTop - paddingBottom - size) / 2f
        for (i in 0 until 9) {
            val row = i / 3
            val col = i % 3
            dotX[i] = startX + cell * (col + 0.5f)
            dotY[i] = startY + cell * (row + 0.5f)
        }
        hitRadius = cell * 0.34f
        ringRadius = cell * 0.25f
        dotRadius = cell * 0.085f
    }

    override fun onDraw(canvas: Canvas) {
        super.onDraw(canvas)
        val activeColor = if (isError) errorColor else accentColor
        val activeHalo = Color.argb(38, Color.red(activeColor), Color.green(activeColor), Color.blue(activeColor))

        if (selectedDots.isNotEmpty()) {
            linePath.reset()
            val first = selectedDots[0]
            linePath.moveTo(dotX[first], dotY[first])
            for (i in 1 until selectedDots.size) {
                val idx = selectedDots[i]
                linePath.lineTo(dotX[idx], dotY[idx])
            }
            if (drawing) {
                linePath.lineTo(touchX, touchY)
            }
            linePaint.color = Color.argb(
                185,
                Color.red(activeColor),
                Color.green(activeColor),
                Color.blue(activeColor)
            )
            canvas.drawPath(linePath, linePaint)
        }

        for (i in 0 until 9) {
            val cx = dotX[i]
            val cy = dotY[i]
            val selected = selectedDots.contains(i)
            if (selected) {
                haloPaint.color = activeHalo
                canvas.drawCircle(cx, cy, ringRadius, haloPaint)
                ringPaint.color = activeColor
                canvas.drawCircle(cx, cy, ringRadius, ringPaint)
                dotPaint.color = activeColor
                canvas.drawCircle(cx, cy, dotRadius * 1.15f, dotPaint)
            } else {
                ringPaint.color = idleRingColor
                canvas.drawCircle(cx, cy, ringRadius * 0.85f, ringPaint)
                dotPaint.color = idleDotColor
                canvas.drawCircle(cx, cy, dotRadius, dotPaint)
            }
        }
    }

    override fun onTouchEvent(event: MotionEvent): Boolean {
        if (!inputEnabled) return false
        when (event.actionMasked) {
            MotionEvent.ACTION_DOWN -> {
                parent?.requestDisallowInterceptTouchEvent(true)
                removeCallbacks(clearErrorRunnable)
                isError = false
                selectedDots.clear()
                touchX = event.x
                touchY = event.y
                drawing = true
                listener?.onPatternStart()
                detectHit(event.x, event.y)
                invalidate()
                return true
            }
            MotionEvent.ACTION_MOVE -> {
                if (!drawing) return false
                touchX = event.x
                touchY = event.y
                detectHit(event.x, event.y)
                invalidate()
                return true
            }
            MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                if (!drawing) return false
                drawing = false
                parent?.requestDisallowInterceptTouchEvent(false)
                invalidate()
                if (selectedDots.isNotEmpty()) {
                    listener?.onPatternComplete(ArrayList(selectedDots))
                }
                return true
            }
        }
        return super.onTouchEvent(event)
    }

    private fun detectHit(x: Float, y: Float) {
        for (i in 0 until 9) {
            if (selectedDots.contains(i)) continue
            if (hypot((x - dotX[i]).toDouble(), (y - dotY[i]).toDouble()) <= hitRadius) {
                if (selectedDots.isNotEmpty()) {
                    val mid = PrivacyPreferences.intermediateDot(selectedDots.last(), i)
                    if (mid != null && !selectedDots.contains(mid)) {
                        selectedDots.add(mid)
                    }
                }
                selectedDots.add(i)
                performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                return
            }
        }
    }

    override fun onDetachedFromWindow() {
        removeCallbacks(clearErrorRunnable)
        super.onDetachedFromWindow()
    }
}
