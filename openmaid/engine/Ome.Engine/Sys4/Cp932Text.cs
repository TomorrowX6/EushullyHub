using System.Buffers;
using System.Text;
using Ome.Engine.Text;

namespace Ome.Engine.Sys4;

public enum FullwidthTextValidationError
{
    None,
    TooLong,
    NonDoubleByteCharacter,
}

/// <summary>AGE's Japanese-locale byte-string operations used by INPUTNAME.</summary>
public static class Cp932Text
{
    public const int NativeNameByteLimit = 16;

    // Active script encoding (CP932, CP932 + mai/word.mai remapping table, CP936, or UTF-8) with '?' fallback.
    private static Encoding ActiveEncoding => Sys4TextEncoding.Replacing;

    private static bool UsesGbkByteRules(Encoding encoding)
        => encoding is Sys4TextEncoding ? Sys4TextEncoding.ActiveCodePage == 936 : encoding.CodePage == 936;

    private static bool UsesUtf8ByteRules(Encoding encoding)
        => encoding is Sys4TextEncoding ? Sys4TextEncoding.ActiveCodePage == 65001 : encoding.CodePage == 65001;

    private static int Utf8UnitLength(ReadOnlySpan<byte> bytes, int offset)
    {
        if (bytes[offset] < 0x80) return 1;
        return Rune.DecodeFromUtf8(bytes[offset..], out _, out int consumed) == OperationStatus.Done
            ? consumed
            : 1;
    }

    private static bool IsLeadByte(byte value, bool gbk)
        => gbk
            ? value is >= 0x81 and <= 0xfe
            : value is >= 0x81 and <= 0x9f or >= 0xe0 and <= 0xfc;

    private static bool IsTrailByte(byte value, bool gbk)
        => gbk
            ? value is >= 0x40 and <= 0xfe
            : value is >= 0x40 and <= 0x7e or >= 0x80 and <= 0xfc;

    private static byte[] EncodeCString(string value, Encoding encoding)
    {
        int nul = value.IndexOf('\0');
        return encoding.GetBytes(nul < 0 ? value : value[..nul]);
    }

    public static int CharacterLength(string value, Encoding encoding)
    {
        bool utf8 = UsesUtf8ByteRules(encoding);
        bool gbk = UsesGbkByteRules(encoding);
        byte[] bytes = EncodeCString(value, encoding);
        int count = 0;
        for (int offset = 0; offset < bytes.Length; count++)
        {
            if (utf8)
                offset += Utf8UnitLength(bytes, offset);
            else if (IsLeadByte(bytes[offset], gbk) && offset + 1 < bytes.Length
                                                    && IsTrailByte(bytes[offset + 1], gbk))
                offset += 2;
            else
                offset++;
        }
        return count;
    }

    public static string Substring(
        string value, int start, int count, Encoding encoding)
    {
        bool utf8 = UsesUtf8ByteRules(encoding);
        bool gbk = UsesGbkByteRules(encoding);
        byte[] bytes = EncodeCString(value, encoding);
        var characters = new List<(int Offset, int Length)>();
        for (int offset = 0; offset < bytes.Length;)
        {
            int length = utf8
                ? Utf8UnitLength(bytes, offset)
                : IsLeadByte(bytes[offset], gbk) && offset + 1 < bytes.Length
                                                 && IsTrailByte(bytes[offset + 1], gbk)
                    ? 2
                    : 1;
            characters.Add((offset, length));
            offset += length;
        }

        int end = unchecked(start + count);
        if (end < 1 || end > characters.Count) end = characters.Count;

        using var selected = new MemoryStream();
        for (int index = 0; index < characters.Count; index++)
        {
            if (index < start || index >= end) continue;
            (int offset, int length) = characters[index];
            selected.Write(bytes, offset, length);
        }
        return encoding.GetString(selected.ToArray());
    }

    /// <summary>
    /// AGE 4.38D's SBSubstr (op 0x2c7): <paramref name="count"/> bytes of the string from byte
    /// <paramref name="start"/>, kept from splitting a double-byte character. A start in the middle of one moves past
    /// its second byte (<paramref name="startMoved"/>), and an end in the middle of one drops its first byte
    /// (<paramref name="endMoved"/>); native traces a warning for each. A start at or past the string's end, compared
    /// unsigned, or a count below 1 gives the empty string. Lead bytes follow <paramref name="encoding"/>:
    /// <c>0x81..0xFE</c> for CP936 (GBK) and <c>0x81..0x9F</c> or <c>&gt;= 0xE0</c> for CP932 (Shift-JIS).
    /// </summary>
    public static string ByteSubstring(string value, int start, int count, Encoding encoding,
                                       out bool startMoved, out bool endMoved)
    {
        startMoved = endMoved = false;
        bool utf8 = UsesUtf8ByteRules(encoding);
        bool gbk = UsesGbkByteRules(encoding);
        byte[] bytes = EncodeCString(value, encoding);
        if (unchecked((uint)start) >= (uint)bytes.Length || count < 1) return "";
        if (utf8)
        {
            if (start > 0 && Utf8SequenceEndCrossing(bytes, start) is { } nextStart && nextStart <= bytes.Length)
            {
                startMoved = true;
                int delta = nextStart - start;
                start = nextStart;
                count -= delta;
            }
            if (start >= bytes.Length || count <= 0) return "";
            int endLimit = (int)System.Math.Min((long)start + count, bytes.Length);
            if (endLimit < bytes.Length && Utf8SequenceStartCrossing(bytes, endLimit) is { } prevEnd && prevEnd >= start)
            {
                endMoved = true;
                count = prevEnd - start;
            }
            int availUtf8 = bytes.Length - start;
            if (availUtf8 <= 0 || count <= 0) return "";
            return encoding.GetString(bytes, start, System.Math.Min(count, availUtf8));
        }
        if (start > 0 && LeadByteEndsAt(bytes, start, gbk) is { } first && first < bytes.Length)
        {
            startMoved = true;
            start++;
            count--;
        }
        int end = unchecked(start + count);
        if (end > 0 && LeadByteEndsAt(bytes, end, gbk) is { } last && last < bytes.Length)
        {
            endMoved = true;
            count--;
        }
        int available = bytes.Length - start;
        if (available <= 0 || count <= 0) return "";
        return encoding.GetString(bytes, start, System.Math.Min(count, available));

        static int? Utf8SequenceEndCrossing(byte[] bytes, int pos)
        {
            int idx = 0;
            while (idx < bytes.Length)
            {
                int len = Utf8UnitLength(bytes, idx);
                if (idx < pos && pos < idx + len) return idx + len;
                if (idx >= pos) return null;
                idx += len;
            }
            return null;
        }

        static int? Utf8SequenceStartCrossing(byte[] bytes, int pos)
        {
            int idx = 0;
            while (idx < bytes.Length)
            {
                int len = Utf8UnitLength(bytes, idx);
                if (idx < pos && pos < idx + len) return idx;
                if (idx >= pos) return null;
                idx += len;
            }
            return null;
        }

        // Native walks the bytes before the limit; the count it stopped at, when the last byte walked is the first of
        // a double-byte character, and null otherwise.
        static int? LeadByteEndsAt(byte[] bytes, int limit, bool gbk)
        {
            bool lead = false;
            int index = 0;
            for (; index < limit && index < bytes.Length; index++)
                lead = !lead && (gbk
                    ? bytes[index] is >= 0x81 and <= 0xfe
                    : bytes[index] is >= 0x81 and <= 0x9f || bytes[index] >= 0xe0);
            return lead ? index : null;
        }
    }

    /// <summary>
    /// AGE 4.24J's and 4.33G's op 0x2c7: std::string's substr(<paramref name="start"/>, <paramref name="count"/>) of the
    /// string's bytes, with no care for double-byte characters. The count is unsigned, so a negative one takes the rest
    /// of the string. A start past the end, compared unsigned, is null: native throws out_of_range there. A start at the
    /// end gives the empty string. An interval that cuts a double-byte character keeps the lone byte, as native does;
    /// the VM's <see cref="Sys4TextEncoding"/> holds it as a private-use character.
    /// </summary>
    public static string? PlainByteSubstring(string value, int start, int count, Encoding encoding)
    {
        byte[] bytes = EncodeCString(value, encoding);
        if (unchecked((uint)start) > (uint)bytes.Length) return null;
        int available = bytes.Length - start;
        int length = unchecked((uint)count) < (uint)available ? count : available;
        return encoding.GetString(bytes, start, length);
    }

    public static FullwidthTextValidationError ValidateFullwidthName(
        string value, Encoding encoding, int byteLimit = NativeNameByteLimit)
    {
        bool utf8 = UsesUtf8ByteRules(encoding);
        if (utf8)
        {
            int nul = value.IndexOf('\0');
            ReadOnlySpan<char> slice = nul < 0 ? value.AsSpan() : value.AsSpan(0, nul);
            long cellBytes = 0;
            bool hasNonDoubleByte = false;
            foreach (Rune rune in slice.EnumerateRunes())
            {
                bool isFullwidth = rune.Value >= 0x80 && CharacterCells.IsWide(rune.Value);
                cellBytes += isFullwidth ? 2 : 1;
                if (!isFullwidth) hasNonDoubleByte = true;
            }
            if (cellBytes > byteLimit) return FullwidthTextValidationError.TooLong;
            return hasNonDoubleByte
                ? FullwidthTextValidationError.NonDoubleByteCharacter
                : FullwidthTextValidationError.None;
        }

        bool gbk = UsesGbkByteRules(encoding);
        byte[] bytes = EncodeCString(value, encoding);
        if (bytes.Length > byteLimit) return FullwidthTextValidationError.TooLong;

        for (int offset = 0; offset < bytes.Length; offset += 2)
        {
            if (offset + 1 >= bytes.Length
                || !IsLeadByte(bytes[offset], gbk)
                || !IsTrailByte(bytes[offset + 1], gbk))
                return FullwidthTextValidationError.NonDoubleByteCharacter;
        }
        return FullwidthTextValidationError.None;
    }

    public static FullwidthTextValidationError ValidateFullwidthName(
        string value, int byteLimit = NativeNameByteLimit)
        => ValidateFullwidthName(value, ActiveEncoding, byteLimit);

    /// <summary>A result of more than <paramref name="byteLimit"/> encoded bytes is too long, whatever its characters:
    /// 創刻のアテリアル's dialog 10 (AGERC.DLL <c>+0x1760</c>, 字数オーバーです over 24).</summary>
    public static FullwidthTextValidationError ValidateByteLength(string value, int byteLimit)
        => EncodeCString(value, ActiveEncoding).Length > byteLimit
            ? FullwidthTextValidationError.TooLong
            : FullwidthTextValidationError.None;

    /// <summary>
    /// The longest prefix of <paramref name="value"/> whose width fits <paramref name="maxWidth"/>, a double-byte
    /// character counting <paramref name="doubleByteWidth"/> and any other byte <paramref name="singleByteWidth"/>: 魔導巧殻's
    /// dialog 10 (AGERC.DLL <c>+0x17c0</c>, 15, 8 and 564), which shows no error and keeps the prefix. A character is
    /// double-byte when its encoded bytes start with a lead byte and follow with a trail byte under the active script
    /// encoding (CP932, CP932 + <c>word.mai</c>, or CP936). Slices the original Unicode input so kept characters never
    /// degrade to fallback placeholders.
    /// </summary>
    public static string WidthPrefix(string value, int doubleByteWidth, int singleByteWidth, int maxWidth)
    {
        int nul = value.IndexOf('\0');
        int limit = nul < 0 ? value.Length : nul;
        Encoding encoding = ActiveEncoding;
        bool utf8 = UsesUtf8ByteRules(encoding);
        bool gbk = UsesGbkByteRules(encoding);
        Span<byte> encoded = stackalloc byte[8];
        int width = 0;
        int charEnd = 0;
        while (charEnd < limit)
        {
            int charStep = charEnd + 1 < limit && char.IsSurrogatePair(value[charEnd], value[charEnd + 1]) ? 2 : 1;
            int unitWidth = 0;
            if (utf8 && Rune.DecodeFromUtf16(value.AsSpan(charEnd, charStep), out Rune rune, out _) == OperationStatus.Done)
            {
                unitWidth = CharacterCells.HalfCells(rune.Value) == 2 ? doubleByteWidth : singleByteWidth;
            }
            else
            {
                int byteCount = encoding.GetBytes(value.AsSpan(charEnd, charStep), encoded);
                for (int off = 0; off < byteCount;)
                {
                    bool doubleByte = off + 1 < byteCount && IsLeadByte(encoded[off], gbk) && IsTrailByte(encoded[off + 1], gbk);
                    unitWidth += doubleByte ? doubleByteWidth : singleByteWidth;
                    off += doubleByte ? 2 : 1;
                }
            }
            if (width + unitWidth > maxWidth) break;
            width += unitWidth;
            charEnd += charStep;
        }
        return charEnd == value.Length ? value : value[..charEnd];
    }
}
