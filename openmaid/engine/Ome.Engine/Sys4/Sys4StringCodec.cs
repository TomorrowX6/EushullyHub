using System.Text;
namespace Ome.Engine.Sys4;
/// <summary>
/// A script's inline (operand type 2) strings: dwords stored XOR 0xFFFFFFFF, bytes up to the first NUL. Native AGE
/// reads every byte before the NUL (vm_operand_read_string_buffer@0x418ff0 in SYS4433) and checks none, so every
/// such string decodes, through <see cref="Sys4TextEncoding"/>, which encodes it back byte for byte. Only a string
/// with no NUL within the limit is refused.
/// </summary>
public static class Sys4StringCodec
{
    public static (byte[]? Raw, int NDwords) DecodeRaw(IReadOnlyList<uint> dwords, int start, int limit = 4096)
    {
        int n = dwords.Count, end = Math.Min(start + limit, n);
        int byteLen = -1;
        for (int j = start; j < end; j++)
        {
            uint x = dwords[j] ^ 0xFFFFFFFFu;
            if ((x & 0xFFu) == 0) { byteLen = (j - start) * 4; break; }
            if ((x & 0xFF00u) == 0) { byteLen = (j - start) * 4 + 1; break; }
            if ((x & 0xFF0000u) == 0) { byteLen = (j - start) * 4 + 2; break; }
            if ((x & 0xFF000000u) == 0) { byteLen = (j - start) * 4 + 3; break; }
        }
        if (byteLen < 0) return (null, 0);
        if (byteLen == 0) return ([], 1);
        var s = new byte[byteLen];
        int fullDwords = byteLen >> 2;
        int offset = 0;
        for (int k = 0; k < fullDwords; k++)
        {
            uint x = dwords[start + k] ^ 0xFFFFFFFFu;
            s[offset] = (byte)x;
            s[offset + 1] = (byte)(x >> 8);
            s[offset + 2] = (byte)(x >> 16);
            s[offset + 3] = (byte)(x >> 24);
            offset += 4;
        }
        int rem = byteLen & 3;
        if (rem > 0)
        {
            uint x = dwords[start + fullDwords] ^ 0xFFFFFFFFu;
            for (int r = 0; r < rem; r++)
                s[offset + r] = (byte)(x >> (r * 8));
        }
        return (s, (byteLen / 4) + 1);
    }

    public static (string? Text, int NDwords) Decode(IReadOnlyList<uint> dwords, int start, int limit = 4096)
    {
        var (s, ndwords) = DecodeRaw(dwords, start, limit);
        if (s == null) return (null, 0);
        if (s.Length < 1) return ("", 1);
        return (Sys4TextEncoding.Strict.GetString(s), ndwords);
    }

    /// <summary>
    /// Decodes a SYS5 inline string (UTF-16LE code units stored XOR 0xFFFF in body dwords until NUL 0x0000).
    /// </summary>
    public static (string? Text, int NDwords) DecodeUtf16(IReadOnlyList<uint> dwords, int start, int limit = 4096)
    {
        int n = dwords.Count, end = Math.Min(start + limit, n);
        var sb = new StringBuilder();
        bool sawNul = false;
        int consumed = 0;
        for (int j = start; j < end; j++)
        {
            consumed++;
            uint x = dwords[j] ^ 0xFFFFFFFFu;
            char c0 = (char)(x & 0xFFFFu);
            if (c0 == '\0') { sawNul = true; break; }
            sb.Append(c0);
            char c1 = (char)((x >> 16) & 0xFFFFu);
            if (c1 == '\0') { sawNul = true; break; }
            sb.Append(c1);
        }
        if (!sawNul) return (null, 0);
        return (sb.ToString(), consumed);
    }
}
