using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Ome.Engine.Devices;
using Ome.Engine.Diagnostics;
using Ome.Engine.Model;
using Ome.Engine.Sys4;

namespace Ome.Engine.Hosting;

/// <summary>
/// The reference renderer (engine layering spec §6.3, part 2): draws a frame description into one canvas-sized RGBA
/// buffer that the front end shows. It defines what each frame item means, and the GPU renderer must match it within
/// the stated tolerance. Decoded catalog pixels, with their colour key baked in, are cached by identity, since this
/// runs every frame it draws; a dynamic surface's are never cached.
/// </summary>
/// <remarks>The front end draws with it on its thread: a screen transition, a diagnostic log, a frame the GPU renderer
/// declines, or a run with <c>--render-backend software</c>. Normal play draws on the GPU. A render-target publication
/// draws with its rules, uncached (<see cref="DrawItems(RgbaImage, IReadOnlyList{FrameItem})"/>).</remarks>
public sealed class ReferenceRenderer
{
    private readonly int _width;
    private readonly int _height;
    // One managed target for the entire frame. Items draw into it in place; only the finished frame crosses to the
    // front end, which avoids a read-back per item.
    private readonly byte[] _pixels;
    private byte[] _transitionSourcePixels = [];
    private byte[] _dynamicScratch = [];
    private byte[] _dynamicScratch2 = [];
    private RgbaImage? _lastDynamicSource;
    private long _lastDynamicKey = -1;
    // A static asset's pixels with its colour key baked in. Source: the decoded pixels the entry was prepared from,
    // held weakly so the cache does not keep an image the graphics native has let go. A static asset's decoded image is
    // one instance until the native drops it (past its budget, or a language switch), so another instance under the
    // same key is that file decoded again, or the newer one.
    private sealed record CachedPixels(int Width, int Height, byte[] Rgba, WeakReference<byte[]> Source)
    {
        public bool IsFrom(byte[] pixels) => Source.TryGetTarget(out byte[]? source) && ReferenceEquals(source, pixels);
    }

    /// <summary>The bytes of colour-keyed pixels the renderer keeps between frames.</summary>
    public const long PreparedPixelBudgetBytes = 64L << 20;

    private readonly ByteBudgetCache<(int AssetId, long Key), CachedPixels> _pixelCache;

    public ReferenceRenderer(Sys4LogicalCanvas canvas, long preparedPixelBudgetBytes = PreparedPixelBudgetBytes)
    {
        _width = canvas.Width;
        _height = canvas.Height;
        _pixels = new byte[canvas.RgbaByteCount];
        _pixelCache = new ByteBudgetCache<(int AssetId, long Key), CachedPixels>(preparedPixelBudgetBytes);
    }

    /// <summary>The drawn frame: <c>Width * Height</c> RGBA8 pixels, rows top down. Valid after <see cref="Draw"/>
    /// until the next call.</summary>
    public byte[] Pixels => _pixels;
    public int Width => _width;
    public int Height => _height;

    /// <summary><c>--perf-log</c>'s per-frame counters.</summary>
    public PerformanceFrameLog? Perf { get; init; }

    /// <summary>Drops the prepared pixels of every catalog image and idle scratch buffers: after a language switch,
    /// its language assets apply (localization spec §12), and under memory pressure the renderer sheds idle LOH
    /// buffers before compaction.</summary>
    public void ForgetPreparedPixels()
    {
        _pixelCache.Clear();
        _dynamicScratch = [];
        _dynamicScratch2 = [];
        _lastDynamicSource = null;
        _lastDynamicKey = -1;
        _transitionSourcePixels = [];
    }

    /// <summary>Draw <paramref name="frame"/> into <see cref="Pixels"/>. A frame that starts clean clears to black and
    /// fills its background colour; a whole-screen transition draws its source, then blends its flattened target
    /// over it, shows the target in a pattern's rectangles, or breaks the source into a mosaic's blocks.</summary>
    public void Draw(FrameDescription frame)
    {
        _pixelCache.BeginFrame();
        _lastDynamicSource = null;
        _lastDynamicKey = -1;
        long phase = Perf != null ? PerformanceFrameLog.Timestamp() : 0;
        FrameScreenTransition? screen = frame.ScreenTransition;
        if (screen != null || !frame.PreserveExistingPixels)
        {
            if (frame.BackgroundRgb != 0)
            {
                FillOpaqueCanvas(frame.BackgroundRgb);
                Perf?.RecordFillLayer();
            }
            else if (NativeAcceleration.FillU32 is { } nativeZero)
            {
                nativeZero(_pixels, _pixels.Length, 0u);
            }
            else
            {
                System.Array.Clear(_pixels);
            }
        }
        Perf?.RecordClear(PerformanceFrameLog.Timestamp() - phase);
        long allocated = Perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
        if (screen != null)
        {
            DrawItems(screen.Source);
            if (screen.Alpha != 0) DrawFlattenedTransitionTarget(screen);
            LegacyScreenTransitionComposite.Mosaic(_pixels, _width, _height, screen.MosaicDot);
        }
        else DrawItems(frame.Items);
        Perf?.RecordCompositeAllocation(PerformanceFrameLog.AllocatedBytes() - allocated);
        _pixelCache.Trim();
    }

    /// <summary>Draw <paramref name="items"/> into <paramref name="destination"/> by this renderer's rules, with nothing
    /// cached across calls: a render-target publication. Repeated colour-keyed sources within the same batch reuse one
    /// prepared copy.</summary>
    public static void DrawItems(RgbaImage destination, IReadOnlyList<FrameItem> items)
        => DrawItems(destination, items, resolveColorKeyed: null);

    internal static void DrawItems(RgbaImage destination, IReadOnlyList<FrameItem> items,
                                   Func<RgbaImage, int, bool, long, RgbaImage>? resolveColorKeyed)
    {
        RgbaImage? lastSource = null;
        long lastKey = -1;
        RgbaImage? lastResult = null;
        Dictionary<(RgbaImage Source, long ColorKey), RgbaImage>? batchCache = null;

        for (int index = 0; index < items.Count; index++)
        {
            FrameItem item = items[index];
            if (item.Kind == FrameItemKind.Fill)
            {
                SoftwareAffineRasterizer.FillRgba(
                    destination.Pixels, destination.Width, destination.Height,
                    item.Width, item.Height, item.Matrix, item.Tint, item.Opacity);
                continue;
            }
            if (item.Kind == FrameItemKind.Polygon)
            {
                RgbaImage? first = item.Pixels is { } pixels
                    ? PrepareColorKeyed(pixels, item.AssetId, item.Dynamic, item.ColorKey)
                    : null;
                RgbaImage? second = item.SecondTexture is { Pixels: { } secondPixels } texture
                    ? PrepareColorKeyed(secondPixels, texture.AssetId, texture.Dynamic, texture.ColorKey)
                    : null;
                SoftwareAffineRasterizer.DrawPolygonRgba(
                    destination.Pixels, destination.Width, destination.Height,
                    item.Polygon!.Vertices, item.Polygon.Blend, item.Opacity,
                    first?.Pixels, first?.Width ?? 0, first?.Height ?? 0,
                    second?.Pixels, second?.Width ?? 0, second?.Height ?? 0);
                continue;
            }
            if (!item.TryClipToImage(out FrameItem clipped)) continue;
            RgbaImage source = PrepareColorKeyed(item.Pixels!, item.AssetId, item.Dynamic, item.ColorKey);
            SoftwareAffineRasterizer.BlitRgba(
                destination.Pixels, destination.Width, destination.Height,
                source.Pixels, source.Width, source.Height,
                clipped.SourceX, clipped.SourceY, clipped.Width, clipped.Height, clipped.Matrix,
                item.Tint, item.TintStrength / 255f, item.Opacity, item.MultiplyTint, item.Blend);
        }

        RgbaImage PrepareColorKeyed(RgbaImage source, int assetId, bool dynamic, long colorKey)
        {
            if (!BlendMath.HasColorKey(colorKey)) return source;
            if (resolveColorKeyed != null && !dynamic)
                return resolveColorKeyed(source, assetId, dynamic, colorKey);
            if (ReferenceEquals(source, lastSource) && colorKey == lastKey)
                return lastResult!;
            if (batchCache != null && batchCache.TryGetValue((source, colorKey), out RgbaImage? cached))
            {
                lastSource = source;
                lastKey = colorKey;
                lastResult = cached;
                return cached;
            }
            RgbaImage keyed = RgbaSurfaceOps.WithColorKey(source, colorKey);
            if (lastSource != null)
            {
                batchCache ??= new Dictionary<(RgbaImage, long), RgbaImage>(SourceKeyComparer.Instance);
                batchCache.TryAdd((lastSource, lastKey), lastResult!);
                batchCache[(source, colorKey)] = keyed;
            }
            lastSource = source;
            lastKey = colorKey;
            lastResult = keyed;
            return keyed;
        }
    }

    private sealed class SourceKeyComparer : IEqualityComparer<(RgbaImage Source, long ColorKey)>
    {
        public static readonly SourceKeyComparer Instance = new();

        public bool Equals((RgbaImage Source, long ColorKey) x, (RgbaImage Source, long ColorKey) y)
            => x.ColorKey == y.ColorKey && ReferenceEquals(x.Source.Pixels, y.Source.Pixels);

        public int GetHashCode((RgbaImage Source, long ColorKey) obj)
            => HashCode.Combine(RuntimeHelpers.GetHashCode(obj.Source.Pixels), obj.ColorKey);
    }

    // Native screen_transition_tick mode 4: the target surface, flattened over the overlay colour, blends over the
    // source already in the buffer at the transition's alpha. A patterned reveal (pattern_surface_transition_tick)
    // shows it inside the pattern's rectangles instead, with the source everywhere else.
    private void DrawFlattenedTransitionTarget(FrameScreenTransition screen)
    {
        if (_transitionSourcePixels.Length != _pixels.Length)
            _transitionSourcePixels = new byte[_pixels.Length];
        System.Buffer.BlockCopy(_pixels, 0, _transitionSourcePixels, 0, _pixels.Length);
        FillOpaqueCanvas(screen.OverlayRgb);
        Perf?.RecordFillLayer();
        DrawItems(screen.Target);
        if (screen.Patterned)
            LegacyScreenTransitionComposite.RevealTargetOverSource(
                _pixels, _transitionSourcePixels, _width, _height, screen.Reveal);
        else if (screen.Alpha < 256)
            LegacyScreenTransitionComposite.BlendTargetOverSource(_pixels, _transitionSourcePixels, screen.Alpha);
    }

    private void DrawItems(List<FrameItem> items)
    {
        for (int index = 0; index < items.Count; index++)
        {
            FrameItem item = items[index];
            if (item.Kind == FrameItemKind.Fill)
                FillAffineQuad(item.Width, item.Height, item.Matrix, item.Tint, item.Opacity);
            else if (item.Kind == FrameItemKind.Polygon)
                DrawPolygon(item);
            else
                BlitLayer(item);
        }
    }

    // A polygon item's triangles, in canvas pixels, with its textures prepared as a texture item's pixels are.
    private void DrawPolygon(in FrameItem item)
    {
        long rasterStarted = Perf != null ? PerformanceFrameLog.Timestamp() : 0;
        byte[]? first = null, second = null;
        int firstWidth = 0, firstHeight = 0, secondWidth = 0, secondHeight = 0;
        if (item.Pixels is { } pixels)
            first = PreparedPixels(pixels, item.AssetId, item.Dynamic, item.ColorKey, ref _dynamicScratch,
                                   useDynamicCache: true, out firstWidth, out firstHeight);
        if (item.SecondTexture is { Pixels: { } secondPixels } texture)
            second = PreparedPixels(secondPixels, texture.AssetId, texture.Dynamic, texture.ColorKey,
                                    ref _dynamicScratch2, useDynamicCache: false, out secondWidth, out secondHeight);
        SoftwareAffineRasterizer.DrawPolygonRgba(
            _pixels, _width, _height, item.Polygon!.Vertices, item.Polygon.Blend, item.Opacity,
            first, firstWidth, firstHeight, second, secondWidth, secondHeight);
        Perf?.RecordRaster(_width, _height, new Affine2D(1, 0, 0, 1, 0, 0), _width, _height, item.Dynamic,
                           BlendKind.Alpha, PerformanceFrameLog.Timestamp() - rasterStarted);
    }

    // Blit one texture item's rectangle. Static source pixels with a colour key are cached per (assetId, colorKey): on
    // first use, texels matching the key are made transparent (native bakes the key at load — engine-re.md §Blend). Mode 0 uses
    // the tint strength to move texel RGB toward the tint. Mode 1 uses packed RGB modulation and SRCALPHA/ONE additive
    // composition; black source pixels therefore contribute nothing.
    private void BlitLayer(in FrameItem item)
    {
        // Native gfx_object_blit_d3d9 clips the explicit source rectangle and returns without drawing when
        // right<=left or bottom<=top. FIELD deliberately creates zero-area prototype objects from SO005;
        // expanding those dimensions to the full texture leaks the entire spritesheet onto the map.
        // A rectangle that reaches outside the image is clipped as native clips it (FrameItem.ClipSourceToImage).
        if (!item.TryClipToImage(out FrameItem clipped)) return;
        long sourcePrepStarted = Perf != null ? PerformanceFrameLog.Timestamp() : 0;
        long sourcePrepAllocated = Perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
        byte[] sourcePixels = PreparedPixels(item.Pixels!, item.AssetId, item.Dynamic, item.ColorKey,
                                             ref _dynamicScratch, useDynamicCache: true, out int sourceWidth, out int sourceHeight);
        Perf?.RecordSourcePrep(PerformanceFrameLog.Timestamp() - sourcePrepStarted);
        Perf?.RecordSourcePrepAllocation(PerformanceFrameLog.AllocatedBytes() - sourcePrepAllocated);
        long rasterStarted = Perf != null ? PerformanceFrameLog.Timestamp() : 0;
        SoftwareAffineRasterizer.BlitRgba(
            _pixels, _width, _height, sourcePixels, sourceWidth, sourceHeight,
            clipped.SourceX, clipped.SourceY, clipped.Width, clipped.Height, clipped.Matrix, item.Tint,
            item.TintStrength / 255f, item.Opacity, item.MultiplyTint, item.Blend);
        Perf?.RecordRaster(clipped.Width, clipped.Height, clipped.Matrix, _width, _height, item.Dynamic, item.Blend,
                           PerformanceFrameLog.Timestamp() - rasterStarted);
    }

    // A texture's pixels with its colour key applied: the decoded pixels themselves when it has no key, a cached
    // copy for a static asset, a reused scratch buffer for a dynamic surface (avoiding per-frame LOH churn).
    private byte[] PreparedPixels(RgbaImage decoded, int assetId, bool dynamic, long colorKey,
                                  ref byte[] dynamicScratch, bool useDynamicCache, out int width, out int height)
    {
        if (dynamic || !BlendMath.HasColorKey(colorKey))
        {
            // Pixels without a key are drawn as decoded, so nothing is kept for them. Decoder samples replace the
            // pixels of one retained surface: never enter them in the static cache, and copy into reusable scratch
            // when applying a key so the decoder-owned newest-frame buffer remains untouched without LOH allocations.
            width = decoded.Width;
            height = decoded.Height;
            byte[] source = decoded.Pixels;
            if (BlendMath.HasColorKey(colorKey))
            {
                int byteLen = source.Length;
                if (useDynamicCache && ReferenceEquals(decoded, _lastDynamicSource)
                    && colorKey == _lastDynamicKey && dynamicScratch.Length >= byteLen)
                {
                    return dynamicScratch;
                }
                if (dynamicScratch.Length < byteLen)
                    dynamicScratch = new byte[byteLen];
                System.Buffer.BlockCopy(source, 0, dynamicScratch, 0, byteLen);
                BakeColorKey(dynamicScratch, byteLen, colorKey);
                if (useDynamicCache)
                {
                    _lastDynamicSource = decoded;
                    _lastDynamicKey = colorKey;
                }
                return dynamicScratch;
            }
            return source;
        }
        var cacheKey = (assetId, colorKey);
        if (!_pixelCache.TryGet(cacheKey, out var cached) || !cached.IsFrom(decoded.Pixels))
        {
            byte[] pixels = (byte[])decoded.Pixels.Clone();
            BakeColorKey(pixels, pixels.Length, colorKey);
            cached = new CachedPixels(decoded.Width, decoded.Height, pixels, new WeakReference<byte[]>(decoded.Pixels));
            _pixelCache.Set(cacheKey, cached, pixels.LongLength);
        }
        width = cached.Width;
        height = cached.Height;
        return cached.Rgba;
    }

    private void FillAffineQuad(int width, int height, Affine2D localToDest, long tint, float alpha)
    {
        long rasterStarted = Perf != null ? PerformanceFrameLog.Timestamp() : 0;
        SoftwareAffineRasterizer.FillRgba(_pixels, _width, _height, width, height, localToDest, tint, alpha);
        Perf?.RecordRaster(width, height, localToDest, _width, _height, false, BlendKind.Alpha,
                           PerformanceFrameLog.Timestamp() - rasterStarted);
    }

    // Fill the entire canvas buffer with an opaque RGB (0xRRGGBB, alpha=255) color via vectorized uint fill.
    private void FillOpaqueCanvas(long rgb)
    {
        byte r = (byte)((rgb >> 16) & 0xff);
        byte g = (byte)((rgb >> 8) & 0xff);
        byte b = (byte)(rgb & 0xff);
        if (System.BitConverter.IsLittleEndian)
        {
            uint packed = (uint)r | ((uint)g << 8) | ((uint)b << 16) | 0xff00_0000u;
            if (NativeAcceleration.FillU32 is { } nativeFill)
            {
                nativeFill(_pixels, _pixels.Length, packed);
                return;
            }
            MemoryMarshal.Cast<byte, uint>(_pixels.AsSpan()).Fill(packed);
            return;
        }
        byte[] dst = _pixels;
        for (int i = 0; i < dst.Length; i += 4)
        {
            dst[i] = r;
            dst[i + 1] = g;
            dst[i + 2] = b;
            dst[i + 3] = 255;
        }
    }

    /// <summary>Optional native color-key baker hook (used on Switch Mono interpreter).</summary>
    public static Action<byte[], int, long>? NativeBakeColorKey;

    // Make colour-key-matching texels transparent (native bakes the colour key at surface load).
    private static void BakeColorKey(byte[] px, int length, long colorKey)
    {
        if (NativeBakeColorKey is { } nativeBake)
        {
            nativeBake(px, length, colorKey);
            return;
        }
        if (System.BitConverter.IsLittleEndian)
        {
            uint keyRgb = (uint)(((colorKey >> 16) & 0xff)
                               | (((colorKey >> 8) & 0xff) << 8)
                               | ((colorKey & 0xff) << 16));
            System.Span<uint> pixels = MemoryMarshal.Cast<byte, uint>(px.AsSpan(0, length & ~3));
            for (int i = 0; i < pixels.Length; i++)
            {
                if ((pixels[i] & 0x00ff_ffffu) == keyRgb)
                    pixels[i] = keyRgb;
            }
            return;
        }
        for (int i = 0; i < length; i += 4)
            if (BlendMath.ColorKeyMatches(px[i], px[i + 1], px[i + 2], colorKey))
                px[i + 3] = 0;
    }
}
