package io.github.eushullyhub

import android.content.Context
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.view.Gravity
import android.view.MotionEvent
import android.widget.FrameLayout
import android.widget.TextView

/**
 * Translucent on-screen touch gamepad overlay modeled after AliceHub's virtual controls.
 * Maps directly to AGE Win32 VK codes (arrows, Enter, Space, Esc, Ctrl) and right-click.
 */
class VirtualGamepadView(
    context: Context,
    private val onKey: (vk: Int, pressed: Boolean) -> Unit,
    private val onRightClick: (pressed: Boolean) -> Unit
) : FrameLayout(context) {

    init {
        isClickable = false
        isFocusable = false
        buildLayout()
    }

    private fun dp(v: Int): Int = (v * resources.displayMetrics.density + 0.5f).toInt()

    private fun makeKeyButton(label: String, sizeDp: Int, action: (Boolean) -> Unit): TextView {
        val tv = TextView(context).apply {
            text = label
            textSize = 13f
            typeface = Typeface.DEFAULT_BOLD
            setTextColor(Color.WHITE)
            gravity = Gravity.CENTER
            background = GradientDrawable().apply {
                shape = GradientDrawable.OVAL
                setColor(0x66171A21)
                setStroke(dp(1), 0x88FFFFFF.toInt())
            }
            setOnTouchListener { v, ev ->
                when (ev.actionMasked) {
                    MotionEvent.ACTION_DOWN -> {
                        v.alpha = 1.0f
                        action(true)
                        true
                    }
                    MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                        v.alpha = 0.72f
                        action(false)
                        true
                    }
                    else -> true
                }
            }
            alpha = 0.72f
        }
        val sz = dp(sizeDp)
        tv.layoutParams = LayoutParams(sz, sz)
        return tv
    }

    private fun buildLayout() {
        val pad = dp(18)
        val btn = 48
        val step = dp(52)

        // Left D-Pad (Up / Down / Left / Right)
        val dpad = FrameLayout(context).apply {
            layoutParams = LayoutParams(step * 3, step * 3, Gravity.BOTTOM or Gravity.START).apply {
                setMargins(pad, 0, 0, pad)
            }
        }
        dpad.addView(makeKeyButton("▲", btn) { onKey(0x26, it) }.apply {
            (layoutParams as LayoutParams).apply { gravity = Gravity.TOP or Gravity.CENTER_HORIZONTAL }
        })
        dpad.addView(makeKeyButton("▼", btn) { onKey(0x28, it) }.apply {
            (layoutParams as LayoutParams).apply { gravity = Gravity.BOTTOM or Gravity.CENTER_HORIZONTAL }
        })
        dpad.addView(makeKeyButton("◀", btn) { onKey(0x25, it) }.apply {
            (layoutParams as LayoutParams).apply { gravity = Gravity.START or Gravity.CENTER_VERTICAL }
        })
        dpad.addView(makeKeyButton("▶", btn) { onKey(0x27, it) }.apply {
            (layoutParams as LayoutParams).apply { gravity = Gravity.END or Gravity.CENTER_VERTICAL }
        })
        addView(dpad)

        // Right Action Cluster (OK/Enter, Cancel/RClick, Space, Ctrl Skip)
        val actions = FrameLayout(context).apply {
            layoutParams = LayoutParams(step * 3, step * 3, Gravity.BOTTOM or Gravity.END).apply {
                setMargins(0, 0, pad, pad)
            }
        }
        actions.addView(makeKeyButton("确认", 54) { onKey(0x0D, it) }.apply {
            (layoutParams as LayoutParams).apply { gravity = Gravity.BOTTOM or Gravity.END }
        })
        actions.addView(makeKeyButton("右键", 50) { onRightClick(it) }.apply {
            (layoutParams as LayoutParams).apply {
                gravity = Gravity.BOTTOM or Gravity.START
                marginStart = dp(12)
            }
        })
        actions.addView(makeKeyButton("快进", 46) { onKey(0x11, it) }.apply {
            (layoutParams as LayoutParams).apply {
                gravity = Gravity.TOP or Gravity.END
                marginEnd = dp(4)
            }
        })
        actions.addView(makeKeyButton("ESC", 44) { onKey(0x1B, it) }.apply {
            (layoutParams as LayoutParams).apply {
                gravity = Gravity.TOP or Gravity.START
                marginStart = dp(14)
            }
        })
        addView(actions)
    }
}
