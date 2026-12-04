using System.Buffers;
using System.Text;
using Ome.Engine.Model;

namespace Ome.Engine.Text;

/// <summary>
/// AGE's furigana (op 0x196, docs/engine-re.md "Furigana"). adv_text_build_glyph_records@0x4576c0 draws the base word
/// as ordinary glyphs and then hands each drawn row its share of the ruby, which adv_text_draw_ruby_over_row@0x456b40
/// spreads over the row with the ruby font. History (text_history_render_records@0x4526c0) spreads a ruby the same way
/// over the record drawn before it.
/// </summary>
public static class RubyTextLayout
{
    /// <summary>adv_text_manager_initialize copies the initial primary LOGFONT into the ruby one (+0x508), then
    /// sets the face to MS Gothic (0x577f60). Op 0x1a5 changes only the primary face, so the ruby stays MS Gothic at
    /// the default weight, unless AGE 4.48I's op 0x2fe names another (<see cref="AdvTextStyle.RubyFontFace"/>).</summary>
    public const string FontFace = "ＭＳ ゴシック";

    /// <summary>The ruby LOGFONT's initial height (lfHeight -8, lfWidth -4).</summary>
    public const int DefaultSize = 8;

    /// <summary>The ruby font's height for op 0x197's size: the build adjusts it as it does the primary font's
    /// (<see cref="FontSizeRule"/>; 4.24J's text_set_ruby_font_size@0x415c40 takes a pixel off an odd size and 32).
    /// </summary>
    public static int PixelHeight(int rubyFontSize, FontSizeRule fontSizes = FontSizeRule.Adjusted)
        => rubyFontSize <= 0 ? DefaultSize : fontSizes.PixelHeight(rubyFontSize);

    /// <summary>The ruby's requests, in the ruby font. A character of the user-defined area also names the primary
    /// font, whose height and weight the extended face draws it at (<see cref="GlyphRasterRequest.ExtendedFont"/>).
    /// </summary>
    public static IReadOnlyList<GlyphRasterRequest> CreateRequests(
        string ruby, AdvTextStyle style, GlyphRasterPolicy policy, bool antialias,
        FontSizeRule fontSizes = FontSizeRule.Adjusted)
    {
        IReadOnlyList<GlyphRasterRequest> requests = ImmediateSurfaceTextRenderer.CreateRequests(
            ruby,
            style with
            {
                PrimaryFontSize = style.RubyFontSize > 0 ? style.RubyFontSize : DefaultSize,
                Bold = false,
                FontFace = style.RubyFontFace ?? FontFace,
            },
            policy,
            antialias,
            fontSizes: fontSizes);
        if (!requests.Any(request => ExtendedFaceGlyphRasterizer.IsExtended(request.Cp932Code))) return requests;
        GlyphRasterRequest primary = ImmediateSurfaceTextRenderer.CreateRequests(" ", style, policy, antialias,
                                                                                 fontSizes: fontSizes)[0];
        var primaryFont = new ExtendedGlyphFont(primary.PixelHeight, primary.Weight);
        return requests
            .Select(request => ExtendedFaceGlyphRasterizer.IsExtended(request.Cp932Code)
                ? request with { ExtendedFont = primaryFont }
                : request)
            .ToArray();
    }

    /// <summary>
    /// Split a ruby over the base text's drawn rows as adv_text_build_glyph_records does at each horizontal wrap:
    /// a row before the last takes <c>((rubyLeft * rowBytes) / baseLeft / 2) * 2</c> bytes of the ruby, where
    /// <c>rubyLeft</c> and <c>baseLeft</c> are the CP932 bytes still undrawn from the row's start. The last row takes
    /// the rest.
    /// </summary>
    public static IReadOnlyList<string> SplitAcrossRows(string baseText, IReadOnlyList<AdvTextRow> rows, string ruby)
    {
        ArgumentNullException.ThrowIfNull(baseText);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(ruby);
        var shares = new List<string>(rows.Count);
        if (rows.Count == 0) return shares;
        if (rows.Count == 1)
        {
            shares.Add(ruby);
            return shares;
        }

        int[] baseCells = baseText.EnumerateRunes().Select(rune => CharacterCells.HalfCells(rune.Value)).ToArray();
        var rubyRunes = new List<(int CharStart, int CharLength, int HalfCells)>();
        int totalRubyCells = 0;
        int charPos = 0;
        while (charPos < ruby.Length)
        {
            if (Rune.DecodeFromUtf16(ruby.AsSpan(charPos), out Rune rune, out int charsConsumed) == OperationStatus.Done)
            {
                int halfCells = CharacterCells.HalfCells(rune.Value);
                rubyRunes.Add((charPos, charsConsumed, halfCells));
                totalRubyCells += halfCells;
                charPos += charsConsumed;
            }
            else
            {
                rubyRunes.Add((charPos, 1, 1));
                totalRubyCells += 1;
                charPos += 1;
            }
        }

        int rubyRuneIndex = 0;
        int consumedRubyCells = 0;
        for (int index = 0; index < rows.Count; index++)
        {
            int startChar = rubyRuneIndex < rubyRunes.Count ? rubyRunes[rubyRuneIndex].CharStart : ruby.Length;
            if (index == rows.Count - 1)
            {
                shares.Add(ruby[startChar..]);
                break;
            }

            int rubyLeft = totalRubyCells - consumedRubyCells;
            AdvTextRow row = rows[index];
            int rowCells = SumBytes(baseCells, row.FirstGlyph, row.GlyphCount);
            int baseLeft = SumBytes(baseCells, row.FirstGlyph, baseCells.Length - row.FirstGlyph);
            int targetCells = baseLeft > 0 ? rubyLeft * rowCells / baseLeft / 2 * 2 : rubyLeft;

            int takenCells = 0;
            while (rubyRuneIndex < rubyRunes.Count && takenCells + rubyRunes[rubyRuneIndex].HalfCells <= targetCells)
            {
                takenCells += rubyRunes[rubyRuneIndex].HalfCells;
                rubyRuneIndex++;
            }
            int endChar = rubyRuneIndex < rubyRunes.Count ? rubyRunes[rubyRuneIndex].CharStart : ruby.Length;
            shares.Add(ruby[startChar..endChar]);
            consumedRubyCells += takenCells;
        }
        return shares;
    }

    /// <summary>
    /// Draw a ruby over a base of <paramref name="baseWidth"/> pixels whose first glyph's cell starts at
    /// (<paramref name="baseLeft"/>, <paramref name="baseTop"/>), as adv_text_draw_ruby_over_row@0x456b40 (SYS4422) and
    /// adv_text_draw_ruby_over_row_sys4433@0x4590d0 do, under <paramref name="rules"/>:
    /// <list type="bullet">
    /// <item>With the ruby narrower than the base, an equal gap of <c>(base - ruby) / d</c> goes before, between
    /// and after its characters, d being <c>bytes / 2 + 1</c> (SYS4422) or <c>(bytes + 3) >> 1</c> (SYS4433), bytes the
    /// ruby's CP932 length. SYS4433 follows a single-byte character with half the gap. Otherwise the ruby is centred
    /// and overhangs both sides by half the difference.</item>
    /// <item>The cells start at <c>baseTop + lfHeight</c> plus the rules' top offset (live or History), lfHeight being
    /// minus the ruby pixel height, and a mode-3 effect raises them by the effect's y offset when the rules say
    /// so.</item>
    /// <item>Each character is drawn plain (no effect) in the text color, and its record's right/bottom are the
    /// character's own extent. SYS4433 draws a control character or DEL as a space.</item>
    /// </list>
    /// SYS4422 gives the first record chain flag 0 and every later one 1, so the first ruby character publishes alone
    /// and the rest publish together in the next tick (adv_text_publish_next_glyph@0x451220). SYS4433 gives every
    /// record chain flag 1, so the whole ruby publishes in one tick.
    /// <para>The characters go through AGE's glyph drawers, so given <paramref name="dashJoin"/> (a build with an
    /// extended face) a dash of the user-defined area is joined after it is drawn, as in the base text, with the
    /// primary font's size (<see cref="ExtendedDashJoin"/>). The drawer's pen moves by the room the primary text's
    /// glyphs take: the glyph's own advance, or in aspect mode the reference cell, since the ADV append, History and
    /// op 0x82 set the aspect-layout flag (+0x35598) around the ruby too.</para>
    /// </summary>
    public static IReadOnlyList<AdvRetainedGlyphRecord> Draw(
        RgbaImage? destination,
        IGlyphMaskRasterizer rasterizer,
        int baseLeft,
        int baseTop,
        int baseWidth,
        string ruby,
        AdvTextStyle style,
        GlyphRasterPolicy policy,
        bool antialias,
        RubyLayoutRules rules,
        bool history = false,
        GlyphCoverageAlpha coverageAlpha = GlyphCoverageAlpha.Sixteenths,
        GlyphRoom? dashJoin = null,
        FontSizeRule fontSizes = FontSizeRule.Adjusted)
    {
        ArgumentNullException.ThrowIfNull(rasterizer);
        ArgumentNullException.ThrowIfNull(ruby);
        ArgumentNullException.ThrowIfNull(rules);
        string drawn = rules.HalfWidthAwareSpacing ? ControlCharactersAsSpaces(ruby) : ruby;
        IReadOnlyList<GlyphRasterRequest> requests = CreateRequests(drawn, style, policy, antialias, fontSizes);
        var masks = new GlyphMask[requests.Count];
        int rubyWidth = 0;
        for (int index = 0; index < requests.Count; index++)
        {
            masks[index] = rasterizer.Rasterize(requests[index]);
            rubyWidth = checked(rubyWidth + masks[index].CellWidth);
        }

        int difference = baseWidth - rubyWidth;
        int gap = 0, overhang = 0;
        if (difference > 0)
        {
            int halfCells = CharacterCells.HalfCells(ruby);
            int divisor = rules.HalfWidthAwareSpacing ? (halfCells + 3) >> 1 : halfCells / 2 + 1;
            gap = (int)((uint)difference / (uint)divisor);
        }
        else
            overhang = -(difference / 2);
        int x = checked(baseLeft - overhang + gap);
        int y = checked(baseTop - PixelHeight(style.RubyFontSize, fontSizes)
                        + (history ? rules.HistoryTopOffset : rules.LiveTopOffset));
        if (style.RenderMode == 3 && rules.RaiseByEffectInMode3) y = checked(y - style.EffectOffsetY);

        return DrawCells(destination, requests, masks, x, y, gap, style, rules, coverageAlpha, dashJoin);
    }

    /// <summary>
    /// Draw ruby characters side by side from the cell at (<paramref name="x"/>, <paramref name="y"/>), as op 0x82's
    /// text_redraw_retained_group@0x451530 (SYS4433 @0x4553c0) draws a retained ruby record at its rectangle: plain, in
    /// the ruby font, with no gap.
    /// </summary>
    public static IReadOnlyList<AdvRetainedGlyphRecord> DrawAt(
        RgbaImage? destination,
        IGlyphMaskRasterizer rasterizer,
        int x,
        int y,
        string ruby,
        AdvTextStyle style,
        GlyphRasterPolicy policy,
        bool antialias,
        RubyLayoutRules rules,
        GlyphCoverageAlpha coverageAlpha = GlyphCoverageAlpha.Sixteenths,
        GlyphRoom? dashJoin = null,
        FontSizeRule fontSizes = FontSizeRule.Adjusted)
    {
        ArgumentNullException.ThrowIfNull(rasterizer);
        ArgumentNullException.ThrowIfNull(ruby);
        ArgumentNullException.ThrowIfNull(rules);
        IReadOnlyList<GlyphRasterRequest> requests = CreateRequests(
            rules.HalfWidthAwareSpacing ? ControlCharactersAsSpaces(ruby) : ruby, style, policy, antialias, fontSizes);
        GlyphMask[] masks = requests.Select(rasterizer.Rasterize).ToArray();
        return DrawCells(destination, requests, masks, x, y, 0, style, rules, coverageAlpha, dashJoin);
    }

    private static List<AdvRetainedGlyphRecord> DrawCells(
        RgbaImage? destination,
        IReadOnlyList<GlyphRasterRequest> requests,
        GlyphMask[] masks,
        int x,
        int y,
        int gap,
        AdvTextStyle style,
        RubyLayoutRules rules,
        GlyphCoverageAlpha coverageAlpha,
        GlyphRoom? dashJoin)
    {
        AdvTextStyle plain = style with { RenderMode = 0 };
        var records = new List<AdvRetainedGlyphRecord>(requests.Count);
        int inkY = checked(y - rules.InkRaise);
        for (int index = 0; index < requests.Count; index++)
        {
            GlyphMask mask = masks[index];
            int right = checked(x + mask.CellWidth);
            if (destination != null)
            {
                AgeGlyphMaskCompositor.DrawGlyph(
                    destination, mask, x, inkY,
                    AgeGlyphMaskCompositor.CellTopToBaseline(mask, requests[index].PixelHeight), plain, coverageAlpha);
                // The style keeps the primary size and the effect offset the join reads.
                if (dashJoin != null && ExtendedDashJoin.Applies(requests[index].Cp932Code))
                    ExtendedDashJoin.AfterGlyph(destination, requests[index], mask, x, inkY,
                                                AgeGlyphMaskCompositor.CellTopToBaseline(mask, requests[index].PixelHeight),
                                                checked(x + dashJoin.Of(requests[index]).Advance), style,
                                                dashJoin.DashStrip);
            }
            int chain = rules.ChainEveryRubyRecord || index > 0 ? 1 : 0;
            records.Add(new AdvRetainedGlyphRecord(chain, x, y, right, checked(y + mask.CellHeight)));
            bool singleByte = CharacterCells.HalfCells(requests[index]) == 1;
            x = checked(right + (rules.HalfWidthAwareSpacing && singleByte ? gap / 2 : gap));
        }
        return records;
    }

    /// <summary>SYS4433 draws each ruby byte below 0x20, and DEL, as a space.</summary>
    private static string ControlCharactersAsSpaces(string ruby)
    {
        if (!ruby.Any(character => character < ' ' || character == '')) return ruby;
        return string.Create(ruby.Length, ruby, static (span, source) =>
        {
            for (int index = 0; index < source.Length; index++)
                span[index] = source[index] < ' ' || source[index] == '' ? ' ' : source[index];
        });
    }

    private static int SumBytes(int[] glyphBytes, int first, int count)
    {
        int total = 0;
        for (int index = Math.Max(0, first); index < Math.Min(glyphBytes.Length, first + count); index++)
            total += glyphBytes[index];
        return total;
    }
}
