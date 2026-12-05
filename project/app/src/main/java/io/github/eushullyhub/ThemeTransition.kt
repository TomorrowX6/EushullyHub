package io.github.eushullyhub

import android.animation.Animator
import android.animation.AnimatorListenerAdapter
import android.animation.ValueAnimator
import android.app.Activity
import android.content.Context
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Paint
import android.graphics.PorterDuff
import android.graphics.PorterDuffXfermode
import android.graphics.RadialGradient
import android.graphics.Rect
import android.graphics.Shader
import android.os.Build
import android.os.SystemClock
import android.view.MotionEvent
import android.view.View
import android.view.ViewGroup
import android.view.ViewTreeObserver
import android.view.animation.PathInterpolator
import kotlin.math.hypot
import kotlin.math.max
import kotlin.math.min

/**
 * Smooth full-window transition for light/dark theme and palette switches across
 * Activity recreation. Captures the previous window surface before recreate() and
 * reveals the newly themed Activity via a soft-feathered circular wave (when
 * anchored to a tapped control) or a gentle cross-fade.
 */
object ThemeTransition {
    private const val REVEAL_DURATION_MS = 420L
    private const val FADE_DURATION_MS = 260L
    private const val PENDING_MAX_AGE_MS = 2_000L
    private const val OVERLAY_TAG = "eushullyhub_theme_transition_overlay"

    private data class Pending(
        val activityClassName: String,
        val bitmap: Bitmap,
        val anchorX: Float?,
        val anchorY: Float?,
        val circularReveal: Boolean,
        val createdAtMs: Long,
    )

    private var pending: Pending? = null

    fun hasPendingFor(activity: Activity): Boolean {
        val current = pending ?: return false
        if (SystemClock.uptimeMillis() - current.createdAtMs > PENDING_MAX_AGE_MS) {
            clearPending()
            return false
        }
        return current.activityClassName == activity::class.java.name
    }

    fun clearPending() {
        val old = pending
        pending = null
        if (old != null && !old.bitmap.isRecycled) {
            old.bitmap.recycle()
        }
    }

    @Suppress("DEPRECATION")
    fun recreateAnimated(
        activity: Activity,
        anchorView: View? = null,
        circularReveal: Boolean = anchorView != null,
        beforeRecreate: (() -> Unit)? = null,
    ) {
        if (activity.isFinishing || activity.isDestroyed) {
            beforeRecreate?.invoke()
            return
        }

        val captured = captureWindow(activity, anchorView, circularReveal)
        beforeRecreate?.invoke()
        if (captured != null) {
            clearPending()
            pending = captured
        }

        activity.recreate()
        if (captured != null) {
            if (Build.VERSION.SDK_INT >= 34) {
                activity.overrideActivityTransition(Activity.OVERRIDE_TRANSITION_OPEN, 0, 0)
                activity.overrideActivityTransition(Activity.OVERRIDE_TRANSITION_CLOSE, 0, 0)
            } else {
                activity.overridePendingTransition(0, 0)
            }
        }
    }

    fun attachIfPending(activity: Activity) {
        val current = pending ?: return
        if (current.activityClassName != activity::class.java.name) return
        pending = null

        if (SystemClock.uptimeMillis() - current.createdAtMs > PENDING_MAX_AGE_MS ||
            current.bitmap.isRecycled ||
            activity.isFinishing ||
            activity.isDestroyed
        ) {
            if (!current.bitmap.isRecycled) current.bitmap.recycle()
            return
        }

        val decor = activity.window?.decorView as? ViewGroup
        if (decor == null) {
            current.bitmap.recycle()
            return
        }

        removeExistingOverlay(decor)

        val overlay = ThemeRevealOverlayView(
            context = activity,
            snapshot = current.bitmap,
            anchorX = current.anchorX,
            anchorY = current.anchorY,
            circularReveal = current.circularReveal,
        ).apply {
            tag = OVERLAY_TAG
            outlineProvider = null
            translationZ = 1000f
        }

        decor.addView(
            overlay,
            ViewGroup.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.MATCH_PARENT,
            )
        )

        val vto = decor.viewTreeObserver
        vto.addOnPreDrawListener(object : ViewTreeObserver.OnPreDrawListener {
            override fun onPreDraw(): Boolean {
                if (decor.viewTreeObserver.isAlive) {
                    decor.viewTreeObserver.removeOnPreDrawListener(this)
                }
                overlay.startTransition {
                    if (overlay.parent === decor) {
                        decor.removeView(overlay)
                    }
                    overlay.release()
                }
                return true
            }
        })
    }

    fun cleanup(activity: Activity) {
        val decor = activity.window?.decorView as? ViewGroup
        if (decor != null) {
            removeExistingOverlay(decor)
        }
        if (activity.isFinishing && !activity.isChangingConfigurations &&
            pending?.activityClassName == activity::class.java.name
        ) {
            clearPending()
        }
    }

    private fun removeExistingOverlay(decor: ViewGroup) {
        val existing = decor.findViewWithTag<View>(OVERLAY_TAG)
        if (existing is ThemeRevealOverlayView) {
            existing.cancelAndRelease()
        }
        if (existing != null && existing.parent === decor) {
            decor.removeView(existing)
        }
    }

    private fun captureWindow(
        activity: Activity,
        anchorView: View?,
        circularReveal: Boolean,
    ): Pending? {
        if (!ValueAnimator.areAnimatorsEnabled()) return null
        val decor = activity.window?.decorView ?: return null
        val width = decor.width
        val height = decor.height
        if (width <= 0 || height <= 0 || !decor.isLaidOut) return null

        val bitmap = try {
            Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888)
        } catch (_: OutOfMemoryError) {
            return null
        } catch (_: Throwable) {
            return null
        }

        try {
            val canvas = Canvas(bitmap)
            decor.draw(canvas)
        } catch (_: Throwable) {
            bitmap.recycle()
            return null
        }

        var cx: Float? = null
        var cy: Float? = null
        if (circularReveal && anchorView != null && anchorView.width > 0 && anchorView.height > 0) {
            val loc = IntArray(2)
            anchorView.getLocationInWindow(loc)
            cx = (loc[0] + anchorView.width * 0.5f).coerceIn(0f, width.toFloat())
            cy = (loc[1] + anchorView.height * 0.5f).coerceIn(0f, height.toFloat())
        }

        return Pending(
            activityClassName = activity::class.java.name,
            bitmap = bitmap,
            anchorX = cx,
            anchorY = cy,
            circularReveal = circularReveal && cx != null && cy != null,
            createdAtMs = SystemClock.uptimeMillis(),
        )
    }

    private class ThemeRevealOverlayView(
        context: Context,
        private val snapshot: Bitmap,
        private val anchorX: Float?,
        private val anchorY: Float?,
        private val circularReveal: Boolean,
    ) : View(context) {
        private val bitmapPaint = Paint(Paint.ANTI_ALIAS_FLAG or Paint.FILTER_BITMAP_FLAG)
        private val clearPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            xfermode = PorterDuffXfermode(PorterDuff.Mode.DST_OUT)
        }
        private val destRect = Rect()
        private val featherColors = intArrayOf(0xFF000000.toInt(), 0xFF000000.toInt(), 0x00000000)
        private val featherStops = FloatArray(3)
        private var progress = 0f
        private var animator: ValueAnimator? = null
        private var released = false

        init {
            isClickable = false
            isFocusable = false
            importantForAccessibility = IMPORTANT_FOR_ACCESSIBILITY_NO
        }

        override fun onAttachedToWindow() {
            super.onAttachedToWindow()
            if (circularReveal) {
                setLayerType(
                    if (isHardwareAccelerated) LAYER_TYPE_HARDWARE else LAYER_TYPE_SOFTWARE,
                    null
                )
            }
        }

        override fun onTouchEvent(event: MotionEvent?): Boolean = false

        fun startTransition(onEnd: () -> Unit) {
            if (released || snapshot.isRecycled) {
                onEnd()
                return
            }
            animator?.cancel()
            val anim = ValueAnimator.ofFloat(0f, 1f).apply {
                duration = if (circularReveal) REVEAL_DURATION_MS else FADE_DURATION_MS
                interpolator = if (circularReveal) {
                    PathInterpolator(0.4f, 0f, 0.2f, 1f)
                } else {
                    PathInterpolator(0.2f, 0f, 0f, 1f)
                }
                addUpdateListener { va ->
                    val value = va.animatedValue as Float
                    progress = value
                    if (!circularReveal) {
                        alpha = 1f - value
                    } else if (value > 0.90f) {
                        alpha = ((1f - value) / 0.10f).coerceIn(0f, 1f)
                    }
                    invalidate()
                }
                addListener(object : AnimatorListenerAdapter() {
                    private var finished = false
                    private fun finishOnce() {
                        if (!finished) {
                            finished = true
                            onEnd()
                        }
                    }

                    override fun onAnimationEnd(animation: Animator) = finishOnce()
                    override fun onAnimationCancel(animation: Animator) = finishOnce()
                })
            }
            animator = anim
            anim.start()
        }

        fun cancelAndRelease() {
            animator?.cancel()
            animator = null
            release()
        }

        fun release() {
            if (released) return
            released = true
            animator = null
            clearPaint.shader = null
            if (!snapshot.isRecycled) {
                snapshot.recycle()
            }
        }

        override fun onDraw(canvas: Canvas) {
            if (released || snapshot.isRecycled) return
            val w = width
            val h = height
            if (w <= 0 || h <= 0) return

            destRect.set(0, 0, w, h)
            canvas.drawBitmap(snapshot, null, destRect, bitmapPaint)

            if (circularReveal && progress > 0f) {
                val cx = anchorX ?: (w * 0.5f)
                val cy = anchorY ?: (h * 0.5f)
                val maxDx = max(cx, w - cx)
                val maxDy = max(cy, h - cy)
                val maxRadius = hypot(maxDx.toDouble(), maxDy.toDouble()).toFloat()
                val feather = (min(w, h) * 0.14f).coerceIn(48f, 160f)
                val outerRadius = ((maxRadius + feather) * progress).coerceAtLeast(0.5f)
                val innerRadius = (outerRadius - feather).coerceAtLeast(0f)
                val innerStop = (innerRadius / outerRadius).coerceIn(0f, 0.98f)
                featherStops[0] = 0f
                featherStops[1] = innerStop
                featherStops[2] = 1f
                clearPaint.shader = RadialGradient(
                    cx, cy, outerRadius,
                    featherColors, featherStops,
                    Shader.TileMode.CLAMP
                )
                canvas.drawCircle(cx, cy, outerRadius, clearPaint)
            }
        }
    }
}
