namespace Ome.Engine.Text;

/// <summary>
/// How a build turns the size op 0x75 (the primary font) or op 0x197 (the ruby font) gives into the height of the
/// font it creates, the LOGFONT's <c>lfHeight</c> negated (docs/engine-re.md, "Font sizes"). In every build the
/// handler sets <c>lfWidth</c> to <c>-(size / 2)</c> of the size as written, unless aspect mode calibrates it
/// (<see cref="AspectFontRealization"/>), so an adjusted height keeps the width of the size asked for.
/// </summary>
public enum FontSizeRule
{
    /// <summary>An odd size and 32 lose a pixel, and 33 becomes 31: 4.24J's text_set_primary_font_size@0x415bd0 and
    /// text_set_ruby_font_size@0x415c40, 4.15D's @0x414140 and @0x4141b0, 4.24N's @0x416520 and @0x416590. Each
    /// stores <c>-(size / 2)</c> as the width before it adjusts the height: 32 draws as -31 by -16.</summary>
    Adjusted,

    /// <summary>The size is the height: 4.33G's text_set_primary_font_size@0x4163f0 and op_0x197@0x41d530, and the
    /// builds after it (4.46E's @0x417860 and @0x4178f0). 神のラプソディ's text is 32 pixels, and native 4.46E creates
    /// ＭＳ 明朝 at -32 by -16 (a capture of its CreateFontIndirectA calls, 2026-11-28).</summary>
    AsWritten,
}

public static class FontSizes
{
    /// <summary>The size an unset font draws at.</summary>
    public const int Unset = 24;

    /// <summary>The pixel height (<c>-lfHeight</c>) of the font a build creates for <paramref name="size"/>; 24 for a
    /// size that is not above 0.</summary>
    public static int PixelHeight(this FontSizeRule rule, int size)
    {
        if (size <= 0) return Unset;
        if (rule == FontSizeRule.AsWritten) return size;
        if (size is 32 or 33) return 31;
        return (size & 1) != 0 ? size - 1 : size;
    }

    /// <summary>The <c>lfWidth</c> of the font a build creates for <paramref name="size"/> outside aspect mode: half
    /// the size as written, whatever <see cref="PixelHeight"/> makes of its height.</summary>
    public static int Width(int size) => -((size > 0 ? size : Unset) / 2);
}
