package io.github.eushullyhub

import android.content.Context
import android.graphics.drawable.Drawable
import android.util.AttributeSet
import android.view.View
import android.view.ViewGroup.LayoutParams.MATCH_PARENT
import android.widget.ImageView

/** The game row's fixed frame determines the icon size, even while artwork is loading. */
internal class LauncherIconView(context: Context, attrs: AttributeSet) : ImageView(context, attrs) {
    private var replacingArtwork = false

    // ImageView.setImageBitmap also delegates to setImageDrawable.
    override fun setImageDrawable(drawable: Drawable?) = replaceArtwork {
        super.setImageDrawable(drawable)
    }

    override fun setImageResource(resId: Int) = replaceArtwork {
        super.setImageResource(resId)
    }

    private inline fun replaceArtwork(update: () -> Unit) {
        replacingArtwork = true
        try {
            update()
        } finally {
            replacingArtwork = false
        }
    }

    override fun requestLayout() {
        // ImageView already updates its FIT_CENTER matrix and invalidates on a drawable change.
        // Avoid laying out the whole ListView when an asynchronous decode finishes mid-scroll.
        if (replacingArtwork && isLaidOut && !adjustViewBounds) {
            val icon = layoutParams
            val frame = (parent as? View)?.layoutParams
            if (icon?.width == MATCH_PARENT && icon.height == MATCH_PARENT &&
                frame != null && frame.width > 0 && frame.height > 0
            ) return
        }
        super.requestLayout()
    }
}
