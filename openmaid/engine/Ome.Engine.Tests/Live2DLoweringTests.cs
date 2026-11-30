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

        Assert.Equal([FrameItemKind.Polygon, FrameItemKind.Polygon], frame.Items.Select(item => item.Kind));
        Assert.All(frame.Items, item => Assert.Null(item.Pixels));
        // B first, by its lower draw order; each item one mesh's triangle, white at the mesh's opacity.
        Assert.Equal(50.5f, frame.Items[0].Polygon!.Vertices[0].X);
        Assert.Equal(0.5f, frame.Items[1].Polygon!.Vertices[0].X);
        Assert.All(frame.Items, item => Assert.All(item.Polygon!.Vertices, v => Assert.Equal(0xffffffffu, v.Argb)));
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

        // gfx_render_frame's walk (0x4b06d0): the Live2D record's two meshes, the polygon (a strip of four, two
        // triangles), then the object.
        Assert.Equal([FrameItemKind.Polygon, FrameItemKind.Polygon, FrameItemKind.Polygon, FrameItemKind.Texture],
                     frame.Items.Select(item => item.Kind));
        Assert.Equal([3, 3, 6], frame.Items.Take(3).Select(item => item.Polygon!.Vertices.Length));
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
