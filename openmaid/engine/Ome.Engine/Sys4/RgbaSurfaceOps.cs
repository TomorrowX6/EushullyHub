using Ome.Engine.Model;

namespace Ome.Engine.Sys4;

/// <summary>Platform-neutral mutation helpers for AGE's software-modeled RGBA surfaces.</summary>
public static class RgbaSurfaceOps
{
    public static bool FillRect(RgbaImage destination, int x, int y, int width, int height,
                                byte alpha, long rgb)
    {
        long left = x, top = y, right = left + width, bottom = top + height;
        if (width <= 0 || height <= 0) return false;
        left = System.Math.Max(0, left);
        top = System.Math.Max(0, top);
        right = System.Math.Min(destination.Width, right);
        bottom = System.Math.Min(destination.Height, bottom);
        if (right <= left || bottom <= top) return false;

        byte red = (byte)((rgb >> 16) & 0xff);
        byte green = (byte)((rgb >> 8) & 0xff);
        byte blue = (byte)(rgb & 0xff);
        for (int row = (int)top; row < (int)bottom; row++)
        {
            int offset = checked((row * destination.Width + (int)left) * 4);
            for (int column = (int)left; column < (int)right; column++, offset += 4)
            {
                destination.Pixels[offset] = red;
                destination.Pixels[offset + 1] = green;
                destination.Pixels[offset + 2] = blue;
                destination.Pixels[offset + 3] = alpha;
            }
        }
        return true;
    }

    public static RgbaImage WithColorKey(RgbaImage source, long colorKey)
    {
        if (!Ome.Engine.Model.BlendMath.HasColorKey(colorKey)) return source;
        byte[] pixels = (byte[])source.Pixels.Clone();
        for (int index = 0; index < pixels.Length; index += 4)
            if (Ome.Engine.Model.BlendMath.ColorKeyMatches(
                    pixels[index], pixels[index + 1], pixels[index + 2], colorKey))
                pixels[index + 3] = 0;
        return new RgbaImage(source.Width, source.Height, pixels);
    }

    /// <summary>Copy a rectangle while clipping source and destination together. A temporary buffer
    /// preserves native blit behavior when the two rectangles overlap in the same surface.</summary>
    public static bool CopyRect(RgbaImage source, RgbaImage destination,
                                int sourceX, int sourceY, int width, int height,
                                int destinationX, int destinationY)
    {
        long sx = sourceX, sy = sourceY, dx = destinationX, dy = destinationY;
        long w = width, h = height;
        if (w <= 0 || h <= 0) return false;

        if (sx < 0) { long n = -sx; sx = 0; dx += n; w -= n; }
        if (sy < 0) { long n = -sy; sy = 0; dy += n; h -= n; }
        if (dx < 0) { long n = -dx; dx = 0; sx += n; w -= n; }
        if (dy < 0) { long n = -dy; dy = 0; sy += n; h -= n; }
        w = System.Math.Min(w, source.Width - sx);
        h = System.Math.Min(h, source.Height - sy);
        w = System.Math.Min(w, destination.Width - dx);
        h = System.Math.Min(h, destination.Height - dy);
        if (w <= 0 || h <= 0) return false;

        int clippedWidth = checked((int)w);
        int clippedHeight = checked((int)h);
        int rowBytes = checked(clippedWidth * 4);
        byte[] pixels = new byte[checked(rowBytes * clippedHeight)];
        for (int row = 0; row < clippedHeight; row++)
        {
            int sourceOffset = checked(((int)sy + row) * source.Width * 4 + (int)sx * 4);
            source.Pixels.AsSpan(sourceOffset, rowBytes).CopyTo(pixels.AsSpan(row * rowBytes, rowBytes));
        }
        for (int row = 0; row < clippedHeight; row++)
        {
            int destinationOffset = checked(((int)dy + row) * destination.Width * 4 + (int)dx * 4);
            pixels.AsSpan(row * rowBytes, rowBytes)
                .CopyTo(destination.Pixels.AsSpan(destinationOffset, rowBytes));
        }
        return true;
    }

    /// <summary>
    /// Scale one RGBA rectangle into another with area-weighted sampling, as AGE's shrink does
    /// (gfx_downsample_surface_rect_area, 4.24J <c>0x4786b0</c>; docs/engine-re.md, "Scaled surface rectangle copy --
    /// opcode 0x32"). Each destination pixel's edges are its index times the source extent over the destination extent;
    /// every source pixel it covers adds its covered area, and its channels times that area, to five sums, and each
    /// channel is <c>trunc(sum / total + 0.5)</c>. AGE's x87 runs at single precision, so each step rounds to a float,
    /// in native's order: an average that is an exact half in doubles can land just under it. A source whose kind is
    /// not 0 (<paramref name="opaqueSource"/>) gives alpha 255. Source pixels are read from a stable image, and writes
    /// are clipped to the destination surface. Native's enlargement sampler is not modelled: growing takes this path
    /// too.
    /// </summary>
    public static bool ScaleCopyRect(RgbaImage source, RgbaImage destination,
                                     int sourceX, int sourceY, int sourceWidth, int sourceHeight,
                                     int destinationX, int destinationY,
                                     int destinationWidth, int destinationHeight, bool opaqueSource = false)
    {
        if (sourceWidth <= 0 || sourceHeight <= 0
            || destinationWidth <= 0 || destinationHeight <= 0) return false;

        long left = System.Math.Max(0L, destinationX);
        long top = System.Math.Max(0L, destinationY);
        long right = System.Math.Min((long)destination.Width, (long)destinationX + destinationWidth);
        long bottom = System.Math.Min((long)destination.Height, (long)destinationY + destinationHeight);
        if (right <= left || bottom <= top) return false;

        bool wrote = false;
        for (int y = (int)top; y < (int)bottom; y++)
        {
            long row = y - (long)destinationY;
            float sy0 = (float)(row * sourceHeight) / destinationHeight;
            float sy1 = (float)((row + 1) * sourceHeight) / destinationHeight;
            int firstRow = (int)sy0, lastRow = CeilingOf(sy1);
            for (int x = (int)left; x < (int)right; x++)
            {
                long column = x - (long)destinationX;
                float sx0 = (float)(column * sourceWidth) / destinationWidth;
                float sx1 = (float)((column + 1) * sourceWidth) / destinationWidth;
                int firstColumn = (int)sx0, lastColumn = CeilingOf(sx1);

                float total = 0, alpha = 0, red = 0, green = 0, blue = 0;
                for (int sourceRow = firstRow; sourceRow < lastRow; sourceRow++)
                {
                    long imageRow = (long)sourceY + sourceRow;
                    if (imageRow < 0 || imageRow >= source.Height) continue;
                    float yWeight = (sy1 < sourceRow + 1 ? sy1 : sourceRow + 1) - (sy0 > sourceRow ? sy0 : sourceRow);
                    for (int sourceColumn = firstColumn; sourceColumn < lastColumn; sourceColumn++)
                    {
                        long imageColumn = (long)sourceX + sourceColumn;
                        if (imageColumn < 0 || imageColumn >= source.Width) continue;
                        float xWeight = (sx1 < sourceColumn + 1 ? sx1 : sourceColumn + 1)
                                        - (sx0 > sourceColumn ? sx0 : sourceColumn);
                        float weight = xWeight * yWeight;
                        int sourceOffset = checked((int)(imageRow * source.Width + imageColumn) * 4);
                        total += weight;
                        alpha += source.Pixels[sourceOffset + 3] * weight;
                        red += source.Pixels[sourceOffset] * weight;
                        green += source.Pixels[sourceOffset + 1] * weight;
                        blue += source.Pixels[sourceOffset + 2] * weight;
                    }
                }
                if (total <= 0) continue;

                int destinationOffset = checked((y * destination.Width + x) * 4);
                destination.Pixels[destinationOffset] = AverageByte(red, total);
                destination.Pixels[destinationOffset + 1] = AverageByte(green, total);
                destination.Pixels[destinationOffset + 2] = AverageByte(blue, total);
                destination.Pixels[destinationOffset + 3] = opaqueSource ? (byte)255 : AverageByte(alpha, total);
                wrote = true;
            }
        }
        return wrote;
    }

    // An edge's last pixel: native truncates the edge and adds one unless it was whole.
    private static int CeilingOf(float edge)
    {
        int truncated = (int)edge;
        return truncated == edge ? truncated : truncated + 1;
    }

    // Native's channel: the float quotient, plus 0.5 rounded to a float, truncated and clamped.
    private static byte AverageByte(float sum, float total)
    {
        float quotient = sum / total;
        float half = quotient + 0.5f;
        return (byte)System.Math.Clamp((int)half, 0, 255);
    }

    /// <summary>SYS3 DirectDraw blit with source alpha / colorkey transparency (op 0x011 when useKey != 0).</summary>
    public static bool BlitRectAlphaOrKey(RgbaImage source, RgbaImage destination,
                                          int sourceX, int sourceY, int width, int height,
                                          int destinationX, int destinationY, long colorKey)
    {
        long sx = sourceX, sy = sourceY, dx = destinationX, dy = destinationY;
        long w = width, h = height;
        if (w <= 0 || h <= 0) return false;

        if (sx < 0) { long n = -sx; sx = 0; dx += n; w -= n; }
        if (sy < 0) { long n = -sy; sy = 0; dy += n; h -= n; }
        if (dx < 0) { long n = -dx; dx = 0; sx += n; w -= n; }
        if (dy < 0) { long n = -dy; dy = 0; sy += n; h -= n; }
        w = System.Math.Min(w, source.Width - sx);
        h = System.Math.Min(h, source.Height - sy);
        w = System.Math.Min(w, destination.Width - dx);
        h = System.Math.Min(h, destination.Height - dy);
        if (w <= 0 || h <= 0) return false;

        int cw = checked((int)w);
        int ch = checked((int)h);
        bool hasKey = Ome.Engine.Model.BlendMath.HasColorKey(colorKey);
        // Snapshot source rect when blitting inside the same buffer.
        byte[] srcBuf = ReferenceEquals(source.Pixels, destination.Pixels)
            ? (byte[])source.Pixels.Clone()
            : source.Pixels;
        byte[] dstBuf = destination.Pixels;

        for (int row = 0; row < ch; row++)
        {
            int sOff = checked(((int)sy + row) * source.Width * 4 + (int)sx * 4);
            int dOff = checked(((int)dy + row) * destination.Width * 4 + (int)dx * 4);
            for (int col = 0; col < cw; col++, sOff += 4, dOff += 4)
            {
                byte sr = srcBuf[sOff], sg = srcBuf[sOff + 1], sb = srcBuf[sOff + 2], sa = srcBuf[sOff + 3];
                if (sa == 0) continue;
                if (hasKey && Ome.Engine.Model.BlendMath.ColorKeyMatches(sr, sg, sb, colorKey)) continue;
                if (sa == 255)
                {
                    dstBuf[dOff] = sr;
                    dstBuf[dOff + 1] = sg;
                    dstBuf[dOff + 2] = sb;
                    dstBuf[dOff + 3] = 255;
                }
                else
                {
                    int inv = 255 - sa;
                    dstBuf[dOff] = (byte)((sr * sa + dstBuf[dOff] * inv + 127) / 255);
                    dstBuf[dOff + 1] = (byte)((sg * sa + dstBuf[dOff + 1] * inv + 127) / 255);
                    dstBuf[dOff + 2] = (byte)((sb * sa + dstBuf[dOff + 2] * inv + 127) / 255);
                    dstBuf[dOff + 3] = (byte)System.Math.Min(255, sa + (dstBuf[dOff + 3] * inv + 127) / 255);
                }
            }
        }
        return true;
    }

    /// <summary>SYS3 DirectDraw scaled blit with alpha / colorkey (op 0x00b when useKey != 0).</summary>
    public static bool ScaleBlitRectAlphaOrKey(RgbaImage source, RgbaImage destination,
                                               int sx, int sy, int sw, int sh,
                                               int dx, int dy, int dw, int dh, long colorKey)
    {
        if (sw <= 0 || sh <= 0 || dw <= 0 || dh <= 0) return false;
        long left = System.Math.Max(0L, dx);
        long top = System.Math.Max(0L, dy);
        long right = System.Math.Min((long)destination.Width, (long)dx + dw);
        long bottom = System.Math.Min((long)destination.Height, (long)dy + dh);
        if (right <= left || bottom <= top) return false;

        bool hasKey = Ome.Engine.Model.BlendMath.HasColorKey(colorKey);
        byte[] srcBuf = ReferenceEquals(source.Pixels, destination.Pixels)
            ? (byte[])source.Pixels.Clone()
            : source.Pixels;
        byte[] dstBuf = destination.Pixels;

        for (int y = (int)top; y < (int)bottom; y++)
        {
            int srcY = sy + (int)((long)(y - dy) * sh / dh);
            if ((uint)srcY >= (uint)source.Height) continue;
            int dRow = y * destination.Width;
            int sRow = srcY * source.Width;
            for (int x = (int)left; x < (int)right; x++)
            {
                int srcX = sx + (int)((long)(x - dx) * sw / dw);
                if ((uint)srcX >= (uint)source.Width) continue;
                int sOff = (sRow + srcX) * 4;
                byte sr = srcBuf[sOff], sg = srcBuf[sOff + 1], sb = srcBuf[sOff + 2], sa = srcBuf[sOff + 3];
                if (sa == 0) continue;
                if (hasKey && Ome.Engine.Model.BlendMath.ColorKeyMatches(sr, sg, sb, colorKey)) continue;
                int dOff = (dRow + x) * 4;
                if (sa == 255)
                {
                    dstBuf[dOff] = sr;
                    dstBuf[dOff + 1] = sg;
                    dstBuf[dOff + 2] = sb;
                    dstBuf[dOff + 3] = 255;
                }
                else
                {
                    int inv = 255 - sa;
                    dstBuf[dOff] = (byte)((sr * sa + dstBuf[dOff] * inv + 127) / 255);
                    dstBuf[dOff + 1] = (byte)((sg * sa + dstBuf[dOff + 1] * inv + 127) / 255);
                    dstBuf[dOff + 2] = (byte)((sb * sa + dstBuf[dOff + 2] * inv + 127) / 255);
                    dstBuf[dOff + 3] = 255;
                }
            }
        }
        return true;
    }

    /// <summary>SYS3 DirectDraw rect tint/darken (op 0x01e): blend source toward rgb by alpha (0..16 or 0..255).</summary>
    public static bool TintRect(RgbaImage source, RgbaImage destination,
                                int x, int y, int width, int height, int alpha, long rgb)
    {
        if (width <= 0 || height <= 0) return false;
        int left = System.Math.Max(0, x);
        int top = System.Math.Max(0, y);
        int right = System.Math.Min(System.Math.Min(source.Width, destination.Width), x + width);
        int bottom = System.Math.Min(System.Math.Min(source.Height, destination.Height), y + height);
        if (right <= left || bottom <= top) return false;

        int a256 = alpha <= 16
            ? System.Math.Clamp(alpha, 0, 16) * 16
            : System.Math.Clamp(alpha, 0, 255);
        int inv = 256 - a256;
        byte tr = (byte)((rgb >> 16) & 0xff);
        byte tg = (byte)((rgb >> 8) & 0xff);
        byte tb = (byte)(rgb & 0xff);
        byte[] srcBuf = source.Pixels;
        byte[] dstBuf = destination.Pixels;

        for (int row = top; row < bottom; row++)
        {
            int sOff = (row * source.Width + left) * 4;
            int dOff = (row * destination.Width + left) * 4;
            for (int col = left; col < right; col++, sOff += 4, dOff += 4)
            {
                dstBuf[dOff] = (byte)((srcBuf[sOff] * inv + tr * a256) >> 8);
                dstBuf[dOff + 1] = (byte)((srcBuf[sOff + 1] * inv + tg * a256) >> 8);
                dstBuf[dOff + 2] = (byte)((srcBuf[sOff + 2] * inv + tb * a256) >> 8);
                dstBuf[dOff + 3] = 255;
            }
        }
        return true;
    }

    /// <summary>SYS3 DirectDraw alpha-blended blit of <paramref name="source"/> over <paramref name="background"/>
    /// into <paramref name="destination"/> (ops 0x01f and 0x034).</summary>
    public static bool AlphaBlendOver(RgbaImage source, RgbaImage background, RgbaImage destination,
                                      int sx, int sy, int sw, int sh,
                                      int dx, int dy, int alpha, long srcColorKey)
    {
        if (sw <= 0 || sh <= 0) return false;
        long sX = sx, sY = sy, dX = dx, dY = dy, w = sw, h = sh;
        if (sX < 0) { long n = -sX; sX = 0; dX += n; w -= n; }
        if (sY < 0) { long n = -sY; sY = 0; dY += n; h -= n; }
        if (dX < 0) { long n = -dX; dX = 0; sX += n; w -= n; }
        if (dY < 0) { long n = -dY; dY = 0; sY += n; h -= n; }
        w = System.Math.Min(w, source.Width - sX);
        h = System.Math.Min(h, source.Height - sY);
        w = System.Math.Min(w, System.Math.Min(background.Width, destination.Width) - dX);
        h = System.Math.Min(h, System.Math.Min(background.Height, destination.Height) - dY);
        if (w <= 0 || h <= 0) return false;

        int cw = checked((int)w);
        int ch = checked((int)h);
        int globalA = alpha <= 16
            ? System.Math.Clamp(alpha, 0, 16) * 255 / 16
            : System.Math.Clamp(alpha, 0, 255);
        bool hasKey = Ome.Engine.Model.BlendMath.HasColorKey(srcColorKey);
        byte[] srcBuf = source.Pixels;
        byte[] bgBuf = ReferenceEquals(background.Pixels, destination.Pixels)
            ? (byte[])background.Pixels.Clone()
            : background.Pixels;
        byte[] dstBuf = destination.Pixels;

        for (int row = 0; row < ch; row++)
        {
            int sOff = (((int)sY + row) * source.Width + (int)sX) * 4;
            int bOff = (((int)dY + row) * background.Width + (int)dX) * 4;
            int dOff = (((int)dY + row) * destination.Width + (int)dX) * 4;
            for (int col = 0; col < cw; col++, sOff += 4, bOff += 4, dOff += 4)
            {
                byte sr = srcBuf[sOff], sg = srcBuf[sOff + 1], sb = srcBuf[sOff + 2], sa = srcBuf[sOff + 3];
                if (sa == 0 || (hasKey && Ome.Engine.Model.BlendMath.ColorKeyMatches(sr, sg, sb, srcColorKey)))
                {
                    dstBuf[dOff] = bgBuf[bOff];
                    dstBuf[dOff + 1] = bgBuf[bOff + 1];
                    dstBuf[dOff + 2] = bgBuf[bOff + 2];
                    dstBuf[dOff + 3] = 255;
                    continue;
                }
                int effA = sa * globalA / 255;
                int inv = 255 - effA;
                dstBuf[dOff] = (byte)((sr * effA + bgBuf[bOff] * inv + 127) / 255);
                dstBuf[dOff + 1] = (byte)((sg * effA + bgBuf[bOff + 1] * inv + 127) / 255);
                dstBuf[dOff + 2] = (byte)((sb * effA + bgBuf[bOff + 2] * inv + 127) / 255);
                dstBuf[dOff + 3] = 255;
            }
        }
        return true;
    }

    /// <summary>SYS3 ACIF alpha-masked blit (op 0x02d, e.g. SO023.ACI in 戦女神2).</summary>
    public static bool MaskedBlendOver(AciMask mask, RgbaImage source, RgbaImage background, RgbaImage destination,
                                       int sx, int sy, int sw, int sh, int dx, int dy)
    {
        if (sw <= 0 || sh <= 0) return false;
        long sX = sx, sY = sy, dX = dx, dY = dy, w = sw, h = sh;
        if (sX < 0) { long n = -sX; sX = 0; dX += n; w -= n; }
        if (sY < 0) { long n = -sY; sY = 0; dY += n; h -= n; }
        if (dX < 0) { long n = -dX; dX = 0; sX += n; w -= n; }
        if (dY < 0) { long n = -dY; dY = 0; sY += n; h -= n; }
        w = System.Math.Min(w, System.Math.Min(source.Width, mask.Width) - sX);
        h = System.Math.Min(h, System.Math.Min(source.Height, mask.Height) - sY);
        w = System.Math.Min(w, System.Math.Min(background.Width, destination.Width) - dX);
        h = System.Math.Min(h, System.Math.Min(background.Height, destination.Height) - dY);
        if (w <= 0 || h <= 0) return false;

        int cw = checked((int)w);
        int ch = checked((int)h);
        byte[] srcBuf = source.Pixels;
        byte[] bgBuf = ReferenceEquals(background.Pixels, destination.Pixels)
            ? (byte[])background.Pixels.Clone()
            : background.Pixels;
        byte[] dstBuf = destination.Pixels;

        for (int row = 0; row < ch; row++)
        {
            int mRow = ((int)sY + row) * mask.Width + (int)sX;
            int sOff = (((int)sY + row) * source.Width + (int)sX) * 4;
            int bOff = (((int)dY + row) * background.Width + (int)dX) * 4;
            int dOff = (((int)dY + row) * destination.Width + (int)dX) * 4;
            for (int col = 0; col < cw; col++, mRow++, sOff += 4, bOff += 4, dOff += 4)
            {
                int a = mask.Alpha[mRow];
                int inv = 255 - a;
                dstBuf[dOff] = (byte)((srcBuf[sOff] * a + bgBuf[bOff] * inv + 127) / 255);
                dstBuf[dOff + 1] = (byte)((srcBuf[sOff + 1] * a + bgBuf[bOff + 1] * inv + 127) / 255);
                dstBuf[dOff + 2] = (byte)((srcBuf[sOff + 2] * a + bgBuf[bOff + 2] * inv + 127) / 255);
                dstBuf[dOff + 3] = 255;
            }
        }
        return true;
    }
}
