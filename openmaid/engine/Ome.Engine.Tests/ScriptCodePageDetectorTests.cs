using System.Buffers.Binary;
using System.Text;
using Ome.Engine.Model;
using Ome.Engine.Sys4;
using Xunit;

[Collection("Sys4TextEncoding")]
public class ScriptCodePageDetectorTests
{
    private static readonly Encoding Cp932;
    private static readonly Encoding Cp936;
    private static readonly OpcodeTable MinimalTable;

    static ScriptCodePageDetectorTests()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Cp932 = Encoding.GetEncoding(932);
        Cp936 = Encoding.GetEncoding(936);
        MinimalTable = OpcodeTableJson.LoadEmbedded("SYS4415");
    }

    /// <summary>Builds a valid SYS4 script binary containing the given raw (pre-encoded) strings.</summary>
    private static byte[] BuildRawScript(params byte[][] rawStrings)
    {
        // Use op 0x6e (ShowText) with 1 string operand (type=2) per string, terminated by op 0x02 (Exit).
        int argc6e = MinimalTable.Argc(0x6e);
        int codeLen = rawStrings.Length * (1 + 2 * argc6e) + 1;

        var strDwords = new List<uint>();
        var strOffsets = new int[rawStrings.Length];
        for (int i = 0; i < rawStrings.Length; i++)
        {
            strOffsets[i] = codeLen + strDwords.Count;
            byte[] s = rawStrings[i];
            int padded = ((s.Length + 1) + 3) & ~3;
            byte[] buf = new byte[padded];
            s.CopyTo(buf, 0);
            for (int b = 0; b < padded; b += 4)
            {
                uint le = BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(b, 4));
                strDwords.Add(le ^ 0xFFFFFFFFu);
            }
        }

        var body = new List<uint>(codeLen + strDwords.Count);
        for (int i = 0; i < rawStrings.Length; i++)
        {
            body.Add(0x6eu);
            for (int a = 0; a < argc6e; a++)
            {
                if (a == 0)
                {
                    body.Add(2u);
                    body.Add((uint)strOffsets[i]);
                }
                else
                {
                    body.Add(0u);
                    body.Add(0u);
                }
            }
        }
        body.Add(0x02u); // exit
        body.AddRange(strDwords);

        byte[] result = new byte[0x3C + body.Count * 4];
        Encoding.ASCII.GetBytes("SYS4415 ").CopyTo(result, 0);
        // fields[8] = messageTableOffset = codeLen
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 + 8 * 4, 4), codeLen);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 + 10 * 4, 4), codeLen);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 + 12 * 4, 4), codeLen);
        for (int i = 0; i < body.Count; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(0x3C + i * 4, 4), body[i]);
        return result;
    }

    [Fact]
    public void DetectsJapaneseCp932IncludingMadouKoukakuTerms()
    {
        byte[] script = BuildRawScript(
            Cp932.GetBytes("アイテム"),
            Cp932.GetBytes("周回ボーナス"),
            Cp932.GetBytes("魔導巧殻 ～闇の月女神は導国で詠う～"),
            Cp932.GetBytes("「よし、これでこっちの動きは封じた！」"));

        CodePageDetectionResult result = ScriptCodePageDetector.DetectFromScripts([script], MinimalTable);

        Assert.Equal(932, result.CodePage);
        Assert.Equal(1, result.ScriptsInspected);
        Assert.True(result.SjisKanaCount > 10);
        Assert.True(result.SjisScore > result.GbkScore);
    }

    [Fact]
    public void DetectsJapaneseKanjiOnlyScriptAsCp932WithoutFalsePositive()
    {
        byte[] script = BuildRawScript(
            Cp932.GetBytes("魔導巧殻"),
            Cp932.GetBytes("戦女神"),
            Cp932.GetBytes("周回"),
            Cp932.GetBytes("攻撃力防御力魔力"));

        CodePageDetectionResult result = ScriptCodePageDetector.DetectFromScripts([script], MinimalTable);

        Assert.Equal(932, result.CodePage);
        Assert.Equal(0, result.GbkCommonCount);
    }

    [Fact]
    public void DetectsSimplifiedChineseCp936GbkPatchScripts()
    {
        byte[] script = BuildRawScript(
            Cp936.GetBytes("开始游戏"),
            Cp936.GetBytes("读取存档"),
            Cp936.GetBytes("魔导巧壳 简体中文汉化版"),
            Cp936.GetBytes("「欢迎来到游戏世界，请确认你的存档位置！」"),
            Cp936.GetBytes("一二三四五正数明暗道具装备周回继承"));

        CodePageDetectionResult result = ScriptCodePageDetector.DetectFromScripts([script], MinimalTable);

        Assert.Equal(936, result.CodePage);
        Assert.Equal(1, result.ScriptsInspected);
        Assert.True(result.GbkCommonCount > 20);
        Assert.True(result.GbkScore > result.SjisScore);
    }

    [Fact]
    public void DetectsUtf8ChinesePatchScripts()
    {
        byte[] script = BuildRawScript(
            Encoding.UTF8.GetBytes("开始游戏"),
            Encoding.UTF8.GetBytes("读取存档"),
            Encoding.UTF8.GetBytes("幻燐的姬将军2 UTF-8 汉化版"),
            Encoding.UTF8.GetBytes("「欢迎来到游戏世界，请确认你的存档位置！」"));

        CodePageDetectionResult result = ScriptCodePageDetector.DetectFromScripts([script], MinimalTable);

        Assert.Equal(65001, result.CodePage);
        Assert.Equal(1, result.ScriptsInspected);
        Assert.Equal(0, result.Utf8InvalidCount);
        Assert.True(result.Utf8MultiByteCount > 20);
        Assert.Equal("utf8-dominant", result.Reason);
    }

    [Fact]
    public void Sys4LoaderDecodesUtf8ScriptsAndRescuesUntranslatedShiftJisArchiveScripts()
    {
        int prev = Sys4TextEncoding.ActiveCodePage;
        try
        {
            Sys4TextEncoding.SetActiveCodePage(65001);

            byte[] utf8Blob = BuildRawScript(
                Encoding.UTF8.GetBytes("「UTF-8 简体中文与繁體中文測試！」"),
                Encoding.UTF8.GetBytes("HP 999 / MP 500"));
            Script utf8Script = Sys4Loader.Parse(utf8Blob, MinimalTable, "SC000.BIN");
            Assert.Contains("「UTF-8 简体中文与繁體中文測試！」", utf8Script.Strings.Values);
            Assert.Contains("HP 999 / MP 500", utf8Script.Strings.Values);

            byte[] sjisArchiveBlob = BuildRawScript(
                Cp932.GetBytes("「これは未翻訳の日本語スクリプトです。」"),
                Cp932.GetBytes("アイテムと周回ボーナス"));
            Script sjisScript = Sys4Loader.Parse(sjisArchiveBlob, MinimalTable, "ARCH.BIN");
            Assert.Contains("「これは未翻訳の日本語スクリプトです。」", sjisScript.Strings.Values);
            Assert.Contains("アイテムと周回ボーナス", sjisScript.Strings.Values);
        }
        finally
        {
            Sys4TextEncoding.SetActiveCodePage(prev);
        }
    }

    [Fact]
    public void LooseGbkPatchScriptsOverrideArchivedJapaneseScripts()
    {
        string temp = Directory.CreateTempSubdirectory("ome-cp-detect-").FullName;
        string archives = Path.Combine(temp, "archives");
        string loose = Path.Combine(temp, "loose");
        Directory.CreateDirectory(archives);
        Directory.CreateDirectory(loose);
        try
        {
            byte[] jpScript = BuildRawScript(
                Cp932.GetBytes("「これは日本語のスクリプトです。アイテムと周回。」"));
            byte[] cnScript = BuildRawScript(
                Cp936.GetBytes("「这是简体中文汉化补丁脚本。道具装备、读取存档、开始游戏！」"));

            File.WriteAllBytes(Path.Combine(archives, "DATA.ALF"), jpScript);
            byte[] catalogBytes = BuildCatalogWithSingleArchiveEntry("SC0000.BIN", jpScript.Length);
            var catalog = Sys4AssetCatalog.Parse(catalogBytes);

            // Without loose Chinese scripts -> detects CP932 from archive.
            using (var jpStore = new Sys4AssetStore(catalog, archives, loose))
            {
                CodePageDetectionResult jpRes = ScriptCodePageDetector.Detect(
                    catalog, jpStore, MinimalTable, [loose], "SC0000.BIN");
                Assert.Equal(932, jpRes.CodePage);
            }

            // Drop a loose GBK SC0000.BIN -> loose root is inspected first and detects CP936!
            File.WriteAllBytes(Path.Combine(loose, "SC0000.BIN"), cnScript);
            using (var cnStore = new Sys4AssetStore(catalog, archives, loose))
            {
                CodePageDetectionResult cnRes = ScriptCodePageDetector.Detect(
                    catalog, cnStore, MinimalTable, [loose], "SC0000.BIN");
                Assert.Equal(936, cnRes.CodePage);
            }
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void PureAsciiScriptDefaultsToCp932AndUsesTitleTiebreaker()
    {
        byte[] asciiScript = BuildRawScript(
            Encoding.ASCII.GetBytes("SYSTEM4"),
            Encoding.ASCII.GetBytes("INITCONFIG"));

        CodePageDetectionResult plain = ScriptCodePageDetector.DetectFromScripts([asciiScript], MinimalTable);
        Assert.Equal(932, plain.CodePage);

        CodePageDetectionResult gbkTitle = ScriptCodePageDetector.DetectFromScripts(
            [asciiScript], MinimalTable, Cp936.GetBytes("战女神零汉化测试版"));
        Assert.Equal(936, gbkTitle.CodePage);

        CodePageDetectionResult jpTitle = ScriptCodePageDetector.DetectFromScripts(
            [asciiScript], MinimalTable, Cp932.GetBytes("戦女神ＺＥＲＯ"));
        Assert.Equal(932, jpTitle.CodePage);
    }

    [Fact]
    public void TryEncodeRuneMatchesStrictCp932WithoutThrowing()
    {
        int prev = Sys4TextEncoding.ActiveCodePage;
        try
        {
            Sys4TextEncoding.SetActiveCodePage(932);
            Assert.True(Sys4TextEncoding.TryEncodeRune(new Rune('A'), out ushort aCode));
            Assert.Equal((ushort)0x41, aCode);

            Assert.True(Sys4TextEncoding.TryEncodeRune(new Rune('あ'), out ushort hiragana));
            Assert.Equal((ushort)0x82A0, hiragana);

            Assert.True(Sys4TextEncoding.TryEncodeRune(new Rune(Sys4TextEncoding.RawBase + 0xED40), out ushort raw));
            Assert.Equal((ushort)0xED40, raw);

            Assert.False(Sys4TextEncoding.TryEncodeRune(new Rune('é'), out _));
        }
        finally
        {
            Sys4TextEncoding.SetActiveCodePage(prev);
        }
    }

    private static byte[] BuildCatalogWithSingleArchiveEntry(string fileName, int size)
    {
        var blob = new byte[4 + 256 + 4 + 64 + 16 + 4 + 4];
        int p = 0;
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(p, 4), 1); p += 4;
        Encoding.ASCII.GetBytes("DATA.ALF").CopyTo(blob, p); p += 256;
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(p, 4), 1); p += 4;
        Encoding.ASCII.GetBytes(fileName).CopyTo(blob, p); p += 64;
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(p, 4), 0); p += 4; // arcId
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(p, 4), 0); p += 4; // fileNumber
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(p, 4), 0); p += 4; // offset
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(p, 4), checked((uint)size)); p += 4; // size
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(p, 4), 0); p += 4; // VM metadata
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(p, 4), 0); // strings size
        return SyntheticCatalog.Wrap(blob);
    }
}
