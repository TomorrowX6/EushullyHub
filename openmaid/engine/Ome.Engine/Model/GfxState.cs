using System.Linq;

namespace Ome.Engine.Model;

/// <summary>Host-agnostic model of the AGE native gfx command-buffer (reversed in
/// docs/engine-re.md, gfx op-contract table). One registry maps an object handle to a GfxObject — the
/// native retained-gfx owner+0x408 map (EngineCtx+0x46a1c) that op 0x215 queries and the geometry get/set ops share. Each object carries a
/// slot (returned by 0x215) and three 3-vectors: V18 (set 0x217 / get 0x218, anchor), V24 (set 0x219 /
/// get 0x21a, position), V16c (set 0x1ff). The native DirectDraw workers are NOT modelled — only the data
/// the query ops read back, which is all the bytecode geometry math needs.</summary>
public sealed partial class GfxState
{
    private long _mutationGeneration;
    private long _publishedMutationGeneration;
    private static long s_snapshotPrefixVersionCounter;

    private readonly record struct DynamicSnapshotSlot(int ListIndex, long Handle, GfxObject? Obj, GfxPolygon? Polygon);

    // Scene-lifetime state: op 0x9's reset rebuilds it (engine layering spec §5.1, rule 5). The live surface-record
    // table is the boot one at construction and a cleared one after a reset.
    private sealed class Scene(int[] surfaceRecords)
    {
        public uint PreviousFrameTimeMilliseconds;
        public uint CurrentFrameTimeMilliseconds;
        public long PreviousFrameTimeMs;
        public long CurrentFrameTimeMs;
        public readonly Dictionary<int, SurfaceTransition> SurfaceTransitions = new();
        public readonly Dictionary<long, PatternedSurfaceTransition> PatternedSurfaceTransitions = new();
        public readonly Dictionary<int, MovieMaskTransition> MovieMaskTransitions = new();
        public readonly Dictionary<long, RadialBlurRangeTransition> RadialBlurTransitions = new();
        public readonly Dictionary<long, DirectionalBlurRangeTransition> DirectionalBlurTransitions = new();
        // ---- geometry/draw object store (V18/V24/draw bind, the compositor's input) ----
        // Populated lazily by the geometry SET ops and draw-texture. Op 0x215 queries this same native map and
        // returns the object's live source slot (obj+4), or -1 when the handle has not been drawn/bound yet.
        public readonly Dictionary<long, GfxObject> Objects = new();
        // Native composition is handle-ascending z order. Mutations maintain this small index so snapshots do
        // not rebuild/sort a dictionary-sized LINQ buffer, while hot handle lookup remains O(1).
        public readonly List<long> OrderedObjectHandles = new();
        // Generation-cached animation indices so 60 Hz ConsumePresentationReasons / presentation polls skip
        // scanning all Objects.Values when zero animated objects exist.
        public long AnimSummaryGeneration = -1;
        public long AnimMutationGen;
        public readonly List<GfxObject> ActiveContinuousObjects = new();
        public readonly List<GfxObject> ActiveOneShotObjects = new();
        public readonly List<GfxObject> ActiveSrcAnimObjects = new();
        // Generation-cached visible snapshot: while _mutationGeneration is unchanged (e.g. smooth 60 Hz movement
        // across dense static map geometry), only the dynamic slots are re-sampled into CachedSnapshotObjects and
        // copied out, avoiding re-evaluating thousands of static objects every frame. When mutations only touch
        // handles strictly above SnapshotPrefixMaxHandle and surface slots outside SnapshotPrefixSlotMask, the
        // static prefix [0..SnapshotStaticPrefixCount) and SnapshotPrefixVersion survive intact.
        public long SnapshotCacheGen = -1;
        public long SnapshotPrefixVersion;
        public int SnapshotStaticPrefixCount;
        public long SnapshotPrefixMaxHandle = long.MinValue;
        public long SnapshotDirtyMinHandle = long.MaxValue;
        public bool SnapshotPrefixInvalidated = true;
        public readonly ulong[] SnapshotPrefixSlotMask = new ulong[16];
        public bool SnapshotPrefixUsesOutOfRangeSlot;
        public bool SnapshotHasSrcOneShot;
        public bool SnapshotCacheCanReuse;
        public readonly List<RenderObject> CachedSnapshotObjects = new();
        public readonly List<DynamicSnapshotSlot> CachedDynamicSlots = new();
        // AGE 4.38D's polygon objects: a second map keyed by the same handles (native owner +0x42c), with its own
        // ascending index. The frame walk merges the two (GfxState.Polygons.cs).
        public readonly Dictionary<long, GfxPolygon> Polygons = new();
        public readonly List<long> OrderedPolygonHandles = new();
        // AGE 4.43B's models: a third map keyed by the same handles (native owner +0x43c; GfxState.Models.cs).
        public readonly Dictionary<long, GfxModel> Models = new();
        // AGE 4.60B's Live2D models: a fourth map keyed by the same handles (native owner +0x44c; GfxState.Live2D.cs).
        // It holds a few records, so a snapshot sorts its handles (GfxState.OrderedLive2DHandles).
        public readonly Dictionary<long, GfxModel> Live2DModels = new();
        // Ops 0x229-0x22e address one embedded gfx-object record outside the ordinary object map. Its sampled
        // matrix is post-multiplied onto only the selected handle range during native composition. FIELD uses
        // this as its map camera while the surrounding dungeon UI remains screen-fixed.
        public long RangeTransformFirst;
        public long RangeTransformCount;
        public GfxObject RangeTransform = new();
        public long CurrentObject;
        public int CurrentRenderTargetSlot = -1;
        // Native surface record +0x08. Ordinary create/load/release workers leave this bit unchanged;
        // the numbered-save restore loop consults it to decide which asset-backed surfaces to reopen.
        public readonly HashSet<int> ReloadableSurfaces = new();
        // A separate entry models the native CMovieToTexture object attached to a surface. A null value means
        // the movie object exists but its host decoder supplied no usable IMediaPosition stop time.
        public readonly Dictionary<int, long?> MovieStopTimesMs = new();
        public readonly int[] SurfaceRecords = surfaceRecords;
        public readonly int[] SurfaceRecordSnapshot = NewSurfaceRecordTable();
        // EngineCtx+0x14e08 (SYS4433 +0x14e04), op 0x80's: the reset's text_manager_initialize sets it to 1.
        // Ops 0x13a and 0x2da's records. The reset zeroes all ten.
        public readonly NumericGlyphStyle[] NumericGlyphStyles = new NumericGlyphStyle[NumericGlyphStyleCount];
    }

    /// <summary>Native's numeric glyph styles (ops 0x13a, 0x2da and 0x23b; EngineCtx+0x55180, ten records). Native's
    /// test admits style 10, which lands in the return-stack table after them; the interpreter halts there.</summary>
    public const int NumericGlyphStyleCount = 10;

    private Scene _scene = new(NewBootSurfaceRecordTable());

    /// <summary>Process-owned solid display background selected by opcode 0x25a (0xRRGGBB).</summary>
    public long DisplayBackgroundColor { get; private set; }

    public void SetDisplayBackgroundColor(long packedRgb)
    {
        DisplayBackgroundColor = packedRgb & 0x00ff_ffff;
        DisplayBackgroundPicture = null;
        MarkRetainedMutation();
    }

    /// <summary>The picture op 0x25b selects for the display background (its packed resource id), null while it is a
    /// color (op 0x25a). Native draws it as the frame around the game in full screen, scaled to the device, and loads
    /// it only there (ctx+0xa3f64, the windowed flag, 0); in a window the color surface stays as it was. The port draws
    /// no such frame (docs/backlog.md), so the picture changes nothing it shows.</summary>
    public long? DisplayBackgroundPicture { get; private set; }

    public void SetDisplayBackgroundPicture(long packedId) => DisplayBackgroundPicture = packedId;

    /// <summary>Monotonically incremented whenever retained graphics state mutates.</summary>
    public long MutationGeneration => _mutationGeneration;

    private void MarkRetainedMutation()
    {
        _mutationGeneration++;
        _scene.AnimMutationGen++;
        _scene.SnapshotPrefixInvalidated = true;
        _scene.SnapshotDirtyMinHandle = long.MinValue;
    }

    private void MarkFrameDirtyOnly()
    {
        _mutationGeneration++;
    }

    private void MarkHandleMutation(long handle, bool animFlagsMayChange = true)
    {
        _mutationGeneration++;
        if (animFlagsMayChange)
            _scene.AnimMutationGen++;
        if (handle < _scene.SnapshotDirtyMinHandle)
            _scene.SnapshotDirtyMinHandle = handle;
        if (!_scene.SnapshotPrefixInvalidated && handle <= _scene.SnapshotPrefixMaxHandle)
            _scene.SnapshotPrefixInvalidated = true;
    }

    private void MarkSurfaceSlotMutation(int slot)
    {
        _mutationGeneration++;
        if (_scene.SnapshotPrefixInvalidated) return;
        bool hitsPrefix = (uint)slot < 1024u
            ? (_scene.SnapshotPrefixSlotMask[slot >> 6] & (1UL << (slot & 63))) != 0
            : _scene.SnapshotPrefixUsesOutOfRangeSlot;
        if (hitsPrefix)
        {
            _scene.SnapshotPrefixInvalidated = true;
            _scene.SnapshotDirtyMinHandle = long.MinValue;
            return;
        }
        long tailStart = _scene.SnapshotPrefixMaxHandle == long.MaxValue
            ? long.MaxValue
            : _scene.SnapshotPrefixMaxHandle + 1;
        if (tailStart < _scene.SnapshotDirtyMinHandle)
            _scene.SnapshotDirtyMinHandle = tailStart;
    }

    private void MarkSurfaceSlotRangeMutation(int firstSlot, long endExclusive)
    {
        _mutationGeneration++;
        if (_scene.SnapshotPrefixInvalidated) return;
        bool hitsPrefix = false;
        if (firstSlot < 1024 && endExclusive > 0)
        {
            int lo = System.Math.Max(0, firstSlot);
            int hi = (int)System.Math.Min(1024L, endExclusive);
            for (int s = lo; s < hi; s++)
            {
                if ((_scene.SnapshotPrefixSlotMask[s >> 6] & (1UL << (s & 63))) != 0)
                {
                    hitsPrefix = true;
                    break;
                }
            }
        }
        if (!hitsPrefix && _scene.SnapshotPrefixUsesOutOfRangeSlot && (firstSlot < 0 || endExclusive > 1024))
            hitsPrefix = true;
        if (hitsPrefix)
        {
            _scene.SnapshotPrefixInvalidated = true;
            _scene.SnapshotDirtyMinHandle = long.MinValue;
            return;
        }
        long tailStart = _scene.SnapshotPrefixMaxHandle == long.MaxValue
            ? long.MaxValue
            : _scene.SnapshotPrefixMaxHandle + 1;
        if (tailStart < _scene.SnapshotDirtyMinHandle)
            _scene.SnapshotDirtyMinHandle = tailStart;
    }

    /// <summary>Native scene_context_init_reset ownership boundary used by opcode 0x9: discard retained objects,
    /// command/query state, both surface-record tables, movie objects, transitions, render-target selection and the
    /// scene animation clock. The surfaces themselves stay: native releases them only when set:AutoFreeTex asks, which
    /// the VM decides (docs/engine-re.md, "AutoFreeTex"). VM globals and decoded host assets are outside this
    /// model.</summary>
    public void ResetSceneContext()
    {
        // gfx_surface_record_tables_init: both tables zeroed, then resource id -1 in every record (record +0x08 with
        // them); every ctx+0x52bd4 movie object is deleted.
        _scene = new(NewSurfaceRecordTable());
        ClearAnimationServiceForObjectClear();
        MarkRetainedMutation();
    }

    /// <summary>
    /// The state a numbered save writes, with each of <paramref name="sourceText"/>'s object ranges holding the glyphs
    /// the source-language run would have bound (localization spec §8) in place of the drawn ones. A range with no drawn
    /// object stays empty, as the layout's objects are released. A source glyph keeps the drawn object at its handle
    /// with the glyph's bind applied (gfx_object_bind_draw), or binds a new object.
    /// </summary>
    public GfxPersistenceSnapshot CapturePersistenceSnapshot(IReadOnlyList<AdvTextSourceObjects>? sourceText)
    {
        GfxPersistenceSnapshot snapshot = CapturePersistenceSnapshot();
        if (sourceText is not { Count: > 0 }) return snapshot;
        var objects = snapshot.Objects.ToDictionary(item => item.Handle, item => item.Object);
        foreach (AdvTextSourceObjects layout in sourceText)
        {
            if (layout.Capacity <= 0) continue;
            long endHandle = layout.FirstHandle > long.MaxValue - layout.Capacity
                ? long.MaxValue
                : layout.FirstHandle + layout.Capacity;
            var drawn = new Dictionary<long, GfxObject>();
            if (layout.Capacity <= (long)objects.Count * 2L)
            {
                for (long handle = layout.FirstHandle; handle < endHandle; handle++)
                    if (objects.Remove(handle, out GfxObject? existing)) drawn[handle] = existing;
            }
            else
            {
                var matched = new List<long>();
                foreach (long handle in objects.Keys)
                    if (handle >= layout.FirstHandle && handle < endHandle)
                        matched.Add(handle);
                foreach (long handle in matched)
                    if (objects.Remove(handle, out GfxObject? existing)) drawn[handle] = existing;
            }
            if (drawn.Count == 0) continue;
            for (int index = 0; index < layout.Glyphs.Count; index++)
            {
                AdvRetainedGlyphPlacement placement = layout.Glyphs[index];
                AdvRetainedGlyphRecord cell = placement.Record;
                if (cell.Width <= 0 || cell.Height <= 0) continue;
                long handle = layout.FirstHandle + index;
                GfxObject bound = drawn.GetValueOrDefault(handle) ?? new GfxObject();
                bound.SourceSlot = layout.SurfaceSlot;
                bound.SrcRect = placement.SourceRect;
                bound.SrcCollapsed = false;
                bound.V24 = (placement.ObjectPosition.X, placement.ObjectPosition.Y, 0);
                bound.Visible = true;
                bound.PostBindStaticColorBlend = false;
                objects[handle] = bound;
            }
            if (layout.Pending is { } pending)
            {
                // Op 0x20a's pending record, past the last source glyph: empty, as it is bound.
                long handle = layout.FirstHandle + layout.Glyphs.Count;
                GfxObject bound = drawn.GetValueOrDefault(handle) ?? new GfxObject();
                bound.SourceSlot = layout.SurfaceSlot;
                bound.SrcRect = pending.SourceRect;
                bound.SrcCollapsed = false;
                bound.V24 = (pending.ObjectPosition.X, pending.ObjectPosition.Y, 0);
                bound.Visible = true;
                bound.PostBindStaticColorBlend = false;
                objects[handle] = bound;
            }
        }
        return snapshot with
        {
            Objects = objects.OrderBy(item => item.Key).Select(item => (item.Key, item.Value)).ToArray(),
        };
    }

    public GfxPersistenceSnapshot CapturePersistenceSnapshot()
    {
        var surfaces = _surfaces.Keys
            .Concat(_scene.ReloadableSurfaces)
            .Distinct()
            .Select(slot =>
            {
                bool active = _surfaces.TryGetValue(slot, out var value);
                return new GfxSurfacePersistenceState(
                    slot, active ? value.ResId : -1, active ? value.ColorKey : 0,
                    active && _createdSurfaces.Contains(slot),
                    _scene.ReloadableSurfaces.Contains(slot));
            })
            .OrderBy(item => item.Slot)
            .ToArray();
        var objects = _scene.OrderedObjectHandles
            .Select(handle => (handle, CloneState(_scene.Objects[handle])))
            .ToArray();
        return new GfxPersistenceSnapshot(
            surfaces, objects, _scene.RangeTransformFirst, _scene.RangeTransformCount,
            CloneState(_scene.RangeTransform));
    }

    public void RestorePersistenceSnapshot(GfxPersistenceSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _surfaces.Clear();
        _createdSurfaces.Clear();
        _externalLoadedSurfaces.Clear();
        _scene.ReloadableSurfaces.Clear();
        foreach (GfxSurfacePersistenceState surface in snapshot.Surfaces)
        {
            if (surface.ResourceId >= 0 || surface.Created)
                _surfaces[surface.Slot] = (surface.ResourceId, surface.ColorKey);
            if (surface.Created) _createdSurfaces.Add(surface.Slot);
            if (surface.ReloadOnRestore) _scene.ReloadableSurfaces.Add(surface.Slot);
        }
        _scene.Objects.Clear();
        _scene.OrderedObjectHandles.Clear();
        foreach (var (handle, state) in snapshot.Objects)
        {
            _scene.Objects[handle] = CloneState(state);
            _scene.OrderedObjectHandles.Add(handle);
        }
        _scene.OrderedObjectHandles.Sort();
        _scene.RangeTransformFirst = snapshot.RangeFirst;
        _scene.RangeTransformCount = snapshot.RangeCount;
        _scene.RangeTransform = CloneState(snapshot.RangeTransform);
        MarkRetainedMutation();
    }

}
