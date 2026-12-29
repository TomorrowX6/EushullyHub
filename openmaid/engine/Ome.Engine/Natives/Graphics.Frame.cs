using System.Runtime.InteropServices;
using Ome.Engine.Devices;
using Ome.Engine.Diagnostics;
using Ome.Engine.Hosting;
using Ome.Engine.Model;

namespace Ome.Engine.Natives;

// The frame lowering (engine layering spec §6.3, part 1): the visible objects, sampled once, become one frame
// description that every renderer draws. This is the only traversal of the object model for drawing: effects are
// lowered here (a surface transition draws its target range at the sampled progress, a blur draws its samples), and
// a render-target publication lowers its range here too.
public sealed partial class Graphics
{
    private sealed class BlurScratchEntry
    {
        public required RgbaImage Image;
        public int DirtyX0;
        public int DirtyY0;
        public int DirtyX1;
        public int DirtyY1;
    }

    private sealed class BlurScratchPool
    {
        public readonly List<FrameItem> SourceItems = new(64);
        // 3 buffer slots: [0],[1] match _frames[0],[1]; [2] for synchronous offscreen publishes.
        // Each slot holds a list so multiple blur ranges in a single frame never alias each other.
        public readonly List<BlurScratchEntry>[] ScratchBuffers = [new(), new(), new()];
        public int UsedInCurrentFrame;
        public long Version;

        public BlurScratchEntry Acquire(int bufIdx, int width, int height, Func<int, byte[]> allocateBytes, out int scratchIndex)
        {
            scratchIndex = UsedInCurrentFrame++;
            List<BlurScratchEntry> slotList = ScratchBuffers[bufIdx];
            int byteCount = checked(width * height * 4);
            if (scratchIndex < slotList.Count)
            {
                BlurScratchEntry existing = slotList[scratchIndex];
                if (existing.Image.Width == width && existing.Image.Height == height && existing.Image.Pixels.Length == byteCount)
                    return existing;
                var resized = new BlurScratchEntry { Image = new RgbaImage(width, height, allocateBytes(byteCount)) };
                slotList[scratchIndex] = resized;
                return resized;
            }
            var created = new BlurScratchEntry { Image = new RgbaImage(width, height, allocateBytes(byteCount)) };
            slotList.Add(created);
            return created;
        }

        public void ClearBuffers()
        {
            for (int i = 0; i < ScratchBuffers.Length; i++)
                ScratchBuffers[i].Clear();
        }
    }

    private const long BlurScratchDynamicKeyBase = -20_000_000L;

    // The engine thread's, in a frame turn. Two descriptions take turns, each with its screen transition, so the front
    // end draws one while the next is lowered into the other; the snapshot they are lowered from is reused.
    private readonly FrameDescription?[] _frames = new FrameDescription?[2];
    private readonly FrameScreenTransition[] _frameScreenTransitions = [new(), new()];
    private int _nextFrame;
    private readonly List<RenderObject> _frameObjects = new(1024);
    private readonly BlurRangeSources _blurSources = new();
    private readonly BlurScratchPool _blurScratch = new();
    // Per-model atlas texture cache reused across LowerLive2D calls (at most 10 textures per Live2D model).
    private readonly long[] _live2DAtlasResIds = new long[16];
    private readonly ResolvedFrameTexture?[] _live2DAtlasTextures = new ResolvedFrameTexture?[16];

    // Static lowered prefix cache: when a frame begins with >= 16 strictly static objects (e.g. Arterial's
    // 1,650+ overworld background/road/node sprites under a moving unit), reuse the lowered FrameItems
    // across frames after validating the handful of unique slots and catalog assets they reference.
    private const int MinLoweredStaticPrefixObjects = 16;

    private readonly record struct PrefixSlotDep(int Slot, bool WasDynamic, byte[]? Pixels, long SlotVersion);
    private readonly record struct PrefixCpuAssetDep(int AssetId, long ColorKey, RgbaImage Image);
    private readonly record struct PrefixGpuAssetDep(int AssetId, long ColorKey, int Width, int Height);

    private sealed class LoweredPrefixCache
    {
        public readonly List<FrameItem> Items = new(256);
        public readonly List<PrefixSlotDep> Slots = new(16);
        public readonly List<PrefixCpuAssetDep> CpuAssets = new(16);
        public readonly List<PrefixGpuAssetDep> GpuAssets = new(16);
        public long InvalidationGen;
        public long CapturedInvalidationGen = -1;
        public long SnapshotVersion;
        public int ObjectCount;
        public long Version;
        public bool Valid;

        public void Invalidate()
        {
            InvalidationGen++;
            Valid = false;
            Items.Clear();
            Slots.Clear();
            CpuAssets.Clear();
            GpuAssets.Clear();
        }
    }

    private readonly LoweredPrefixCache _loweredPrefix = new();

    internal void InvalidateLoweredPrefixCache() => _loweredPrefix.Invalidate();

    /// <summary>
    /// Lower the frame to present at <paramref name="nowMs"/>: the pending screen transition, or the backbuffer's
    /// published objects and whether they land over the current pixels. The description is valid until the call after
    /// next: the waits lower it in a frame turn, and the front end draws it while the next is lowered into the other.
    /// </summary>
    /// <param name="perf"><c>--perf-log</c>'s counters: snapshot, object visits, layers and resolve times. The caller
    /// starts the frame's record and ends it after drawing; this begins the recomposition.</param>
    /// <param name="decisions">When given, each object's outcome by handle, the text <c>--gfx-log</c> and the
    /// timeline's <c>objects</c> event report.</param>
    public FrameDescription LowerFrame(long nowMs, PerformanceFrameLog? perf = null,
                                       Dictionary<long, string>? decisions = null)
    {
        // The images this frame resolves stay in the decoded-image cache past its budget; it trims at the end and
        // closes the frame window so inter-frame texture loads can evict strictly to the budget.
        _images.BeginFrame();
        _surfaceCoW.LowerFrameGen++;
        try
        {
        int buffer = _nextFrame;
        _nextFrame ^= 1;
        _surfaceCoW.CurrentLowerFrameBuffer = buffer;
        _surfaceCoW.InDisplayLowerFrame = true;
        _blurScratch.UsedInCurrentFrame = 0;
        FrameDescription frame = _frames[buffer] ??= new FrameDescription { Width = _screenWidth, Height = _screenHeight };
        frame.Items.Clear();
        frame.ScreenTransition = null;
        frame.StaticPrefixVersion = 0;
        frame.StaticPrefixCount = 0;
        _frameScreenTransitions[buffer].Clear();

        long phase = perf != null ? PerformanceFrameLog.Timestamp() : 0;
        long allocated = perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
        bool hasScreenTransition = TrySnapshotScreenTransition(nowMs, out var transition);
        perf?.RecordSnapshotAllocation(PerformanceFrameLog.AllocatedBytes() - allocated);
        perf?.RecordSnapshot(PerformanceFrameLog.Timestamp() - phase);
        BackbufferPublicationPolicy policy = default;
        if (!hasScreenTransition)
        {
            phase = perf != null ? PerformanceFrameLog.Timestamp() : 0;
            allocated = perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
            State.BeginDisplayFrameLive2DPool();
            try
            {
                policy = SnapshotBackbufferObjects(nowMs, _frameObjects);
            }
            finally
            {
                State.EndDisplayFrameLive2DPool();
            }
            perf?.RecordSnapshotAllocation(PerformanceFrameLog.AllocatedBytes() - allocated);
            perf?.RecordSnapshot(PerformanceFrameLog.Timestamp() - phase);
        }
        perf?.BeginRecomposite(hasScreenTransition);

        frame.BackgroundRgb = State.DisplayBackgroundColor;
        frame.PreserveExistingPixels = policy.PreserveExistingPixels;
        frame.AppendLayers = policy.AppendGpuLayers;
        frame.SurfaceVersion = SurfaceVersion;
        allocated = perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
        if (hasScreenTransition)
        {
            // Native mode 4 keeps the captured source opaque and alpha-composites the complete target surface over
            // it. The target is one flattened surface: its objects drawn opaquely over the surface's clear (black, or
            // the overlay colour for the white fade). Fading each object on its own instead dims the whole frame
            // mid-transition and lets the target's layers show through each other.
            FrameScreenTransition screen = _frameScreenTransitions[buffer];
            screen.Source.Clear();
            screen.Target.Clear();
            screen.Reveal.Clear();
            screen.Patterned = false;
            screen.MosaicDot = 0;
            screen.OverlayRgb = transition.OverlayRgb;
            if (transition.Mosaic)
            {
                // Op 0x36: one of the two surfaces alone, in blocks. Before the first period nothing has been drawn
                // yet, and the port shows the source as it is; it does the same for the dot of 0 MosaicTexture
                // refuses on the first period.
                (bool showsTarget, int dot) = transition.Periods <= 0
                    ? (false, 1) : LegacyScreenTransitionTiming.MosaicAt(transition.Periods);
                LowerObjects(AsRenderObjectSpan(showsTarget ? transition.Target : transition.Source),
                             screen.Source, perf, decisions, sceneEffects: showsTarget, checkBlurs: true);
                screen.Alpha = 0;
                screen.MosaicDot = dot;
            }
            else
            {
                if (transition.SourceOverlayRgb is { } sourceRgb && _screenWidth > 0 && _screenHeight > 0)
                    screen.Source.Add(FrameItem.Fill(_screenWidth, _screenHeight,
                        new Affine2D(1, 0, 0, 1, 0, 0), sourceRgb, 1f));
                LowerObjects(AsRenderObjectSpan(transition.Source), screen.Source, perf, decisions, checkBlurs: true);
                if (transition.Pattern is { } pattern)
                {
                    // Ops 0x26 to 0x28: the target shows inside the rectangles the tick has drawn so far.
                    LegacyPatternReveal.Rects(_screenWidth, _screenHeight, pattern.Divisions, pattern.Mode,
                                              transition.Periods, screen.Reveal);
                    screen.Patterned = true;
                    screen.Alpha = screen.Reveal.Count == 0 ? 0 : 256;
                }
                else if (transition.Tiles is { } tiles)
                {
                    // Op 0x2b: the target shows in the tiles the tick has copied so far.
                    tiles.Rects(transition.TilesShown, screen.Reveal);
                    screen.Patterned = true;
                    screen.Alpha = screen.Reveal.Count == 0 ? 0 : 256;
                }
                else screen.Alpha = LegacyScreenTransitionComposite.Alpha(transition.Progress);
                if (screen.Alpha != 0)
                    LowerObjects(AsRenderObjectSpan(transition.Target), screen.Target, perf, decisions,
                                 sceneEffects: true, checkBlurs: true);
            }
            frame.ScreenTransition = screen;
        }
        else if (DrawMode == 0 && _frameObjects.Count == 0)
            LowerDirectDrawPrimarySurface(frame.Items);
        else
            LowerDisplayObjects(frame, perf, decisions);
        // Native draws the 3D effects in the walk, then steps them (display_scene_effects_step_60hz@0x44f6f0).
        StepSceneEffects(nowMs);
        perf?.RecordCompositeAllocation(PerformanceFrameLog.AllocatedBytes() - allocated);
        return frame;
        }
        finally
        {
            _surfaceCoW.InDisplayLowerFrame = false;
            _images.Trim();
            _images.EndFrame();
        }
    }

    private static ReadOnlySpan<RenderObject> AsRenderObjectSpan(IReadOnlyList<RenderObject> visible)
    {
        if (visible is List<RenderObject> list) return CollectionsMarshal.AsSpan(list);
        if (visible is RenderObject[] array) return array;
        int count = visible.Count;
        if (count == 0) return ReadOnlySpan<RenderObject>.Empty;
        var copy = new RenderObject[count];
        for (int i = 0; i < count; i++) copy[i] = visible[i];
        return copy;
    }

    // The objects in z-order (ascending handle). Native scale and translation channels are already sampled; an
    // object's opacity comes only from its blend and colour. The decision strings exist only for --gfx-log and the
    // timeline: DEBUGMAP visits about a thousand objects per frame, so they are formatted only when asked for.
    // A walk with sceneEffects draws the 3D effects where native's walk does (SceneEffectWalk), ending with walkEnd: a
    // range present's first handle plus its count, or every object's. A screen transition's source walk draws none
    // (docs/backlog.md, "The 3D scene's other cases are not drawn").
    private void LowerDisplayObjects(FrameDescription frame, PerformanceFrameLog? perf,
                                     Dictionary<long, string>? decisions)
    {
        ReadOnlySpan<RenderObject> visible = CollectionsMarshal.AsSpan(_frameObjects);
        long walkEnd = WalkEnd(_scene.BackbufferRange.First, _scene.BackbufferRange.Count);
        bool checkBlurs = State.HasActiveBlurs;
        int prefixObjCount = State.SnapshotStaticPrefixCount;
        bool eligible = perf == null && decisions == null && !checkBlurs
            && _scene.BackbufferRange == GfxHandleRange.All
            && State.SnapshotTotalCount == visible.Length
            && prefixObjCount >= MinLoweredStaticPrefixObjects
            && prefixObjCount <= visible.Length;
        if (eligible && (HasFirstHandleEffects || HasSecondHandleEffects))
        {
            long lastPrefixHandle = visible[prefixObjCount - 1].Handle;
            (long first3D, long second3D) = _scene3D.EffectHandles;
            if ((HasFirstHandleEffects && first3D <= lastPrefixHandle)
                || (HasSecondHandleEffects && second3D <= lastPrefixHandle))
                eligible = false;
        }
        if (!eligible)
        {
            LowerObjects(visible, frame.Items, perf, decisions, sceneEffects: true,
                         walkEnd: walkEnd, checkBlurs: checkBlurs);
            return;
        }

        long snapVersion = State.SnapshotStaticPrefixVersion;
        LoweredPrefixCache cache = _loweredPrefix;
        if (cache.Valid
            && cache.CapturedInvalidationGen == cache.InvalidationGen
            && cache.SnapshotVersion == snapVersion
            && cache.ObjectCount == prefixObjCount
            && ValidateLoweredPrefixDependencies())
        {
            int itemCount = cache.Items.Count;
            CollectionsMarshal.SetCount(frame.Items, itemCount);
            CollectionsMarshal.AsSpan(cache.Items).CopyTo(CollectionsMarshal.AsSpan(frame.Items));
            frame.StaticPrefixVersion = cache.Version;
            frame.StaticPrefixCount = itemCount;
            if (prefixObjCount < visible.Length)
            {
                LowerObjects(visible.Slice(prefixObjCount), frame.Items, perf: null, decisions: null,
                             sceneEffects: true, walkEnd: walkEnd, checkBlurs: false);
            }
            else if (HasFirstHandleEffects || HasSecondHandleEffects)
            {
                var effects = new SceneEffectWalk(this, draws: true, _screenWidth, _screenHeight, allowGpuResident: true);
                effects.End(walkEnd, frame.Items);
            }
            return;
        }

        // Prefix cache miss: lower the static prefix cleanly, record its dependencies, then lower the trailing objects.
        LowerObjects(visible.Slice(0, prefixObjCount), frame.Items, perf: null, decisions: null,
                     sceneEffects: false, walkEnd: walkEnd, checkBlurs: false);
        int prefixItemCount = frame.Items.Count;
        if (TryCaptureLoweredPrefix(visible.Slice(0, prefixObjCount), frame.Items, prefixItemCount, snapVersion))
        {
            frame.StaticPrefixVersion = cache.Version;
            frame.StaticPrefixCount = prefixItemCount;
        }
        if (prefixObjCount < visible.Length)
        {
            LowerObjects(visible.Slice(prefixObjCount), frame.Items, perf: null, decisions: null,
                         sceneEffects: true, walkEnd: walkEnd, checkBlurs: false);
        }
        else if (HasFirstHandleEffects || HasSecondHandleEffects)
        {
            var effects = new SceneEffectWalk(this, draws: true, _screenWidth, _screenHeight, allowGpuResident: true);
            effects.End(walkEnd, frame.Items);
        }
    }

    private bool ValidateLoweredPrefixDependencies()
    {
        LoweredPrefixCache cache = _loweredPrefix;
        for (int i = 0; i < cache.Slots.Count; i++)
        {
            PrefixSlotDep dep = cache.Slots[i];
            if (_movies.IsBound(dep.Slot) || _movies.IsMaskedSurface(dep.Slot))
                return false;
            if (dep.WasDynamic)
            {
                if (!_surfaceImages.TryGetValue(dep.Slot, out RgbaImage? img)
                    || !ReferenceEquals(img.Pixels, dep.Pixels)
                    || _surfaceCoW.GetSlotVersion(dep.Slot) != dep.SlotVersion)
                    return false;
                MarkDisplayFrameExposed(dep.Slot, img.Pixels);
            }
            else if (_surfaceImages.ContainsKey(dep.Slot))
            {
                return false;
            }
        }
        IGpuStaticTextureIndex? gpu = _gpuStaticTextures;
        for (int i = 0; i < cache.CpuAssets.Count; i++)
        {
            PrefixCpuAssetDep dep = cache.CpuAssets[i];
            // Once a static asset finishes uploading to GPU VRAM, rebuild the prefix once so future
            // frames emit zero-copy GPU-resident items without pinning CPU RGBA buffers.
            if (gpu != null && gpu.TryGetResidentStaticTexture(dep.AssetId, dep.ColorKey, out _, out _))
                return false;
            // Calling _images.TryGet also marks the asset used in the current BeginFrame window so Trim keeps it.
            if (!_images.TryGet(dep.AssetId, out RgbaImage? cached) || !ReferenceEquals(cached, dep.Image))
                return false;
        }
        for (int i = 0; i < cache.GpuAssets.Count; i++)
        {
            PrefixGpuAssetDep dep = cache.GpuAssets[i];
            if (gpu == null
                || !gpu.TryGetResidentStaticTexture(dep.AssetId, dep.ColorKey, out int gw, out int gh)
                || gw != dep.Width || gh != dep.Height)
                return false;
        }
        return true;
    }

    private bool TryCaptureLoweredPrefix(ReadOnlySpan<RenderObject> prefixObjects, List<FrameItem> frameItems,
                                         int prefixItemCount, long snapVersion)
    {
        LoweredPrefixCache cache = _loweredPrefix;
        cache.Valid = false;
        cache.Slots.Clear();
        cache.CpuAssets.Clear();
        cache.GpuAssets.Clear();
        if (prefixItemCount < MinLoweredStaticPrefixObjects)
        {
            cache.Items.Clear();
            return false;
        }

        for (int i = 0; i < prefixObjects.Length; i++)
        {
            ref readonly RenderObject v = ref prefixObjects[i];
            if (v.Extras is { } extras)
            {
                if (extras.Live2D != null
                    || extras.SurfaceTransition != null
                    || extras.PatternedSurfaceTransition != null
                    || extras.RadialBlurTransition != null
                    || extras.DirectionalBlurTransition != null)
                {
                    cache.Items.Clear();
                    return false;
                }
                if (extras.Polygon is { } poly)
                {
                    if (!RecordSlotDep(poly.Texture0.Slot, poly.Texture0.ResourceId)
                        || !RecordSlotDep(poly.Texture1.Slot, poly.Texture1.ResourceId))
                    {
                        cache.Items.Clear();
                        return false;
                    }
                    continue;
                }
            }
            int? rawSlot = v.SourceSlot
                ?? (State.TryGetSourceSlot(v.Handle, out int slot) ? slot
                    : v.Handle <= DirectDrawSyntheticHandleBase ? checked((int)(DirectDrawSyntheticHandleBase - v.Handle))
                    : null);
            if (rawSlot is { } s)
            {
                if (!RecordSlotDep(s, v.SurfaceResId))
                {
                    cache.Items.Clear();
                    return false;
                }
            }
            else if (v.SurfaceResId != 0)
            {
                if (_movies.IsKnownMovieResource(v.SurfaceResId) || _movies.TryResolveResource(v.SurfaceResId, out _))
                {
                    cache.Items.Clear();
                    return false;
                }
            }
        }

        ReadOnlySpan<FrameItem> itemSpan = CollectionsMarshal.AsSpan(frameItems).Slice(0, prefixItemCount);
        for (int i = 0; i < itemSpan.Length; i++)
        {
            ref readonly FrameItem item = ref itemSpan[i];
            if (item.Kind == FrameItemKind.Fill) continue;
            if (!item.Dynamic && item.AssetId != 0)
            {
                if (item.Pixels is { } img)
                    RecordCpuAssetDep(item.AssetId, item.ColorKey, img);
                else if (item.TextureWidth > 0 && item.TextureHeight > 0)
                    RecordGpuAssetDep(item.AssetId, item.ColorKey, item.TextureWidth, item.TextureHeight);
            }
            if (item.SecondTexture is { } sec && !sec.Dynamic && sec.AssetId != 0)
            {
                if (sec.Pixels is { } secImg)
                    RecordCpuAssetDep(sec.AssetId, sec.ColorKey, secImg);
                else if (sec.TextureWidth > 0 && sec.TextureHeight > 0)
                    RecordGpuAssetDep(sec.AssetId, sec.ColorKey, sec.TextureWidth, sec.TextureHeight);
            }
        }

        CollectionsMarshal.SetCount(cache.Items, prefixItemCount);
        itemSpan.CopyTo(CollectionsMarshal.AsSpan(cache.Items));
        cache.SnapshotVersion = snapVersion;
        cache.ObjectCount = prefixObjects.Length;
        cache.CapturedInvalidationGen = cache.InvalidationGen;
        cache.Version++;
        cache.Valid = true;
        return true;

        bool RecordSlotDep(int slot, long resId)
        {
            if (slot < 0) return true;
            if (slot == DirectDrawTransitionSnapshotSlot
                || _movies.IsBound(slot)
                || _movies.IsMaskedSurface(slot)
                || (resId != 0 && (_movies.IsKnownMovieResource(resId) || _movies.TryResolveResource(resId, out _))))
                return false;
            for (int k = 0; k < cache.Slots.Count; k++)
                if (cache.Slots[k].Slot == slot) return true;
            if (_surfaceImages.TryGetValue(slot, out RgbaImage? img))
                cache.Slots.Add(new PrefixSlotDep(slot, WasDynamic: true, img.Pixels, _surfaceCoW.GetSlotVersion(slot)));
            else
                cache.Slots.Add(new PrefixSlotDep(slot, WasDynamic: false, Pixels: null, SlotVersion: -1));
            return true;
        }

        void RecordCpuAssetDep(int assetId, long colorKey, RgbaImage img)
        {
            for (int k = 0; k < cache.CpuAssets.Count; k++)
            {
                PrefixCpuAssetDep existing = cache.CpuAssets[k];
                if (existing.AssetId == assetId && existing.ColorKey == colorKey && ReferenceEquals(existing.Image, img))
                    return;
            }
            cache.CpuAssets.Add(new PrefixCpuAssetDep(assetId, colorKey, img));
        }

        void RecordGpuAssetDep(int assetId, long colorKey, int w, int h)
        {
            for (int k = 0; k < cache.GpuAssets.Count; k++)
            {
                PrefixGpuAssetDep existing = cache.GpuAssets[k];
                if (existing.AssetId == assetId && existing.ColorKey == colorKey)
                    return;
            }
            cache.GpuAssets.Add(new PrefixGpuAssetDep(assetId, colorKey, w, h));
        }
    }

    private void LowerObjects(ReadOnlySpan<RenderObject> visible, List<FrameItem> items,
                              PerformanceFrameLog? perf, Dictionary<long, string>? decisions, bool sceneEffects = false,
                              long walkEnd = long.MaxValue, bool checkBlurs = true)
    {
        var effects = new SceneEffectWalk(this, sceneEffects, _screenWidth, _screenHeight, allowGpuResident: true);
        bool hasBlurs = false;
        if (checkBlurs)
        {
            long blurStarted = perf != null ? PerformanceFrameLog.Timestamp() : 0;
            long blurAllocated = perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
            _blurSources.Collect(visible);
            hasBlurs = _blurSources.HasBlurs;
            perf?.RecordGpuBlurScan(PerformanceFrameLog.Timestamp() - blurStarted,
                PerformanceFrameLog.AllocatedBytes() - blurAllocated);
        }
        // Per-walk 1-entry fast cache: dense maps draw hundreds/thousands of consecutive sprites from the same
        // surface slot (e.g. Arterial's 1,526 road dots on slot 72), skipping repeated catalog/LRU lookups.
        int lastTexSlot = int.MinValue;
        long lastTexResId = long.MinValue;
        long lastTexColorKey = long.MinValue;
        ResolvedFrameTexture? lastSurfaceTex = null;
        bool lastMovieBound = false;
        int z = 0;
        for (int index = 0; index < visible.Length; index++)
        {
            ref readonly RenderObject v = ref visible[index];
            effects.At(v.Handle, items);
            perf?.RecordObject(v.TimeVarying);
            RenderObjectExtras? extras = v.Extras;
            if (extras != null)
            {
                if (extras.Live2D is { } model)
                {
                    // A model in a blur's source range is drawn here, unblurred, as a polygon is (docs/backlog.md).
                    int drawn = LowerLive2D(model, 1f, items, allowGpuResident: true);
                    if (drawn == 0) perf?.RecordSkippedLayer();
                    if (decisions != null) decisions[v.Handle] = $"z{z} LIVE2D meshes={drawn}";
                    z++;
                    continue;
                }
                if (extras.Polygon is { } polygon)
                {
                    // A polygon in a blur's source range is drawn here, unblurred (docs/backlog.md).
                    bool drew = LowerPolygon(polygon, 1f, items, allowGpuResident: true);
                    if (!drew) perf?.RecordSkippedLayer();
                    if (decisions != null)
                        decisions[v.Handle] = $"z{z} POLYGON triangles={polygon.Geometry.VertexCount / 3} " +
                                              $"blend={polygon.Geometry.Blend} textures=({polygon.Texture0.Slot}," +
                                              $"{polygon.Texture1.Slot}){(drew ? "" : " SKIP(no triangles)")}";
                    z++;
                    continue;
                }
            }
            if (hasBlurs)
            {
                long blurStarted = perf != null ? PerformanceFrameLog.Timestamp() : 0;
                long blurAllocated = perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
                bool blurSource = (extras == null || (extras.RadialBlurTransition == null && extras.DirectionalBlurTransition == null))
                                  && _blurSources.Contains(v.Handle);
                perf?.RecordGpuBlurScan(PerformanceFrameLog.Timestamp() - blurStarted,
                    PerformanceFrameLog.AllocatedBytes() - blurAllocated);
                if (blurSource)
                {
                    perf?.RecordSkippedLayer();
                    if (decisions != null) decisions[v.Handle] = "SKIP(blur source range)";
                    continue;
                }
            }
            long started = perf != null ? PerformanceFrameLog.Timestamp() : 0;
            long allocated = perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
            Affine2D matrix = ObjectMatrix(in v);
            perf?.RecordGpuTransform(PerformanceFrameLog.Timestamp() - started,
                PerformanceFrameLog.AllocatedBytes() - allocated);
            bool hasSpecialTransition = extras != null
                && (extras.DirectionalBlurTransition != null
                    || extras.RadialBlurTransition != null
                    || extras.PatternedSurfaceTransition != null
                    || extras.SurfaceTransition != null);
            if (!v.TimeVarying && !hasSpecialTransition && decisions == null && v.W > 0 && v.H > 0
                && IsQuadOffscreen(in matrix, v.W, v.H, _screenWidth, _screenHeight))
            {
                perf?.RecordSkippedLayer();
                z++;
                continue;
            }
            float opacity = v.Alpha / 255f;           // transform Z is never opacity
            float strength = v.TintStrength / 255f;   // tint-blend / fill strength
            started = perf != null ? PerformanceFrameLog.Timestamp() : 0;
            allocated = perf != null ? PerformanceFrameLog.AllocatedBytes() : 0;
            int? rawSlot = v.SourceSlot
                ?? (State.TryGetSourceSlot(v.Handle, out int slot) ? slot
                    : v.Handle <= DirectDrawSyntheticHandleBase ? checked((int)(DirectDrawSyntheticHandleBase - v.Handle))
                    : null);
            perf?.RecordGpuObjectLookup(PerformanceFrameLog.Timestamp() - started,
                PerformanceFrameLog.AllocatedBytes() - allocated);
            long resolveStarted = perf != null ? PerformanceFrameLog.Timestamp() : 0;
            ResolvedFrameTexture? surfaceTexture;
            bool movieSurfaceBound;
            if (rawSlot is { } s)
            {
                if (s == lastTexSlot && v.SurfaceResId == lastTexResId && v.ColorKey == lastTexColorKey)
                {
                    surfaceTexture = lastSurfaceTex;
                    movieSurfaceBound = lastMovieBound;
                }
                else
                {
                    surfaceTexture = ResolveDisplaySurfaceTexture(s, v.SurfaceResId, v.ColorKey);
                    movieSurfaceBound = _movies.IsBound(s);
                    lastTexSlot = s;
                    lastTexResId = v.SurfaceResId;
                    lastTexColorKey = v.ColorKey;
                    lastSurfaceTex = surfaceTexture;
                    lastMovieBound = movieSurfaceBound;
                }
            }
            else
            {
                surfaceTexture = null;
                movieSurfaceBound = false;
            }
            perf?.RecordResolve(PerformanceFrameLog.Timestamp() - resolveStarted);
            string? outcome = null;
            if (extras?.DirectionalBlurTransition is { } directionalBlur)
            {
                perf?.RecordTransitionLayer();
                int layers = LowerBlurRange(visible, directionalBlur, null, items, perf);
                if (decisions != null)
                    outcome = $"DIRECTIONAL-BLUR key=0x{directionalBlur.CommandKey:x} " +
                              $"angle={directionalBlur.AngleDegrees:0.0} " +
                              $"length={directionalBlur.Length:0.0} " +
                              $"progress={directionalBlur.Progress:0.000} layers={layers}";
            }
            else if (extras?.RadialBlurTransition is { } radialBlur)
            {
                perf?.RecordTransitionLayer();
                int layers = LowerBlurRange(visible, null, radialBlur, items, perf);
                if (decisions != null)
                    outcome = $"RADIAL-BLUR key=0x{radialBlur.CommandKey:x} " +
                              $"center=({radialBlur.CenterX:0.0},{radialBlur.CenterY:0.0}) " +
                              $"length={radialBlur.Length:0.0} progress={radialBlur.Progress:0.000} layers={layers}";
            }
            else if (extras?.PatternedSurfaceTransition is { } patterned)
            {
                // The portable contract keeps the native mask mode and thickness. No renderer has the pattern masks
                // yet, so the same timed ranges are drawn as a crossfade.
                perf?.RecordTransitionLayer();
                int layers = LowerTransitionRange(visible, CrossfadeApproximation(patterned), items, perf);
                if (decisions != null)
                    outcome = $"PATTERN-TRANSITION slot={patterned.TargetSlot} " +
                              $"key=0x{patterned.CommandKey:x} mode={(int)patterned.Mode} " +
                              $"thickness={patterned.PatternThickness} progress={patterned.Progress:0.000} " +
                              $"forced={patterned.Forced} layers={layers}";
            }
            else if (extras?.SurfaceTransition is { } transition)
            {
                perf?.RecordTransitionLayer();
                int layers = LowerTransitionRange(visible, transition, items, perf);
                if (decisions != null)
                    outcome = $"TRANSITION slot={transition.TargetSlot} key=0x{transition.CommandKey:x} " +
                              $"progress={transition.Progress:0.000} forced={transition.Forced} layers={layers}";
            }
            else if (v.SurfaceResId == 0 && surfaceTexture == null)
            {
                // A coloured object with no bound surface is a fade or flash fill (fade-to-black, say). Its presence
                // is the tint strength (0 = absent, 255 = solid), scaled by the object's opacity; a one-shot or
                // mode-1 packed colour gives the opacity directly. An uncoloured surfaceless object is a render
                // target, and draws nothing.
                if (v.Blend != BlendKind.Opaque)
                {
                    int width = v.W > 0 ? v.W : _screenWidth;
                    int height = v.H > 0 ? v.H : _screenHeight;
                    if (!v.TimeVarying && decisions == null && width > 0 && height > 0
                        && IsQuadOffscreen(in matrix, width, height, _screenWidth, _screenHeight))
                    {
                        perf?.RecordSkippedLayer();
                    }
                    else
                    {
                        float fillOpacity = v.MultiplyTint ? opacity : opacity * strength;
                        perf?.RecordFillLayer();
                        items.Add(FrameItem.Fill(width, height, matrix, v.Tint, fillOpacity));
                        if (decisions != null)
                        {
                            var t = v.Transform;
                            var (dstX, dstY) = Projected(matrix);
                            outcome = $"FILL tint=0x{v.Tint:x6} a={fillOpacity:0.00} {width}x{height}@({dstX},{dstY}) " +
                                      $"base=({v.DstX},{v.DstY}) anchor=({t.AnchorX:0.0},{t.AnchorY:0.0}) " +
                                      $"scale=({t.ScaleX:0.00},{t.ScaleY:0.00}) " +
                                      $"trans=({t.TranslateX:0.0},{t.TranslateY:0.0}) rot={v.Rotation.AngleDegrees:0.0}" +
                                      ColorTimeline(v.ColorTransition);
                        }
                    }
                }
                else
                {
                    perf?.RecordSkippedLayer();
                    if (decisions != null) outcome = "SKIP(no-resId, opaque render-target)";
                }
            }
            else
            {
                ResolvedFrameTexture? texture = surfaceTexture;
                if (texture == null && !movieSurfaceBound)
                {
                    resolveStarted = perf != null ? PerformanceFrameLog.Timestamp() : 0;
                    texture = ResolveDisplayResIdTexture(v.SurfaceResId, v.ColorKey);
                    perf?.RecordResolve(PerformanceFrameLog.Timestamp() - resolveStarted);
                }
                if (texture == null)
                {
                    perf?.RecordSkippedLayer();
                    if (decisions != null) outcome = $"SKIP(resId=0x{v.SurfaceResId:x} UNRESOLVED)";
                }
                else
                {
                    items.Add(TextureItem(in v, texture.Value, rawSlot, matrix, opacity, v.Blend));
                    if (decisions != null)
                    {
                        var t = v.Transform;
                        var (dstX, dstY) = Projected(matrix);
                        outcome = $"slot={rawSlot} DRAWN resId=0x{v.SurfaceResId:x} {texture.Value.Name} " +
                                  $"src=({v.SrcX},{v.SrcY} {v.W}x{v.H}) base=({v.DstX},{v.DstY}) " +
                                  $"anchor=({t.AnchorX:0.0},{t.AnchorY:0.0}) dst=({dstX},{dstY}) " +
                                  $"scale=({t.ScaleX:0.00},{t.ScaleY:0.00}) trans=({t.TranslateX:0.0},{t.TranslateY:0.0}) " +
                                  $"rot=({t.RotationAngleDegrees:0.0}+{v.Rotation.AngleDegrees:0.0}) " +
                                  $"mode={State.TryGet(v.Handle)?.StaticColorMode} op={opacity:0.00} tintStr={strength:0.00}" +
                                  ColorTimeline(v.ColorTransition);
                    }
                }
            }
            if (decisions != null) decisions[v.Handle] = $"z{z} {outcome}";
            z++;
        }
        effects.End(walkEnd, items);
    }

    // Native type-0 surface commands first leave range A in normal z-order, then alpha-composite range B into the
    // target surface. SC0000 binds that target to handle+2, above both source handles, so drawing range B here with
    // progress produces old*(1-progress)+new*progress without disturbing ambient channels.
    private int LowerTransitionRange(ReadOnlySpan<RenderObject> visible, SurfaceTransitionState transition,
                                     List<FrameItem> items, PerformanceFrameLog? perf)
    {
        int lowered = 0;
        long end = transition.RangeBStart + transition.RangeBCount;
        for (int index = 0; index < visible.Length; index++)
        {
            ref readonly RenderObject source = ref visible[index];
            if (source.Handle < transition.RangeBStart || source.Handle >= end)
                continue;
            RenderObjectExtras? extras = source.Extras;
            if (extras != null)
            {
                if (extras.SurfaceTransition != null || extras.PatternedSurfaceTransition != null)
                    continue;
                perf?.RecordObject(source.TimeVarying);
                if (extras.Polygon is { } polygon)
                {
                    // Native's pre-pass draws a range's polygons into the transition's surface with its objects.
                    if (LowerPolygon(polygon, (float)transition.Progress, items, allowGpuResident: true)) lowered++;
                    continue;
                }
                if (extras.Live2D is { } model)
                {
                    // And its Live2D models, which the same walk draws (live2d design §2.1).
                    if (LowerLive2D(model, (float)transition.Progress, items, allowGpuResident: true) > 0) lowered++;
                    continue;
                }
            }
            else
            {
                perf?.RecordObject(source.TimeVarying);
            }
            Affine2D matrix = ObjectMatrix(in source);
            float opacity = source.Alpha / 255f * (float)transition.Progress;
            int? rawSlot = source.SourceSlot ?? (State.TryGetSourceSlot(source.Handle, out int slot) ? slot : null);
            long resolveStarted = perf != null ? PerformanceFrameLog.Timestamp() : 0;
            ResolvedFrameTexture? texture = rawSlot != null
                ? ResolveDisplaySurfaceTexture(rawSlot.Value, source.SurfaceResId, source.ColorKey)
                : null;
            perf?.RecordResolve(PerformanceFrameLog.Timestamp() - resolveStarted);
            bool movieSurfaceBound = rawSlot != null && _movies.IsBound(rawSlot.Value);
            if (source.SurfaceResId == 0 && texture == null)
            {
                if (source.Blend == BlendKind.Opaque)
                {
                    perf?.RecordSkippedLayer();
                    continue;
                }
                int width = source.W > 0 ? source.W : _screenWidth;
                int height = source.H > 0 ? source.H : _screenHeight;
                perf?.RecordFillLayer();
                items.Add(FrameItem.Fill(width, height, matrix, source.Tint, opacity * source.TintStrength / 255f));
            }
            else
            {
                if (!movieSurfaceBound && texture == null)
                {
                    resolveStarted = perf != null ? PerformanceFrameLog.Timestamp() : 0;
                    texture = ResolveDisplayResIdTexture(source.SurfaceResId, source.ColorKey);
                    perf?.RecordResolve(PerformanceFrameLog.Timestamp() - resolveStarted);
                }
                if (texture == null)
                {
                    perf?.RecordSkippedLayer();
                    continue;
                }
                items.Add(TextureItem(in source, texture.Value, rawSlot, matrix, opacity, source.Blend));
            }
            lowered++;
        }
        return lowered;
    }

    /// <summary>A patterned transition drawn as a crossfade over the same ranges and timing: no renderer has the
    /// pattern masks yet.</summary>
    private static SurfaceTransitionState CrossfadeApproximation(PatternedSurfaceTransitionState transition)
        => new(transition.CommandKey, transition.TargetSlot,
               transition.RangeAStart, transition.RangeACount,
               transition.RangeBStart, transition.RangeBCount,
               transition.DelayMs, transition.DurationMs, transition.StartMs,
               transition.Progress, transition.Forced);

    // SYS4433's mode-0/1 shaders consume Angle/Length or CenterU/CenterV/Length. We have no copy of those D3D9
    // effects, so a blur is six alpha-weighted translated or centre-zoomed samples of its range; length zero takes
    // the exact one-sample path native draws at the terminal frame.
    private int LowerBlurRange(ReadOnlySpan<RenderObject> visible,
                               DirectionalBlurRangeTransitionState? directional,
                               RadialBlurRangeTransitionState? radial,
                               List<FrameItem> items, PerformanceFrameLog? perf)
    {
        double length = directional?.Length ?? radial!.Value.Length;
        int samples = System.Math.Abs(length) < 0.5 ? 1 : (NativeAcceleration.IsAvailable ? 4 : 6);
        int lowered = 0;

        // On Switch (NativeAcceleration.IsAvailable), flattening a multi-object blur range ONCE into a reusable
        // ping-pong scratch buffer reduces N*4 full-screen blits down to N + 4 blits while matching native D3D9's
        // single-render-target blur semantics. Desktop (!NativeAcceleration.IsAvailable) keeps the exact per-object path.
        if (NativeAcceleration.IsAvailable && samples > 1 && _screenWidth > 0 && _screenHeight > 0)
        {
            List<FrameItem> sourceItems = _blurScratch.SourceItems;
            sourceItems.Clear();
            bool canFlatten = true;
            try
            {
                for (int index = 0; index < visible.Length; index++)
                {
                    ref readonly RenderObject source = ref visible[index];
                    bool contains = directional?.Contains(source.Handle) ?? radial!.Value.Contains(source.Handle);
                    if (!contains) continue;
                    RenderObjectExtras? extras = source.Extras;
                    if (extras != null && (extras.DirectionalBlurTransition != null || extras.RadialBlurTransition != null
                        || extras.Polygon != null || extras.Live2D != null))
                        continue;
                    perf?.RecordObject(source.TimeVarying);
                    Affine2D baseMatrix = ObjectMatrix(in source);
                    int? rawSlot = source.SourceSlot ?? (State.TryGetSourceSlot(source.Handle, out int slot) ? slot : null);
                    long resolveStarted = perf != null ? PerformanceFrameLog.Timestamp() : 0;
                    ResolvedFrameTexture? texture = rawSlot != null
                        ? ResolveDisplaySurfaceTexture(rawSlot.Value, source.SurfaceResId, source.ColorKey)
                        : null;
                    perf?.RecordResolve(PerformanceFrameLog.Timestamp() - resolveStarted);
                    bool movieSurfaceBound = rawSlot != null && _movies.IsBound(rawSlot.Value);
                    if (source.SurfaceResId == 0 && texture == null)
                    {
                        if (source.Blend == BlendKind.Opaque) { perf?.RecordSkippedLayer(); continue; }
                        int width = source.W > 0 ? source.W : _screenWidth;
                        int height = source.H > 0 ? source.H : _screenHeight;
                        sourceItems.Add(FrameItem.Fill(
                            width, height, baseMatrix, source.Tint, source.Alpha / 255f * source.TintStrength / 255f));
                        continue;
                    }
                    if (!movieSurfaceBound && texture == null)
                        texture = ResolveDisplayResIdTexture(source.SurfaceResId, source.ColorKey);
                    if (texture == null) { perf?.RecordSkippedLayer(); continue; }
                    if (texture.Value.Image == null)
                        canFlatten = false;
                    sourceItems.Add(TextureItem(in source, texture.Value, rawSlot, baseMatrix,
                        source.Alpha / 255f, source.Blend));
                }

                if (sourceItems.Count == 0)
                    return 0;

                if (sourceItems.Count > 1 && canFlatten)
                {
                    if (!TryComputeItemsBounds(sourceItems, _screenWidth, _screenHeight,
                                               out int bx0, out int by0, out int bx1, out int by1))
                        return 0;

                    int bufIdx = ActiveScene3DBufferIndex;
                    BlurScratchEntry entry = _blurScratch.Acquire(
                        bufIdx, _screenWidth, _screenHeight, AllocatePixelBytes, out int scratchIdx);
                    RgbaImage scratch = entry.Image;
                    ClearScratchDirtyRect(scratch, entry.DirtyX0, entry.DirtyY0, entry.DirtyX1, entry.DirtyY1);
                    ReferenceRenderer.DrawItems(scratch, sourceItems, ResolveColorKeyedImage);
                    entry.DirtyX0 = bx0;
                    entry.DirtyY0 = by0;
                    entry.DirtyX1 = bx1;
                    entry.DirtyY1 = by1;

                    // Pad by 1px (clamped to canvas) so bilinear edge sampling into surrounding transparent
                    // zeroed texels matches a full-canvas scratch blit bit-for-bit.
                    int rx0 = System.Math.Max(0, bx0 - 1);
                    int ry0 = System.Math.Max(0, by0 - 1);
                    int rx1 = System.Math.Min(_screenWidth, bx1 + 1);
                    int ry1 = System.Math.Min(_screenHeight, by1 + 1);
                    int rw = rx1 - rx0;
                    int rh = ry1 - ry0;
                    var sourceOffset = new Affine2D(1, 0, 0, 1, rx0, ry0);
                    float sampleOpacity = 1f / samples;
                    long dynamicKey = BlurScratchDynamicKeyBase - (bufIdx * 64L + scratchIdx);
                    long version = ++_blurScratch.Version;
                    for (int sample = 0; sample < samples; sample++)
                    {
                        items.Add(new FrameItem(
                            FrameItemKind.Texture, scratch,
                            AssetId: int.MinValue + (int)(dynamicKey & 0x7fff_ffffL),
                            Dynamic: true, DynamicKey: dynamicKey, ColorKey: -1,
                            SourceX: rx0, SourceY: ry0, Width: rw, Height: rh,
                            Matrix: BlurSampleMatrix(sourceOffset, directional, radial, sample, samples),
                            Opacity: sampleOpacity, Tint: 0xffffff, TintStrength: 0,
                            MultiplyTint: false, Blend: BlendKind.Alpha,
                            TextureWidth: _screenWidth, TextureHeight: _screenHeight,
                            SurfaceContentVersion: version));
                        lowered++;
                    }
                    return lowered;
                }

                for (int i = 0; i < sourceItems.Count; i++)
                {
                    FrameItem src = sourceItems[i];
                    for (int sample = 0; sample < samples; sample++)
                    {
                        if (src.Kind == FrameItemKind.Fill)
                        {
                            perf?.RecordFillLayer();
                            items.Add(FrameItem.Fill(
                                src.Width, src.Height,
                                BlurSampleMatrix(src.Matrix, directional, radial, sample, samples),
                                src.Tint, src.Opacity / samples));
                        }
                        else
                        {
                            items.Add(src with
                            {
                                Matrix = BlurSampleMatrix(src.Matrix, directional, radial, sample, samples),
                                Opacity = src.Opacity / samples,
                                Blend = BlendKind.Alpha,
                            });
                        }
                        lowered++;
                    }
                }
                return lowered;
            }
            finally
            {
                sourceItems.Clear();
            }
        }

        for (int index = 0; index < visible.Length; index++)
        {
            ref readonly RenderObject source = ref visible[index];
            bool contains = directional?.Contains(source.Handle) ?? radial!.Value.Contains(source.Handle);
            if (!contains) continue;
            RenderObjectExtras? extras = source.Extras;
            if (extras != null && (extras.DirectionalBlurTransition != null || extras.RadialBlurTransition != null
                || extras.Polygon != null || extras.Live2D != null))
                continue;
            perf?.RecordObject(source.TimeVarying);
            Affine2D baseMatrix = ObjectMatrix(in source);
            int? rawSlot = source.SourceSlot ?? (State.TryGetSourceSlot(source.Handle, out int slot) ? slot : null);
            long resolveStarted = perf != null ? PerformanceFrameLog.Timestamp() : 0;
            ResolvedFrameTexture? texture = rawSlot != null
                ? ResolveDisplaySurfaceTexture(rawSlot.Value, source.SurfaceResId, source.ColorKey)
                : null;
            perf?.RecordResolve(PerformanceFrameLog.Timestamp() - resolveStarted);
            bool movieSurfaceBound = rawSlot != null && _movies.IsBound(rawSlot.Value);
            if (source.SurfaceResId == 0 && texture == null)
            {
                if (source.Blend == BlendKind.Opaque) { perf?.RecordSkippedLayer(); continue; }
                int width = source.W > 0 ? source.W : _screenWidth;
                int height = source.H > 0 ? source.H : _screenHeight;
                for (int sample = 0; sample < samples; sample++)
                {
                    perf?.RecordFillLayer();
                    items.Add(FrameItem.Fill(
                        width, height, BlurSampleMatrix(baseMatrix, directional, radial, sample, samples),
                        source.Tint, source.Alpha / 255f * source.TintStrength / 255f / samples));
                    lowered++;
                }
                continue;
            }
            if (!movieSurfaceBound && texture == null)
                texture = ResolveDisplayResIdTexture(source.SurfaceResId, source.ColorKey);
            if (texture == null) { perf?.RecordSkippedLayer(); continue; }

            for (int sample = 0; sample < samples; sample++)
            {
                items.Add(TextureItem(in source, texture.Value, rawSlot,
                    BlurSampleMatrix(baseMatrix, directional, radial, sample, samples),
                    source.Alpha / 255f / samples, BlendKind.Alpha));
                lowered++;
            }
        }
        return lowered;
    }

    // One of a blur's samples: a translated copy along the angle (directional) or a zoom about the centre (radial).
    private Affine2D BlurSampleMatrix(Affine2D source, DirectionalBlurRangeTransitionState? directional,
                                      RadialBlurRangeTransitionState? radial, int sample, int sampleCount)
    {
        double fraction = sampleCount == 1 ? 0 : sample / (double)(sampleCount - 1);
        if (directional is { } directionalEffect)
        {
            double radians = directionalEffect.AngleDegrees * System.Math.PI / 180.0;
            double distance = directionalEffect.Length * fraction;
            return source.Then(new Affine2D(
                1, 0, 0, 1,
                System.Math.Cos(radians) * distance,
                System.Math.Sin(radians) * distance));
        }
        RadialBlurRangeTransitionState effect = radial!.Value;
        double scale = 1.0 + effect.Length / System.Math.Max(1, _screenWidth) * fraction;
        var zoom = new Affine2D(scale, 0, 0, scale,
            effect.CenterX * (1 - scale), effect.CenterY * (1 - scale));
        return source.Then(zoom);
    }

    private void ClearScratchDirtyRect(RgbaImage scratch, int x0, int y0, int x1, int y1)
    {
        if (x1 <= x0 || y1 <= y0) return;
        int w = scratch.Width, h = scratch.Height;
        if (x0 <= 0 && y0 <= 0 && x1 >= w && y1 >= h)
        {
            ZeroPixelBytes(scratch.Pixels);
            return;
        }
        int cx0 = System.Math.Max(0, x0), cy0 = System.Math.Max(0, y0);
        int cx1 = System.Math.Min(w, x1), cy1 = System.Math.Min(h, y1);
        if (cx1 <= cx0 || cy1 <= cy0) return;
        byte[] px = scratch.Pixels;
        int stride = w * 4;
        if (cx0 == 0 && cx1 == w)
        {
            System.Array.Clear(px, cy0 * stride, (cy1 - cy0) * stride);
            return;
        }
        int rowBytes = (cx1 - cx0) * 4;
        int xOff = cx0 * 4;
        for (int y = cy0; y < cy1; y++)
            System.Array.Clear(px, y * stride + xOff, rowBytes);
    }

    private static bool TryComputeItemsBounds(List<FrameItem> items, int canvasW, int canvasH,
                                              out int minX, out int minY, out int maxX, out int maxY)
    {
        minX = canvasW; minY = canvasH; maxX = 0; maxY = 0;
        ReadOnlySpan<FrameItem> span = CollectionsMarshal.AsSpan(items);
        for (int i = 0; i < span.Length; i++)
        {
            ref readonly FrameItem item = ref span[i];
            if (item.Kind == FrameItemKind.Fill)
            {
                if (item.Width <= 0 || item.Height <= 0 || item.Opacity <= 0f) continue;
                UnionQuadBounds(item.Matrix, item.Width, item.Height, canvasW, canvasH,
                                ref minX, ref minY, ref maxX, ref maxY);
            }
            else if (item.Kind == FrameItemKind.Texture)
            {
                if (item.Pixels is not { } pixels || item.Width <= 0 || item.Height <= 0) continue;
                if (item.Opacity <= 0f && item.Blend != BlendKind.CopyAll) continue;
                int sx = item.SourceX, sy = item.SourceY, w = item.Width, h = item.Height;
                Affine2D m = item.Matrix;
                if (sx < 0 || sy < 0 || (long)sx + w > pixels.Width || (long)sy + h > pixels.Height)
                {
                    if (!FrameItem.ClipSourceToImage(pixels.Width, pixels.Height, ref sx, ref sy, ref w, ref h, ref m))
                        continue;
                }
                UnionQuadBounds(m, w, h, canvasW, canvasH, ref minX, ref minY, ref maxX, ref maxY);
            }
            else if (item.Kind == FrameItemKind.Polygon && item.Polygon is { VertexCount: >= 3 } poly)
            {
                if (item.Opacity <= 0f && poly.Blend != FramePolygonBlend.Replace) continue;
                ReadOnlySpan<FramePolygonVertex> verts = poly.VertexSpan;
                float vx0 = float.PositiveInfinity, vy0 = float.PositiveInfinity;
                float vx1 = float.NegativeInfinity, vy1 = float.NegativeInfinity;
                for (int v = 0; v < verts.Length; v++)
                {
                    float x = verts[v].X, y = verts[v].Y;
                    if (x < vx0) vx0 = x;
                    if (x > vx1) vx1 = x;
                    if (y < vy0) vy0 = y;
                    if (y > vy1) vy1 = y;
                }
                int x0 = System.Math.Max(0, (int)System.Math.Floor(vx0) - 1);
                int y0 = System.Math.Max(0, (int)System.Math.Floor(vy0) - 1);
                int x1 = System.Math.Min(canvasW, (int)System.Math.Ceiling(vx1) + 1);
                int y1 = System.Math.Min(canvasH, (int)System.Math.Ceiling(vy1) + 1);
                if (x1 > x0 && y1 > y0)
                {
                    if (x0 < minX) minX = x0;
                    if (y0 < minY) minY = y0;
                    if (x1 > maxX) maxX = x1;
                    if (y1 > maxY) maxY = y1;
                }
            }
        }
        return maxX > minX && maxY > minY;

        static void UnionQuadBounds(in Affine2D m, int w, int h, int cw, int ch,
                                    ref int bMinX, ref int bMinY, ref int bMaxX, ref int bMaxY)
        {
            var a = m.Apply(0, 0); var b = m.Apply(w, 0);
            var c = m.Apply(0, h); var d = m.Apply(w, h);
            double lx = System.Math.Min(System.Math.Min(a.X, b.X), System.Math.Min(c.X, d.X));
            double ly = System.Math.Min(System.Math.Min(a.Y, b.Y), System.Math.Min(c.Y, d.Y));
            double rx = System.Math.Max(System.Math.Max(a.X, b.X), System.Math.Max(c.X, d.X));
            double ry = System.Math.Max(System.Math.Max(a.Y, b.Y), System.Math.Max(c.Y, d.Y));
            int x0 = System.Math.Max(0, (int)System.Math.Floor(lx));
            int y0 = System.Math.Max(0, (int)System.Math.Floor(ly));
            int x1 = System.Math.Min(cw, (int)System.Math.Ceiling(rx));
            int y1 = System.Math.Min(ch, (int)System.Math.Ceiling(ry));
            if (x1 <= x0 || y1 <= y0) return;
            if (x0 < bMinX) bMinX = x0;
            if (y0 < bMinY) bMinY = y0;
            if (x1 > bMaxX) bMaxX = x1;
            if (y1 > bMaxY) bMaxY = y1;
        }
    }

    // ---- a published range (ops 0x222 and 0x20c into a render target, and a movie mask's capture) ----

    // A published range draws its objects plainly: each object in the range as its texture or its fill, with no
    // effects (a transition or blur on an object in the range is the backbuffer's) and fills sized to the
    // destination. A source rectangle is clipped to its texture as native clips it (FrameItem.ClipSourceToImage), and
    // one that misses it draws nothing. With
    // sceneEffects the 3D effects are drawn in the walk, as native's frame render and range present draw them into the
    // render target, at its size (SceneEffectWalk). With copyTarget the destination is a kind-1 render target, into
    // which a colour mode 2 object is copied (BlendKind.Copy, or CopyAll where the build has no alpha test). Returns how
    // many objects drew.
    private int LowerPublishedRange(IReadOnlyList<RenderObject> visible, long firstHandle, long count,
                                    int width, int height, List<FrameItem> items, bool sceneEffects,
                                    bool copyTarget = false)
        => LowerPublishedRange(AsRenderObjectSpan(visible), firstHandle, count, width, height, items,
                               sceneEffects, copyTarget);

    private int LowerPublishedRange(ReadOnlySpan<RenderObject> visible, long firstHandle, long count,
                                    int width, int height, List<FrameItem> items, bool sceneEffects,
                                    bool copyTarget = false)
    {
        if (count <= 0) return 0;
        var effects = new SceneEffectWalk(this, sceneEffects, width, height, allowGpuResident: false);
        int lowered = 0;
        for (int index = 0; index < visible.Length; index++)
        {
            ref readonly RenderObject item = ref visible[index];
            if (item.Handle < firstHandle || item.Handle - firstHandle >= count) continue;
            effects.At(item.Handle, items);
            RenderObjectExtras? extras = item.Extras;
            if (extras != null)
            {
                if (extras.Polygon is { } polygon)
                {
                    if (LowerPolygon(polygon, 1f, items)) lowered++;
                    continue;
                }
                if (extras.Live2D is { } model)
                {
                    // gfx_present_object_range@0x4b4460 walks the Live2D map with the objects (live2d design §2.1).
                    if (LowerLive2D(model, 1f, items) > 0) lowered++;
                    continue;
                }
            }
            Affine2D matrix = ObjectMatrix(in item);
            int? rawSlot = item.SourceSlot ?? (State.TryGetSourceSlot(item.Handle, out int slot) ? slot : null);
            SurfaceTexture? texture = rawSlot != null
                ? ResolveSurfaceTexture(rawSlot.Value, item.SurfaceResId)
                : ResolveResIdTexture(item.SurfaceResId);
            float opacity = item.Alpha / 255f;
            if (texture == null)
            {
                if (item.SurfaceResId != 0 || item.Blend == BlendKind.Opaque) continue;
                int fillWidth = item.W > 0 ? item.W : width;
                int fillHeight = item.H > 0 ? item.H : height;
                float fillOpacity = item.MultiplyTint ? opacity : opacity * (item.TintStrength / 255f);
                items.Add(FrameItem.Fill(fillWidth, fillHeight, matrix, item.Tint, fillOpacity));
                lowered++;
                continue;
            }
            // Only what is left of the rectangle inside the image draws (FrameItem.ClipSourceToImage).
            RgbaImage image = texture.Value.Image;
            int srcX = item.SrcX, srcY = item.SrcY, srcW = item.W, srcH = item.H;
            Affine2D clipMatrix = matrix;
            if (!FrameItem.ClipSourceToImage(image.Width, image.Height, ref srcX, ref srcY, ref srcW, ref srcH,
                                             ref clipMatrix))
                continue;
            BlendKind blend = copyTarget && item.CopiesIntoAlphaTarget
                ? SpriteAlphaTest ? BlendKind.Copy : BlendKind.CopyAll
                : item.Blend;
            items.Add(TextureItem(in item, texture.Value, rawSlot, matrix, opacity, blend));
            lowered++;
        }
        effects.End(WalkEnd(firstHandle, count), items);
        return lowered;
    }

    /// <summary>Draw the objects of <paramref name="visible"/> whose handles fall in the range into
    /// <paramref name="destination"/>, as a render-target publication does: lowered plainly (no object effects, fills
    /// sized to the destination) and drawn by the reference renderer's rules. With <paramref name="sceneEffects"/> the 3D
    /// effects are drawn where the walk reaches their handles. With <paramref name="copyTarget"/> the destination is a
    /// kind-1 render target, which a colour mode 2 object is copied into. Returns how many objects drew.</summary>
    public int DrawObjectRange(RgbaImage destination, IReadOnlyList<RenderObject> visible, long firstHandle, long count,
                               bool sceneEffects = false, bool copyTarget = false)
    {
        if (destination.Width <= 0 || destination.Height <= 0
            || destination.Pixels.Length != checked(destination.Width * destination.Height * 4))
            return 0;
        var items = new List<FrameItem>();
        int lowered = LowerPublishedRange(visible, firstHandle, count, destination.Width, destination.Height, items,
                                          sceneEffects, copyTarget);
        ReferenceRenderer.DrawItems(destination, items, ResolveColorKeyedImage);
        return lowered;
    }

    // ---- shared ----

    // A polygon object as one item: its triangles, with the textures of the stages that name a surface. Native binds
    // what it finds in order, so a second stage's texture alone is the first. Returns false when it has no triangle.
    private bool LowerPolygon(PolygonRenderState polygon, float opacity, List<FrameItem> items,
                              bool allowGpuResident = false)
    {
        if (polygon.Geometry.VertexCount == 0) return false;
        ResolvedFrameTexture? first = PolygonTexture(polygon.Texture0), second = PolygonTexture(polygon.Texture1);
        PolygonTextureState firstState = polygon.Texture0, secondState = polygon.Texture1;
        if (first == null)
        {
            (first, firstState) = (second, secondState);
            second = null;
        }
        if (first is not { } texture)
        {
            items.Add(FrameItem.PolygonItem(polygon.Geometry, opacity));
            return true;
        }
        FramePolygonTexture? secondTexture = second is { } other
            ? new FramePolygonTexture(other.Image, other.AssetId, other.IsDynamic, secondState.Slot,
                                      secondState.ColorKey, other.Width, other.Height)
            : null;
        items.Add(FrameItem.PolygonItem(polygon.Geometry, opacity, texture.Image, texture.AssetId, texture.IsDynamic,
                                        firstState.Slot, firstState.ColorKey, secondTexture,
                                        texture.Width, texture.Height, texture.ContentVersion));
        return true;

        ResolvedFrameTexture? PolygonTexture(PolygonTextureState state)
        {
            if (state.Slot < 0) return null;
            if (allowGpuResident)
                return ResolveDisplaySurfaceTexture(state.Slot, state.ResourceId, state.ColorKey);
            return ResolveSurfaceTexture(state.Slot, state.ResourceId) is { } cpu
                ? new ResolvedFrameTexture(cpu.Image, cpu.Name, cpu.AssetId, cpu.IsDynamic,
                                           cpu.Image.Width, cpu.Image.Height, cpu.ContentVersion)
                : null;
        }
    }

    // A Live2D model as one textured polygon item for each mesh, in draw order (live2d design §3.4), at an opacity the
    // caller gives (a transition's progress, else 1). A mesh whose picture is missing is drawn untextured, as Direct3D
    // draws a mesh with no texture bound: its vertex colour alone.
    private int LowerLive2D(Live2DRenderState model, float opacity, List<FrameItem> items,
                            bool allowGpuResident = false)
    {
        int drawn = 0;
        int cachedAtlasCount = 0;
        try
        {
            foreach (Live2DMeshRenderState mesh in model.Meshes)
            {
                if (mesh.Geometry.VertexCount == 0) continue;
                ResolvedFrameTexture? texture = null;
                long resId = mesh.TextureResourceId;
                if (resId >= 0)
                {
                    bool found = false;
                    for (int i = 0; i < cachedAtlasCount; i++)
                    {
                        if (_live2DAtlasResIds[i] == resId)
                        {
                            texture = _live2DAtlasTextures[i];
                            found = true;
                            break;
                        }
                    }
                    if (!found)
                    {
                        texture = allowGpuResident
                            ? ResolveDisplayLive2DTexture(resId)
                            : ResolveLive2DTexture(resId) is { } cpu
                                ? new ResolvedFrameTexture(cpu.Image, cpu.Name, cpu.AssetId, cpu.IsDynamic,
                                                           cpu.Image.Width, cpu.Image.Height)
                                : null;
                        if (cachedAtlasCount < _live2DAtlasResIds.Length)
                        {
                            _live2DAtlasResIds[cachedAtlasCount] = resId;
                            _live2DAtlasTextures[cachedAtlasCount] = texture;
                            cachedAtlasCount++;
                        }
                    }
                }
                items.Add(texture is { } picture
                    ? FrameItem.PolygonItem(mesh.Geometry, opacity, picture.Image, picture.AssetId, picture.IsDynamic,
                                            picture.AssetId, -1, second: null, picture.Width, picture.Height)
                    : FrameItem.PolygonItem(mesh.Geometry, opacity));
                drawn++;
            }
        }
        finally
        {
            if (cachedAtlasCount > 0)
                System.Array.Clear(_live2DAtlasTextures, 0, cachedAtlasCount);
        }
        return drawn;
    }

    // Conservative offscreen AABB test with a 1px safety margin so bilinear/subpixel edge filtering on sprites
    // right outside [0, screenW) x [0, screenH) is never clipped. NaN coordinates evaluate all comparisons as false
    // and therefore never cull.
    private static bool IsQuadOffscreen(in Affine2D m, int width, int height, int screenW, int screenH)
    {
        if (screenW <= 0 || screenH <= 0) return false;
        double minX, maxX, minY, maxY;
        if (m.XY == 0.0 && m.YX == 0.0)
        {
            double x0 = m.TX;
            double x1 = m.XX * width + m.TX;
            if (x0 <= x1) { minX = x0; maxX = x1; } else { minX = x1; maxX = x0; }
            if (maxX <= -1.0 || minX >= screenW + 1.0) return true;
            double y0 = m.TY;
            double y1 = m.YY * height + m.TY;
            if (y0 <= y1) { minY = y0; maxY = y1; } else { minY = y1; maxY = y0; }
            return maxY <= -1.0 || minY >= screenH + 1.0;
        }
        // Row-vector convention matching Affine2D.Apply(x, y): (x*XX + y*YX + TX, x*XY + y*YY + TY).
        double x00 = m.TX;
        double x10 = m.XX * width + m.TX;
        double x01 = m.YX * height + m.TX;
        double x11 = x10 + x01 - m.TX;
        minX = System.Math.Min(System.Math.Min(x00, x10), System.Math.Min(x01, x11));
        maxX = System.Math.Max(System.Math.Max(x00, x10), System.Math.Max(x01, x11));
        if (maxX <= -1.0 || minX >= screenW + 1.0) return true;
        double y00 = m.TY;
        double y10 = m.XY * width + m.TY;
        double y01 = m.YY * height + m.TY;
        double y11 = y10 + y01 - m.TY;
        minY = System.Math.Min(System.Math.Min(y00, y10), System.Math.Min(y01, y11));
        maxY = System.Math.Max(System.Math.Max(y00, y10), System.Math.Max(y01, y11));
        return maxY <= -1.0 || minY >= screenH + 1.0;
    }

    private static Affine2D ObjectMatrix(in RenderObject item)
    {
        RenderObjectExtras? extras = item.Extras;
        Affine2D matrix = extras == null
            ? Transform2DMath.Build(item.Transform).FromLocalOrigin(item.DstX, item.DstY)
            : Transform2DMath.Build(item.Transform, extras.Rotation, extras.ScaleCycle, extras.TranslationCycle)
                .FromLocalOrigin(item.DstX, item.DstY);
        return extras?.RangeTransform is { } rangeTransform ? matrix.Then(rangeTransform) : matrix;
    }

    // A dynamic surface is cached by its slot (its pixels change by replacement); an object with no slot by its handle.
    private static FrameItem TextureItem(in RenderObject item, SurfaceTexture texture, int? rawSlot, Affine2D matrix,
                                         float opacity, BlendKind blend)
        => new(FrameItemKind.Texture, texture.Image, texture.AssetId, texture.IsDynamic, rawSlot ?? item.Handle,
               item.ColorKey, item.SrcX, item.SrcY, item.W, item.H, matrix, opacity, item.Tint, item.TintStrength,
               item.MultiplyTint, blend, TextureWidth: texture.Image.Width, TextureHeight: texture.Image.Height,
               SurfaceContentVersion: texture.ContentVersion);

    private static FrameItem TextureItem(in RenderObject item, ResolvedFrameTexture texture, int? rawSlot, Affine2D matrix,
                                         float opacity, BlendKind blend)
        => new(FrameItemKind.Texture, texture.Image, texture.AssetId, texture.IsDynamic, rawSlot ?? item.Handle,
               item.ColorKey, item.SrcX, item.SrcY, item.W, item.H, matrix, opacity, item.Tint, item.TintStrength,
               item.MultiplyTint, blend, TextureWidth: texture.Width, TextureHeight: texture.Height,
               SurfaceContentVersion: texture.ContentVersion);

    // SYS3 DirectDraw (DrawMode=0): present the primary composited surface (slot 0, falling back to the last written
    // DirectDraw display surface such as slot 3) as a single full-canvas opaque quad for both CPU and GLES 3.0 renderers.
    private void LowerDirectDrawPrimarySurface(List<FrameItem> items)
    {
        int displaySlot = 0;
        SurfaceTexture? texture = ResolveSurfaceTexture(0, 0);
        if (texture == null && _scene.DirectDrawLastWrittenSlot > 0)
        {
            displaySlot = _scene.DirectDrawLastWrittenSlot;
            texture = ResolveSurfaceTexture(displaySlot, 0);
        }
        if (texture == null)
        {
            displaySlot = 3;
            texture = ResolveSurfaceTexture(3, 0);
        }
        if (texture is not { } resolved) return;
        RgbaImage img = resolved.Image;
        if (img.Width <= 0 || img.Height <= 0) return;
        items.Add(new FrameItem(
            FrameItemKind.Texture, img, resolved.AssetId, Dynamic: true,
            DynamicKey: displaySlot, ColorKey: -1,
            SourceX: 0, SourceY: 0, Width: img.Width, Height: img.Height,
            Matrix: new Affine2D(1, 0, 0, 1, 0, 0), Opacity: 1f,
            Tint: 0xffffff, TintStrength: 0, MultiplyTint: false, Blend: BlendKind.Opaque,
            SurfaceContentVersion: resolved.ContentVersion));
    }

    private static (int X, int Y) Projected(Affine2D matrix)
    {
        var projected = matrix.Apply(0, 0);
        return ((int)System.Math.Round(projected.X), (int)System.Math.Round(projected.Y));
    }

    private static string ColorTimeline(ColorTransitionState? state)
        => state is { } c
            ? $" color=0x{c.Current:x8}->0x{c.Target:x8} colorProgress={c.Progress:0.000}"
            : "";
}
