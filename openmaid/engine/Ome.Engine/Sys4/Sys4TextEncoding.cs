using System.Buffers;
using System.Text;

namespace Ome.Engine.Sys4;

/// <summary>
/// The text form of a SYS4 script's strings, which decodes any byte string and encodes it back byte for byte.
/// Native AGE keeps a string as bytes: it reads every byte before the NUL and lays out a byte below 0x80, or from
/// 0xA0 to 0xDF, as a character by itself, and any other byte as the lead of a two-byte character with the byte after
/// it (adv_text_append_horizontal_glyph_records@0x45b710; docs/engine-re.md, "Strings with control characters"). GDI
/// draws each character by its code.
/// <para>Each such character unit decodes through CP932 when CP932 decodes it to one character and encodes that
/// character back to the same bytes: ASCII and control characters, half-width katakana, JIS X 0208, NEC row 13, the
/// IBM extensions (0xFA-0xFC), the user-defined area (0xF0-0xF9, to U+E000-U+E757) and the single byte 0xA0 (to
/// U+F8F0). Any other unit decodes to one private-use scalar, <see cref="RawBase"/> plus its code (U+F0000 plus the
/// byte, or plus lead &lt;&lt; 8 | trail): the NEC-selected IBM extensions (0xED, 0xEE), whose characters CP932
/// encodes as their IBM codes; the IBM codes whose characters it encodes to NEC row 13 or JIS X 0208 (0xFA4A-0xFA54,
/// 0xFA58-0xFA5B); the unused leads 0xEB, 0xEC and 0xEF; a unit led by 0x80 or 0xFD-0xFF, which CP932 reads as two
/// characters; a bad trail byte; and a lead with no byte after it. That scalar encodes back to its bytes, and its code
/// is what the glyph request carries.</para>
/// <para>Characters from other text (Lua, language packages) encode through CP932; the encoder fallback decides what
/// happens to one it lacks.</para>
/// </summary>
public sealed class Sys4TextEncoding : Encoding
{
    /// <summary>The first raw scalar: plane 15's private-use area. A raw unit's scalar is this plus its code.</summary>
    public const int RawBase = 0xF0000;

    /// <summary>Throws on a character CP932 lacks.</summary>
    public static Sys4TextEncoding Strict { get; }

    /// <summary>Writes '?' for a character CP932 lacks, as <c>Encoding.GetEncoding(932)</c> does.</summary>
    public static Sys4TextEncoding Replacing { get; }

    // Marks a unit the active code page does not decode, or a character it does not encode, without the cost of an exception.
    private const char NotDecoded = '\uffff';
    private static readonly Encoding ProbeCp932;
    private static readonly Encoding ProbeCp936;
    // The scalar each unit decodes to: by byte for a single-byte unit, by (lead - 0x80) << 8 | trail for a two-byte
    // one. Built lazily for CP936 (GBK) when Chinese-patched scripts are enabled.
    private static readonly int[] SingleByteUnits = new int[0x100];
    private static readonly int[] DoubleByteUnits = new int[0x80 << 8];
    private static int[]? _singleByteUnits936;
    private static int[]? _doubleByteUnits936;
    private static int[]? _maiDoubleByteUnits;
    private static ushort[]? _maiEncodeMap;
    private static bool _wordMaiActive;
    private static int _activeCodePage = 932;
    private static int[] _activeSingleByteUnits = SingleByteUnits;
    private static int[] _activeDoubleByteUnits = DoubleByteUnits;

    private readonly EncoderFallback _encoderFallback;
    private Encoding _cp932;

    /// <summary>The active script code page (932 = Shift-JIS / CP932, 936 = GBK / CP936, 65001 = UTF-8).</summary>
    public static int ActiveCodePage => _activeCodePage;

    /// <summary>Whether a <c>mai/word.mai</c> SJIS-remapped Chinese translation table is currently active.</summary>
    public static bool IsWordMaiActive => _wordMaiActive;

    /// <summary>Clears any active <c>mai/word.mai</c> table and restores the active code page's native tables.</summary>
    public static void ClearWordMaiTable()
    {
        _wordMaiActive = false;
        _maiDoubleByteUnits = null;
        _maiEncodeMap = null;
        _activeSingleByteUnits = _activeCodePage == 936 ? _singleByteUnits936! : SingleByteUnits;
        _activeDoubleByteUnits = _activeCodePage == 936 ? _doubleByteUnits936! : DoubleByteUnits;
    }

    /// <summary>
    /// Builds and activates the bidirectional SJIS &lt;-&gt; Unicode table defined by a 65,536-byte <c>mai/word.mai</c>
    /// character bitmap (used by open-file Eushully Chinese patches). Characters already in standard CP932 retain their
    /// native Shift-JIS codes; remaining characters in <paramref name="wordMai"/> are packed deterministically into
    /// unused Shift-JIS double-byte slots (<c>0x81..0x9F</c>, <c>0xE0..0xEF</c>; trail <c>0x40..0x7E</c>,
    /// <c>0x80..0x9E</c>, <c>0xA0..0xFC</c>). Unclaimed slots retain standard CP932 decoding as fallback.
    /// </summary>
    public static int SetWordMaiTable(ReadOnlySpan<byte> wordMai, int slotFloor = 0x8140)
    {
        if (wordMai.Length < 0x10000)
            throw new ArgumentException("word.mai must be at least 65536 bytes.", nameof(wordMai));

        SetActiveCodePage(932);

        // 1. Build standard CP932 Unicode -> Shift-JIS table (excluding EUDC/PUA 0xF0..0xF9; IBM 0xFA..0xFC wins).
        // Use the default CP932 best-fit decoder (not ProbeCp932 with custom fallback) so duplicate NEC Row 13 / IBM
        // codes (0x8790..0x879C, 0xFA4A..0xFA5B) overwrite earlier slots identically to mai.dll's static table,
        // guarding against .NET's invalid-DBCS replacement '\u30fb' (valid only at 0x8145).
        Encoding cp932 = GetEncoding(932);
        var staticU2s = new ushort[0x10000];
        Array.Fill(staticU2s, (ushort)0x3F);
        Span<byte> one = stackalloc byte[1];
        for (int b = 0xA1; b <= 0xDF; b++)
        {
            one[0] = (byte)b;
            string s = cp932.GetString(one);
            if (s.Length == 1 && s[0] != '?' && s[0] != '\ufffd' && s[0] != '\u30fb')
                staticU2s[s[0]] = (ushort)b;
        }
        Span<byte> two = stackalloc byte[2];
        for (int lead = 0x81; lead <= 0xFC; lead++)
        {
            if (lead is >= 0xA0 and <= 0xDF || lead is >= 0xF0 and <= 0xF9) continue;
            two[0] = (byte)lead;
            for (int trail = 0x40; trail <= 0xFC; trail++)
            {
                if (trail == 0x7F) continue;
                two[1] = (byte)trail;
                ushort code = (ushort)((lead << 8) | trail);
                string s = cp932.GetString(two);
                if (s.Length == 1 && s[0] != '?' && s[0] != '\ufffd' && (s[0] != '\u30fb' || code == 0x8145))
                    staticU2s[s[0]] = code;
            }
        }

        // 2. Mark allocatable Shift-JIS 2-byte slots (matching mai.dll: leads 0x81..0x9F, 0xE0..0xEF;
        //    trails 0x40..0x7E, 0x80..0x9E, 0xA0..0xFC). Newer MaiHH.dll builds (e.g. fukan 4.72) reserve
        //    slots below 0x889F to protect Shift-JIS kana/punctuation, so Pass 2 starts at slotFloor.
        var freeSlot = new bool[0x10000];
        for (int hi = 0x81; hi <= 0xEF; hi++)
        {
            if (hi is >= 0xA0 and <= 0xDF) continue;
            for (int lo = 0x40; lo <= 0xFC; lo++)
            {
                if (lo is 0x7F or 0x9F) continue;
                int code = (hi << 8) | lo;
                if (code >= slotFloor)
                    freeSlot[code] = true;
            }
        }

        byte[] wm = wordMai[..0x10000].ToArray();
        var uniToSjis = new ushort[0x10000];
        Array.Fill(uniToSjis, (ushort)0x3F);
        for (int u = 0; u < 0x7F; u++) uniToSjis[u] = (ushort)u;

        // Pass 1: preserve native CP932 codes for characters present in both CP932 and word.mai.
        int mappedCount = 0;
        for (int u = 0x80; u < 0x10000; u++)
        {
            if (wm[u] == 0) continue;
            ushort code = staticU2s[u];
            if (code == 0x3F) continue;
            uniToSjis[u] = code;
            freeSlot[code] = false;
            wm[u] = 0;
            mappedCount++;
        }

        // Pass 2: assign remaining Unicode characters from word.mai sequentially into remaining free slots.
        int cursor = 0;
        for (int u = 0x80; u < 0x10000; u++)
        {
            // Never emit lone UTF-16 surrogates from malformed word.mai tables.
            if (u is >= 0xD800 and <= 0xDFFF) continue;
            if (wm[u] == 0) continue;
            while (cursor < 0x10000 && !freeSlot[cursor]) cursor++;
            if (cursor >= 0x10000) break;
            uniToSjis[u] = (ushort)cursor;
            cursor++;
            mappedCount++;
        }

        // 3. Build runtime decode & encode tables, keeping standard CP932 for untouched slots.
        var db = (int[])DoubleByteUnits.Clone();
        var enc = new ushort[0x10000];
        for (int u = 0x80; u < 0x10000; u++)
        {
            ushort code = uniToSjis[u];
            if ((code & 0xFF00) == 0) continue;
            int lead = code >> 8;
            int trail = code & 0xFF;
            if (lead >= 0x80)
            {
                db[((lead - 0x80) << 8) | trail] = u;
                enc[u] = code;
            }
        }

        _maiDoubleByteUnits = db;
        _maiEncodeMap = enc;
        _wordMaiActive = true;
        _activeSingleByteUnits = SingleByteUnits;
        _activeDoubleByteUnits = db;
        return mappedCount;
    }

    /// <summary>Switches script string decoding/encoding between CP932 (Japanese, default), CP936 (GBK Chinese patches),
    /// and CP65001 (UTF-8). Must be called before loading scripts.</summary>
    public static void SetActiveCodePage(int codePage)
    {
        int target = codePage switch
        {
            936 => 936,
            65001 => 65001,
            _ => 932,
        };
        if (target == 936 && _singleByteUnits936 == null)
        {
            var sb = new int[0x100];
            var db = new int[0x80 << 8];
            for (int b = 0; b < 0x100; b++) sb[b] = DecodeUnit(ProbeCp936, [(byte)b]);
            for (int lead = 0x80; lead < 0x100; lead++)
            {
                for (int trail = 0; trail < 0x100; trail++)
                    db[(lead - 0x80) << 8 | trail] = DecodeUnit(ProbeCp936, [(byte)lead, (byte)trail]);
            }
            _singleByteUnits936 = sb;
            _doubleByteUnits936 = db;
        }
        _wordMaiActive = false;
        _maiDoubleByteUnits = null;
        _maiEncodeMap = null;
        _activeCodePage = target;
        _activeSingleByteUnits = target == 936 ? _singleByteUnits936! : SingleByteUnits;
        _activeDoubleByteUnits = target == 936 ? _doubleByteUnits936! : DoubleByteUnits;
        Strict._cp932 = GetEncoding(target, Strict._encoderFallback, DecoderFallback.ExceptionFallback);
        Replacing._cp932 = GetEncoding(target, Replacing._encoderFallback, DecoderFallback.ExceptionFallback);
    }

    static Sys4TextEncoding()
    {
        RegisterProvider(CodePagesEncodingProvider.Instance);
        ProbeCp932 = GetEncoding(932, new EncoderReplacementFallback(""),
                                 new DecoderReplacementFallback(NotDecoded.ToString()));
        ProbeCp936 = GetEncoding(936, new EncoderReplacementFallback(""),
                                 new DecoderReplacementFallback(NotDecoded.ToString()));
        for (int b = 0; b < 0x100; b++) SingleByteUnits[b] = DecodeUnit(ProbeCp932, [(byte)b]);
        for (int lead = 0x80; lead < 0x100; lead++)
        {
            if (IsSingleByteUnitFor(932, (byte)lead)) continue;
            for (int trail = 0; trail < 0x100; trail++)
                DoubleByteUnits[(lead - 0x80) << 8 | trail] = DecodeUnit(ProbeCp932, [(byte)lead, (byte)trail]);
        }
        // After the provider is registered: each instance wraps the code page.
        Strict = new Sys4TextEncoding(EncoderFallback.ExceptionFallback);
        Replacing = new Sys4TextEncoding(EncoderFallback.ReplacementFallback);
    }

    private Sys4TextEncoding(EncoderFallback encoderFallback)
        : base(932, encoderFallback, DecoderFallback.ExceptionFallback)
    {
        _encoderFallback = encoderFallback;
        _cp932 = GetEncoding(932, encoderFallback, DecoderFallback.ExceptionFallback);
    }

    /// <summary>Whether native lays a byte out as a character by itself under the active code page.</summary>
    public static bool IsSingleByteUnit(byte value) => IsSingleByteUnitFor(_activeCodePage, value);

    private static bool IsSingleByteUnitFor(int codePage, byte value)
        => codePage is 936 or 65001 ? value < 0x80 : value < 0x80 || value is >= 0xA0 and <= 0xDF;

    /// <summary>Whether a scalar is a raw unit's, and its code (one byte, or lead &lt;&lt; 8 | trail).</summary>
    public static bool TryGetRawCode(int scalar, out int code)
    {
        code = scalar - RawBase;
        return code is >= 0 and <= 0xFFFF;
    }

    /// <summary>
    /// Zero-allocation, non-throwing encoding of a single Unicode scalar into its 1- or 2-byte active codepage
    /// (CP932 / CP936 / word.mai / raw unit) code. Returns false when the active codepage cannot represent
    /// <paramref name="rune"/>.
    /// </summary>
    public static bool TryEncodeRune(Rune rune, out ushort code)
    {
        int scalar = rune.Value;
        if (scalar < 0x80)
        {
            code = (ushort)scalar;
            return true;
        }
        if (TryGetRawCode(scalar, out int rawCode))
        {
            code = (ushort)rawCode;
            return true;
        }
        if (_wordMaiActive && _maiEncodeMap is { } maiMap && (uint)scalar < (uint)maiMap.Length)
        {
            ushort maiCode = maiMap[scalar];
            if (maiCode != 0)
            {
                code = maiCode;
                return true;
            }
        }

        if (_activeCodePage == 65001)
        {
            code = 0;
            return false;
        }

        Encoding probe = _activeCodePage == 936 ? ProbeCp936 : ProbeCp932;
        Span<char> chars = stackalloc char[2];
        int charLen = rune.EncodeToUtf16(chars);
        Span<byte> bytes = stackalloc byte[4];
        int byteLen = probe.GetBytes(chars[..charLen], bytes);
        if (byteLen == 1)
        {
            code = bytes[0];
            return true;
        }
        if (byteLen == 2)
        {
            code = (ushort)((bytes[0] << 8) | bytes[1]);
            return true;
        }
        code = 0;
        return false;
    }

    private static int DecodeUnit(Encoding probe, byte[] unit)
    {
        int code = unit.Length == 1 ? unit[0] : unit[0] << 8 | unit[1];
        string text = probe.GetString(unit);
        if (text.Contains(NotDecoded) || !Rune.TryGetRuneAt(text, 0, out Rune rune)
            || rune.Utf16SequenceLength != text.Length)
            return RawBase + code;
        return probe.GetBytes(text).AsSpan().SequenceEqual(unit) ? rune.Value : RawBase + code;
    }

    // ---- decoding: every unit to one scalar ----

    /// <summary>Decode raw script bytes explicitly through standard CP932 (Shift-JIS) without changing
    /// <see cref="ActiveCodePage"/> (used to rescue untranslated Shift-JIS archive scripts when CP936 is active).</summary>
    public static string DecodeCp932Bytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return "";
        int charCount = 0;
        for (int i = 0; i < bytes.Length;)
        {
            byte b = bytes[i];
            int scalar;
            if (IsSingleByteUnitFor(932, b) || i + 1 >= bytes.Length)
            {
                i++;
                scalar = IsSingleByteUnitFor(932, b) ? SingleByteUnits[b] : RawBase + b;
            }
            else
            {
                scalar = DoubleByteUnits[(b - 0x80) << 8 | bytes[i + 1]];
                i += 2;
            }
            charCount += scalar > 0xFFFF ? 2 : 1;
        }
        char[] chars = new char[charCount];
        int at = 0;
        for (int i = 0; i < bytes.Length;)
        {
            byte b = bytes[i];
            int scalar;
            if (IsSingleByteUnitFor(932, b) || i + 1 >= bytes.Length)
            {
                i++;
                scalar = IsSingleByteUnitFor(932, b) ? SingleByteUnits[b] : RawBase + b;
            }
            else
            {
                scalar = DoubleByteUnits[(b - 0x80) << 8 | bytes[i + 1]];
                i += 2;
            }
            if (scalar > 0xFFFF)
            {
                new Rune(scalar).EncodeToUtf16(chars.AsSpan(at));
                at += 2;
            }
            else
            {
                chars[at++] = (char)scalar;
            }
        }
        return new string(chars);
    }

    private static int NextUnit(ReadOnlySpan<byte> bytes, ref int i)
    {
        byte b = bytes[i];
        if (_activeCodePage == 65001)
        {
            if (b < 0x80)
            {
                i++;
                return b;
            }
            if (Rune.DecodeFromUtf8(bytes[i..], out Rune rune, out int consumed) == OperationStatus.Done
                && !TryGetRawCode(rune.Value, out _))
            {
                i += consumed;
                return rune.Value;
            }
            i++;
            return RawBase + b;
        }
        if (IsSingleByteUnit(b) || i + 1 >= bytes.Length)
        {
            i++;
            return IsSingleByteUnit(b) ? _activeSingleByteUnits[b] : RawBase + b;   // a lead with nothing after it stays raw
        }
        int scalar = _activeDoubleByteUnits[(b - 0x80) << 8 | bytes[i + 1]];
        i += 2;
        return scalar;
    }

    public override int GetCharCount(byte[] bytes, int index, int count)
    {
        ReadOnlySpan<byte> span = bytes.AsSpan(index, count);
        int chars = 0;
        for (int i = 0; i < span.Length;) chars += NextUnit(span, ref i) > 0xFFFF ? 2 : 1;
        return chars;
    }

    public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
    {
        ReadOnlySpan<byte> span = bytes.AsSpan(byteIndex, byteCount);
        int at = charIndex;
        for (int i = 0; i < span.Length;)
        {
            int scalar = NextUnit(span, ref i);
            if (scalar > 0xFFFF)
            {
                if (at + 2 > chars.Length) throw new ArgumentException("The output buffer is too small.", nameof(chars));
                new Rune(scalar).EncodeToUtf16(chars.AsSpan(at));
                at += 2;
            }
            else
            {
                if (at >= chars.Length) throw new ArgumentException("The output buffer is too small.", nameof(chars));
                chars[at++] = (char)scalar;
            }
        }
        return at - charIndex;
    }

    // ---- encoding: raw scalars to their bytes, the rest through CP932 ----

    public override int GetByteCount(char[] chars, int index, int count)
    {
        int bytes = 0;
        Walk(chars.AsSpan(index, count), text => bytes += _cp932.GetByteCount(text), code => bytes += code > 0xFF ? 2 : 1);
        return bytes;
    }

    public override int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
    {
        int at = byteIndex;
        Walk(chars.AsSpan(charIndex, charCount),
            text => at += _cp932.GetBytes(text, bytes.AsSpan(at)),
            code =>
            {
                if (code > 0xFF) bytes[at++] = (byte)(code >> 8);
                bytes[at++] = (byte)code;
            });
        return at - byteIndex;
    }

    private delegate void TextRun(ReadOnlySpan<char> text);

    // Hands each run of ordinary text to the code page and each raw or word.mai scalar to its own writer.
    private static void Walk(ReadOnlySpan<char> chars, TextRun text, Action<int> raw)
    {
        ushort[]? maiMap = _wordMaiActive ? _maiEncodeMap : null;
        int start = 0;
        for (int i = 0; i < chars.Length; i++)
        {
            if (i + 1 < chars.Length && char.IsSurrogatePair(chars[i], chars[i + 1]))
            {
                if (TryGetRawCode(char.ConvertToUtf32(chars[i], chars[i + 1]), out int code))
                {
                    if (i > start) text(chars[start..i]);
                    raw(code);
                    start = i + 2;
                    i++;
                }
                continue;
            }
            if (maiMap != null && chars[i] >= 0x80)
            {
                ushort maiCode = maiMap[chars[i]];
                if (maiCode != 0)
                {
                    if (i > start) text(chars[start..i]);
                    raw(maiCode);
                    start = i + 1;
                }
            }
        }
        if (start < chars.Length) text(chars[start..]);
    }

    public override int GetMaxByteCount(int charCount) => checked((charCount + 1) * 3);

    // A unit is one or two bytes and decodes to one scalar, at most two chars.
    public override int GetMaxCharCount(int byteCount) => checked((byteCount + 1) * 2);
}
