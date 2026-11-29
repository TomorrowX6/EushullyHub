namespace Ome.Engine.Text;

/// <summary>
/// AGE's vertical strings (op 0x221; docs/engine-re.md, "Vertical strings"): the class native places a glyph in its
/// column by, and the form a vertical glyph takes for a backend with no vertical font.
/// </summary>
public static class VerticalGlyphs
{
    // The lists text_manager_initialize fills (0x463cc2 to 0x463d55 in 4.48I) and FUN_0046b330 searches: five of
    // double-byte characters, classes 1 to 5, and two of single-byte ones, classes 6 and 7. The third list is
    // "」\x01 』" in the binary; the space in it matches only a blank, which the drawers skip before they classify.
    private const string Commas = "、。，．";
    private const string SmallKana = "ぁぃぅぇぉっゃゅょァィゥェォヵヶッャュョ";
    private const string ClosingQuotes = "」』";
    private const string OpeningQuotes = "「『";
    private const string OpeningBrackets = "（［〔〈《【｛";
    private const string CentredSingles = "~･=*+-ｰ";
    private const string RaisedSingles = "^ﾞﾟ";

    // The double-byte characters GDI's vertical font turns (its vertical forms of the long vowel, the dashes, the
    // wave, the ellipses and the brackets); the portable form turns them too.
    private const string TurnedDoubles = "ー～〜…‥―‐－＝＿￣∥｜（）［］｛｝〔〕【】《》〈〉「」『』";

    /// <summary>The class FUN_0046b330 (4.48I) gives a character, which the vertical drawers place it in its column by:
    /// 1 for 、。，．, 2 for the small kana, 3 for 」』, 4 for 「『, 5 for the opening brackets and 0 for any other
    /// double-byte character; 6 for <c>~･=*+-ｰ</c>, 7 for <c>^ﾞﾟ</c> and 8 for any other single-byte one.</summary>
    public static int Class(GlyphRasterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        string character = char.ConvertFromUtf32(request.UnicodeScalar);
        if (CharacterCells.HalfCells(request) == 1)
            return CentredSingles.Contains(character, StringComparison.Ordinal) ? 6
                : RaisedSingles.Contains(character, StringComparison.Ordinal) ? 7
                : 8;
        string[] lists = [Commas, SmallKana, ClosingQuotes, OpeningQuotes, OpeningBrackets];
        for (int k = 0; k < lists.Length; k++)
            if (lists[k].Contains(character, StringComparison.Ordinal))
                return k + 1;
        return 0;
    }

    /// <summary>
    /// The glyph GDI's vertical font would draw, made from the face's horizontal one, for a backend with no vertical
    /// font. Like GDI's, its cell increments run down the column (<c>CellAdvanceX</c> 0, <c>CellAdvanceY</c> the
    /// horizontal advance). A single-byte character and the characters GDI gives a turned vertical form (ー, the
    /// dashes and the brackets) turn 90 degrees clockwise about the baseline; any other stands upright where it stood in
    /// its em square, and 、。，． move to the upper right by 9/16 of the size. This is near GDI's forms, not theirs: a
    /// small kana stays where it stands horizontally (GDI raises it about a pixel), and a face's own vertical forms
    /// are not read.
    /// </summary>
    public static GlyphMask FromHorizontal(GlyphMask horizontal, GlyphRasterRequest request)
    {
        ArgumentNullException.ThrowIfNull(horizontal);
        ArgumentNullException.ThrowIfNull(request);
        int advance = horizontal.CellAdvanceX;
        string character = char.ConvertFromUtf32(request.UnicodeScalar);
        if (CharacterCells.HalfCells(request) == 1 || TurnedDoubles.Contains(character, StringComparison.Ordinal))
        {
            // A horizontal point (x, y), y up from the baseline, turns to (y, -x): the box's bottom row becomes its
            // left column and its left column its top row.
            int width = horizontal.Height, height = horizontal.Width;
            var coverage = new byte[checked(width * height)];
            ReadOnlySpan<byte> source = horizontal.Coverage.Span;
            for (int row = 0; row < height; row++)
            for (int column = 0; column < width; column++)
                coverage[row * width + column] = source[(horizontal.Height - 1 - column) * horizontal.Stride + row];
            return new GlyphMask(width, height, width, checked(horizontal.OriginY - horizontal.Height),
                                 -horizontal.OriginX, 0, advance, horizontal.CellWidth, horizontal.CellHeight, coverage,
                                 horizontal.Ascent, horizontal.Monochrome);
        }
        // Upright in a column whose baseline is the descent in from its left edge, the em square's top at the pen.
        int ascent = AgeGlyphMaskCompositor.CellTopToBaseline(horizontal, request.PixelHeight);
        int descent = Math.Max(0, horizontal.CellHeight - ascent);
        int shift = Commas.Contains(character, StringComparison.Ordinal) ? (request.PixelHeight * 9 + 8) / 16 : 0;
        return new GlyphMask(horizontal.Width, horizontal.Height, horizontal.Stride,
                             checked(horizontal.OriginX - descent + shift), checked(horizontal.OriginY - ascent + shift),
                             0, advance, horizontal.CellWidth, horizontal.CellHeight, horizontal.Coverage.Span,
                             horizontal.Ascent, horizontal.Monochrome);
    }
}
