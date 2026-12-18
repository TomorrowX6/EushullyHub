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
    private const int DynamicColorKeyCacheCapacity = 4;

    private struct DynamicColorKeyEntry
    {
        public WeakReference<byte[]>? SourcePixels;
        public int Width;
        public int Height;
        public long ColorKey;
        public long SurfaceVersion;
        public byte[]? BakedPixels;
        public ulong LastUsed;
    }

    // One managed target for the entire frame. Items draw into it in place; only the finished frame crosses to the
    // front end, which avoids a read-back per item.
    private readonly byte[] _pixels;
    private byte[] _cachedTransSource = [];
    private byte[] _cachedTransTarget = [];
    private readonly List<FrameItem> _cachedTransSourceItems = new();
    private readonly List<FrameItem> _cachedTransTargetItems = new();
    private long _cachedTransSourceBgRgb;
    private long _cachedTransTargetOverlayRgb;
    private long _cachedTransSourceSurfaceVersion = -1;
    private long _cachedTransTargetSurfaceVersion = -1;
    private bool _cachedTransSourceValid;
    private bool _cachedTransTargetValid;
    private byte[] _dynamicScratch2 = [];
    private readonly DynamicColorKeyEntry[] _dynamicColorKeyCache = new DynamicColorKeyEntry[DynamicColorKeyCacheCapacity];
    private ulong _dynamicColorKeyClock;
    private long _currentFrameSurfaceVersion = -1;

    internal int TransitionSourceRenderCount { get; private set; }
    internal int TransitionTargetRenderCount { get; private set; }
    internal int DynamicColorKeyBakeCount { get; private set; }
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
        System.Array.Clear(_dynamicColorKeyCache);
        _dynamicColorKeyClock = 0;
        _dynamicScratch2 = [];
        _cachedTransSource = [];
        _cachedTransTarget = [];
        _cachedTransSourceItems.Clear();
        _cachedTransTargetItems.Clear();
        _cachedTransSourceValid = false;
        _cachedTransTargetValid = false;
        _cachedTransSourceSurfaceVersion = -1;
        _cachedTransTargetSurfaceVersion = -1;
    }

    /// <summary>Draw <paramref name="frame"/> into <see cref="Pixels"/>. A frame that starts clean clears to black and
    /// fills its background colour; a whole-screen transition draws its source, then blends its flattened target
    /// over it, shows the target in a pattern's rectangles, or breaks the source into a mosaic's blocks.</summary>
    public void Draw(FrameDescription frame)
    {
        _pixelCache.BeginFrame();
        _currentFrameSurfaceVersion = frame.SurfaceVersion;
        if (_currentFrameSurfaceVersion < 0)
            InvalidateDynamicColorKeyEntries();
        long phase = Perf != null ? PerformanceFrameLog.Timestamp() : 0;
        FrameScreenTransition? screen = frame.ScreenTransition;
        if (screen == null)
        {
            if (_cachedTransSourceValid || _cachedTransTargetValid
                || _cachedTransSourceItems.Count > 0 || _cachedTransTargetItems.Count > 0)
            {
                _cachedTransSourceValid = false;
                _cachedTransTargetValid = false;
                _cachedTransSourceItems.Clear();
                _cachedTransTargetItems.Clear();
            }
            if (!frame.PreserveExistingPixels)
                ClearCanvas(frame.BackgroundRgb);
            Perf?.RecordClear(PerformanceFrameLog.Timestamp() - phase);
            long allocated = Perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
            DrawItems(frame.Items);
            Perf?.RecordCompositeAllocation(PerformanceFrameLog.AllocatedBytes() - allocated);
            _pixelCache.Trim();
            return;
        }

        Perf?.RecordClear(PerformanceFrameLog.Timestamp() - phase);
        long transAllocated = Perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
        DrawScreenTransition(frame, screen);
        Perf?.RecordCompositeAllocation(PerformanceFrameLog.AllocatedBytes() - transAllocated);
        _pixelCache.Trim();
    }

    private void ClearCanvas(long backgroundRgb)
    {
        if (backgroundRgb != 0)
        {
            FillOpaqueCanvas(backgroundRgb);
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

    private void InvalidateDynamicColorKeyEntries()
    {
        for (int i = 0; i < _dynamicColorKeyCache.Length; i++)
            _dynamicColorKeyCache[i].SourcePixels = null;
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

        if (items is List<FrameItem> list)
        {
            ReadOnlySpan<FrameItem> span = CollectionsMarshal.AsSpan(list);
            for (int index = 0; index < span.Length; index++)
                DrawStaticItem(in span[index]);
        }
        else if (items is FrameItem[] array)
        {
            for (int index = 0; index < array.Length; index++)
                DrawStaticItem(in array[index]);
        }
        else
        {
            for (int index = 0; index < items.Count; index++)
            {
                FrameItem item = items[index];
                DrawStaticItem(in item);
            }
        }

        void DrawStaticItem(in FrameItem item)
        {
            if (item.Kind == FrameItemKind.Fill)
            {
                SoftwareAffineRasterizer.FillRgba(
                    destination.Pixels, destination.Width, destination.Height,
                    item.Width, item.Height, item.Matrix, item.Tint, item.Opacity);
                return;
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
                    item.Polygon!.VertexSpan, item.Polygon.Blend, item.Opacity,
                    first?.Pixels, first?.Width ?? 0, first?.Height ?? 0,
                    second?.Pixels, second?.Width ?? 0, second?.Height ?? 0);
                return;
            }
            if (item.Pixels is not { } texPixels || item.Width <= 0 || item.Height <= 0) return;
            int srcX = item.SourceX, srcY = item.SourceY, width = item.Width, height = item.Height;
            Affine2D matrix = item.Matrix;
            if (srcX < 0 || srcY < 0 || (long)srcX + width > texPixels.Width || (long)srcY + height > texPixels.Height)
            {
                if (!FrameItem.ClipSourceToImage(texPixels.Width, texPixels.Height,
                                                 ref srcX, ref srcY, ref width, ref height, ref matrix))
                    return;
            }
            RgbaImage source = PrepareColorKeyed(texPixels, item.AssetId, item.Dynamic, item.ColorKey);
            SoftwareAffineRasterizer.BlitRgba(
                destination.Pixels, destination.Width, destination.Height,
                source.Pixels, source.Width, source.Height,
                srcX, srcY, width, height, matrix,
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
    // Flattened static Source and Target scenes are cached across consecutive frames of the same transition and
    // invalidated whenever any item, background/overlay colour, dynamic surface identity, or surface version changes.
    private void DrawScreenTransition(FrameDescription frame, FrameScreenTransition screen)
    {
        long surfaceVersion = frame.SurfaceVersion;
        bool sourceHit = _cachedTransSourceValid
            && _cachedTransSource.Length == _pixels.Length
            && _cachedTransSourceBgRgb == frame.BackgroundRgb
            && FrameItemsMatch(screen.Source, _cachedTransSourceItems, surfaceVersion, _cachedTransSourceSurfaceVersion);

        if (screen.Alpha == 0)
        {
            if (sourceHit)
            {
                System.Buffer.BlockCopy(_cachedTransSource, 0, _pixels, 0, _pixels.Length);
            }
            else
            {
                ClearCanvas(frame.BackgroundRgb);
                DrawItems(screen.Source);
                TransitionSourceRenderCount++;
                if (CanCacheFrameItems(screen.Source, surfaceVersion))
                {
                    if (_cachedTransSource.Length != _pixels.Length)
                        _cachedTransSource = new byte[_pixels.Length];
                    System.Buffer.BlockCopy(_pixels, 0, _cachedTransSource, 0, _pixels.Length);
                    CopyFrameItems(screen.Source, _cachedTransSourceItems);
                    _cachedTransSourceBgRgb = frame.BackgroundRgb;
                    _cachedTransSourceSurfaceVersion = surfaceVersion;
                    _cachedTransSourceValid = true;
                }
                else
                {
                    _cachedTransSourceValid = false;
                    _cachedTransSourceItems.Clear();
                }
            }
            LegacyScreenTransitionComposite.Mosaic(_pixels, _width, _height, screen.MosaicDot);
            return;
        }

        bool needSource = screen.Patterned || screen.Alpha < 256;
        if (needSource && !sourceHit)
        {
            ClearCanvas(frame.BackgroundRgb);
            DrawItems(screen.Source);
            TransitionSourceRenderCount++;
            if (_cachedTransSource.Length != _pixels.Length)
                _cachedTransSource = new byte[_pixels.Length];
            System.Buffer.BlockCopy(_pixels, 0, _cachedTransSource, 0, _pixels.Length);
            if (CanCacheFrameItems(screen.Source, surfaceVersion))
            {
                CopyFrameItems(screen.Source, _cachedTransSourceItems);
                _cachedTransSourceBgRgb = frame.BackgroundRgb;
                _cachedTransSourceSurfaceVersion = surfaceVersion;
                _cachedTransSourceValid = true;
            }
            else
            {
                _cachedTransSourceValid = false;
                _cachedTransSourceItems.Clear();
            }
        }

        bool targetHit = _cachedTransTargetValid
            && _cachedTransTarget.Length == _pixels.Length
            && _cachedTransTargetOverlayRgb == screen.OverlayRgb
            && FrameItemsMatch(screen.Target, _cachedTransTargetItems, surfaceVersion, _cachedTransTargetSurfaceVersion);

        bool pixelsHasTarget = false;
        if (!targetHit)
        {
            FillOpaqueCanvas(screen.OverlayRgb);
            Perf?.RecordFillLayer();
            DrawItems(screen.Target);
            TransitionTargetRenderCount++;
            pixelsHasTarget = true;
            bool cacheTarget = CanCacheFrameItems(screen.Target, surfaceVersion);
            if (cacheTarget || screen.Patterned)
            {
                if (_cachedTransTarget.Length != _pixels.Length)
                    _cachedTransTarget = new byte[_pixels.Length];
                System.Buffer.BlockCopy(_pixels, 0, _cachedTransTarget, 0, _pixels.Length);
            }
            if (cacheTarget)
            {
                CopyFrameItems(screen.Target, _cachedTransTargetItems);
                _cachedTransTargetOverlayRgb = screen.OverlayRgb;
                _cachedTransTargetSurfaceVersion = surfaceVersion;
                _cachedTransTargetValid = true;
            }
            else
            {
                _cachedTransTargetValid = false;
                _cachedTransTargetItems.Clear();
            }
        }

        if (screen.Patterned)
        {
            LegacyScreenTransitionComposite.RevealTargetOverSource(
                _pixels, _cachedTransSource, _cachedTransTarget, _width, _height, screen.Reveal);
        }
        else if (screen.Alpha < 256)
        {
            if (!pixelsHasTarget)
                System.Buffer.BlockCopy(_cachedTransTarget, 0, _pixels, 0, _pixels.Length);
            LegacyScreenTransitionComposite.BlendTargetOverSource(_pixels, _cachedTransSource, screen.Alpha);
        }
        else if (!pixelsHasTarget)
        {
            System.Buffer.BlockCopy(_cachedTransTarget, 0, _pixels, 0, _pixels.Length);
        }

        LegacyScreenTransitionComposite.Mosaic(_pixels, _width, _height, screen.MosaicDot);
    }

    private static bool CanCacheFrameItems(List<FrameItem> items, long surfaceVersion)
    {
        if (surfaceVersion >= 0) return true;
        for (int i = 0; i < items.Count; i++)
        {
            FrameItem item = items[i];
            if (item.Dynamic || item.SecondTexture is { Dynamic: true })
                return false;
        }
        return true;
    }

    private static void CopyFrameItems(List<FrameItem> source, List<FrameItem> destination)
    {
        destination.Clear();
        if (destination.Capacity < source.Count)
            destination.Capacity = source.Count;
        for (int i = 0; i < source.Count; i++)
            destination.Add(source[i]);
    }

    private static bool FrameItemsMatch(List<FrameItem> current, List<FrameItem> cached,
                                        long currentSurfaceVersion, long cachedSurfaceVersion)
    {
        int count = current.Count;
        if (count != cached.Count) return false;
        ReadOnlySpan<FrameItem> curSpan = CollectionsMarshal.AsSpan(current);
        ReadOnlySpan<FrameItem> cacheSpan = CollectionsMarshal.AsSpan(cached);
        for (int i = 0; i < count; i++)
        {
            ref readonly FrameItem a = ref curSpan[i];
            ref readonly FrameItem b = ref cacheSpan[i];
            if (a.Kind != b.Kind
                || a.AssetId != b.AssetId
                || a.Dynamic != b.Dynamic
                || a.DynamicKey != b.DynamicKey
                || a.ColorKey != b.ColorKey
                || a.SourceX != b.SourceX
                || a.SourceY != b.SourceY
                || a.Width != b.Width
                || a.Height != b.Height
                || a.Tint != b.Tint
                || a.TintStrength != b.TintStrength
                || a.MultiplyTint != b.MultiplyTint
                || a.Blend != b.Blend
                || a.TextureWidth != b.TextureWidth
                || a.TextureHeight != b.TextureHeight
                || BitConverter.SingleToInt32Bits(a.Opacity) != BitConverter.SingleToInt32Bits(b.Opacity)
                || !a.Matrix.Equals(b.Matrix)
                || !ReferenceEquals(a.Polygon, b.Polygon)
                || !SameImage(a.Pixels, b.Pixels)
                || !SameSecondTexture(a.SecondTexture, b.SecondTexture))
            {
                return false;
            }
            if (a.Dynamic)
            {
                long curVer = a.SurfaceContentVersion >= 0 ? a.SurfaceContentVersion : currentSurfaceVersion;
                long oldVer = b.SurfaceContentVersion >= 0 ? b.SurfaceContentVersion : cachedSurfaceVersion;
                if (curVer < 0 || curVer != oldVer)
                    return false;
            }
            if (a.SecondTexture is { Dynamic: true }
                && (currentSurfaceVersion < 0 || currentSurfaceVersion != cachedSurfaceVersion))
            {
                return false;
            }
        }
        return true;

        static bool SameImage(RgbaImage? x, RgbaImage? y)
        {
            if (ReferenceEquals(x, y)) return true;
            if (x == null || y == null) return false;
            return x.Width == y.Width && x.Height == y.Height && ReferenceEquals(x.Pixels, y.Pixels);
        }

        static bool SameSecondTexture(FramePolygonTexture? x, FramePolygonTexture? y)
        {
            if (ReferenceEquals(x, y)) return true;
            if (x == null || y == null) return false;
            return x.AssetId == y.AssetId
                && x.Dynamic == y.Dynamic
                && x.DynamicKey == y.DynamicKey
                && x.ColorKey == y.ColorKey
                && x.TextureWidth == y.TextureWidth
                && x.TextureHeight == y.TextureHeight
                && SameImage(x.Pixels, y.Pixels);
        }
    }

    private void DrawItems(List<FrameItem> items)
    {
        ReadOnlySpan<FrameItem> span = CollectionsMarshal.AsSpan(items);
        for (int index = 0; index < span.Length; index++)
        {
            ref readonly FrameItem item = ref span[index];
            if (item.Kind == FrameItemKind.Fill)
                FillAffineQuad(item.Width, item.Height, item.Matrix, item.Tint, item.Opacity);
            else if (item.Kind == FrameItemKind.Polygon)
                DrawPolygon(in item);
            else
                BlitLayer(in item);
        }
    }

    // A polygon item's triangles, in canvas pixels, with its textures prepared as a texture item's pixels are.
    private void DrawPolygon(in FrameItem item)
    {
        long rasterStarted = Perf != null ? PerformanceFrameLog.Timestamp() : 0;
        byte[]? first = null, second = null;
        int firstWidth = 0, firstHeight = 0, secondWidth = 0, secondHeight = 0;
        if (item.Pixels is { } pixels)
            first = PreparedPixels(pixels, item.AssetId, item.Dynamic, item.ColorKey, item.SurfaceContentVersion,
                                   useDynamicCache: true, out firstWidth, out firstHeight);
        if (item.SecondTexture is { Pixels: { } secondPixels } texture)
            second = PreparedPixels(secondPixels, texture.AssetId, texture.Dynamic, texture.ColorKey, -1,
                                    useDynamicCache: false, out secondWidth, out secondHeight);
        SoftwareAffineRasterizer.DrawPolygonRgba(
            _pixels, _width, _height, item.Polygon!.VertexSpan, item.Polygon.Blend, item.Opacity,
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
        if (item.Pixels is not { } pixels || item.Width <= 0 || item.Height <= 0) return;
        int srcX = item.SourceX, srcY = item.SourceY, width = item.Width, height = item.Height;
        Affine2D matrix = item.Matrix;
        if (srcX < 0 || srcY < 0 || (long)srcX + width > pixels.Width || (long)srcY + height > pixels.Height)
        {
            if (!FrameItem.ClipSourceToImage(pixels.Width, pixels.Height,
                                             ref srcX, ref srcY, ref width, ref height, ref matrix))
                return;
        }
        long sourcePrepStarted = Perf != null ? PerformanceFrameLog.Timestamp() : 0;
        long sourcePrepAllocated = Perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
        byte[] sourcePixels = PreparedPixels(pixels, item.AssetId, item.Dynamic, item.ColorKey, item.SurfaceContentVersion,
                                             useDynamicCache: true, out int sourceWidth, out int sourceHeight);
        Perf?.RecordSourcePrep(PerformanceFrameLog.Timestamp() - sourcePrepStarted);
        Perf?.RecordSourcePrepAllocation(PerformanceFrameLog.AllocatedBytes() - sourcePrepAllocated);
        long rasterStarted = Perf != null ? PerformanceFrameLog.Timestamp() : 0;
        SoftwareAffineRasterizer.BlitRgba(
            _pixels, _width, _height, sourcePixels, sourceWidth, sourceHeight,
            srcX, srcY, width, height, matrix, item.Tint,
            item.TintStrength / 255f, item.Opacity, item.MultiplyTint, item.Blend);
        Perf?.RecordRaster(width, height, matrix, _width, _height, item.Dynamic, item.Blend,
                           PerformanceFrameLog.Timestamp() - rasterStarted);
    }

    // A texture's pixels with its colour key applied: the decoded pixels themselves when it has no key, a cached
    // copy for a static asset, or a 4-entry LRU cache keyed by (pixels identity, colorKey, per-slot surfaceVersion) for
    // dynamic surfaces (avoiding per-frame LOH churn and repeated baking across z-order interleaving/frames).
    private byte[] PreparedPixels(RgbaImage decoded, int assetId, bool dynamic, long colorKey, long contentVersion,
                                  bool useDynamicCache, out int width, out int height)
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
                if (useDynamicCache)
                {
                    long version = contentVersion >= 0 ? contentVersion : _currentFrameSurfaceVersion;
                    int victim = 0;
                    ulong oldest = ulong.MaxValue;
                    for (int i = 0; i < _dynamicColorKeyCache.Length; i++)
                    {
                        ref DynamicColorKeyEntry entry = ref _dynamicColorKeyCache[i];
                        if (entry.SourcePixels != null && entry.SourcePixels.TryGetTarget(out byte[]? cachedSrc))
                        {
                            if (ReferenceEquals(cachedSrc, source)
                                && entry.Width == width
                                && entry.Height == height
                                && entry.ColorKey == colorKey
                                && entry.SurfaceVersion == version
                                && entry.BakedPixels != null
                                && entry.BakedPixels.Length >= byteLen)
                            {
                                entry.LastUsed = ++_dynamicColorKeyClock;
                                return entry.BakedPixels;
                            }
                            if (entry.LastUsed < oldest)
                            {
                                oldest = entry.LastUsed;
                                victim = i;
                            }
                        }
                        else if (oldest != 0)
                        {
                            oldest = 0;
                            victim = i;
                        }
                    }

                    ref DynamicColorKeyEntry slot = ref _dynamicColorKeyCache[victim];
                    byte[] baked = slot.BakedPixels != null && slot.BakedPixels.Length >= byteLen
                        ? slot.BakedPixels
                        : new byte[byteLen];
                    System.Buffer.BlockCopy(source, 0, baked, 0, byteLen);
                    BakeColorKey(baked, byteLen, colorKey);
                    DynamicColorKeyBakeCount++;
                    if (slot.SourcePixels == null)
                        slot.SourcePixels = new WeakReference<byte[]>(source);
                    else
                        slot.SourcePixels.SetTarget(source);
                    slot.Width = width;
                    slot.Height = height;
                    slot.ColorKey = colorKey;
                    slot.SurfaceVersion = version;
                    slot.BakedPixels = baked;
                    slot.LastUsed = ++_dynamicColorKeyClock;
                    return baked;
                }
                if (_dynamicScratch2.Length < byteLen)
                    _dynamicScratch2 = new byte[byteLen];
                System.Buffer.BlockCopy(source, 0, _dynamicScratch2, 0, byteLen);
                BakeColorKey(_dynamicScratch2, byteLen, colorKey);
                return _dynamicScratch2;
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
