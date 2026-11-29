using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Sys4;
using Ome.Engine.Text;

public class ImmediateSurfaceTextRendererTests
{
    private sealed class RecordingRasterizer : IGlyphMaskRasterizer
    {
        public List<GlyphRasterRequest> Requests { get; } = new();

        public GlyphMask Rasterize(GlyphRasterRequest request)
        {
            Requests.Add(request);
            return new GlyphMask(
                width: 1, height: 1, stride: 1,
                originX: 0, originY: request.PixelHeight,
                cellAdvanceX: request.Cp932Code <= 0x7f ? 2 : 4,
                cellAdvanceY: 0,
                cellWidth: request.Cp932Code <= 0x7f ? 2 : 4,
                cellHeight: request.PixelHeight,
                coverage: [16]);
        }
    }

    [Fact]
    public void ImmediateStringBuildsExactCp932RequestsAndAdvancesFromGdiMetrics()
    {
        var rasterizer = new RecordingRasterizer();
        var renderer = new ImmediateSurfaceTextRenderer(rasterizer);
        var destination = Image(16, 8);
        AdvTextStyle style = Style() with
        {
            PrimaryFontSize = 5,
            Bold = true,
            FontFace = "ＭＳ ゴシック",
        };

        ImmediateSurfaceTextResult result =
            renderer.Render(destination, 1, 2, "Aあ", style);

        Assert.Equal(new ImmediateSurfaceTextResult(2, 7, 2) { Ink = new TextExtent(1, 7) }, result);
        Assert.Collection(rasterizer.Requests,
            ascii => Assert.Equal(
                ("ＭＳ ゴシック", 4, -2, 700, 0x41, (ushort)0x41),
                RequestIdentity(ascii)),
            japanese => Assert.Equal(
                ("ＭＳ ゴシック", 4, -2, 700, 0x3042, (ushort)0x82a0),
                RequestIdentity(japanese)));
        Assert.Equal((255, 255, 255, 255), Pixel(destination, 1, 2));
        Assert.Equal((255, 255, 255, 255), Pixel(destination, 3, 2));
    }

    /// <summary>GDI's synthetic bold: every cell one pixel wider than the font's half or full width.</summary>
    private sealed class BoldCellRasterizer : IGlyphMaskRasterizer
    {
        public List<GlyphRasterRequest> Requests { get; } = new();

        public GlyphMask Rasterize(GlyphRasterRequest request)
        {
            Requests.Add(request);
            int cell = (request.Cp932Code <= 0xff ? request.PixelHeight / 2 : request.PixelHeight) + 1;
            return new GlyphMask(
                width: 1, height: 1, stride: 1,
                originX: 0, originY: request.PixelHeight,
                cellAdvanceX: cell, cellAdvanceY: 0, cellWidth: cell, cellHeight: request.PixelHeight,
                coverage: [16]);
        }
    }

    [Fact]
    public void ABlankMovesThePenByTheFontsHalfWidthNotByItsCell()
    {
        // Verita's BUNKI indents a choice with 0x8140 in bold 20 px Mincho (SC2010@0xeb1): the raster workers skip a
        // blank and move by -lfWidth, twice for 0x8140, so the bold cell's extra pixel is not taken.
        var rasterizer = new BoldCellRasterizer();
        var renderer = new ImmediateSurfaceTextRenderer(rasterizer);
        AdvTextStyle style = Style() with { PrimaryFontSize = 20, Bold = true, FontFace = "ＭＳ 明朝" };

        ImmediateSurfaceTextResult wide = renderer.Render(Image(64, 24), 0, 0, "\u3000あ", style);
        ImmediateSurfaceTextResult narrow = renderer.Render(Image(64, 24), 0, 0, " A\u0001B", style);

        Assert.Equal(20 + 21, wide.CursorX);
        Assert.Equal(new TextExtent(20, 41), wide.Ink);
        Assert.Equal(10 + 11 + 10 + 11, narrow.CursorX);
        Assert.Equal(new TextExtent(10, 42), narrow.Ink);
        Assert.DoesNotContain(rasterizer.Requests, request => request.Cp932Code is 0x20 or 0x01 or 0x8140);
    }

    [Fact]
    public void UnsupportedCp932CharacterFailsBeforeRasterizationOrPixelMutation()
    {
        var rasterizer = new RecordingRasterizer();
        var renderer = new ImmediateSurfaceTextRenderer(rasterizer);
        var destination = Image(8, 8);

        Assert.Throws<ArgumentException>(
            () => renderer.Render(destination, 0, 0, "A😀", Style()));

        Assert.Empty(rasterizer.Requests);
        Assert.All(destination.Pixels, value => Assert.Equal(0, value));
    }

    [Fact]
    public void PortableRequestsPreserveUnicodeOutsideCp932()
    {
        IReadOnlyList<GlyphRasterRequest> requests =
            ImmediateSurfaceTextRenderer.CreateRequests(
                "A😀",
                Style(),
                GlyphRasterPolicy.PortableUnicode);

        Assert.Collection(
            requests,
            request =>
            {
                Assert.Equal(GlyphRasterPolicy.PortableUnicode, request.Policy);
                Assert.Equal((ushort)0x41, request.Cp932Code);
            },
            request =>
            {
                Assert.Equal(GlyphRasterPolicy.PortableUnicode, request.Policy);
                Assert.Equal(0x1f600, request.UnicodeScalar);
                Assert.Null(request.Cp932Code);
            });
    }

    [Theory]
    [InlineData(FontSizeRule.Adjusted, 24, 24)]
    [InlineData(FontSizeRule.Adjusted, 25, 24)]
    [InlineData(FontSizeRule.Adjusted, 32, 31)]
    [InlineData(FontSizeRule.Adjusted, 33, 31)]
    [InlineData(FontSizeRule.AsWritten, 25, 25)]
    [InlineData(FontSizeRule.AsWritten, 32, 32)]
    [InlineData(FontSizeRule.AsWritten, 33, 33)]
    [InlineData(FontSizeRule.AsWritten, 0, 24)]
    public void NativeFontHeightMatchesDecodedLogfontRebuildRules(FontSizeRule rule, int requested, int expected)
        => Assert.Equal(expected, rule.PixelHeight(requested));

    /// <summary>4.24J's text_set_primary_font_size@0x415bd0 stores the width before it adjusts the height, so 32
    /// creates -31 by -16; 4.33G and later create -32 by -16 (神のラプソディ's ＭＳ 明朝, captured from native 4.46E).</summary>
    [Theory]
    [InlineData(FontSizeRule.Adjusted, 32, 31, -16)]
    [InlineData(FontSizeRule.Adjusted, 33, 31, -16)]
    [InlineData(FontSizeRule.Adjusted, 25, 24, -12)]
    [InlineData(FontSizeRule.AsWritten, 32, 32, -16)]
    [InlineData(FontSizeRule.AsWritten, 33, 33, -16)]
    public void ARequestKeepsTheWidthOfTheSizeAsWritten(FontSizeRule rule, int size, int height, int width)
    {
        GlyphRasterRequest request = Assert.Single(ImmediateSurfaceTextRenderer.CreateRequests(
            "姫", AdvTextStyle.Default with { PrimaryFontSize = size }, fontSizes: rule));
        Assert.Equal((height, width), (request.PixelHeight, request.RequestedWidth));
    }

    [Fact]
    public void RasterizedTextPixelsObeyRetainedOrderAlphaTintTransformAndSourceClip()
    {
        var renderer = new ImmediateSurfaceTextRenderer(new RecordingRasterizer());
        var textSurface = Image(8, 8);
        renderer.Render(textSurface, 1, 1, "AA", Style());

        var graphics = Graphics.Headless();
        GfxState gfx = graphics.State;
        graphics.CreateSurface(2, 8, 8);
        graphics.PublishSurfacePixels(2, textSurface);
        gfx.BindDraw(10, 2, 1, 1, 1, 1, 0, 0);
        gfx.SetCurrentScale(10, (200, 200, 100));
        gfx.SetCurrentTranslation(10, (3, 2, 0));
        gfx.SetObjectColorResolved(10, 128, 0x00ff00);

        graphics.CreateSurface(3, 1, 1);
        graphics.PublishSurfacePixels(3, new RgbaImage(1, 1, [9, 8, 7, 255]));
        gfx.BindDraw(20, 3, 0, 0, 1, 1, 3, 2);

        var destination = Image(8, 8);
        IReadOnlyList<RenderObject> visible = gfx.SnapshotVisibleObjects();
        int rendered = graphics.DrawObjectRange(destination, visible, 10, 1);

        // The doubled one-pixel region covers 2x2 pixels. Objects sample bilinearly as native's D3D9 sprite does, and
        // the texture clamp reads past the region, so each pixel takes 192/256 x 192/256 of the white texel and the
        // rest from its transparent neighbours: alpha 143, then 71.8 at opacity 128, which the fragment writes as 72;
        // green 143 * 72 / 255 = 40.4, written as 40. The alpha blends by its own factor, as Direct3D 9's does into a
        // render target: 72 * 72 / 255 = 20.3 over the clear one, written as 20.
        Assert.Equal(1, rendered);
        Assert.Equal((0, 40, 0, 20), Pixel(destination, 3, 2));
        Assert.Equal((0, 40, 0, 20), Pixel(destination, 4, 2));
        Assert.Equal((0, 0, 0, 0), Pixel(destination, 5, 2));

        graphics.DrawObjectRange(destination, visible, 20, 1);
        Assert.Equal((9, 8, 7, 255), Pixel(destination, 3, 2));
    }

    [Fact]
    public void RasterizedTextPixelsInheritTheBoundObjectsAnimatedFade()
    {
        var renderer = new ImmediateSurfaceTextRenderer(new RecordingRasterizer());
        var textSurface = Image(8, 8);
        renderer.Render(textSurface, 1, 1, "A", Style());

        var graphics = Graphics.Headless();
        GfxState gfx = graphics.State;
        graphics.CreateSurface(2, 8, 8);
        graphics.PublishSurfacePixels(2, textSurface);
        gfx.BindDraw(10, 2, 1, 1, 1, 1, 2, 3);
        gfx.SetObjectColorResolved(10, 255, 0xffffff);
        gfx.SetAnimatedObjectColorResolved(
            10, delayMs: 0, durationMs: 100, alpha: 0, rgb: 0xffffff);
        gfx.SnapshotVisibleObjects(nowMs: 1000); // establish the native one-shot start
        IReadOnlyList<RenderObject> midpoint = gfx.SnapshotVisibleObjects(nowMs: 1050);
        var destination = Image(8, 8);

        graphics.DrawObjectRange(destination, midpoint, 10, 1);

        Assert.InRange(Pixel(destination, 2, 3).A, 62, 64);   // half faded, 127, by its own factor: 127 * 127 / 255
        Assert.Equal(0, gfx.SnapshotVisibleObjects(nowMs: 1100).Single().Alpha);
    }

    [Fact]
    public void RasterizedTextSurvivesSurfaceCopyAndCanBeClearedAsPixels()
    {
        var renderer = new ImmediateSurfaceTextRenderer(new RecordingRasterizer());
        var source = Image(8, 8);
        renderer.Render(source, 1, 1, "A", Style());
        var captured = new RgbaImage(
            source.Width, source.Height, (byte[])source.Pixels.Clone());
        var destination = Image(8, 8);

        Assert.True(RgbaSurfaceOps.CopyRect(captured, destination, 1, 1, 1, 1, 4, 5));
        Assert.Equal((255, 255, 255, 255), Pixel(destination, 4, 5));

        Assert.True(RgbaSurfaceOps.FillRect(destination, 4, 5, 1, 1, 0, 0));
        Assert.Equal((0, 0, 0, 0), Pixel(destination, 4, 5));
    }

    private static AdvTextStyle Style()
        => new(
            PrimaryFontSize: 4,
            RubyFontSize: 0,
            Bold: false,
            TextColor: 0xffffff,
            EffectColor: 0,
            RenderMode: 0,
            EffectOffsetX: 0,
            EffectOffsetY: 0,
            LineSpacing: 0,
            FontFace: "");

    private static (
        string Face, int Height, int Width, int Weight, int Scalar, ushort Cp932)
        RequestIdentity(GlyphRasterRequest request)
        => (
            request.FontFace, request.PixelHeight, request.RequestedWidth, request.Weight,
            request.UnicodeScalar, request.Cp932Code!.Value);

    private static RgbaImage Image(int width, int height)
        => new(width, height, new byte[checked(width * height * 4)]);

    private static (byte R, byte G, byte B, byte A) Pixel(RgbaImage image, int x, int y)
    {
        int offset = checked((y * image.Width + x) * 4);
        return (
            image.Pixels[offset],
            image.Pixels[offset + 1],
            image.Pixels[offset + 2],
            image.Pixels[offset + 3]);
    }
}
