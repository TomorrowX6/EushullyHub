using System.Text;
using Ome.Engine.Model;

namespace Ome.Engine.Text;

public readonly record struct ImmediateSurfaceTextResult(
    int GlyphCount,
    int CursorX,
    int CursorY)
{
    /// <summary>Where the string's ink runs (<see cref="TextExtent"/>); null when it drew only blanks.</summary>
    public TextExtent? Ink { get; init; }
}

/// <summary>
/// Converts one string into backend-policy glyph requests and composites it directly into an AGE
/// RGBA surface. Request construction completes before any pixels change, so an unsupported
/// character cannot leave a partially drawn string behind.
/// </summary>
public sealed class ImmediateSurfaceTextRenderer
{
    public const string DefaultFontFace = "ＭＳ 明朝";

    private static readonly Encoding Cp932 = CreateCp932();
    private readonly IGlyphMaskRasterizer _rasterizer;
    private readonly GlyphRasterPolicy _policy;
    private readonly GlyphCoverageAlpha _coverageAlpha;
    private readonly bool _joinsExtendedDashes;
    private readonly DashStripRows _dashStrip;
    private readonly FontSizeRule _fontSizes;

    /// <param name="joinsExtendedDashes">Whether a 0xF042 or 0xF043 dash is joined to its neighbours after it is
    /// drawn (<see cref="ExtendedDashJoin"/>): the builds that draw the user-defined area with their own face.</param>
    /// <param name="dashStrip">Which rows that join copies (the build's <c>TextRules.DashStrip</c>).</param>
    /// <param name="fontSizes">How a size becomes a font's height (the build's <c>TextRules.FontSizes</c>).</param>
    public ImmediateSurfaceTextRenderer(
        IGlyphMaskRasterizer rasterizer,
        GlyphRasterPolicy policy = GlyphRasterPolicy.NativeCp932Gray4,
        GlyphCoverageAlpha coverageAlpha = GlyphCoverageAlpha.Sixteenths,
        bool joinsExtendedDashes = false,
        DashStripRows dashStrip = DashStripRows.Cell,
        FontSizeRule fontSizes = FontSizeRule.Adjusted)
    {
        _rasterizer = rasterizer ?? throw new ArgumentNullException(nameof(rasterizer));
        _policy = policy;
        _coverageAlpha = coverageAlpha;
        _joinsExtendedDashes = joinsExtendedDashes;
        _dashStrip = dashStrip;
        _fontSizes = fontSizes;
    }

    /// <param name="antialias">message:UseAntiFont (text manager +0x544). draw_string_to_surface@0x450150 calls the
    /// raster workers directly, so an aliased string keeps its position.</param>
    /// <param name="realization">The installed-font list and metrics behind SYS4433's aspect-mode font widths; without
    /// one every font is half its height wide.</param>
    /// <param name="blankExtentMode">SYS4INI <c>BLANKEXTENTMODE</c> = 1: in aspect mode a blank advances by its own extent
    /// in the reference font rather than by the reference cell.</param>
    /// <param name="destination">Null measures only: presented text aligns against the source string's extent
    /// (localization spec §7.2).</param>
    /// <param name="widthPercent">Narrows every glyph and the room it takes (localization spec §7.2, <c>fit</c>).</param>
    public ImmediateSurfaceTextResult Render(
        RgbaImage? destination,
        int x,
        int y,
        string text,
        AdvTextStyle style,
        bool antialias = true,
        AspectFontRealization? realization = null,
        bool blankExtentMode = false,
        int widthPercent = 100)
    {
        ArgumentNullException.ThrowIfNull(text);
        IReadOnlyList<GlyphRasterRequest> requests = CreateRequests(text, style, _policy, antialias, realization, _fontSizes);
        if (widthPercent < 100)
            requests = requests.Select(request => request with { WidthPercent = widthPercent }).ToArray();
        if (style.AspectMode != 0)
            return RenderAspect(destination, x, y, requests, style, antialias, blankExtentMode);
        return RenderGlyphs(destination, x, y, requests, style);
    }

    /// <summary>Draws <paramref name="requests"/> from the pen at (<paramref name="x"/>, <paramref name="y"/>), each
    /// advancing it by its cell, as a string outside aspect mode draws. A blank is not drawn: a space or a control byte
    /// moves the pen by the font's half width, <c>-lfWidth</c>, and the full-width space 0x8140 by twice that
    /// (text_raster_string_cached and _uncached: 4.24N @0x45bfa0 and @0x45a730, 4.33G @0x45b600 and @0x459d90). Where
    /// the blank's own cell is wider, as in a bold font (Verita's BUNKI indents a choice with 0x8140 in bold 20 px
    /// Mincho, whose cell is 21), the text after it starts where native's does. A null <paramref name="destination"/>
    /// measures only.</summary>
    private ImmediateSurfaceTextResult RenderGlyphs(
        RgbaImage? destination, int x, int y, IReadOnlyList<GlyphRasterRequest> requests, AdvTextStyle style)
    {
        int cursorX = x;
        int cursorY = y;
        int? inkLeft = null;
        int inkRight = x;
        foreach (GlyphRasterRequest request in requests)
        {
            if (BlankHalves(request.Cp932Code) is int halves)
            {
                cursorX = checked(cursorX + GlyphMaskNarrowing.Scale(-halves * request.RequestedWidth,
                                                                      request.WidthPercent));
                continue;
            }
            GlyphMask mask = _rasterizer.Rasterize(request);
            if (destination != null)
            {
                AgeGlyphMaskCompositor.DrawGlyph(
                    destination, mask, cursorX, cursorY,
                    AgeGlyphMaskCompositor.CellTopToBaseline(mask, request.PixelHeight), style, _coverageAlpha);
                if (_joinsExtendedDashes)
                    ExtendedDashJoin.AfterGlyph(destination, request, mask, cursorX, cursorY,
                                                AgeGlyphMaskCompositor.CellTopToBaseline(mask, request.PixelHeight),
                                                checked(cursorX + mask.CellAdvanceX), style, _dashStrip);
            }
            if (!PresentedTextPlacement.IsSpace(request.UnicodeScalar) && request.UnicodeScalar >= 0x20)
            {
                inkLeft ??= cursorX;
                inkRight = checked(cursorX + mask.CellWidth);
            }
            cursorX = checked(cursorX + mask.CellAdvanceX);
            cursorY = checked(cursorY + mask.CellAdvanceY);
        }
        return new ImmediateSurfaceTextResult(requests.Count, cursorX, cursorY)
        {
            Ink = inkLeft is { } left ? new TextExtent(left, inkRight) : null,
        };
    }

    /// <summary>
    /// SYS4433's aspect-mode surface text (text_draw_string_to_surface_sys4433@0x44f8a0 and its glyph-string draws;
    /// docs/engine-re.md, "Aspect-mode surface text"). Mode 1 moves y by the reference ＭＳ ゴシック's ascent minus the
    /// primary font's, so every glyph's baseline is <c>y + ref.tmAscent</c> (other modes keep the primary font's). Each
    /// glyph draws at the pen, with no in-cell placement. The two draws advance differently:
    /// <list type="bullet">
    /// <item>without an effect (text_draw_glyph_string_plain@0x45e4e0) a glyph advances by its own cell, and a blank
    /// (a space, 0x8140 or a control byte) by the reference 激's cell, halved for one byte;</item>
    /// <item>with an outline or shadow (text_draw_glyph_string_effect@0x460250) a glyph advances by
    /// <c>trunc(ref.gmCellIncX / (one byte ? 2.0 : 1.0) + 0.5)</c>, and a blank by the font size, halved for one
    /// byte.</item>
    /// </list>
    /// Under <c>BLANKEXTENTMODE</c> a space or 0x8140 advances instead by its extent in the reference font
    /// (text_measure_blank_extent@0x404da0); the effect draw does so only in aspect mode 1. AGE measures a control
    /// byte's extent too; here a control byte keeps the fallback advance.
    /// </summary>
    private ImmediateSurfaceTextResult RenderAspect(
        RgbaImage? destination, int x, int y, IReadOnlyList<GlyphRasterRequest> requests, AdvTextStyle style,
        bool antialias, bool blankExtentMode)
    {
        if (requests.Count == 0) return new ImmediateSurfaceTextResult(0, x, y);
        AdvTextStyle referenceStyle = style with { FontFace = AspectFontRealization.ReferenceFace };
        GlyphMask reference = _rasterizer.Rasterize(CreateRequests("激", referenceStyle, _policy, antialias, fontSizes: _fontSizes)[0]);
        GlyphRasterRequest first = requests[0];
        int pixelHeight = first.PixelHeight;
        int baseline;
        if (style.AspectMode == 1)
            baseline = AgeGlyphMaskCompositor.CellTopToBaseline(reference, pixelHeight);
        else
        {
            // GetTextMetrics on the primary font, whatever single-byte font a glyph is drawn in; its width does not
            // change its ascent.
            GlyphRasterRequest primary = CreateRequests("激", style, _policy, antialias, fontSizes: _fontSizes)[0];
            baseline = AgeGlyphMaskCompositor.CellTopToBaseline(_rasterizer.Rasterize(primary), pixelHeight);
        }

        bool effect = style.RenderMode != 0;
        int cursorX = x;
        int? inkLeft = null;
        int inkRight = x;
        foreach (GlyphRasterRequest request in requests)
        {
            // One half cell (CharacterCells): a single-byte character, or one CP932 lacks that is not Wide.
            bool singleByte = CharacterCells.HalfCells(request) == 1;
            if (IsBlank(request.Cp932Code))
            {
                int advance = effect
                    ? pixelHeight / (singleByte ? 2 : 1)
                    : reference.CellAdvanceX / (singleByte ? 2 : 1);
                if (blankExtentMode && request.Cp932Code is 0x20 or 0x8140 && (!effect || style.AspectMode == 1))
                    advance = _rasterizer.Rasterize(
                        CreateRequests(char.ConvertFromUtf32(request.UnicodeScalar), referenceStyle, _policy, antialias,
                                       fontSizes: _fontSizes)[0])
                        .CellWidth;
                cursorX = checked(cursorX + GlyphMaskNarrowing.Scale(advance, request.WidthPercent));
                continue;
            }
            GlyphMask mask = _rasterizer.Rasterize(request);
            int next = checked(cursorX + (effect
                ? GlyphMaskNarrowing.Scale(EffectAdvance(reference, singleByte), request.WidthPercent)
                : mask.CellAdvanceX));
            if (destination != null)
            {
                AgeGlyphMaskCompositor.DrawGlyph(destination, mask, cursorX, y, baseline, style, _coverageAlpha);
                if (_joinsExtendedDashes)
                    ExtendedDashJoin.AfterGlyph(destination, request, mask, cursorX, y, baseline, next, style,
                                                _dashStrip);
            }
            inkLeft ??= cursorX;
            inkRight = checked(cursorX + mask.CellWidth);
            cursorX = next;
        }
        return new ImmediateSurfaceTextResult(requests.Count, cursorX, y)
        {
            Ink = inkLeft is { } left ? new TextExtent(left, inkRight) : null,
        };
    }

    /// <summary>
    /// Op 0x221's vertical string (text_draw_vertical_string_to_surface@0x455820 in 4.48I, the same since 4.33G;
    /// docs/engine-re.md, "Vertical strings"): each glyph in the face's vertical font
    /// (<see cref="GlyphRasterRequest.Vertical"/>) down a column whose left edge is <paramref name="x"/>, from the pen at
    /// <paramref name="y"/>, which is the glyph's top less its <c>OriginY</c>. Render mode 0 draws with
    /// text_draw_glyph_string_vertical@0x46c870, any other with text_draw_glyph_string_vertical_effect@0x471980, which
    /// differ in two ways:
    /// <list type="bullet">
    /// <item>A glyph's column position comes from its class (<see cref="VerticalGlyphs.Class"/>): 、。，． start right
    /// of the middle, a small kana ends at the column's right edge, a single-byte glyph (turned) has its baseline at
    /// the size less the ascent, and any other is centred. The plain draw measures the column with <c>-lfWidth</c>
    /// (<c>tmAveCharWidth</c>, which GDI makes the font's width) where the effect draw takes half the size.</item>
    /// <item>The plain draw advances by the glyph's <c>gmCellIncX</c>, which GDI's vertical font reports as 0, so its
    /// glyphs fall on one another; the effect draw advances in aspect modes 1 and 2 by the size, halved for one byte,
    /// and otherwise by <c>gmCellIncY</c>.</item>
    /// </list>
    /// A blank (a space, 0x8140 or a control byte) advances by <c>-lfWidth</c>, twice that for 0x8140; under
    /// <c>BLANKEXTENTMODE</c> a space or 0x8140 advances instead by its extent (text_measure_blank_extent, in the reference
    /// ＭＳ ゴシック in aspect mode): its width for a space, its height for 0x8140. Not modelled: the dash joins of
    /// 0xF151 to 0xF153, the escapement-1800 font and the drop of 0xF040 to 0xF044, and the vertical calibration of a
    /// face aspect mode calibrates, which measures the face's vertical font where the port takes the horizontal widths
    /// (docs/backlog.md).
    /// </summary>
    public ImmediateSurfaceTextResult RenderVertical(
        RgbaImage? destination,
        int x,
        int y,
        string text,
        AdvTextStyle style,
        bool antialias = true,
        AspectFontRealization? realization = null,
        bool blankExtentMode = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        GlyphRasterRequest[] requests = CreateRequests(text, style, _policy, antialias, realization, _fontSizes)
            .Select(request => request with { Vertical = true }).ToArray();
        if (requests.Length == 0) return new ImmediateSurfaceTextResult(0, x, y);
        // The size as op 0x75 wrote it (+0x313d4), the vertical font's lfWidth (+0x18e58) and its ascent, which the
        // drawers' GetTextMetrics give.
        int size = style.PrimaryFontSize > 0 ? style.PrimaryFontSize : FontSizes.Unset;
        GlyphRasterRequest font = CreateRequests("激", style, _policy, antialias, realization, _fontSizes)[0]
            with { Vertical = true };
        int width = font.RequestedWidth;
        int ascent = AgeGlyphMaskCompositor.CellTopToBaseline(_rasterizer.Rasterize(font), font.PixelHeight);
        bool effect = style.RenderMode != 0;
        int pen = y;
        foreach (GlyphRasterRequest request in requests)
        {
            bool singleByte = CharacterCells.HalfCells(request) == 1;
            if (IsVerticalBlank(request))
            {
                int advance = singleByte ? -width : -2 * width;
                if (blankExtentMode && request.UnicodeScalar is 0x20 or 0x3000)
                {
                    GlyphRasterRequest blank = style.AspectMode != 0
                        ? CreateRequests(char.ConvertFromUtf32(request.UnicodeScalar),
                                         style with { FontFace = AspectFontRealization.ReferenceFace }, _policy, antialias,
                                         fontSizes: _fontSizes)[0]
                        : request;
                    GlyphMask extent = _rasterizer.Rasterize(blank);
                    advance = singleByte ? extent.CellWidth : extent.CellHeight;
                }
                pen = checked(pen + advance);
                continue;
            }
            GlyphMask mask = _rasterizer.Rasterize(request);
            int boxWidth = mask.Width;
            int left;
            if (effect)
            {
                int half = size / 2;
                left = VerticalGlyphs.Class(request) switch
                {
                    1 => half + (boxWidth >> 1) - mask.OriginX + x,
                    2 => size - mask.OriginX - boxWidth + x,
                    7 or 8 => size - ascent + x,
                    _ => half - (boxWidth >> 1) - mask.OriginX + x,
                };
            }
            else
            {
                int average = -width;
                left = VerticalGlyphs.Class(request) switch
                {
                    1 => (boxWidth >> 1) + average - mask.OriginX + x,
                    2 => 2 * average - mask.OriginX - boxWidth + x,
                    7 or 8 => size - ascent + x,
                    _ => average - (boxWidth >> 1) - mask.OriginX + x,
                };
            }
            if (destination != null)
                AgeGlyphMaskCompositor.DrawGlyph(destination, mask, left, pen, 0, style, _coverageAlpha);
            int step = !effect ? mask.CellAdvanceX
                : style.AspectMode is 1 or 2 ? size / (singleByte ? 2 : 1)
                : mask.CellAdvanceY;
            pen = checked(pen + step);
        }
        return new ImmediateSurfaceTextResult(requests.Length, x, pen);
    }

    /// <summary>The characters the vertical drawers skip as blanks: a space, the full-width space and the control bytes
    /// (0x7F among them).</summary>
    private static bool IsVerticalBlank(GlyphRasterRequest request)
        => request.Cp932Code is { } code
            ? code is < 0x21 or 0x7f or 0x8140
            : request.UnicodeScalar is < 0x21 or 0x7f or 0x3000;

    /// <summary>text_draw_glyph_string_effect's aspect-mode advance outside the ADV layout: the reference 激's
    /// <c>gmCellIncX</c>, halved for one byte, rounded half up (<c>_ftol</c> of <c>cell / 2.0f + 0.5</c>).</summary>
    private static int EffectAdvance(GlyphMask reference, bool singleByte) =>
        (int)(reference.CellAdvanceX / (singleByte ? 2.0f : 1.0f) + 0.5);

    /// <summary>The characters AGE's glyph-string draws skip as blanks: a space, the full-width space and the control
    /// bytes.</summary>
    private static bool IsBlank(ushort? code) => code is < 0x21 or 0x8140;

    /// <summary>A blank of the raster workers outside aspect mode, in half widths: 1 for a space or a single-byte
    /// control byte (0x7F among them), 2 for 0x8140; null for a glyph they draw.</summary>
    private static int? BlankHalves(ushort? code) => code switch
    {
        < 0x21 or 0x7f => 1,
        0x8140 => 2,
        _ => null,
    };

    public static IReadOnlyList<GlyphRasterRequest> CreateRequests(
        string text,
        AdvTextStyle style,
        GlyphRasterPolicy policy = GlyphRasterPolicy.NativeCp932Gray4,
        bool antialias = true,
        AspectFontRealization? realization = null,
        FontSizeRule fontSizes = FontSizeRule.Adjusted)
    {
        ArgumentNullException.ThrowIfNull(text);
        int requestedHeight = style.PrimaryFontSize > 0 ? style.PrimaryFontSize : FontSizes.Unset;
        int pixelHeight = fontSizes.PixelHeight(requestedHeight);
        int weight = style.Bold ? 700 : 0;
        string fontFace = string.IsNullOrWhiteSpace(style.FontFace)
            ? DefaultFontFace
            : style.FontFace;
        // Outside aspect mode the width is half the size as written, whatever the build makes of the height.
        int requestedWidth = realization != null && style.AspectMode != 0
            ? realization.RequestedWidth(fontFace, pixelHeight, weight, style.AspectMode)
            : FontSizes.Width(requestedHeight);
        var requests = new List<GlyphRasterRequest>(text.Length);

        foreach (Rune rune in text.EnumerateRunes())
        {
            ushort? cp932Code = null;
            try
            {
                byte[] encoded = Cp932.GetBytes(rune.ToString());
                if (encoded.Length is < 1 or > 2)
                    throw new ArgumentException(
                        $"U+{rune.Value:X4} encoded to unsupported CP932 length {encoded.Length}.",
                        nameof(text));
                cp932Code = encoded.Length == 1
                    ? encoded[0]
                    : (ushort)((encoded[0] << 8) | encoded[1]);
            }
            catch (EncoderFallbackException error)
            {
                if (policy == GlyphRasterPolicy.NativeCp932Gray4)
                    throw new ArgumentException(
                        $"U+{rune.Value:X4} is not representable in native CP932 text.",
                        nameof(text), error);
            }
            // Outside ruby, aspect mode draws a single-byte glyph in a font calibrated against that character
            // (text_create_calibrated_single_byte_font@0x451b70). Ruby requests come without a realization.
            int width = realization != null && cp932Code is { } code && code <= 0xff && !IsBlank(code)
                ? realization.SingleByteWidth(fontFace, pixelHeight, weight, code, style.AspectMode)
                : requestedWidth;
            requests.Add(new GlyphRasterRequest(
                fontFace, pixelHeight, width, weight,
                rune.Value, cp932Code, policy, antialias));
        }
        return requests;
    }

    // A raw unit of a script string (Sys4TextEncoding) asks GDI for its own code, as native does.
    private static Encoding CreateCp932() => Sys4.Sys4TextEncoding.Strict;
}
