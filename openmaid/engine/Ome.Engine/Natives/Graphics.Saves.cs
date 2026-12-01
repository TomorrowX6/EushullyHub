using Ome.Engine.Model;
using Ome.Engine.Persistence;

namespace Ome.Engine.Natives;

/// <summary>The graphics records of a numbered save (spec §5.1, rule 6): the surface records, the retained objects and
/// the range transform. The save native decides when they are written and read.</summary>
public sealed partial class Graphics
{
    /// <summary>The graphics records, encoded in the profile's record size. Presented text's glyphs are saved as the
    /// source text's (<paramref name="sourceText"/>, localization spec §8).</summary>
    public NativeNumberedSaveState WriteSaveRecords(NativeNumberedSaveState state, int recordSize,
                                                    IReadOnlyList<AdvTextSourceObjects> sourceText)
    {
        var gfx = NativeGfxPersistenceCodec.Capture(State, recordSize, sourceText);
        return state with
        {
            SurfaceRecords = gfx.SurfaceRecords,
            GfxObjects = gfx.Objects,
            RangeTransformFirst = gfx.RangeFirst,
            RangeTransformCount = gfx.RangeCount,
            RangeTransformRecord = gfx.RangeRecord,
            GraphicsRecordSize = recordSize,
        };
    }

    /// <summary>
    /// A numbered load's graphics records, decoded beforehand so a damaged record fails the load before anything
    /// changes. save_data_deserialize_and_begin_restore: with <paramref name="releaseAllSurfaces"/> ((CreateObject &amp;
    /// 2) &amp;&amp; (AutoFreeTex &amp; 2)) the release worker runs over every slot first (docs/engine-re.md,
    /// "AutoFreeTex"). The restore loop reopens each flagged record through gfx_surface_load_asset, which also rewrites
    /// that slot's live record; the rest of the live and snapshot tables are not replaced by the load. After the
    /// release AGE 4.38D clears its polygon map with <paramref name="clearPolygons"/> (CreateObject &amp; 2): a save
    /// holds no polygon, so a load leaves none. AGE 4.60B also clears its Live2D map and releases the ten Live2D slots
    /// there (save_data_deserialize_and_begin_restore@0x410160, at 0x41023b to 0x410260), which a save holds none of
    /// either; in older builds both are empty.
    /// </summary>
    public void ReadSaveRecords(GfxPersistenceSnapshot snapshot, bool releaseAllSurfaces, bool clearPolygons = false)
    {
        if (releaseAllSurfaces)
        {
            ReleaseSurfaceRange(0, 1000);
            // Also release any Late-SYS4 D2D internal pool surfaces (>= 2048) so they never leak across loads.
            foreach (int slot in LiveSurfaceSlots())
                if (slot >= 2048) ReleaseSurface(slot);
        }
        if (clearPolygons)
        {
            State.ClearPolygons();
            State.ClearLive2DModels();
            State.ReleaseLive2DSlots();
        }
        var restoredSurfaces = State.CapturePersistenceSnapshot().Surfaces
            .ToDictionary(item => item.Slot);
        // Visible restored retained objects whose saved surface record holds an asset resource id (for example,
        // soukai1 4.13C SC0100@0x1052..0x10ec where op 0x203 creates an unbound object before op 0x215 returns slot 0,
        // loading EV019A.AGF into slot 0 which op 0x258 never flagged ReloadOnRestore): on cold boot slot 0 holds
        // SYSTEM4's blank kind-2 render target, so failing to reload it renders the background CG solid black.
        var visibleObjectSlots = new HashSet<int>();
        foreach (var (_, obj) in snapshot.Objects)
            if (obj.Visible && obj.SourceSlot >= 0) visibleObjectSlots.Add(obj.SourceSlot);

        var surfacesToReload = new List<GfxSurfacePersistenceState>();
        foreach (GfxSurfacePersistenceState surface in snapshot.Surfaces)
        {
            if (surface.ResourceId < 0) continue;
            bool shouldReload = surface.ReloadOnRestore;
            if (!shouldReload && visibleObjectSlots.Contains(surface.Slot))
            {
                bool liveMatches = restoredSurfaces.TryGetValue(surface.Slot, out var live)
                    && !live.Created
                    && live.ResourceId == surface.ResourceId;
                if (!liveMatches) shouldReload = true;
            }
            if (!shouldReload) continue;
            restoredSurfaces[surface.Slot] = surface;
            surfacesToReload.Add(surface);
        }
        State.RestorePersistenceSnapshot(snapshot with
        {
            Surfaces = restoredSurfaces.Values.OrderBy(item => item.Slot).ToArray(),
        });
        foreach (GfxSurfacePersistenceState surface in surfacesToReload)
            ReloadSurface(surface.Slot, surface.ResourceId, surface.ColorKey);
    }
}
