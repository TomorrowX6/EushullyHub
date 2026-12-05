using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using Ome.Engine.Model;

namespace Ome.Engine.Sys4;

/// <summary>Result of byte-level script string-pool codepage detection (CP932 Shift-JIS vs CP936 GBK vs CP65001 UTF-8).</summary>
public readonly record struct CodePageDetectionResult(
    int CodePage,
    int ScriptsInspected,
    long SjisScore,
    long GbkScore,
    int SjisKanaCount,
    int GbkCommonCount,
    int SjisInvalidCount,
    int GbkInvalidCount,
    string Reason,
    long Utf8Score = 0,
    int Utf8MultiByteCount = 0,
    int Utf8InvalidCount = 0);

/// <summary>
/// Detects whether an AGE SYS3/SYS4 game's script string pools are encoded in CP932 (Shift-JIS, Japanese)
/// or CP936 (GBK, Simplified Chinese patch) by extracting actual inline string-pool bytes (operand type 2,
/// XOR 0xFFFFFFFF) and scoring Shift-JIS vs GB2312/GBK byte distributions.
/// </summary>
public static class ScriptCodePageDetector
{
    private const int HeaderSize = 0x3C;
    private const int ArrayOpcode = 0x64;
    private const int MaxStringBytes = 4096;
    private const int MaxScriptsToInspect = 10;
    private const int SufficientNonAsciiUnits = 2000;

    public struct ScoreAccumulator
    {
        public long SjisScore;
        public long GbkScore;
        public long Utf8Score;
        public int SjisKanaCount;
        public int GbkCommonCount;
        public int Utf8MultiByteCount;
        public int Utf8CjkCount;
        public int SjisInvalidCount;
        public int GbkInvalidCount;
        public int Utf8InvalidCount;
        public int NonAsciiUnits;
    }

    private static readonly string[] PreferredUiScripts =
    [
        "MENU.BIN", "SAVE.BIN", "CONFIG.BIN", "TITLE.BIN", "TOWN.BIN",
        "SHOP.BIN", "BTL.BIN", "ITMES.BIN", "VIMES.BIN",
    ];

    /// <summary>
    /// Inspect loose `.BIN` overrides first, then catalog scripts via <paramref name="store"/>,
    /// with optional <c>SYS4INI.BIN</c>/<c>SYS3INI.BIN</c> raw title bytes as a weak tiebreaker.
    /// </summary>
    public static CodePageDetectionResult Detect(
        Sys4AssetCatalog catalog,
        IAssetStore store,
        OpcodeTable opcodeTable,
        IReadOnlyList<string>? looseRoots = null,
        string? bootScriptName = null,
        string? sys4IniPath = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(opcodeTable);

        if (catalog.IsSys5)
            return new CodePageDetectionResult(65001, 0, 0, 0, 0, 0, 0, 0, "SYS5 native UTF-16LE");

        var acc = default(ScoreAccumulator);
        var tried = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenOffsets = new HashSet<int>();
        var scratch = new byte[MaxStringBytes];
        int inspected = 0;

        // 1. Prefer loose .BIN scripts in looseRoots (patches often drop translated .BIN files loose).
        if (looseRoots != null)
        {
            foreach (string root in looseRoots)
            {
                if (inspected >= MaxScriptsToInspect || acc.NonAsciiUnits >= SufficientNonAsciiUnits)
                    break;
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;

                List<(int Priority, string Name, string Path)> candidates = [];
                try
                {
                    foreach (string path in Directory.EnumerateFiles(root))
                    {
                        string fileName = Path.GetFileName(path);
                        if (!fileName.EndsWith(".BIN", StringComparison.OrdinalIgnoreCase)) continue;
                        if (IsNonScriptBin(fileName)) continue;
                        if (tried.Contains(fileName)) continue;
                        candidates.Add((ScriptPriority(fileName, bootScriptName), fileName, path));
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                candidates.Sort(static (a, b) =>
                {
                    int cmp = a.Priority.CompareTo(b.Priority);
                    return cmp != 0 ? cmp : StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
                });

                foreach (var (_, fileName, path) in candidates)
                {
                    if (inspected >= MaxScriptsToInspect || acc.NonAsciiUnits >= SufficientNonAsciiUnits)
                        break;
                    if (!tried.Add(fileName)) continue;
                    try
                    {
                        byte[] data = File.ReadAllBytes(path);
                        if (InspectScriptBlob(data, opcodeTable, seenOffsets, scratch, ref acc))
                            inspected++;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // Ignore unreadable loose files.
                    }
                }
            }
        }

        // 2. Inspect archived/store scripts (boot script, UI scripts, SC*.BIN dialogue, INIT*.BIN).
        if (inspected < MaxScriptsToInspect && acc.NonAsciiUnits < SufficientNonAsciiUnits)
        {
            var catalogCandidates = new List<(int Priority, AssetEntry Entry)>();
            foreach (AssetEntry entry in catalog.Files)
            {
                if (entry.IsPlaceholder) continue;
                if (!entry.Name.EndsWith(".BIN", StringComparison.OrdinalIgnoreCase)) continue;
                if (IsNonScriptBin(entry.Name) || tried.Contains(entry.Name)) continue;
                catalogCandidates.Add((ScriptPriority(entry.Name, bootScriptName), entry));
            }

            catalogCandidates.Sort(static (a, b) =>
            {
                int cmp = a.Priority.CompareTo(b.Priority);
                return cmp != 0 ? cmp : StringComparer.OrdinalIgnoreCase.Compare(a.Entry.Name, b.Entry.Name);
            });

            foreach (var (_, entry) in catalogCandidates)
            {
                if (inspected >= MaxScriptsToInspect || acc.NonAsciiUnits >= SufficientNonAsciiUnits)
                    break;
                if (!tried.Add(entry.Name)) continue;
                try
                {
                    byte[] data = store.ReadAll(entry);
                    if (InspectScriptBlob(data, opcodeTable, seenOffsets, scratch, ref acc))
                        inspected++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    // Ignore unreadable entries.
                }
            }
        }

        // 3. Weak tiebreaker: raw SYS4INI.BIN / SYS3INI.BIN header title bytes when scripts had negligible CJK text.
        if (acc.SjisKanaCount + acc.GbkCommonCount + acc.Utf8MultiByteCount < 8 && !string.IsNullOrEmpty(sys4IniPath))
        {
            byte[]? titleBytes = TryReadSys4IniTitleBytes(sys4IniPath);
            if (titleBytes is { Length: > 0 })
                ScoreRawString(titleBytes, ref acc);
        }

        return FinalizeResult(acc, inspected);
    }

    /// <summary>Detect CP932 vs CP936 directly from raw script `.BIN` blobs (for unit testing & tools).</summary>
    public static CodePageDetectionResult DetectFromScripts(
        IEnumerable<byte[]> scriptBlobs,
        OpcodeTable opcodeTable,
        ReadOnlySpan<byte> fallbackTitleBytes = default)
    {
        ArgumentNullException.ThrowIfNull(scriptBlobs);
        ArgumentNullException.ThrowIfNull(opcodeTable);

        var acc = default(ScoreAccumulator);
        var seenOffsets = new HashSet<int>();
        var scratch = new byte[MaxStringBytes];
        int inspected = 0;

        foreach (byte[] data in scriptBlobs)
        {
            if (inspected >= MaxScriptsToInspect || acc.NonAsciiUnits >= SufficientNonAsciiUnits)
                break;
            if (InspectScriptBlob(data, opcodeTable, seenOffsets, scratch, ref acc))
                inspected++;
        }

        if (acc.SjisKanaCount + acc.GbkCommonCount + acc.Utf8MultiByteCount < 8 && !fallbackTitleBytes.IsEmpty)
            ScoreRawString(fallbackTitleBytes, ref acc);

        return FinalizeResult(acc, inspected);
    }

    /// <summary>Score a single raw NUL-free script string byte sequence under CP932 and CP936 hypotheses.</summary>
    public static void ScoreRawString(ReadOnlySpan<byte> bytes, ref ScoreAccumulator acc)
    {
        if (bytes.IsEmpty) return;

        bool hasNonAscii = false;
        for (int i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] >= 0x80)
            {
                hasNonAscii = true;
                break;
            }
        }
        if (!hasNonAscii) return;

        // Pass 1: Score as CP932 (Shift-JIS).
        for (int i = 0; i < bytes.Length;)
        {
            byte b = bytes[i];
            if (b < 0x80)
            {
                i++;
                continue;
            }
            if (b is >= 0xA1 and <= 0xDF)
            {
                // Single-byte half-width katakana in Shift-JIS (rare in VN scripts, whereas GB2312 Chinese
                // text consists heavily of byte pairs in 0xA1..0xFE).
                i++;
                continue;
            }
            if ((b is >= 0x81 and <= 0x9F or >= 0xE0 and <= 0xFC) && i + 1 < bytes.Length)
            {
                byte b2 = bytes[i + 1];
                if (b2 is >= 0x40 and <= 0x7E or >= 0x80 and <= 0xFC)
                {
                    acc.NonAsciiUnits++;
                    if (b == 0x82 && b2 is >= 0x9F and <= 0xF1)
                    {
                        // Shift-JIS Hiragana (strongest Japanese indicator).
                        acc.SjisScore += 6;
                        acc.SjisKanaCount++;
                    }
                    else if (b == 0x83 && b2 is >= 0x40 and <= 0x96 && b2 != 0x7F)
                    {
                        // Shift-JIS Katakana (strongest Japanese indicator).
                        acc.SjisScore += 6;
                        acc.SjisKanaCount++;
                    }
                    else if (b == 0x81 && b2 is >= 0x40 and <= 0xAC && b2 != 0x7F)
                    {
                        // JIS full-width punctuation & symbols (「」・、。！ etc.).
                        acc.SjisScore += 4;
                    }
                    else if (b == 0x82 && (b2 is >= 0x4F and <= 0x58 or >= 0x60 and <= 0x79 or >= 0x81 and <= 0x9A))
                    {
                        // Shift-JIS full-width digits / Latin.
                        acc.SjisScore += 2;
                    }
                    else if ((b == 0x88 && b2 >= 0x9F) || (b is >= 0x89 and <= 0x97) || (b == 0x98 && b2 <= 0x72))
                    {
                        // JIS X 0208 Level-1 Kanji (0x889F..0x9872).
                        acc.SjisScore += 3;
                    }
                    else if ((b == 0x98 && b2 >= 0x9F) || (b is >= 0x99 and <= 0x9F) || (b is >= 0xE0 and <= 0xEA))
                    {
                        // JIS X 0208 Level-2 Kanji.
                        acc.SjisScore += 1;
                    }
                    i += 2;
                    continue;
                }
                acc.SjisInvalidCount++;
                acc.SjisScore -= 8;
                i++;
                continue;
            }
            acc.SjisInvalidCount++;
            acc.SjisScore -= 8;
            i++;
        }

        // Pass 2: Score as CP936 (GBK / GB2312).
        for (int i = 0; i < bytes.Length;)
        {
            byte b = bytes[i];
            if (b < 0x80)
            {
                i++;
                continue;
            }
            if (b is >= 0x81 and <= 0xFE && i + 1 < bytes.Length)
            {
                byte b2 = bytes[i + 1];
                if (b2 is >= 0x40 and <= 0x7E or >= 0x80 and <= 0xFE)
                {
                    if (b is >= 0xB0 and <= 0xD7 && b2 is >= 0xA1 and <= 0xFE && !(b == 0xD7 && b2 >= 0xFA))
                    {
                        // GB2312 Level-1 Simplified Chinese (3,755 most common chars; lead 0xB0..0xD7 is NOT a SJIS lead).
                        acc.GbkScore += b2 is 0xFD or 0xFE ? 7 : 5;
                        acc.GbkCommonCount++;
                        acc.NonAsciiUnits++;
                    }
                    else if (b is 0xA1 or 0xA3 && b2 is >= 0xA1 and <= 0xFE)
                    {
                        // GB2312 punctuation & full-width ASCII (。、，！？「」“” etc.; lead 0xA1/0xA3 is NOT a SJIS lead).
                        acc.GbkScore += b2 is 0xFD or 0xFE ? 6 : 4;
                        acc.GbkCommonCount++;
                        acc.NonAsciiUnits++;
                    }
                    else if (b is >= 0xA2 and <= 0xA9 && b2 is >= 0xA1 and <= 0xFE)
                    {
                        // GB2312 symbols / kana / Greek / Cyrillic (lead 0xA2..0xA9 is NOT a SJIS lead).
                        acc.GbkScore += 2;
                        acc.GbkCommonCount++;
                        acc.NonAsciiUnits++;
                    }
                    else if (b is >= 0xD8 and <= 0xF7 && b2 is >= 0xA1 and <= 0xFE)
                    {
                        // GB2312 Level-2 Chinese. Note 0xE0..0xEA overlaps JIS L2, while 0xD8..0xDF and 0xEB..0xF7
                        // or trail 0xFD..0xFE do not overlap standard JIS L2.
                        bool outsideJisL2 = b <= 0xDF || b >= 0xEB || b2 >= 0xFD;
                        acc.GbkScore += outsideJisL2 ? 4 : 2;
                        if (outsideJisL2) acc.GbkCommonCount++;
                        acc.NonAsciiUnits++;
                    }
                    // Note: GBK/3 (lead 0x81..0xA0) and GBK/4 (trail 0x40..0xA0) overlap heavily with Shift-JIS
                    // kana/kanji/punctuation, so they receive 0 score here to prevent false CP936 detection on Japanese.
                    i += 2;
                    continue;
                }
                acc.GbkInvalidCount++;
                acc.GbkScore -= 8;
                i++;
                continue;
            }
            acc.GbkInvalidCount++;
            acc.GbkScore -= 8;
            i++;
        }

        // Pass 3: Score as CP65001 (UTF-8).
        for (int i = 0; i < bytes.Length;)
        {
            byte b = bytes[i];
            if (b < 0x80)
            {
                i++;
                continue;
            }
            if (Rune.DecodeFromUtf8(bytes[i..], out Rune rune, out int consumed) == OperationStatus.Done && consumed >= 2)
            {
                int cp = rune.Value;
                acc.Utf8MultiByteCount++;
                acc.NonAsciiUnits++;
                if (cp is (>= 0x4E00 and <= 0x9FFF) or (>= 0x3400 and <= 0x4DBF) or (>= 0xF900 and <= 0xFAFF) or (>= 0x20000 and <= 0x2FA1F))
                {
                    acc.Utf8Score += 6;
                    acc.Utf8CjkCount++;
                }
                else if (cp is (>= 0x3040 and <= 0x30FF) or (>= 0xFF61 and <= 0xFF9F))
                {
                    acc.Utf8Score += 6;
                }
                else if (cp is (>= 0x3000 and <= 0x303F) or (>= 0xFF01 and <= 0xFF60) or (>= 0x2010 and <= 0x203F) or (>= 0xFE30 and <= 0xFE4F))
                {
                    acc.Utf8Score += 4;
                    acc.Utf8CjkCount++;
                }
                else
                {
                    acc.Utf8Score += 3;
                }
                i += consumed;
                continue;
            }
            acc.Utf8InvalidCount++;
            acc.Utf8Score -= 12;
            i++;
        }
    }

    private static bool InspectScriptBlob(
        ReadOnlySpan<byte> data,
        OpcodeTable opcodeTable,
        HashSet<int> seenOffsets,
        byte[] scratch,
        ref ScoreAccumulator acc)
    {
        if (data.Length < HeaderSize || (data.Length & 3) != 0) return false;
        if (!(data[0] == (byte)'S' && data[1] == (byte)'Y' && data[2] == (byte)'S'
              && (data[3] == (byte)'4' || data[3] == (byte)'3')))
            return false;

        int nbody = (data.Length - HeaderSize) / 4;
        int messageTableOffset = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(8 + 8 * 4, 4));
        if (messageTableOffset < 0 || messageTableOffset > nbody) return false;

        seenOffsets.Clear();
        int codeEnd = messageTableOffset;
        int i = 0;
        int stringsScored = 0;

        while (i < codeEnd)
        {
            int op = (int)ReadBodyDword(data, i);
            int argc = opcodeTable.Argc(op);
            if (argc < 0) break;
            int baseI = i + 1;
            if (baseI + 2 * argc > codeEnd) break;

            for (int a = 0; a < argc; a++)
            {
                int atype = (int)ReadBodyDword(data, baseI + 2 * a);
                long aval = ReadBodyDword(data, baseI + 2 * a + 1);
                if (atype == 2 && aval >= 0 && aval < nbody)
                {
                    int strOff = (int)aval;
                    if (strOff < codeEnd) codeEnd = strOff;
                    if (seenOffsets.Add(strOff))
                    {
                        int len = DecodeRawXorString(data, nbody, strOff, scratch);
                        if (len > 0)
                        {
                            ScoreRawString(scratch.AsSpan(0, len), ref acc);
                            stringsScored++;
                        }
                    }
                }
                else if (op == ArrayOpcode && a == 1 && aval >= 0 && aval < nbody)
                {
                    if ((int)aval < codeEnd) codeEnd = (int)aval;
                }
            }
            i = baseI + 2 * argc;
        }

        return stringsScored > 0;
    }

    private static int DecodeRawXorString(ReadOnlySpan<byte> data, int nbody, int startDword, byte[] dst)
    {
        int maxDwords = Math.Min(nbody - startDword, dst.Length / 4);
        int outLen = 0;
        for (int j = 0; j < maxDwords; j++)
        {
            uint x = ReadBodyDword(data, startDword + j) ^ 0xFFFFFFFFu;
            byte b0 = (byte)(x & 0xFF);
            if (b0 == 0) return outLen;
            dst[outLen++] = b0;

            byte b1 = (byte)((x >> 8) & 0xFF);
            if (b1 == 0) return outLen;
            dst[outLen++] = b1;

            byte b2 = (byte)((x >> 16) & 0xFF);
            if (b2 == 0) return outLen;
            dst[outLen++] = b2;

            byte b3 = (byte)((x >> 24) & 0xFF);
            if (b3 == 0) return outLen;
            dst[outLen++] = b3;
        }
        return 0; // No NUL terminator within limit.
    }

    private static uint ReadBodyDword(ReadOnlySpan<byte> data, int dwordIndex)
        => BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(HeaderSize + dwordIndex * 4, 4));

    private static CodePageDetectionResult FinalizeResult(in ScoreAccumulator acc, int inspected)
    {
        long sjisPositive = Math.Max(0L, acc.SjisScore);
        long gbkPositive = Math.Max(0L, acc.GbkScore);
        bool chooseUtf8 = acc.Utf8MultiByteCount >= 4
            && acc.Utf8Score > 0
            && acc.Utf8InvalidCount * 20 <= acc.Utf8MultiByteCount
            && (acc.SjisInvalidCount > 0 || acc.GbkInvalidCount > 0
                || acc.Utf8Score > Math.Max(sjisPositive, gbkPositive) * 3 / 2);

        bool chooseGbk = !chooseUtf8
            && acc.GbkCommonCount >= 4
            && acc.GbkScore > 0
            && acc.GbkScore > sjisPositive * 3 / 2
            && acc.GbkCommonCount > acc.SjisKanaCount * 2;

        int codePage = chooseUtf8 ? 65001 : chooseGbk ? 936 : 932;
        string reason = chooseUtf8
            ? "utf8-dominant"
            : chooseGbk
                ? "gbk-dominant"
                : acc.SjisKanaCount > 0 || acc.SjisScore > 0
                    ? "sjis-dominant"
                    : "default-cp932";

        return new CodePageDetectionResult(
            codePage,
            inspected,
            acc.SjisScore,
            acc.GbkScore,
            acc.SjisKanaCount,
            acc.GbkCommonCount,
            acc.SjisInvalidCount,
            acc.GbkInvalidCount,
            reason,
            acc.Utf8Score,
            acc.Utf8MultiByteCount,
            acc.Utf8InvalidCount);
    }

    private static bool IsNonScriptBin(string fileName)
        => fileName.Equals("SYS5INI.BIN", StringComparison.OrdinalIgnoreCase)
        || fileName.Equals("SYS4INI.BIN", StringComparison.OrdinalIgnoreCase)
        || fileName.Equals("SYS3INI.BIN", StringComparison.OrdinalIgnoreCase)
        || fileName.Equals("SYS4AB.BIN", StringComparison.OrdinalIgnoreCase)
        || fileName.Equals("SYS4RK.BIN", StringComparison.OrdinalIgnoreCase)
        || fileName.Equals("SYS5AB.BIN", StringComparison.OrdinalIgnoreCase)
        || fileName.Equals("SYS5RK.BIN", StringComparison.OrdinalIgnoreCase);

    private static int ScriptPriority(string fileName, string? bootScriptName)
    {
        if (fileName.StartsWith("SC", StringComparison.OrdinalIgnoreCase)) return 0;
        foreach (string ui in PreferredUiScripts)
            if (fileName.Equals(ui, StringComparison.OrdinalIgnoreCase)) return 1;
        if (bootScriptName != null && fileName.Equals(bootScriptName, StringComparison.OrdinalIgnoreCase)) return 2;
        if (fileName.StartsWith("SYSTEM", StringComparison.OrdinalIgnoreCase)) return 2;
        if (fileName.StartsWith("INIT", StringComparison.OrdinalIgnoreCase)) return 3;
        return 4;
    }

    private static byte[]? TryReadSys4IniTitleBytes(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            if (fs.Length < 12) return null;
            int len = (int)Math.Min(256, fs.Length - 8);
            byte[] buf = new byte[len];
            fs.Position = 8;
            int read = fs.ReadAtLeast(buf, len, throwOnEndOfStream: false);
            int nul = Array.IndexOf(buf, (byte)0, 0, read);
            int actual = nul >= 0 ? nul : read;
            return actual > 0 ? buf[..actual] : null;
        }
        catch
        {
            return null;
        }
    }
}
