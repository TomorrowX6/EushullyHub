using System.Buffers;
using System.Text;
using Ome.Engine.Sys4;

namespace Ome.Engine.Text;

/// <summary>
/// How an engine build chooses the characters a horizontal ADV layout keeps on the line they overflow
/// (docs/engine-re.md, "Kamidori against Arterial, triaged"): where they come from differs between builds, so the
/// build names the source (docs/superpowers/specs/2026-11-12-engine-layering-design.md §7.3, form 3).
/// </summary>
public abstract class LineEndRule
{
    private LineEndRule() { }

    /// <summary>The same three whatever the catalog says: 4.24J's and 4.33G's layout builders
    /// (adv_text_append_horizontal_glyph_records@0x45b710 in 4.33G) compare the glyph's bytes with <c>81 41</c>,
    /// <c>81 42</c> and <c>81 76</c>.</summary>
    public static LineEndRule FixedThree { get; } = new Fixed();

    /// <summary>The catalog trailer's <c>JUSTIFYCHAR</c> values and nothing else: 4.38D's builder calls
    /// text_is_justify_character@0x457950, which compares the glyph's bytes with each entry of a list
    /// engine_initialize@0x416c00 fills from those pairs. A catalog without the key keeps no character.</summary>
    public static LineEndRule CatalogList { get; } = new Catalog();

    /// <summary>The characters for an install's settings.</summary>
    public abstract LineEndCharacters For(Sys4StartupSettings settings);

    private sealed class Fixed : LineEndRule
    {
        public override LineEndCharacters For(Sys4StartupSettings settings) => LineEndCharacters.FixedThree;
    }

    private sealed class Catalog : LineEndRule
    {
        public override LineEndCharacters For(Sys4StartupSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            return LineEndCharacters.Of(settings.JustifyCharacters);
        }
    }
}

/// <summary>
/// The characters a horizontal ADV layout does not wrap before: one that crosses the right bound stays on its line
/// (<see cref="RetainedGlyphLayoutEngine"/>). A build picks them through its <see cref="LineEndRule"/>.
/// </summary>
public sealed class LineEndCharacters
{
    // Standard Japanese + Chinese line-end forbidden-at-line-start (kinsoku) punctuation used when a Chinese
    // translation (CP936 or word.mai) is active, so GBK punctuation (lead bytes 0xA1..0xA9) and Unicode full-width
    // punctuation never dangle alone at the start of a wrapped line.
    private static readonly HashSet<int> ChineseKinsokuScalars =
    [
        '、', '。', '，', '」', '』', '！', '？', '：', '；', '）', '】', '》',
        '…', '—', '”', '’', '〕', '〉', '］', '｝', '．', '～',
    ];

    private readonly HashSet<ushort> _codes;
    private readonly HashSet<int> _unicodeScalars;

    private LineEndCharacters(IEnumerable<ushort> codes, IEnumerable<int> unicodeScalars)
    {
        _codes = [.. codes];
        _unicodeScalars = [.. unicodeScalars];
    }

    /// <summary>、 。 and 」 (<see cref="LineEndRule.FixedThree"/>).</summary>
    public static LineEndCharacters FixedThree { get; } = new([0x8141, 0x8142, 0x8176], ['、', '。', '」']);

    /// <summary>No character: every glyph that crosses the bound wraps.</summary>
    public static LineEndCharacters None { get; } = new([], []);

    /// <summary>
    /// The characters <paramref name="entries"/> name (<see cref="LineEndRule.CatalogList"/>). Native compares a
    /// glyph's one or two CP932 bytes with a whole entry, so an entry that is not exactly one character matches no
    /// glyph and is left out, as is a character the active code page lacks. Single-rune Unicode scalars are also
    /// retained so Chinese/Unicode punctuation matches cleanly under CP936 and word.mai.
    /// </summary>
    public static LineEndCharacters Of(IEnumerable<string> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        Encoding activeEncoding = Sys4TextEncoding.Strict;
        bool isGbk = Sys4TextEncoding.ActiveCodePage == 936;
        var codes = new List<ushort>();
        var scalars = new List<int>();
        foreach (string entry in entries)
        {
            if (string.IsNullOrEmpty(entry)) continue;
            if (Rune.DecodeFromUtf16(entry, out Rune rune, out int consumed) == OperationStatus.Done
                && consumed == entry.Length)
                scalars.Add(rune.Value);

            byte[] bytes;
            try { bytes = activeEncoding.GetBytes(entry); }
            catch (EncoderFallbackException) { continue; }
            if (bytes.Length == 1)
                codes.Add(bytes[0]);
            else if (bytes.Length == 2
                     && (isGbk
                         ? bytes[0] is >= 0x81 and <= 0xfe
                         : bytes[0] is >= 0x81 and <= 0x9f or >= 0xe0 and <= 0xfc))
                codes.Add((ushort)(bytes[0] << 8 | bytes[1]));
        }
        return new LineEndCharacters(codes, scalars);
    }

    /// <summary>The CP932/active-codepage codes, a single byte as its value and a double byte as lead × 256 + trail.</summary>
    public IReadOnlyCollection<ushort> Codes => _codes;

    /// <summary>The Unicode scalars explicitly registered in this line-end character set.</summary>
    public IReadOnlyCollection<int> UnicodeScalars => _unicodeScalars;

    /// <summary>Whether a glyph with this CP932 code stays on the line it overflows.</summary>
    public bool Contains(ushort cp932) => _codes.Contains(cp932);

    /// <summary>Whether <paramref name="request"/> stays on the line it overflows. Under CP936 or word.mai, matches
    /// by Unicode scalar (including standard Chinese/Japanese closing punctuation whenever any kinsoku rule is active);
    /// under native CP932, matches the configured CP932 code first and falls back to Unicode scalar when no code is set.</summary>
    public bool Contains(GlyphRasterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (Sys4TextEncoding.ActiveCodePage is 936 or 65001 || Sys4TextEncoding.IsWordMaiActive)
        {
            if (_unicodeScalars.Contains(request.UnicodeScalar)) return true;
            return (_codes.Count > 0 || _unicodeScalars.Count > 0)
                   && ChineseKinsokuScalars.Contains(request.UnicodeScalar);
        }
        if (request.Cp932Code is ushort code) return _codes.Contains(code);
        return _unicodeScalars.Contains(request.UnicodeScalar);
    }
}
