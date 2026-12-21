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
    private const int DynamicColorKeyCacheCapacity = 16;
    private const int MinStaticPrefixItems = 16;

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

    // Static prefix canvas cache: snapshots _pixels after drawing a recurring leading prefix of items so
    // animations over dense static backgrounds (e.g. Arterial's 1,650+ map road/node sprites) copy the
    // composited prefix in one BlockCopy and rasterize only the trailing dynamic layers.
    private byte[] _cachedPrefixPixels = [];
    private readonly List<FrameItem> _cachedPrefixItems = new();
    private readonly List<int> _cachedPrefixDynamicIndices = new();
    private long _cachedPrefixBgRgb;
    private long _cachedPrefixSurfaceVersion = -1;
    private long _cachedPrefixFastVersion;
    private int _cachedPrefixFastCount;
    private bool _cachedPrefixHasDynamic;
    private bool _cachedPrefixOpaqueFirst;
    private bool _cachedPrefixValid;

    // Previous normal frame's items for common-prefix detection when StaticPrefixVersion == 0.
    private readonly List<FrameItem> _prevFrameItems = new();
    private long _prevFrameBgRgb;
    private long _prevFrameSurfaceVersion = -1;
    private bool _prevFrameOpaqueFirst;
    private bool _prevFrameValid;

    // Bounded cache of static full-opacity checks + 1-entry versioned dynamic check for FirstItemOpaquelyCoversCanvas.
    private readonly Dictionary<int, (WeakReference<byte[]> Source, bool Opaque)> _opaqueImageCache = new();
    private WeakReference<byte[]>? _lastDynOpaqueSource;
    private long _lastDynOpaqueVersion = -1;
    private bool _lastDynOpaqueResult;

    // Per-Draw 1-entry fast path for PreparedPixels (dense sprites sharing one sheet, e.g. slot 72 road dots).
    private byte[]? _lastPrepSrcPixels;
    private int _lastPrepAssetId;
    private long _lastPrepColorKey;
    private bool _lastPrepDynamic;
    private long _lastPrepContentVersion;
    private byte[]? _lastPrepResult;
    private int _lastPrepWidth;
    private int _lastPrepHeight;

    internal int TransitionSourceRenderCount { get; private set; }
    internal int TransitionTargetRenderCount { get; private set; }
    internal int DynamicColorKeyBakeCount { get; private set; }
    internal int PrefixCacheHitCount { get; private set; }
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
        _cachedPrefixPixels = [];
        _cachedPrefixItems.Clear();
        _cachedPrefixDynamicIndices.Clear();
        _cachedPrefixValid = false;
        _cachedPrefixFastVersion = 0;
        _cachedPrefixFastCount = 0;
        _cachedPrefixHasDynamic = false;
        _cachedPrefixOpaqueFirst = false;
        _cachedPrefixSurfaceVersion = -1;
        _prevFrameItems.Clear();
        _prevFrameValid = false;
        _prevFrameSurfaceVersion = -1;
        _opaqueImageCache.Clear();
        _lastDynOpaqueSource = null;
        _lastDynOpaqueVersion = -1;
        ClearPreparedFastCache();
    }

    private void ClearPreparedFastCache()
    {
        _lastPrepSrcPixels = null;
        _lastPrepResult = null;
    }

    private void InvalidatePrefixCache()
    {
        _cachedPrefixValid = false;
        _cachedPrefixFastVersion = 0;
        _cachedPrefixFastCount = 0;
        _cachedPrefixItems.Clear();
        _cachedPrefixDynamicIndices.Clear();
        _prevFrameValid = false;
        _prevFrameItems.Clear();
    }

    /// <summary>Draw <paramref name="frame"/> into <see cref="Pixels"/>. A frame that starts clean clears to black and
    /// fills its background colour; a whole-screen transition draws its source, then blends its flattened target
    /// over it, shows the target in a pattern's rectangles, or breaks the source into a mosaic's blocks.</summary>
    public void Draw(FrameDescription frame)
    {
        _pixelCache.BeginFrame();
        ClearPreparedFastCache();
        _currentFrameSurfaceVersion = frame.SurfaceVersion;
        if (_currentFrameSurfaceVersion < 0)
            InvalidateDynamicColorKeyEntries();
        try
        {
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
            DrawNormalFrame(frame, phase);
            _pixelCache.Trim();
            return;
        }

        if (_cachedPrefixValid || _prevFrameValid)
            InvalidatePrefixCache();
        Perf?.RecordClear(PerformanceFrameLog.Timestamp() - phase);
        long transAllocated = Perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
        DrawScreenTransition(frame, screen);
        Perf?.RecordCompositeAllocation(PerformanceFrameLog.AllocatedBytes() - transAllocated);
        _pixelCache.Trim();
        }
        finally
        {
            ClearPreparedFastCache();
        }
    }

    private void DrawNormalFrame(FrameDescription frame, long clearPhaseStart)
    {
        List<FrameItem> items = frame.Items;
        int itemCount = items.Count;
        ReadOnlySpan<FrameItem> span = CollectionsMarshal.AsSpan(items);
        long surfaceVersion = frame.SurfaceVersion;
        // Only probe full-canvas opacity on item 0 when PreserveExistingPixels is set (or a cached prefix had a
        // different BackgroundRgb), avoiding unnecessary work when !PreserveExistingPixels already starts clean.
        bool opaqueFirst = !frame.AppendLayers && itemCount > 0
            && (frame.PreserveExistingPixels || (_cachedPrefixValid && _cachedPrefixBgRgb != frame.BackgroundRgb))
            && FirstItemOpaquelyCoversCanvas(in span[0], surfaceVersion);
        bool cleanPrefixStart = !frame.PreserveExistingPixels || opaqueFirst;

        if (!cleanPrefixStart)
        {
            Perf?.RecordClear(PerformanceFrameLog.Timestamp() - clearPhaseStart);
            long uncachedAlloc = Perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
            DrawItemsRange(items, 0, itemCount);
            Perf?.RecordCompositeAllocation(PerformanceFrameLog.AllocatedBytes() - uncachedAlloc);
            _prevFrameValid = false;
            _prevFrameItems.Clear();
            return;
        }

        // 1. O(1) fast-path hit via Graphics.LowerFrame StaticPrefixVersion tag.
        if (_cachedPrefixValid
            && _cachedPrefixPixels.Length == _pixels.Length
            && (opaqueFirst || (!_cachedPrefixOpaqueFirst && _cachedPrefixBgRgb == frame.BackgroundRgb)))
        {
            bool hit = false;
            int prefixLen = _cachedPrefixItems.Count;
            if (frame.StaticPrefixVersion > 0
                && frame.StaticPrefixVersion == _cachedPrefixFastVersion
                && frame.StaticPrefixCount == _cachedPrefixFastCount
                && prefixLen == _cachedPrefixFastCount
                && itemCount >= prefixLen)
            {
                hit = !_cachedPrefixHasDynamic
                    || (surfaceVersion >= 0 && surfaceVersion == _cachedPrefixSurfaceVersion)
                    || DynamicPrefixIndicesMatch(span, surfaceVersion);
            }
            else if (prefixLen >= MinStaticPrefixItems && itemCount >= prefixLen
                && FrameItemsPrefixMatch(items, _cachedPrefixItems, surfaceVersion, _cachedPrefixSurfaceVersion))
            {
                hit = true;
                if (frame.StaticPrefixVersion > 0 && frame.StaticPrefixCount == prefixLen)
                {
                    _cachedPrefixFastVersion = frame.StaticPrefixVersion;
                    _cachedPrefixFastCount = prefixLen;
                }
            }

            if (hit)
            {
                PrefixCacheHitCount++;
                System.Buffer.BlockCopy(_cachedPrefixPixels, 0, _pixels, 0, _pixels.Length);
                Perf?.RecordClear(PerformanceFrameLog.Timestamp() - clearPhaseStart);
                long hitAlloc = Perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
                DrawItemsRange(items, prefixLen, itemCount);
                Perf?.RecordCompositeAllocation(PerformanceFrameLog.AllocatedBytes() - hitAlloc);
                return;
            }
        }

        // 2. Miss: clear if needed, determine whether to capture a static prefix, and draw.
        if (!frame.PreserveExistingPixels)
            ClearCanvas(frame.BackgroundRgb);
        Perf?.RecordClear(PerformanceFrameLog.Timestamp() - clearPhaseStart);
        long allocated = Perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;

        int captureLen = 0;
        if (frame.StaticPrefixVersion > 0
            && frame.StaticPrefixCount >= MinStaticPrefixItems
            && frame.StaticPrefixCount <= itemCount
            && CanCachePrefixItems(items, frame.StaticPrefixCount, surfaceVersion))
        {
            captureLen = frame.StaticPrefixCount;
        }
        else if (_cachedPrefixValid
            && (opaqueFirst || (!_cachedPrefixOpaqueFirst && _cachedPrefixBgRgb == frame.BackgroundRgb)))
        {
            int common = CommonPrefixLength(items, _cachedPrefixItems, surfaceVersion, _cachedPrefixSurfaceVersion);
            if (common >= MinStaticPrefixItems && CanCachePrefixItems(items, common, surfaceVersion))
                captureLen = common;
        }
        else if (_prevFrameValid
            && (opaqueFirst || (!_prevFrameOpaqueFirst && _prevFrameBgRgb == frame.BackgroundRgb)))
        {
            int common = CommonPrefixLength(items, _prevFrameItems, surfaceVersion, _prevFrameSurfaceVersion);
            if (common >= MinStaticPrefixItems && CanCachePrefixItems(items, common, surfaceVersion))
                captureLen = common;
        }

        if (captureLen >= MinStaticPrefixItems)
        {
            DrawItemsRange(items, 0, captureLen);
            if (_cachedPrefixPixels.Length != _pixels.Length)
                _cachedPrefixPixels = new byte[_pixels.Length];
            System.Buffer.BlockCopy(_pixels, 0, _cachedPrefixPixels, 0, _pixels.Length);
            CopyPrefixItems(items, captureLen, _cachedPrefixItems, _cachedPrefixDynamicIndices, out _cachedPrefixHasDynamic);
            _cachedPrefixBgRgb = frame.BackgroundRgb;
            _cachedPrefixSurfaceVersion = surfaceVersion;
            _cachedPrefixOpaqueFirst = opaqueFirst;
            _cachedPrefixFastVersion = (frame.StaticPrefixVersion > 0 && frame.StaticPrefixCount == captureLen)
                ? frame.StaticPrefixVersion : 0;
            _cachedPrefixFastCount = _cachedPrefixFastVersion > 0 ? captureLen : 0;
            _cachedPrefixValid = true;
            _prevFrameValid = false;
            _prevFrameItems.Clear();
            DrawItemsRange(items, captureLen, itemCount);
        }
        else
        {
            DrawItemsRange(items, 0, itemCount);
            if (frame.StaticPrefixVersion == 0 && itemCount >= MinStaticPrefixItems)
            {
                CopyFrameItems(items, _prevFrameItems);
                _prevFrameBgRgb = frame.BackgroundRgb;
                _prevFrameSurfaceVersion = surfaceVersion;
                _prevFrameOpaqueFirst = opaqueFirst;
                _prevFrameValid = true;
            }
            else
            {
                _prevFrameValid = false;
                _prevFrameItems.Clear();
            }
        }
        Perf?.RecordCompositeAllocation(PerformanceFrameLog.AllocatedBytes() - allocated);
    }

    private bool DynamicPrefixIndicesMatch(ReadOnlySpan<FrameItem> currentSpan, long currentSurfaceVersion)
    {
        ReadOnlySpan<FrameItem> cachedSpan = CollectionsMarshal.AsSpan(_cachedPrefixItems);
        for (int i = 0; i < _cachedPrefixDynamicIndices.Count; i++)
        {
            int idx = _cachedPrefixDynamicIndices[i];
            if (!FrameItemMatches(in currentSpan[idx], in cachedSpan[idx],
                                  currentSurfaceVersion, _cachedPrefixSurfaceVersion))
                return false;
        }
        return true;
    }

    private bool FirstItemOpaquelyCoversCanvas(in FrameItem item, long surfaceVersion)
    {
        if (_width <= 0 || _height <= 0) return false;
        if (item.Kind == FrameItemKind.Fill)
        {
            Affine2D fillMatrix = item.Matrix;
            return item.Opacity >= 1f
                && CoversCanvasAxisAligned(item.Width, item.Height, in fillMatrix, _width, _height);
        }
        if (item.Kind != FrameItemKind.Texture || item.Pixels is not { } pixels || item.Width <= 0 || item.Height <= 0)
            return false;
        int srcX = item.SourceX, srcY = item.SourceY, w = item.Width, h = item.Height;
        Affine2D matrix = item.Matrix;
        if (srcX < 0 || srcY < 0 || (long)srcX + w > pixels.Width || (long)srcY + h > pixels.Height)
        {
            if (!FrameItem.ClipSourceToImage(pixels.Width, pixels.Height, ref srcX, ref srcY, ref w, ref h, ref matrix))
                return false;
        }
        if (!CoversCanvasAxisAligned(w, h, in matrix, _width, _height))
            return false;
        if (item.Blend == BlendKind.CopyAll)
            return true;
        if ((item.Blend == BlendKind.Alpha || item.Blend == BlendKind.Opaque)
            && item.Opacity >= 1f
            && !BlendMath.HasColorKey(item.ColorKey))
        {
            long dynVer = item.SurfaceContentVersion >= 0 ? item.SurfaceContentVersion : surfaceVersion;
            return IsImageFullyOpaque(pixels, item.AssetId, item.Dynamic, dynVer);
        }
        return false;
    }

    private bool IsImageFullyOpaque(RgbaImage image, int assetId, bool dynamic, long dynVersion)
    {
        byte[] px = image.Pixels;
        if (!dynamic && assetId != 0
            && _opaqueImageCache.TryGetValue(assetId, out var cached)
            && cached.Source.TryGetTarget(out byte[]? src)
            && ReferenceEquals(src, px))
        {
            return cached.Opaque;
        }
        if (dynamic && dynVersion >= 0
            && _lastDynOpaqueVersion == dynVersion
            && _lastDynOpaqueSource != null
            && _lastDynOpaqueSource.TryGetTarget(out byte[]? dynSrc)
            && ReferenceEquals(dynSrc, px))
        {
            return _lastDynOpaqueResult;
        }

        bool opaque;
        if (NativeAcceleration.HasNonOpaqueAlpha is { } nativeCheck)
        {
            opaque = !nativeCheck(px, px.Length);
        }
        else if (BitConverter.IsLittleEndian)
        {
            opaque = true;
            ReadOnlySpan<uint> words = MemoryMarshal.Cast<byte, uint>(px.AsSpan(0, px.Length & ~3));
            for (int i = 0; i < words.Length; i++)
            {
                if ((words[i] & 0xff00_0000u) != 0xff00_0000u)
                {
                    opaque = false;
                    break;
                }
            }
        }
        else
        {
            opaque = true;
            for (int i = 3; i < px.Length; i += 4)
            {
                if (px[i] != 255)
                {
                    opaque = false;
                    break;
                }
            }
        }

        if (!dynamic && assetId != 0)
        {
            if (_opaqueImageCache.Count >= 128) _opaqueImageCache.Clear();
            _opaqueImageCache[assetId] = (new WeakReference<byte[]>(px), opaque);
        }
        else if (dynamic && dynVersion >= 0)
        {
            if (_lastDynOpaqueSource == null)
                _lastDynOpaqueSource = new WeakReference<byte[]>(px);
            else
                _lastDynOpaqueSource.SetTarget(px);
            _lastDynOpaqueVersion = dynVersion;
            _lastDynOpaqueResult = opaque;
        }
        return opaque;
    }

    private static bool CoversCanvasAxisAligned(int w, int h, in Affine2D m, int cw, int ch)
    {
        if (w <= 0 || h <= 0 || cw <= 0 || ch <= 0) return false;
        if (m.XY != 0.0 || m.YX != 0.0) return false;
        double x0 = m.TX;
        double x1 = w * m.XX + m.TX;
        double y0 = m.TY;
        double y1 = h * m.YY + m.TY;
        double minX = x0 < x1 ? x0 : x1;
        double maxX = x0 > x1 ? x0 : x1;
        double minY = y0 < y1 ? y0 : y1;
        double maxY = y0 > y1 ? y0 : y1;
        return minX <= 0.0 && minY <= 0.0 && maxX >= cw && maxY >= ch;
    }

    private static bool CanCachePrefixItems(List<FrameItem> items, int count, long surfaceVersion)
    {
        if (surfaceVersion >= 0) return true;
        ReadOnlySpan<FrameItem> span = CollectionsMarshal.AsSpan(items).Slice(0, count);
        for (int i = 0; i < span.Length; i++)
        {
            ref readonly FrameItem item = ref span[i];
            if (item.Dynamic || item.SecondTexture is { Dynamic: true })
                return false;
        }
        return true;
    }

    private static void CopyPrefixItems(List<FrameItem> source, int count, List<FrameItem> destination,
                                        List<int> dynamicIndices, out bool hasDynamic)
    {
        CollectionsMarshal.SetCount(destination, count);
        ReadOnlySpan<FrameItem> srcSpan = CollectionsMarshal.AsSpan(source).Slice(0, count);
        srcSpan.CopyTo(CollectionsMarshal.AsSpan(destination));
        dynamicIndices.Clear();
        for (int i = 0; i < count; i++)
        {
            if (srcSpan[i].Dynamic || srcSpan[i].SecondTexture is { Dynamic: true })
                dynamicIndices.Add(i);
        }
        hasDynamic = dynamicIndices.Count > 0;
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

    private static bool FrameItemMatches(in FrameItem a, in FrameItem b,
                                         long currentSurfaceVersion, long cachedSurfaceVersion)
    {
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

    private static bool FrameItemsMatch(List<FrameItem> current, List<FrameItem> cached,
                                        long currentSurfaceVersion, long cachedSurfaceVersion)
    {
        int count = current.Count;
        if (count != cached.Count) return false;
        ReadOnlySpan<FrameItem> curSpan = CollectionsMarshal.AsSpan(current);
        ReadOnlySpan<FrameItem> cacheSpan = CollectionsMarshal.AsSpan(cached);
        for (int i = 0; i < count; i++)
        {
            if (!FrameItemMatches(in curSpan[i], in cacheSpan[i], currentSurfaceVersion, cachedSurfaceVersion))
                return false;
        }
        return true;
    }

    private static bool FrameItemsPrefixMatch(List<FrameItem> current, List<FrameItem> cachedPrefix,
                                              long currentSurfaceVersion, long cachedSurfaceVersion)
    {
        int count = cachedPrefix.Count;
        if (current.Count < count) return false;
        ReadOnlySpan<FrameItem> curSpan = CollectionsMarshal.AsSpan(current);
        ReadOnlySpan<FrameItem> cacheSpan = CollectionsMarshal.AsSpan(cachedPrefix);
        for (int i = 0; i < count; i++)
        {
            if (!FrameItemMatches(in curSpan[i], in cacheSpan[i], currentSurfaceVersion, cachedSurfaceVersion))
                return false;
        }
        return true;
    }

    private static int CommonPrefixLength(List<FrameItem> current, List<FrameItem> previous,
                                          long currentSurfaceVersion, long previousSurfaceVersion)
    {
        int limit = System.Math.Min(current.Count, previous.Count);
        ReadOnlySpan<FrameItem> curSpan = CollectionsMarshal.AsSpan(current);
        ReadOnlySpan<FrameItem> prevSpan = CollectionsMarshal.AsSpan(previous);
        int i = 0;
        for (; i < limit; i++)
        {
            if (!FrameItemMatches(in curSpan[i], in prevSpan[i], currentSurfaceVersion, previousSurfaceVersion))
                break;
        }
        return i;
    }

    private void DrawItems(List<FrameItem> items) => DrawItemsRange(items, 0, items.Count);

    private void DrawItemsRange(List<FrameItem> items, int startIndex, int endExclusive)
    {
        ReadOnlySpan<FrameItem> span = CollectionsMarshal.AsSpan(items);
        for (int index = startIndex; index < endExclusive; index++)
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
        byte[] source = decoded.Pixels;
        if (useDynamicCache
            && ReferenceEquals(source, _lastPrepSrcPixels)
            && assetId == _lastPrepAssetId
            && colorKey == _lastPrepColorKey
            && dynamic == _lastPrepDynamic
            && contentVersion == _lastPrepContentVersion
            && _lastPrepResult != null)
        {
            width = _lastPrepWidth;
            height = _lastPrepHeight;
            return _lastPrepResult;
        }
        if (dynamic || !BlendMath.HasColorKey(colorKey))
        {
            // Pixels without a key are drawn as decoded, so nothing is kept for them. Decoder samples replace the
            // pixels of one retained surface: never enter them in the static cache, and copy into reusable scratch
            // when applying a key so the decoder-owned newest-frame buffer remains untouched without LOH allocations.
            width = decoded.Width;
            height = decoded.Height;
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
                                RecordPreparedFastCache(source, assetId, colorKey, dynamic, contentVersion,
                                                        entry.BakedPixels, width, height);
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
                    RecordPreparedFastCache(source, assetId, colorKey, dynamic, contentVersion, baked, width, height);
                    return baked;
                }
                if (_dynamicScratch2.Length < byteLen)
                    _dynamicScratch2 = new byte[byteLen];
                System.Buffer.BlockCopy(source, 0, _dynamicScratch2, 0, byteLen);
                BakeColorKey(_dynamicScratch2, byteLen, colorKey);
                return _dynamicScratch2;
            }
            if (useDynamicCache)
                RecordPreparedFastCache(source, assetId, colorKey, dynamic, contentVersion, source, width, height);
            return source;
        }
        var cacheKey = (assetId, colorKey);
        if (!_pixelCache.TryGet(cacheKey, out var cached) || !cached.IsFrom(source))
        {
            byte[] pixels = (byte[])source.Clone();
            BakeColorKey(pixels, pixels.Length, colorKey);
            cached = new CachedPixels(decoded.Width, decoded.Height, pixels, new WeakReference<byte[]>(source));
            _pixelCache.Set(cacheKey, cached, pixels.LongLength);
        }
        width = cached.Width;
        height = cached.Height;
        if (useDynamicCache)
            RecordPreparedFastCache(source, assetId, colorKey, dynamic, contentVersion, cached.Rgba, width, height);
        return cached.Rgba;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void RecordPreparedFastCache(byte[] source, int assetId, long colorKey, bool dynamic,
                                         long contentVersion, byte[] result, int width, int height)
    {
        _lastPrepSrcPixels = source;
        _lastPrepAssetId = assetId;
        _lastPrepColorKey = colorKey;
        _lastPrepDynamic = dynamic;
        _lastPrepContentVersion = contentVersion;
        _lastPrepResult = result;
        _lastPrepWidth = width;
        _lastPrepHeight = height;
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
