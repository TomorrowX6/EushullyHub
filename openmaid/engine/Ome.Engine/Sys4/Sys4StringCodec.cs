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
        var raw = new List<byte>();
        bool sawNul = false;
        for (int j = start; j < end; j++)
        {
            uint x = dwords[j] ^ 0xFFFFFFFFu;
            raw.Add((byte)(x & 0xFF)); raw.Add((byte)((x >> 8) & 0xFF));
            raw.Add((byte)((x >> 16) & 0xFF)); raw.Add((byte)((x >> 24) & 0xFF));
            if (raw[^1] == 0 || raw[^2] == 0 || raw[^3] == 0 || raw[^4] == 0) { sawNul = true; break; }
        }
        if (!sawNul) return (null, 0);
        int nul = raw.IndexOf(0);
        byte[] s = raw.GetRange(0, nul < 0 ? raw.Count : nul).ToArray();
        return (s, s.Length < 1 ? 1 : (s.Length / 4) + 1);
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
