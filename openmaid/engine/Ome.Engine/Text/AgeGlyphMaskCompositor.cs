using System.Collections.Concurrent;
using Ome.Engine.Model;

namespace Ome.Engine.Text;

/// <summary>How an engine build's glyph blit turns a gray-4 coverage value (0..16) into alpha
/// (<see cref="TextRules.GlyphCoverage"/>). An aliased glyph's set pixels are opaque under both.</summary>
public enum GlyphCoverageAlpha
{
    /// <summary>4.24J (Himegari; text_blit_glyph_bitmap@0x458c80): <c>c * 255 &gt;&gt; 4</c>, opaque at full
    /// coverage.</summary>
    Sixteenths,

    /// <summary>4.33G (Kamidori; text_blit_glyph_bitmap_sys4433@0x45cff0): <c>c * 255 / 17</c>, so full coverage is
    /// 240 and text never hides what lies under it. (Its GGO_GRAY8 branch, <c>c * 255 / 65</c>, needs text manager
    /// +0x35584 = 1, which nothing sets.)</summary>
    Seventeenths,
}

/// <summary>AGE's deterministic 32-bit glyph-mask compositor, independent of mask provenance.</summary>
public static class AgeGlyphMaskCompositor
{
    /// <summary>
    /// Distance from the cell top to the baseline. Every AGE raster caller passes the selected font's
    /// tmAscent (text manager +0x458, TEXTMETRICA at +0x454; ruby +0x490), not its pixel height.
    /// </summary>
    public static int CellTopToBaseline(GlyphMask mask, int pixelHeight)
        => (mask ?? throw new ArgumentNullException(nameof(mask))).Ascent ?? pixelHeight;

    public static void DrawGlyph(
        RgbaImage destination,
        GlyphMask mask,
        int cellX,
        int cellY,
        int topToBaseline,
        AdvTextStyle style,
        GlyphCoverageAlpha coverageAlpha = GlyphCoverageAlpha.Sixteenths)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(mask);
        ValidateDestination(destination);
        int baselineY = checked(cellY + topToBaseline);

        if (Ome.Engine.Hosting.NativeAcceleration.DrawGlyph is { } nativeDraw)
        {
            int alphaMode = coverageAlpha == GlyphCoverageAlpha.Seventeenths ? 1 : 0;
            if (style.RenderMode == 1)
            {
                _ = checked(cellX + style.EffectOffsetX);
                _ = checked(baselineY + style.EffectOffsetY);
                Span<int> oneOffset = [style.EffectOffsetX, style.EffectOffsetY];
                nativeDraw(destination.Pixels, destination.Width, destination.Height,
                           mask.Coverage.Span, mask.Width, mask.Height, mask.Stride,
                           mask.OriginX, mask.OriginY, cellX, baselineY,
                           oneOffset, mask.Monochrome, 0, alphaMode,
                           drawMain: true, style.EffectColor, style.TextColor);
                return;
            }
            if (style.RenderMode == 3)
            {
                int[] flatOffsets = mask.Monochrome
                    ? GetUniqueMode3FlatOffsets(style.EffectOffsetX, style.EffectOffsetY)
                    : GetMode3FlatOffsets(style.EffectOffsetX, style.EffectOffsetY);
                nativeDraw(destination.Pixels, destination.Width, destination.Height,
                           mask.Coverage.Span, mask.Width, mask.Height, mask.Stride,
                           mask.OriginX, mask.OriginY, cellX, baselineY,
                           flatOffsets, mask.Monochrome, 0, alphaMode,
                           drawMain: true, style.EffectColor, style.TextColor);
                return;
            }
            nativeDraw(destination.Pixels, destination.Width, destination.Height,
                       mask.Coverage.Span, mask.Width, mask.Height, mask.Stride,
                       mask.OriginX, mask.OriginY, cellX, baselineY,
                       default, mask.Monochrome, 0, alphaMode,
                       drawMain: true, 0, style.TextColor);
            if (style.RenderMode == 2)
            {
                if (mask.Monochrome)
                {
                    GlyphMask shifted = ModeTwoBitmapPass(mask);
                    nativeDraw(destination.Pixels, destination.Width, destination.Height,
                               shifted.Coverage.Span, shifted.Width, shifted.Height, shifted.Stride,
                               shifted.OriginX, shifted.OriginY, cellX, baselineY,
                               default, monochrome: true, 0, 0,
                               drawMain: true, 0, style.TextColor);
                }
                else
                {
                    nativeDraw(destination.Pixels, destination.Width, destination.Height,
                               mask.Coverage.Span, mask.Width, mask.Height, mask.Stride,
                               mask.OriginX, mask.OriginY, cellX, baselineY,
                               default, monochrome: false, 2, alphaMode,
                               drawMain: true, 0, style.TextColor);
                }
            }
            return;
        }

        if (style.RenderMode == 1)
            DrawMask(destination, mask,
                checked(cellX + style.EffectOffsetX),
                checked(baselineY + style.EffectOffsetY),
                style.EffectColor, coverageAlpha: coverageAlpha);
        else if (style.RenderMode == 3)
        {
            // For monochrome masks every set pixel writes opaque alpha 255, so duplicate offsets are idempotent;
            // antialiased masks keep every AGE sample because repeated partial-alpha passes accumulate over dst pixels.
            IReadOnlyList<(int X, int Y)> offsets = mask.Monochrome
                ? GetUniqueMode3OutlineOffsets(style.EffectOffsetX, style.EffectOffsetY)
                : GetMode3OutlineOffsets(style.EffectOffsetX, style.EffectOffsetY);
            foreach ((int x, int y) in offsets)
                DrawMask(destination, mask, checked(cellX + x), checked(baselineY + y),
                         style.EffectColor, coverageAlpha: coverageAlpha);
        }

        DrawMask(destination, mask, cellX, baselineY, style.TextColor, coverageAlpha: coverageAlpha);
        if (style.RenderMode == 2)
        {
            if (mask.Monochrome)
                DrawMask(destination, ModeTwoBitmapPass(mask), cellX, baselineY, style.TextColor);
            else
                DrawMask(destination, mask, cellX, baselineY, style.TextColor, coverageShift: 2,
                         coverageAlpha: coverageAlpha);
        }
    }

    /// <summary>
    /// The glyph mode 2's second pass draws for an aliased glyph. text_raster_string_cached@0x45b600 builds that pass's
    /// buffer as <c>(signed char)byte &gt;&gt; 2</c> over the cached glyph bytes. For gray-4 coverage that is a quarter of
    /// each value; for GGO_BITMAP's packed rows it moves each byte's eight pixels two to the right and repeats the
    /// byte's first pixel into its first two, and every set bit still draws at full coverage.
    /// </summary>
    public static GlyphMask ModeTwoBitmapPass(GlyphMask mask)
    {
        ArgumentNullException.ThrowIfNull(mask);
        if (!mask.Monochrome) throw new ArgumentException("The mask is not an aliased glyph.", nameof(mask));
        ReadOnlySpan<byte> source = mask.Coverage.Span;
        var shifted = new byte[source.Length];
        for (int row = 0; row < mask.Height; row++)
        {
            int start = row * mask.Stride;
            for (int column = 0; column < mask.Width; column++)
            {
                int bit = column & 7;
                shifted[start + column] = source[start + (bit < 2 ? column - bit : column - 2)];
            }
        }
        return new GlyphMask(mask.Width, mask.Height, mask.Stride, mask.OriginX, mask.OriginY,
            mask.CellAdvanceX, mask.CellAdvanceY, mask.CellWidth, mask.CellHeight, shifted, mask.Ascent,
            monochrome: true);
    }

    /// <summary>
    /// Draw at a GDI-style baseline. mask.OriginX moves right from the pen and mask.OriginY moves
    /// upward from the baseline. coverageShift=2 reproduces AGE's mode-2 quarter-coverage pass, whose shifted value
    /// goes through the same <paramref name="coverageAlpha"/>.
    /// </summary>
    public static bool DrawMask(
        RgbaImage destination,
        GlyphMask mask,
        int baselineX,
        int baselineY,
        long rgb,
        int coverageShift = 0,
        GlyphCoverageAlpha coverageAlpha = GlyphCoverageAlpha.Sixteenths)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(mask);
        ValidateDestination(destination);
        if (coverageShift is < 0 or > 4)
            throw new ArgumentOutOfRangeException(nameof(coverageShift));

        if (Ome.Engine.Hosting.NativeAcceleration.DrawGlyph is { } nativeDraw)
        {
            _ = checked(baselineX + mask.OriginX);
            _ = checked(baselineY - mask.OriginY);
            int alphaMode = coverageAlpha == GlyphCoverageAlpha.Seventeenths ? 1 : 0;
            return nativeDraw(destination.Pixels, destination.Width, destination.Height,
                              mask.Coverage.Span, mask.Width, mask.Height, mask.Stride,
                              mask.OriginX, mask.OriginY, baselineX, baselineY,
                              default, mask.Monochrome, coverageShift, alphaMode,
                              drawMain: true, 0, rgb);
        }

        int red = (int)((rgb >> 16) & 0xff);
        int green = (int)((rgb >> 8) & 0xff);
        int blue = (int)(rgb & 0xff);
        int left = checked(baselineX + mask.OriginX);
        int top = checked(baselineY - mask.OriginY);
        int dstWidth = destination.Width;
        int dstHeight = destination.Height;
        long clippedRowStart = Math.Max(0L, -(long)top);
        long clippedRowEnd = Math.Min((long)mask.Height, (long)dstHeight - top);
        long clippedColStart = Math.Max(0L, -(long)left);
        long clippedColEnd = Math.Min((long)mask.Width, (long)dstWidth - left);
        if (clippedRowStart >= clippedRowEnd || clippedColStart >= clippedColEnd) return false;

        int rowStart = (int)clippedRowStart;
        int rowEnd = (int)clippedRowEnd;
        int colStart = (int)clippedColStart;
        int colEnd = (int)clippedColEnd;
        ReadOnlySpan<byte> coverage = mask.Coverage.Span;
        byte[] pixels = destination.Pixels;
        bool changed = false;

        if (mask.Monochrome)
        {
            byte r = (byte)red;
            byte g = (byte)green;
            byte b = (byte)blue;
            for (int row = rowStart; row < rowEnd; row++)
            {
                int sourceRow = row * mask.Stride;
                int dstRowOffset = (top + row) * dstWidth + left;
                for (int column = colStart; column < colEnd; column++)
                {
                    if ((coverage[sourceRow + column] >> coverageShift) == 0) continue;
                    int offset = (dstRowOffset + column) * 4;
                    pixels[offset] = r;
                    pixels[offset + 1] = g;
                    pixels[offset + 2] = b;
                    pixels[offset + 3] = 255;
                    changed = true;
                }
            }
            return changed;
        }

        byte[] alphaTable = coverageAlpha == GlyphCoverageAlpha.Seventeenths
            ? SeventeenthsAlphaTable
            : SixteenthsAlphaTable;
        int alphaDivisor = coverageAlpha == GlyphCoverageAlpha.Seventeenths ? 17 : 16;

        for (int row = rowStart; row < rowEnd; row++)
        {
            int sourceRow = row * mask.Stride;
            int dstRowOffset = (top + row) * dstWidth + left;
            for (int column = colStart; column < colEnd; column++)
            {
                int level = coverage[sourceRow + column] >> coverageShift;
                if (level == 0) continue;
                int alpha = (uint)level < (uint)alphaTable.Length
                    ? alphaTable[level]
                    : level * 255 / alphaDivisor;
                BlendTextPixel(pixels, (dstRowOffset + column) * 4, red, green, blue, alpha);
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>
    /// The effect-glyph offsets of mode 3, in AGE's draw order. text_raster_string_cached@0x45b600 steps a float angle
    /// from 0 by <c>360 / (float)((float)sqrt((float)(ry + rx)) * 8)</c> while it is below 360 (sampling at least once),
    /// and text_compute_outline_ellipse_offset@0x459860 turns each angle into <c>cos(a)*rx</c>, <c>sin(a)*ry</c> after
    /// converting it with <c>a * 180 / pi</c>, the inverse of degrees to radians, so the samples fall at scattered
    /// directions. Each value is stored as a float, moved 0.5 away from zero and truncated. For Himegari's (1,1) the
    /// twelve samples cover six neighbours: never (+1,-1) or (-1,+1).
    /// </summary>
    private static readonly ConcurrentDictionary<(int Rx, int Ry), (int X, int Y)[]> Mode3OutlineCache = new();
    private static readonly ConcurrentDictionary<(int Rx, int Ry), (int X, int Y)[]> Mode3UniqueOutlineCache = new();
    private static readonly ConcurrentDictionary<(int Rx, int Ry), int[]> Mode3FlatOutlineCache = new();
    private static readonly ConcurrentDictionary<(int Rx, int Ry), int[]> Mode3UniqueFlatOutlineCache = new();
    private static readonly byte[] SixteenthsAlphaTable = BuildAlphaTable(16);
    private static readonly byte[] SeventeenthsAlphaTable = BuildAlphaTable(17);

    private static int[] GetMode3FlatOffsets(int radiusX, int radiusY)
    {
        return Mode3FlatOutlineCache.GetOrAdd((radiusX, radiusY), static key =>
        {
            IReadOnlyList<(int X, int Y)> offsets = GetMode3OutlineOffsets(key.Rx, key.Ry);
            var flat = new int[offsets.Count * 2];
            for (int i = 0; i < offsets.Count; i++)
            {
                flat[i * 2] = offsets[i].X;
                flat[i * 2 + 1] = offsets[i].Y;
            }
            return flat;
        });
    }

    private static int[] GetUniqueMode3FlatOffsets(int radiusX, int radiusY)
    {
        return Mode3UniqueFlatOutlineCache.GetOrAdd((radiusX, radiusY), static key =>
        {
            IReadOnlyList<(int X, int Y)> offsets = GetUniqueMode3OutlineOffsets(key.Rx, key.Ry);
            var flat = new int[offsets.Count * 2];
            for (int i = 0; i < offsets.Count; i++)
            {
                flat[i * 2] = offsets[i].X;
                flat[i * 2 + 1] = offsets[i].Y;
            }
            return flat;
        });
    }

    private static byte[] BuildAlphaTable(int divisor)
    {
        var table = new byte[17];
        for (int level = 0; level < table.Length; level++)
            table[level] = (byte)(level * 255 / divisor);
        return table;
    }

    private static IReadOnlyList<(int X, int Y)> GetUniqueMode3OutlineOffsets(int radiusX, int radiusY)
    {
        return Mode3UniqueOutlineCache.GetOrAdd((radiusX, radiusY), static key =>
        {
            IReadOnlyList<(int X, int Y)> all = GetMode3OutlineOffsets(key.Rx, key.Ry);
            var seen = new HashSet<(int X, int Y)>();
            var unique = new List<(int X, int Y)>(all.Count);
            foreach (var offset in all)
                if (seen.Add(offset)) unique.Add(offset);
            return unique.ToArray();
        });
    }

    public static IReadOnlyList<(int X, int Y)> GetMode3OutlineOffsets(int radiusX, int radiusY)
    {
        return Mode3OutlineCache.GetOrAdd((radiusX, radiusY), static key =>
        {
            (int rx, int ry) = key;
            float root = (float)Math.Sqrt((float)((double)ry + rx));
            double step = 360.0 / (float)(root * 8.0);
            var result = new List<(int X, int Y)>();
            float angle = 0f;
            do
            {
                double argument = angle * 180.0 / Math.PI;
                result.Add((
                    RoundAwayFromZero((float)(Math.Cos(argument) * rx)),
                    RoundAwayFromZero((float)(Math.Sin(argument) * ry))));
                angle = (float)(angle + step);
            } while (angle < 360f);
            return result.ToArray();
        });
    }

    private static int RoundAwayFromZero(float value)
        => value > 0 ? (int)(float)(value + 0.5) : value < 0 ? (int)(float)(value - 0.5) : 0;

    private static void BlendTextPixel(
        byte[] destination, int offset, int red, int green, int blue, int alpha)
    {
        int destinationAlpha = destination[offset + 3];
        if (alpha == 255 || destinationAlpha == 0)
        {
            destination[offset] = (byte)red;
            destination[offset + 1] = (byte)green;
            destination[offset + 2] = (byte)blue;
            destination[offset + 3] = (byte)alpha;
            return;
        }

        int inverse = 255 - alpha;
        int r = destination[offset] * inverse + red * alpha;
        int g = destination[offset + 1] * inverse + green * alpha;
        int b = destination[offset + 2] * inverse + blue * alpha;
        // Exact integer division by 255 for all 0 <= v <= 65534 (max here is 255 * 255 = 65025).
        destination[offset] = (byte)((r + 1 + (r >> 8)) >> 8);
        destination[offset + 1] = (byte)((g + 1 + (g >> 8)) >> 8);
        destination[offset + 2] = (byte)((b + 1 + (b >> 8)) >> 8);
        destination[offset + 3] = (byte)(destinationAlpha > alpha ? destinationAlpha : alpha);
    }

    private static void ValidateDestination(RgbaImage destination)
    {
        if (destination.Width <= 0 || destination.Height <= 0
            || destination.Pixels.Length != checked(destination.Width * destination.Height * 4))
            throw new ArgumentException("Destination must be a non-empty tightly packed RGBA image.",
                                        nameof(destination));
    }
}
