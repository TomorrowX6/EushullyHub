using Ome.Engine.Devices;

namespace Ome.Engine.Model;

// The triangles of a polygon item (FramePolygonGeometry): what the reference renderer draws for one, and so what the
// item means. Native AGE 4.38D draws a polygon as pre-transformed Direct3D 9 vertices (gfx_draw_polygon_primitive
// @0x4895b0; docs/superpowers/specs/2026-11-19-polygon-objects-design.md §2), whose rules these are: a pixel is
// covered when its centre is inside the triangle, with the top-left rule on an edge; colours and texture coordinates
// are interpolated linearly; a texture is sampled with clamped coordinates and bilinear filtering. The fragment, the
// colour times the texture times the opacity, is worked out in floats and rounded once, as the sprites' is
// (docs/engine-re.md, "The blend's arithmetic").
public static partial class SoftwareAffineRasterizer
{
    // Vertex positions are snapped to 1/256 of a pixel, so that the edge tests are exact integers.
    private const int SubpixelBits = 8;
    private const long SubpixelOne = 1L << SubpixelBits;

    /// <summary>Optional native polygon rasterizer hook (used on Switch Mono interpreter).</summary>
    public delegate void PolygonOverride(
        byte[] dst, int dstW, int dstH, System.ReadOnlySpan<FramePolygonVertex> vertices,
        FramePolygonBlend blend, float opacity,
        byte[]? first, int firstW, int firstH,
        byte[]? second, int secondW, int secondH);

    public static PolygonOverride? NativeDrawPolygon;

    /// <summary>
    /// Draw <paramref name="vertices"/>, a triangle list in destination pixels, into <paramref name="dst"/>.
    /// <paramref name="first"/> and <paramref name="second"/> are the polygon's textures as RGBA8 pixels with their
    /// colour keys already applied, or null; <paramref name="opacity"/> scales the source alpha.
    /// </summary>
    public static void DrawPolygonRgba(byte[] dst, int dstW, int dstH, FramePolygonVertex[] vertices,
                                       FramePolygonBlend blend, float opacity,
                                       byte[]? first, int firstW, int firstH,
                                       byte[]? second, int secondW, int secondH)
        => DrawPolygonRgba(dst, dstW, dstH, vertices.AsSpan(), blend, opacity,
                           first, firstW, firstH, second, secondW, secondH);

    public static void DrawPolygonRgba(byte[] dst, int dstW, int dstH, System.ReadOnlySpan<FramePolygonVertex> vertices,
                                       FramePolygonBlend blend, float opacity,
                                       byte[]? first, int firstW, int firstH,
                                       byte[]? second, int secondW, int secondH)
    {
        if (vertices.Length < 3) return;
        if (NativeDrawPolygon is { } nativePolygon)
        {
            nativePolygon(dst, dstW, dstH, vertices, blend, opacity,
                          first, firstW, firstH, second, secondW, secondH);
            return;
        }
        float alphaScale = System.Math.Clamp(opacity, 0f, 1f);
        if (alphaScale == 0 && blend != FramePolygonBlend.Replace) return;
        if (first == null || firstW <= 0 || firstH <= 0)
        {
            // Native binds the textures it finds to stages in order: a second texture without a first is the first.
            first = second; firstW = secondW; firstH = secondH;
            second = null;
        }
        if (second != null && (secondW <= 0 || secondH <= 0)) second = null;
        if (first != null && (firstW <= 0 || firstH <= 0)) first = null;
        for (int index = 0; index + 2 < vertices.Length; index += 3)
            DrawTriangle(dst, dstW, dstH, vertices[index], vertices[index + 1], vertices[index + 2], blend, alphaScale,
                         first, firstW, firstH, second, secondW, secondH);
    }

    private static void DrawTriangle(byte[] dst, int dstW, int dstH,
                                     FramePolygonVertex a, FramePolygonVertex b, FramePolygonVertex c,
                                     FramePolygonBlend blend, float alphaScale,
                                     byte[]? first, int firstW, int firstH,
                                     byte[]? second, int secondW, int secondH)
    {
        long ax = Snap(a.X), ay = Snap(a.Y), bx = Snap(b.X), by = Snap(b.Y), cx = Snap(c.X), cy = Snap(c.Y);
        long area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
        if (area == 0) return;
        if (area < 0)
        {
            // Both windings are drawn: put the triangle the way the edge tests expect.
            (b, c) = (c, b);
            (bx, cx) = (cx, bx);
            (by, cy) = (cy, by);
            area = -area;
        }

        if (!TryGetClipBounds(dstW, dstH, out int cx0, out int cy0, out int cx1, out int cy1)) return;
        int x0 = (int)System.Math.Max(cx0, System.Math.Min(ax, System.Math.Min(bx, cx)) >> SubpixelBits);
        int y0 = (int)System.Math.Max(cy0, System.Math.Min(ay, System.Math.Min(by, cy)) >> SubpixelBits);
        int x1 = (int)System.Math.Min(cx1 - 1L, System.Math.Max(ax, System.Math.Max(bx, cx)) >> SubpixelBits);
        int y1 = (int)System.Math.Min(cy1 - 1L, System.Math.Max(ay, System.Math.Max(by, cy)) >> SubpixelBits);
        if (x1 < x0 || y1 < y0) return;

        // Edge functions, each zero on its edge and positive inside. A pixel centre on an edge belongs to the
        // triangle only when the edge is a top or a left one, so two triangles that share an edge never both draw it.
        long minAb = TopLeft(bx - ax, by - ay) ? 0 : 1;
        long minBc = TopLeft(cx - bx, cy - by) ? 0 : 1;
        long minCa = TopLeft(ax - cx, ay - cy) ? 0 : 1;
        double inverseArea = 1.0 / area;

        // Incremental integer edge steps per pixel (+SubpixelOne in x or y).
        long abStepX = -(by - ay) << SubpixelBits;
        long abStepY = (bx - ax) << SubpixelBits;
        long bcStepX = -(cy - by) << SubpixelBits;
        long bcStepY = (cx - bx) << SubpixelBits;
        long caStepX = -(ay - cy) << SubpixelBits;
        long caStepY = (ax - cx) << SubpixelBits;

        long px0 = ((long)x0 << SubpixelBits) + SubpixelOne / 2;
        long py0 = ((long)y0 << SubpixelBits) + SubpixelOne / 2;
        long abRow = (bx - ax) * (py0 - ay) - (by - ay) * (px0 - ax);
        long bcRow = (cx - bx) * (py0 - by) - (cy - by) * (px0 - bx);
        long caRow = (ax - cx) * (py0 - cy) - (ay - cy) * (px0 - cx);

        uint ca = a.Argb, cb = b.Argb, cc = c.Argb;
        bool flatColor = ca == cb && cb == cc;

        if (flatColor)
        {
            float flatAlpha = (ca >> 24) & 0xff;
            float flatRed = (ca >> 16) & 0xff;
            float flatGreen = (ca >> 8) & 0xff;
            float flatBlue = ca & 0xff;

            if (first == null)
            {
                // Untextured flat-color fast path (Scene3D rain, Scene3D leaves, solid UI polygons).
                int fr = FragmentUnorm(flatRed);
                int fg = FragmentUnorm(flatGreen);
                int fb = FragmentUnorm(flatBlue);
                int fa = FragmentUnorm(flatAlpha * alphaScale);
                if (fa == 0 && blend != FramePolygonBlend.Replace) return;
                for (int y = y0; y <= y1; y++)
                {
                    long ab = abRow, bc = bcRow, ca2 = caRow;
                    int rowBase = y * dstW;
                    bool entered = false;
                    for (int x = x0; x <= x1; x++)
                    {
                        if (ab >= minAb && bc >= minBc && ca2 >= minCa)
                        {
                            entered = true;
                            BlendPolygon(dst, (rowBase + x) * 4, fr, fg, fb, fa, blend);
                        }
                        else if (entered) break;
                        ab += abStepX; bc += bcStepX; ca2 += caStepX;
                    }
                    abRow += abStepY; bcRow += bcStepY; caRow += caStepY;
                }
                return;
            }

            if (flatAlpha == 0f && blend != FramePolygonBlend.Replace) return;
            double duDx = (a.U * bcStepX + b.U * caStepX + c.U * abStepX) * inverseArea;
            double dvDx = (a.V * bcStepX + b.V * caStepX + c.V * abStepX) * inverseArea;

            if (second == null)
            {
                // Single-textured flat-color fast path (Live2D meshes, Scene3D snow).
                bool whiteRgb = (ca & 0x00ff_ffffu) == 0x00ff_ffffu;
                bool unitAlpha = flatAlpha == 255f && alphaScale == 1f;
                double duWDx = duDx * firstW;
                double dvHDx = dvDx * firstH;
                for (int y = y0; y <= y1; y++)
                {
                    long ab = abRow, bc = bcRow, ca2 = caRow;
                    double uW = (a.U * bcRow + b.U * caRow + c.U * abRow) * inverseArea * firstW;
                    double vH = (a.V * bcRow + b.V * caRow + c.V * abRow) * inverseArea * firstH;
                    int rowBase = y * dstW;
                    bool entered = false;
                    for (int x = x0; x <= x1; x++)
                    {
                        if (ab >= minAb && bc >= minBc && ca2 >= minCa)
                        {
                            entered = true;
                            Tap(uW, firstW, out int xa, out int xb, out int wx);
                            Tap(vH, firstH, out int ya, out int yb, out int wy);
                            Sample(first, firstW, xa, xb, wx, ya, yb, wy, out int r0, out int g0, out int b0, out int a0);
                            int fa = unitAlpha ? a0 : FragmentUnorm((a0 * flatAlpha / 255f) * alphaScale);
                            if (fa != 0 || blend == FramePolygonBlend.Replace)
                            {
                                int fr = whiteRgb ? r0 : FragmentUnorm(r0 * flatRed / 255f);
                                int fg = whiteRgb ? g0 : FragmentUnorm(g0 * flatGreen / 255f);
                                int fb = whiteRgb ? b0 : FragmentUnorm(b0 * flatBlue / 255f);
                                BlendPolygon(dst, (rowBase + x) * 4, fr, fg, fb, fa, blend);
                            }
                        }
                        else if (entered) break;
                        ab += abStepX; bc += bcStepX; ca2 += caStepX;
                        uW += duWDx; vH += dvHDx;
                    }
                    abRow += abStepY; bcRow += bcStepY; caRow += caStepY;
                }
                return;
            }

            // Two-texture flat-color path.
            for (int y = y0; y <= y1; y++)
            {
                long ab = abRow, bc = bcRow, ca2 = caRow;
                double u = (a.U * bcRow + b.U * caRow + c.U * abRow) * inverseArea;
                double v = (a.V * bcRow + b.V * caRow + c.V * abRow) * inverseArea;
                int rowBase = y * dstW;
                bool entered = false;
                for (int x = x0; x <= x1; x++)
                {
                    if (ab >= minAb && bc >= minBc && ca2 >= minCa)
                    {
                        entered = true;
                        SampleClamped(first, firstW, firstH, u, v, out int r0, out int g0, out int b0, out int a0);
                        SampleClamped(second, secondW, secondH, u, v, out int sr, out int sg, out int sb, out int sa);
                        float over = sa / 255f, under = 1 - over;
                        float tr = sr * over + r0 * under;
                        float tg = sg * over + g0 * under;
                        float tb = sb * over + b0 * under;
                        float ta = sa * over + a0 * under;
                        BlendPolygon(dst, (rowBase + x) * 4,
                                     FragmentUnorm(tr * flatRed / 255f),
                                     FragmentUnorm(tg * flatGreen / 255f),
                                     FragmentUnorm(tb * flatBlue / 255f),
                                     FragmentUnorm((ta * flatAlpha / 255f) * alphaScale), blend);
                    }
                    else if (entered) break;
                    ab += abStepX; bc += bcStepX; ca2 += caStepX;
                    u += duDx; v += dvDx;
                }
                abRow += abStepY; bcRow += bcStepY; caRow += caStepY;
            }
            return;
        }

        // General Gouraud-shaded triangle path with incremental edge and UV stepping.
        double gDuDx = first != null ? (a.U * bcStepX + b.U * caStepX + c.U * abStepX) * inverseArea : 0.0;
        double gDvDx = first != null ? (a.V * bcStepX + b.V * caStepX + c.V * abStepX) * inverseArea : 0.0;
        for (int y = y0; y <= y1; y++)
        {
            long ab = abRow, bc = bcRow, ca2 = caRow;
            double u = first != null ? (a.U * bcRow + b.U * caRow + c.U * abRow) * inverseArea : 0.0;
            double v = first != null ? (a.V * bcRow + b.V * caRow + c.V * abRow) * inverseArea : 0.0;
            int rowBase = y * dstW;
            bool entered = false;
            for (int x = x0; x <= x1; x++)
            {
                if (ab >= minAb && bc >= minBc && ca2 >= minCa)
                {
                    entered = true;
                    // Each vertex's weight is the edge function of the edge opposite it.
                    double wa = bc * inverseArea, wb = ca2 * inverseArea, wc = ab * inverseArea;
                    float alpha = Channel(ca, cb, cc, 24, wa, wb, wc);
                    float red = Channel(ca, cb, cc, 16, wa, wb, wc);
                    float green = Channel(ca, cb, cc, 8, wa, wb, wc);
                    float blue = Channel(ca, cb, cc, 0, wa, wb, wc);

                    if (first != null)
                    {
                        SampleClamped(first, firstW, firstH, u, v, out int r0, out int g0, out int b0, out int a0);
                        float tr = r0, tg = g0, tb = b0, ta = a0;
                        if (second != null)
                        {
                            // Stage 1 blends over stage 0 by its own alpha, colour and alpha alike.
                            SampleClamped(second, secondW, secondH, u, v, out int sr, out int sg, out int sb, out int sa);
                            float over = sa / 255f, under = 1 - over;
                            tr = sr * over + tr * under;
                            tg = sg * over + tg * under;
                            tb = sb * over + tb * under;
                            ta = sa * over + ta * under;
                        }
                        red = tr * red / 255f;
                        green = tg * green / 255f;
                        blue = tb * blue / 255f;
                        alpha = ta * alpha / 255f;
                    }

                    BlendPolygon(dst, (rowBase + x) * 4, FragmentUnorm(red), FragmentUnorm(green), FragmentUnorm(blue),
                                 FragmentUnorm(alpha * alphaScale), blend);
                }
                else if (entered) break;
                ab += abStepX; bc += bcStepX; ca2 += caStepX;
                u += gDuDx; v += gDvDx;
            }
            abRow += abStepY; bcRow += bcStepY; caRow += caStepY;
        }
    }

    private static long Snap(float coordinate)
    {
        double scaled = System.Math.Round((double)coordinate * SubpixelOne);
        // Far outside any canvas: keep the products of two differences inside 64 bits.
        return (long)System.Math.Clamp(scaled, -(double)(1L << 30), 1L << 30);
    }

    // For a triangle whose inside is on the positive side of its edges, in pixel coordinates with y down: a top edge
    // runs right along a row, and a left edge runs up.
    private static bool TopLeft(long dx, long dy) => dy < 0 || (dy == 0 && dx > 0);

    // A vertex colour's channel at a pixel, on 0..255 and unrounded, as the hardware interpolates it.
    private static float Channel(uint a, uint b, uint c, int shift, double wa, double wb, double wc)
    {
        double value = ((a >> shift) & 0xff) * wa + ((b >> shift) & 0xff) * wb + ((c >> shift) & 0xff) * wc;
        return value <= 0 ? 0 : value >= 255 ? 255 : (float)value;
    }

    // A texture at (u, v), where 0 and 1 are its edges: the four texels around the point, taps clamped to the image.
    private static void SampleClamped(byte[] texture, int width, int height, double u, double v,
                                      out int r, out int g, out int b, out int a)
    {
        Tap(u * width, width, out int xa, out int xb, out int wx);
        Tap(v * height, height, out int ya, out int yb, out int wy);
        Sample(texture, width, xa, xb, wx, ya, yb, wy, out r, out g, out b, out a);
    }

    private static void BlendPolygon(byte[] d, int i, int r, int g, int b, int a, FramePolygonBlend blend)
    {
        switch (blend)
        {
            case FramePolygonBlend.Replace:
                d[i] = (byte)r; d[i + 1] = (byte)g; d[i + 2] = (byte)b; d[i + 3] = (byte)a;
                return;
            case FramePolygonBlend.Additive:
                if (a != 0) Blend(d, i, r, g, b, a, BlendKind.Additive);
                return;
            case FramePolygonBlend.Subtractive:
                if (a != 0) Blend(d, i, r, g, b, a, BlendKind.Subtractive);
                return;
            default:
                if (a != 0) Blend(d, i, r, g, b, a);
                return;
        }
    }
}
