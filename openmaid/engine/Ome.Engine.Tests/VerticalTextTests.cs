using Ome.Engine.Model;
using Ome.Engine.Text;
using Xunit;

/// <summary>
/// Op 0x221's vertical strings (docs/engine-re.md, "Vertical strings"): native's placement classes, the column
/// positions and advances of its two drawers, and the portable form of a vertical glyph.
/// </summary>
public class VerticalTextTests
{
    // A vertical glyph two pixels square, its top a pixel below the pen; GDI's vertical increments run down.
    private sealed class VerticalRasterizer(int advanceDown) : IGlyphMaskRasterizer
    {
        public List<GlyphRasterRequest> Requests { get; } = new();

        public GlyphMask Rasterize(GlyphRasterRequest request)
        {
            Requests.Add(request);
            bool blank = request.UnicodeScalar is 0x20 or 0x3000;
            return new GlyphMask(
                width: blank ? 0 : 2, height: blank ? 0 : 2, stride: blank ? 0 : 2,
                originX: 1, originY: -1,
                cellAdvanceX: 0, cellAdvanceY: advanceDown,
                cellWidth: request.UnicodeScalar == 0x20 ? 3 : 6, cellHeight: 9,
                coverage: blank ? [] : [16, 16, 16, 16],
                ascent: 8);
        }
    }

    [Theory]
    [InlineData("、", 1)]
    [InlineData("ッ", 2)]
    [InlineData("」", 3)]
    [InlineData("「", 4)]
    [InlineData("（", 5)]
    [InlineData("漢", 0)]
    [InlineData("-", 6)]
    [InlineData("^", 7)]
    [InlineData("A", 8)]
    public void AGlyphsClassIsTheListNativeFindsItIn(string character, int expected)
    {
        GlyphRasterRequest request = ImmediateSurfaceTextRenderer.CreateRequests(character, Style())[0];
        Assert.Equal(expected, VerticalGlyphs.Class(request));
    }

    [Fact]
    public void TheEffectDrawCentresAGlyphAndAdvancesByTheSizeInAspectMode()
    {
        var rasterizer = new VerticalRasterizer(advanceDown: 7);
        var renderer = new ImmediateSurfaceTextRenderer(rasterizer);
        RgbaImage image = Image(40, 40);
        // Size 10: the column is 10 wide, a glyph of two pixels starts 4 in; 、 starts right of the middle, ッ ends
        // at the right edge, A (turned) has its baseline at 10 - ascent 8 and advances by half the size.
        ImmediateSurfaceTextResult result = renderer.RenderVertical(
            image, 3, 2, "漢、ッA", Style() with { RenderMode = 1, AspectMode = 1 });

        Assert.All(rasterizer.Requests, request => Assert.True(request.Vertical));
        Assert.Equal((4, 2 + 10 + 10 + 10 + 5), (result.GlyphCount, result.CursorY));
        AssertInk(image, 3 + 4, 2 + 1);        // 漢: (10 / 2 - 2 / 2) from the column's edge
        AssertInk(image, 3 + 6, 12 + 1);       // 、: 10 / 2 + 2 / 2
        AssertInk(image, 3 + 8, 22 + 1);       // ッ: 10 - 2
        AssertInk(image, 3 + 3, 32 + 1);       // A: 10 - 8 + origin 1
    }

    [Fact]
    public void OutsideAspectModeTheEffectDrawAdvancesByTheCellIncrementDown()
    {
        var rasterizer = new VerticalRasterizer(advanceDown: 7);
        RgbaImage image = Image(40, 40);
        ImmediateSurfaceTextResult result = new ImmediateSurfaceTextRenderer(rasterizer).RenderVertical(
            image, 0, 0, "漢字", Style() with { RenderMode = 1 });

        Assert.Equal(14, result.CursorY);
        AssertInk(image, 4, 1);
        AssertInk(image, 4, 8);
    }

    [Fact]
    public void ThePlainDrawAdvancesByTheCellIncrementAcrossWhichTheVerticalFontGivesAsNone()
    {
        var rasterizer = new VerticalRasterizer(advanceDown: 7);
        RgbaImage image = Image(40, 40);
        ImmediateSurfaceTextResult result = new ImmediateSurfaceTextRenderer(rasterizer).RenderVertical(
            image, 0, 0, "漢字", Style() with { AspectMode = 1 });

        Assert.Equal(0, result.CursorY);   // both glyphs at the pen, as native draws them
        AssertInk(image, 4, 1);            // -lfWidth 5, less half the box
        Assert.Equal(0, Alpha(image, 4, 8));
    }

    [Fact]
    public void ABlankAdvancesByTheHalfWidthOrUnderBlankExtentModeByItsExtent()
    {
        var rasterizer = new VerticalRasterizer(advanceDown: 7);
        var renderer = new ImmediateSurfaceTextRenderer(rasterizer);
        AdvTextStyle style = Style() with { RenderMode = 1, AspectMode = 1 };

        Assert.Equal(5 + 10, renderer.RenderVertical(null, 0, 0, " 　", style).CursorY);
        // Measured in the reference ＭＳ ゴシック: a space's width, 0x8140's height.
        Assert.Equal(3 + 9, renderer.RenderVertical(null, 0, 0, " 　", style, blankExtentMode: true).CursorY);
        Assert.Contains(rasterizer.Requests, request => request.FontFace == AspectFontRealization.ReferenceFace
                                                        && !request.Vertical);
    }

    [Fact]
    public void ASingleByteGlyphTurnsClockwiseAboutItsBaseline()
    {
        // Two columns by three rows, its top-left 1 right of the pen and 5 above the baseline.
        var horizontal = new GlyphMask(2, 3, 2, 1, 5, 4, 0, 4, 9, [1, 2, 3, 4, 5, 6], ascent: 7);
        GlyphRasterRequest request = ImmediateSurfaceTextRenderer.CreateRequests("A", Style())[0] with { Vertical = true };

        GlyphMask turned = VerticalGlyphs.FromHorizontal(horizontal, request);

        Assert.Equal((3, 2, 2, -1, 0, 4), (turned.Width, turned.Height, turned.OriginX, turned.OriginY,
                                           turned.CellAdvanceX, turned.CellAdvanceY));
        Assert.Equal(new byte[] { 5, 3, 1, 6, 4, 2 }, turned.Coverage.ToArray());
    }

    [Fact]
    public void AFullWidthGlyphStandsUprightAndACommaMovesToTheUpperRight()
    {
        var horizontal = new GlyphMask(2, 2, 2, 1, 6, 16, 0, 16, 16, [16, 16, 16, 16], ascent: 14);
        GlyphRasterRequest kanji = ImmediateSurfaceTextRenderer.CreateRequests("漢", Style() with { PrimaryFontSize = 16 })[0];
        GlyphRasterRequest comma = ImmediateSurfaceTextRenderer.CreateRequests("。", Style() with { PrimaryFontSize = 16 })[0];

        GlyphMask upright = VerticalGlyphs.FromHorizontal(horizontal, kanji with { Vertical = true });
        GlyphMask moved = VerticalGlyphs.FromHorizontal(horizontal, comma with { Vertical = true });

        // The baseline 2 (the descent) in from the column's left edge; the em square's top at the pen.
        Assert.Equal((-1, -8, 0, 16), (upright.OriginX, upright.OriginY, upright.CellAdvanceX, upright.CellAdvanceY));
        Assert.Equal((8, 1), (moved.OriginX, moved.OriginY));
    }

    private static void AssertInk(RgbaImage image, int x, int y)
    {
        Assert.NotEqual(0, Alpha(image, x, y));
        Assert.NotEqual(0, Alpha(image, x + 1, y + 1));
        Assert.Equal(0, Alpha(image, x - 1, y));
        Assert.Equal(0, Alpha(image, x + 2, y));
    }

    private static byte Alpha(RgbaImage image, int x, int y) => image.Pixels[checked((y * image.Width + x) * 4 + 3)];

    private static AdvTextStyle Style()
        => new(
            PrimaryFontSize: 10,
            RubyFontSize: 0,
            Bold: false,
            TextColor: 0xffffff,
            EffectColor: 0,
            RenderMode: 0,
            EffectOffsetX: 0,
            EffectOffsetY: 0,
            LineSpacing: 0,
            FontFace: "ＭＳ ゴシック");

    private static RgbaImage Image(int width, int height)
        => new(width, height, new byte[checked(width * height * 4)]);
}
