using Ome.Engine.Devices;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Moc;
using Ome.Engine.Natives;
using Ome.Engine.Sys4;
using Xunit;
using static GraphicsTestSupport;

namespace Ome.Engine.Tests;

// A Live2D record through the frame lowering (live2d design §3.4, Natives/Graphics.Frame.cs): one polygon item for each
// mesh drawn, in the walk's place among the polygons and the objects, and in a published range. The screen is the
// model's 64-pixel canvas, so a model point is a screen pixel (plus the half pixel).
public sealed class Live2DLoweringTests
{
    private const long Handle = 10;
    private static readonly float[] Uvs = [0f, 0f, 1f, 0f, 0f, 1f];

    // Two one-triangle meshes of the part PARTS: A (draw order 600) covers the canvas's top left, B (400) a corner
    // beside it.
    internal static MocModel TwoMeshes()
    {
        var w = new MocTestWriter();
        return MocReader.Read(w.File(m => m.Model(() => m.Array(), () => m.Array(() => m.Part("PARTS", false, true,
            () => m.Array(),
            () => m.Array(
                () => m.Mesh("A", "DST_BASE", () => m.Pivots(), 600, [600], [1f], texture: 0, pointCount: 3,
                             indices: [0, 1, 2], points: [[0, 0, 40, 0, 0, 40]], uvs: Uvs),
                () => m.Mesh("B", "DST_BASE", () => m.Pivots(), 400, [400], [1f], texture: 0, pointCount: 3,
                             indices: [0, 1, 2], points: [[50, 50, 60, 50, 50, 60]], uvs: Uvs)))), 64, 64)));
    }

    private static (Graphics Graphics, FrameClock Clock) WithModel()
    {
        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(64, 64));
        graphics.State.LoadLive2DModel(0, 0x1234, TwoMeshes());
        // A texture the port cannot resolve (no catalog): its meshes are drawn untextured.
        graphics.State.LoadLive2DTexture(0, 0, 0x99);
        graphics.State.SetLive2DModelSlot(Handle, 0);
        return (graphics, clock);
    }

    [Fact]
    public void AModelLowersToAnUntexturedPolygonItemForEachMeshInDrawOrder()
    {
        var (graphics, clock) = WithModel();

        FrameDescription frame = graphics.LowerFrame(clock.NowMs);

        // Consecutive meshes sharing (TextureResourceId, Blend) coalesce into a single polygon batch in draw order.
        FrameItem batched = Assert.Single(frame.Items);
        Assert.Equal(FrameItemKind.Polygon, batched.Kind);
        Assert.Null(batched.Pixels);
        Assert.Equal(6, batched.Polygon!.Vertices.Length);
        // B first (draw order 400), then A (draw order 600), white at each mesh's opacity.
        Assert.Equal(50.5f, batched.Polygon.Vertices[0].X);
        Assert.Equal(0.5f, batched.Polygon.Vertices[3].X);
        Assert.All(batched.Polygon.Vertices, v => Assert.Equal(0xffffffffu, v.Argb));
    }

    [Fact]
    public void ATexturesColourAndAPartsOpacityColourTheMeshesVertices()
    {
        // TEXTUREFACTOR (live2d_DrawParam_D3D_drawTexture_buffered@0x4c1ea0): the texture's colour (op 0x34f) times 255
        // truncated in RGB, and the opacity, the part's (op 0x351) times the mesh's, times 255 truncated in alpha.
        var (graphics, clock) = WithModel();
        Assert.True(graphics.State.SetLive2DTextureColor(0, 0x80 / 255f, 0x40 / 255f, 1f));
        Assert.True(graphics.State.SetLive2DPartOpacity(0, "PARTS", 0x80 / 255f));

        FrameDescription frame = graphics.LowerFrame(clock.NowMs);

        Assert.All(frame.Items, item => Assert.All(item.Polygon!.Vertices, v => Assert.Equal(0x808040ffu, v.Argb)));
    }

    [Fact]
    public void AtOneHandleTheRecordDrawsBeforeThePolygonBeforeTheObject()
    {
        var (graphics, clock) = WithModel();
        GfxState gfx = graphics.State;
        graphics.CreateSurface(2, 4, 4);
        graphics.PublishSurfacePixels(2, Image(4, 4, (_, _) => [200, 100, 50, 255]));
        gfx.BindDraw(Handle, 2, 0, 0, 4, 4, 0, 0);
        gfx.CreatePolygon(Handle,
        [
            new(0, 0, 0, 0xff000000, 0, 0), new(4, 0, 0, 0xff000000, 1, 0),
            new(0, 4, 0, 0xff000000, 0, 1), new(4, 4, 0, 0xff000000, 1, 1),
        ], 0);

        FrameDescription frame = graphics.LowerFrame(clock.NowMs);

        // gfx_render_frame's walk (0x4b06d0): the Live2D record's coalesced same-texture batch (6 verts),
        // the polygon (a strip of four, two triangles = 6 verts), then the object.
        Assert.Equal([FrameItemKind.Polygon, FrameItemKind.Polygon, FrameItemKind.Texture],
                     frame.Items.Select(item => item.Kind));
        Assert.Equal([6, 6], frame.Items.Take(2).Select(item => item.Polygon!.Vertices.Length));
    }

    [Fact]
    public void BatchingPreservesStrictZOrderAcrossTextureAndBlendBarriersAndCachesByPoseGeneration()
    {
        // Four meshes in draw order 100, 200, 300, 400:
        // M1 (tex 0, Normal) + M2 (tex 0, Normal) -> coalesce into batch 0 (6 verts)
        // M3 (tex 1, Normal) -> barrier: batch 1 (3 verts)
        // M4 (tex 0, Normal) -> must NOT merge with batch 0 across M3: batch 2 (3 verts)
        // M5 (tex 0, Additive) -> barrier: batch 3 (3 verts)
        // M6 (tex 0, Normal, opacity 0) -> zero-alpha skipped
        var w = new MocTestWriter();
        MocModel model = MocReader.Read(w.File(m => m.Model(
            () => m.Array(() => m.ParamDef("PARAM_A", 0, 1, 0)),
            () => m.Array(() => m.Part("PARTS", false, true, () => m.Array(), () => m.Array(
                () => m.Mesh("M1", "DST_BASE", () => m.Pivots(("PARAM_A", [0f, 1f])), 100, [100, 100], [1f, 1f],
                             texture: 0, pointCount: 3, indices: [0, 1, 2],
                             points: [[1, 0, 11, 0, 1, 10], [2, 0, 12, 0, 2, 10]], uvs: Uvs, option: 0x20),
                () => m.Mesh("M2", "DST_BASE", () => m.Pivots(), 200, [200], [0.5f],
                             texture: 0, pointCount: 3, indices: [0, 1, 2],
                             points: [[10, 0, 20, 0, 10, 10]], uvs: Uvs, option: 0x20),
                () => m.Mesh("M3", "DST_BASE", () => m.Pivots(), 300, [300], [1f],
                             texture: 1, pointCount: 3, indices: [0, 1, 2],
                             points: [[20, 0, 30, 0, 20, 10]], uvs: Uvs, option: 0x20),
                () => m.Mesh("M4", "DST_BASE", () => m.Pivots(), 400, [400], [1f],
                             texture: 0, pointCount: 3, indices: [0, 1, 2],
                             points: [[30, 0, 40, 0, 30, 10]], uvs: Uvs, option: 0x20),
                () => m.Mesh("M5", "DST_BASE", () => m.Pivots(), 500, [500], [1f],
                             texture: 0, pointCount: 3, indices: [0, 1, 2],
                             points: [[40, 0, 50, 0, 40, 10]], uvs: Uvs, option: 0x22),
                () => m.Mesh("M6", "DST_BASE", () => m.Pivots(), 600, [600], [0.001f],
                             texture: 0, pointCount: 3, indices: [0, 1, 2],
                             points: [[50, 0, 60, 0, 50, 10]], uvs: Uvs, option: 0x20)))),
            64, 64)));

        var gfx = new GfxState { Live2DScreen = (64, 64) };
        gfx.LoadLive2DModel(0, 0x1234, model);
        gfx.LoadLive2DTexture(0, 0, 0x100);
        gfx.LoadLive2DTexture(0, 1, 0x200);
        gfx.SetLive2DModelSlot(Handle, 0);

        Live2DRenderState first = Assert.Single(gfx.SnapshotVisibleObjects(0)).Live2D!;
        Assert.Equal(4, first.Meshes.Count);
        Assert.Equal((0x100L, FramePolygonBlend.Alpha, 6), (first.Meshes[0].TextureResourceId, first.Meshes[0].Geometry.Blend, first.Meshes[0].Geometry.Vertices.Length));
        Assert.Equal((0x200L, FramePolygonBlend.Alpha, 3), (first.Meshes[1].TextureResourceId, first.Meshes[1].Geometry.Blend, first.Meshes[1].Geometry.Vertices.Length));
        Assert.Equal((0x100L, FramePolygonBlend.Alpha, 3), (first.Meshes[2].TextureResourceId, first.Meshes[2].Geometry.Blend, first.Meshes[2].Geometry.Vertices.Length));
        Assert.Equal((0x100L, FramePolygonBlend.Additive, 3), (first.Meshes[3].TextureResourceId, first.Meshes[3].Geometry.Blend, first.Meshes[3].Geometry.Vertices.Length));
        // Z-order inside batch 0: M1 (1.5f) followed by M2 (10.5f) with distinct per-vertex alpha!
        Assert.Equal(1.5f, first.Meshes[0].Geometry.Vertices[0].X);
        Assert.Equal(0xffffffffu, first.Meshes[0].Geometry.Vertices[0].Argb);
        Assert.Equal(10.5f, first.Meshes[0].Geometry.Vertices[3].X);
        Assert.Equal(0x7fffffffu, first.Meshes[0].Geometry.Vertices[3].Argb);

        // Unchanged second snapshot must reuse the exact cached Live2DMeshRenderState[] with zero rebuild!
        Live2DRenderState second = Assert.Single(gfx.SnapshotVisibleObjects(16)).Live2D!;
        Assert.Same(first.Meshes, second.Meshes);

        // Changing a parameter bumps PoseGeneration and rebuilds geometry.
        MocPose pose = gfx.TryGetLive2DSlot(0)!.Pose!;
        long genBefore = pose.PoseGeneration;
        pose.Parameters.Set(0, 1f);
        Live2DRenderState third = Assert.Single(gfx.SnapshotVisibleObjects(32)).Live2D!;
        Assert.Equal(genBefore + 1, pose.PoseGeneration);
        Assert.NotSame(first.Meshes, third.Meshes);
        Assert.Equal(2.5f, third.Meshes[0].Geometry.Vertices[0].X);

        // Changing world transform invalidates the lowered cache even when PoseGeneration is unchanged.
        gfx.SetLive2DModelTranslation(Handle, 10f, 0f, 0f);
        Live2DRenderState fourth = Assert.Single(gfx.SnapshotVisibleObjects(48)).Live2D!;
        Assert.Equal(genBefore + 1, pose.PoseGeneration);
        Assert.NotSame(third.Meshes, fourth.Meshes);
        Assert.Equal(12.5f, fourth.Meshes[0].Geometry.Vertices[0].X);
    }

    [Fact]
    public void APublishedRangeDrawsTheModelsInIt()
    {
        // gfx_present_object_range@0x4b4460 walks the Live2D map with the objects.
        var (graphics, _) = WithModel();
        var destination = new RgbaImage(64, 64, new byte[64 * 64 * 4]);

        int rendered = graphics.DrawObjectRange(destination, graphics.State.SnapshotVisibleObjects(0), Handle, 1);

        Assert.Equal(1, rendered);
        Assert.Equal([255, 255, 255, 255], destination.Pixels.AsSpan((5 * 64 + 5) * 4, 4).ToArray());
        Assert.Equal([0, 0, 0, 0], destination.Pixels.AsSpan((45 * 64 + 45) * 4, 4).ToArray());
    }
}
