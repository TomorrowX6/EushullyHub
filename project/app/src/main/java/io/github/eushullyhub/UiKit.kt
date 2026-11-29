package io.github.eushullyhub

import android.content.Context
import android.content.res.ColorStateList
import android.content.res.Configuration
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.RectF
import android.graphics.Typeface
import android.graphics.drawable.Drawable
import android.graphics.drawable.GradientDrawable
import android.graphics.drawable.LayerDrawable
import android.graphics.drawable.RippleDrawable
import android.util.TypedValue
import android.widget.Button
import android.widget.ImageView
import android.widget.TextView

/**
 * AliceHub-style framework UI helper kit (zero AndroidX / Material Components dependencies).
 */
internal object UiKit {

    enum class Tone(val bgRes: Int, val fgRes: Int) {
        NEUTRAL(R.color.tone_neutral_bg, R.color.tone_neutral_fg),
        INFO(R.color.tone_info_bg, R.color.tone_info_fg),
        SUCCESS(R.color.tone_success_bg, R.color.tone_success_fg),
        WARNING(R.color.tone_warning_bg, R.color.tone_warning_fg),
        DANGER(R.color.tone_danger_bg, R.color.tone_danger_fg),
        PRIMARY(R.color.tone_primary_bg, R.color.tone_primary_fg),
    }

    fun dp(context: Context, value: Float): Float =
        value * context.resources.displayMetrics.density

    fun dpInt(context: Context, value: Int): Int =
        (value * context.resources.displayMetrics.density + 0.5f).toInt()

    fun isNight(context: Context): Boolean =
        (context.resources.configuration.uiMode and Configuration.UI_MODE_NIGHT_MASK) ==
            Configuration.UI_MODE_NIGHT_YES

    fun themeColor(context: Context, attrRes: Int, fallbackColorRes: Int): Int {
        val tv = TypedValue()
        return if (context.theme != null && context.theme.resolveAttribute(attrRes, tv, true)) {
            if (tv.resourceId != 0) context.getColor(tv.resourceId) else tv.data
        } else {
            context.getColor(fallbackColorRes)
        }
    }

    fun blendColors(base: Int, overlay: Int, overlayAlpha: Float): Int {
        val a = overlayAlpha.coerceIn(0f, 1f)
        val inv = 1f - a
        val r = (Color.red(base) * inv + Color.red(overlay) * a).toInt()
        val g = (Color.green(base) * inv + Color.green(overlay) * a).toInt()
        val b = (Color.blue(base) * inv + Color.blue(overlay) * a).toInt()
        return Color.rgb(r, g, b)
    }

    fun cardBackground(context: Context, accentColor: Int, radiusDp: Float = 16f): Drawable {
        val surface = themeColor(context, R.attr.uiSurface, R.color.ui_surface)
        val tint = if (isNight(context)) 0.10f else 0.05f
        val bg = GradientDrawable().apply {
            shape = GradientDrawable.RECTANGLE
            cornerRadius = dp(context, radiusDp)
            setColor(blendColors(surface, accentColor, tint))
            setStroke(dpInt(context, 1), context.getColor(R.color.ui_outline))
        }
        val mask = GradientDrawable().apply {
            shape = GradientDrawable.RECTANGLE
            cornerRadius = dp(context, radiusDp)
            setColor(Color.WHITE)
        }
        return RippleDrawable(ColorStateList.valueOf(context.getColor(R.color.ui_ripple)), bg, mask)
    }

    fun heroCardBackground(context: Context, accentColor: Int): Drawable {
        val surface = themeColor(context, R.attr.uiSurface, R.color.ui_surface)
        val topTint = if (isNight(context)) 0.18f else 0.10f
        val bottomTint = if (isNight(context)) 0.06f else 0.02f
        return GradientDrawable(
            GradientDrawable.Orientation.TL_BR,
            intArrayOf(
                blendColors(surface, accentColor, topTint),
                blendColors(surface, accentColor, bottomTint)
            )
        ).apply {
            cornerRadius = dp(context, 18f)
            setStroke(dpInt(context, 1), context.getColor(R.color.ui_outline))
        }
    }

    fun primaryButtonBackground(context: Context, accentColor: Int, enabled: Boolean = true): Drawable {
        val radius = dp(context, 14f)
        val fill = if (enabled) accentColor else context.getColor(R.color.ui_btn_disabled)
        val shape = GradientDrawable().apply {
            cornerRadius = radius
            setColor(fill)
        }
        val mask = GradientDrawable().apply {
            cornerRadius = radius
            setColor(Color.WHITE)
        }
        return RippleDrawable(ColorStateList.valueOf(context.getColor(R.color.ui_ripple_on_color)), shape, mask)
    }

    fun applyChip(view: TextView, label: CharSequence, tone: Tone) {
        val ctx = view.context
        view.text = label
        view.setTextColor(ctx.getColor(tone.fgRes))
        view.background = GradientDrawable().apply {
            shape = GradientDrawable.RECTANGLE
            cornerRadius = dp(ctx, 999f)
            setColor(ctx.getColor(tone.bgRes))
        }
    }

    fun applyActionRowIcon(button: Button, iconRes: Int, tintColor: Int) {
        val ctx = button.context
        val d = ctx.getDrawable(iconRes)?.mutate() ?: return
        val size = dpInt(ctx, 20)
        d.setBounds(0, 0, size, size)
        d.setTint(tintColor)
        val chevron = ctx.getDrawable(R.drawable.ic_chevron_right)?.mutate()
        chevron?.setBounds(0, 0, size, size)
        chevron?.setTint(ctx.getColor(R.color.ui_text_tertiary))
        button.setCompoundDrawablesRelative(d, null, chevron, null)
        button.compoundDrawablePadding = dpInt(ctx, 12)
    }

    fun bindGameMonogram(imageView: ImageView, desc: GameDescriptor, installed: Boolean) {
        val ctx = imageView.context
        val size = dpInt(ctx, 80)
        val bmp = Bitmap.createBitmap(size, size, Bitmap.Config.ARGB_8888)
        val canvas = Canvas(bmp)
        val bgColor = if (installed) desc.accentColor else blendColors(0xFF475569.toInt(), desc.accentColor, 0.25f)
        val darkColor = blendColors(bgColor, Color.BLACK, 0.35f)
        val bg = GradientDrawable(
            GradientDrawable.Orientation.TL_BR,
            intArrayOf(bgColor, darkColor)
        ).apply {
            cornerRadius = dp(ctx, 16f)
            setBounds(0, 0, size, size)
        }
        bg.draw(canvas)

        val borderPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            style = Paint.Style.STROKE
            strokeWidth = dp(ctx, 1.5f)
            color = 0x33FFFFFF
        }
        val r = dp(ctx, 16f)
        canvas.drawRoundRect(RectF(1f, 1f, size - 1f, size - 1f), r, r, borderPaint)

        val textPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            color = Color.WHITE
            textAlign = Paint.Align.CENTER
            typeface = Typeface.create(Typeface.DEFAULT, Typeface.BOLD)
            textSize = size * if (desc.monogram.length <= 2) 0.38f else 0.30f
        }
        val fm = textPaint.fontMetrics
        val baseline = size / 2f - (fm.ascent + fm.descent) / 2f
        canvas.drawText(desc.monogram, size / 2f, baseline, textPaint)
        imageView.setImageBitmap(bmp)
    }
}
