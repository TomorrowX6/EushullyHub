namespace Ome.Engine.Model;

/// <summary>
/// Pixel blend of the legacy full-frame screen transitions (ops 0x21/0x22/0x24/0x25; native
/// screen_transition_tick mode 4). Native draws the captured source surface opaquely, then the complete target
/// surface over it at the progress alpha. Each surface is flattened first: its objects drawn over the surface's
/// clear. So a pixel that is the same in both surfaces never changes during the transition.
/// </summary>
public static class LegacyScreenTransitionComposite
{
    /// <summary>The 8-bit alpha of a progress in [0, 1], on native's 0..0x100 accumulator scale.</summary>
    public static int Alpha(double progress) => (int)System.Math.Round(System.Math.Clamp(progress, 0.0, 1.0) * 256);

    /// <summary>Optional native transition blend hook (used on Switch Mono interpreter).</summary>
    public static System.Action<byte[], byte[], int>? NativeBlendTargetOverSource;

    /// <summary>Blend <paramref name="target"/> (the flattened target surface, RGBA8) over
    /// <paramref name="source"/> (the flattened source surface) in place: target = source + (target - source) ×
    /// alpha / 256. The result is opaque.</summary>
    public static void BlendTargetOverSource(byte[] target, byte[] source, int alpha)
    {
        if (target.Length != source.Length)
            throw new System.ArgumentException("Source and target surfaces differ in size.", nameof(source));
        if (NativeBlendTargetOverSource is { } nativeBlend)
        {
            nativeBlend(target, source, alpha);
            return;
        }
        alpha = System.Math.Clamp(alpha, 0, 256);
        int keep = 256 - alpha;
        for (int i = 0; i + 3 < target.Length; i += 4)
        {
            target[i] = (byte)((source[i] * keep + target[i] * alpha) >> 8);
            target[i + 1] = (byte)((source[i + 1] * keep + target[i + 1] * alpha) >> 8);
            target[i + 2] = (byte)((source[i + 2] * keep + target[i + 2] * alpha) >> 8);
            target[i + 3] = 255;
        }
    }

    /// <summary>A patterned reveal (ops 0x26 to 0x28; native pattern_surface_transition_tick draws the surface's
    /// rectangles over the frame that was there): <paramref name="target"/> (the flattened target surface, RGBA8)
    /// keeps its pixels inside <paramref name="rects"/> and takes <paramref name="source"/>'s everywhere else. The
    /// rectangles are clipped to the frame, the result is opaque, and <paramref name="source"/> is used as
    /// scratch.</summary>
    public static void RevealTargetOverSource(byte[] target, byte[] source, int width, int height,
                                              System.Collections.Generic.IReadOnlyList<Ome.Engine.Devices.FrameRect> rects)
    {
        if (target.Length != source.Length || target.Length != (long)width * height * 4)
            throw new System.ArgumentException("Source and target surfaces differ in size.", nameof(source));
        CopyRevealRects(target, source, width, height, rects);
        System.Buffer.BlockCopy(source, 0, target, 0, target.Length);
        SetOpaque(target);
    }

    /// <summary>Non-destructive patterned reveal into <paramref name="destination"/>, keeping both
    /// <paramref name="source"/> and <paramref name="target"/> intact for cached transition frames: copies
    /// <paramref name="source"/> into <paramref name="destination"/> once, overlays <paramref name="target"/> inside
    /// <paramref name="rects"/> (coalescing adjacent full-width rows), and sets alpha opaque.</summary>
    public static void RevealTargetOverSource(byte[] destination, byte[] source, byte[] target, int width, int height,
                                              System.Collections.Generic.IReadOnlyList<Ome.Engine.Devices.FrameRect> rects)
    {
        long expected = (long)width * height * 4;
        if (destination.Length != expected || source.Length != expected || target.Length != expected)
            throw new System.ArgumentException("Source, target, and destination surfaces differ in size.", nameof(source));
        System.Buffer.BlockCopy(source, 0, destination, 0, destination.Length);
        CopyRevealRects(target, destination, width, height, rects);
        SetOpaque(destination);
    }

    private static void CopyRevealRects(byte[] target, byte[] dst, int width, int height,
                                        System.Collections.Generic.IReadOnlyList<Ome.Engine.Devices.FrameRect> rects)
    {
        int count = rects.Count;
        if (count == 0) return;
        if (Ome.Engine.Hosting.NativeAcceleration.RevealRects is { } nativeReveal)
        {
            if (rects is System.Collections.Generic.List<Ome.Engine.Devices.FrameRect> list)
            {
                if (nativeReveal(dst, target, width, height, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(list)))
                    return;
            }
            else if (rects is Ome.Engine.Devices.FrameRect[] array)
            {
                if (nativeReveal(dst, target, width, height, array))
                    return;
            }
            else
            {
                var flat = new Ome.Engine.Devices.FrameRect[count];
                for (int i = 0; i < count; i++) flat[i] = rects[i];
                if (nativeReveal(dst, target, width, height, flat))
                    return;
            }
        }
        int stride = width * 4;
        for (int index = 0; index < count; index++)
        {
            Ome.Engine.Devices.FrameRect rect = rects[index];
            int left = System.Math.Max(0, rect.Left), right = System.Math.Min(width, rect.Right);
            int top = System.Math.Max(0, rect.Top), bottom = System.Math.Min(height, rect.Bottom);
            if (left >= right || top >= bottom) continue;
            if (left == 0 && right == width)
            {
                // Coalesce contiguous or overlapping full-width horizontal bands into one memcpy.
                while (index + 1 < count)
                {
                    Ome.Engine.Devices.FrameRect next = rects[index + 1];
                    int nLeft = System.Math.Max(0, next.Left), nRight = System.Math.Min(width, next.Right);
                    int nTop = System.Math.Max(0, next.Top), nBottom = System.Math.Min(height, next.Bottom);
                    if (nLeft >= nRight || nTop >= nBottom)
                    {
                        index++;
                        continue;
                    }
                    if (nLeft == 0 && nRight == width && nTop <= bottom && nBottom >= top)
                    {
                        if (nTop < top) top = nTop;
                        if (nBottom > bottom) bottom = nBottom;
                        index++;
                        continue;
                    }
                    break;
                }
                int offset = top * stride;
                System.Buffer.BlockCopy(target, offset, dst, offset, (bottom - top) * stride);
                continue;
            }
            int rowBytes = (right - left) * 4;
            int rowOffset = top * stride + left * 4;
            for (int y = top; y < bottom; y++, rowOffset += stride)
                System.Buffer.BlockCopy(target, rowOffset, dst, rowOffset, rowBytes);
        }
    }

    private static void SetOpaque(byte[] pixels)
    {
        if (Ome.Engine.Hosting.NativeAcceleration.SetAlphaOpaque is { } nativeOpaque)
            nativeOpaque(pixels, pixels.Length);
        else
            for (int i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
    }

    /// <summary>Native MosaicTexture (AGE 4.38D <c>0x48ee10</c>; op 0x36's transition draws through it): every pixel
    /// of <paramref name="pixels"/> (RGBA8) takes the pixel at the top-left corner of its
    /// <paramref name="dot"/> × <paramref name="dot"/> block, the blocks counted from the frame's top-left corner. A
    /// dot of 1 or less changes nothing.</summary>
    public static void Mosaic(byte[] pixels, int width, int height, int dot)
    {
        if (dot <= 1) return;
        if (pixels.Length != (long)width * height * 4)
            throw new System.ArgumentException("The frame's size does not match its pixels.", nameof(pixels));
        if (Ome.Engine.Hosting.NativeAcceleration.Mosaic is { } nativeMosaic)
        {
            nativeMosaic(pixels, width, height, dot);
            return;
        }
        int stride = width * 4;
        for (int y = 0; y < height; y++)
        {
            int row = y * stride;
            if (y % dot != 0)
            {
                System.Buffer.BlockCopy(pixels, (y - y % dot) * stride, pixels, row, stride);   // the block's first row
                continue;
            }
            for (int x = 0; x < width; x++)
            {
                int sample = x - x % dot;
                if (sample == x) continue;
                int from = row + sample * 4, to = row + x * 4;
                pixels[to] = pixels[from];
                pixels[to + 1] = pixels[from + 1];
                pixels[to + 2] = pixels[from + 2];
                pixels[to + 3] = pixels[from + 3];
            }
        }
    }
}
