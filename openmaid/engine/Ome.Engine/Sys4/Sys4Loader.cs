using Ome.Engine.Model;
using System.Buffers.Binary;
using System.Text;
namespace Ome.Engine.Sys4;
public static class Sys4Loader
{
    private const int HeaderSize = 0x3C, BodyOff = 0x3C, Sys5HeaderSize = 0x44, Sys5BodyOff = 0x44, NumFields = 13, ArrayOpcode = 0x64;

    public static Script Load(string path, OpcodeTable table)
        => Parse(File.ReadAllBytes(path), table, Path.GetFileName(path));

    public static Script Parse(byte[] data, OpcodeTable table, string name = "", uint packedId = 0)
    {
        bool isSys5 = data.Length >= Sys5HeaderSize
            && data[0] == (byte)'S' && data[1] == 0
            && data[2] == (byte)'Y' && data[3] == 0
            && data[4] == (byte)'S' && data[5] == 0
            && data[6] == (byte)'5' && data[7] == 0;
        int headerSize = isSys5 ? Sys5HeaderSize : HeaderSize;
        int bodyOff = isSys5 ? Sys5BodyOff : BodyOff;
        if (data.Length < headerSize) throw new InvalidDataException($"{name}: too small");
        if (!isSys5 && !(data[0] == (byte)'S' && data[1] == (byte)'Y' && data[2] == (byte)'S'
              && (data[3] == (byte)'4' || data[3] == (byte)'3')))
            throw new InvalidDataException($"{name}: bad magic");
        if (data.Length % 4 != 0) throw new InvalidDataException($"{name}: not dword-aligned");
        string engineRevision = isSys5
            ? Encoding.Unicode.GetString(data, 0, 16).TrimEnd('\0', ' ')
            : Encoding.ASCII.GetString(data, 0, 8).TrimEnd('\0', ' ');

        var fields = new int[NumFields];
        int fieldBase = isSys5 ? 16 : 8;
        for (int k = 0; k < NumFields; k++) fields[k] = BitConverter.ToInt32(data, fieldBase + k * 4);
        int nbody = (data.Length - bodyOff) / 4;
        var dw = new uint[nbody];
        if (nbody > 0)
        {
            if (BitConverter.IsLittleEndian)
                Buffer.BlockCopy(data, bodyOff, dw, 0, nbody * 4);
            else
                for (int k = 0; k < nbody; k++) dw[k] = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(bodyOff + k * 4, 4));
        }

        var header = new ScriptHeader(fields[0], fields[1], fields[2], fields[3], fields[4], fields[5]);
        // F8 is both the T1 table's offset and the end of code, so it is checked before the code is decoded.
        int messageCount = fields[7];
        int messageTableOffset = fields[8];
        if (messageCount < 0 || messageTableOffset < 0
            || messageTableOffset > nbody || messageCount > nbody - messageTableOffset)
            throw new InvalidDataException($"{name}: invalid T1 read-message table");
        var (instrs, idxByOff, strings) = DecodeCode(
            dw, fields, nbody, table, engineRevision, name, packedId, isSys5);
        int[] messageOffsets = ReadOffsetTable(dw, messageCount, messageTableOffset, nbody, name, "T1 read-message");
        int[] scriptCallOffsets = ReadOffsetTable(dw, fields[9], fields[10], nbody, name, "T2 script-call");
        int[] localCallOffsets = ReadOffsetTable(dw, fields[11], fields[12], nbody, name, "T3 local-call");
        return new Script
        {
            Name = name,
            EngineRevision = engineRevision,
            PackedId = packedId,
            Header = header,
            Instructions = instrs,
            IndexByOffset = idxByOff,
            Strings = strings,
            BodyDwords = dw,
            ReadMessageOffsets = messageOffsets,
            ScriptCallOffsets = scriptCallOffsets,
            LocalCallOffsets = localCallOffsets,
        };
    }

    private static int[] ReadOffsetTable(
        uint[] body, int count, int offset, int bodyLength, string name, string tableName)
    {
        if (count < 0 || offset < 0 || offset > bodyLength || count > bodyLength - offset)
            throw new InvalidDataException($"{name}: invalid {tableName} table");
        int[] offsets = new int[count];
        for (int k = 0; k < count; k++)
        {
            uint value = body[offset + k];
            if (value > int.MaxValue) throw new InvalidDataException($"{name}: invalid {tableName} table entry {k}");
            offsets[k] = (int)value;
        }
        return offsets;
    }

    private static (Instruction[], Dictionary<int, int>, Dictionary<int, string>)
        DecodeCode(uint[] dw, int[] fields, int nbody, OpcodeTable table,
                   string engineRevision, string scriptName, uint packedId, bool isSys5)
    {
        int codeEnd = fields[8];                       // F8; shrinks to first inline string/array offset
        int estimatedInstrs = Math.Max(16, codeEnd / 5);
        var instrs = new List<Instruction>(estimatedInstrs);
        var idx = new Dictionary<int, int>(estimatedInstrs);
        var strings = new Dictionary<int, string>();
        int i = 0;
        int lastOp = -1;
        bool hasAppendedStrings = false;
        bool checkCp932Fallback = !isSys5 && Sys4TextEncoding.ActiveCodePage is 936 or 65001 && !Sys4TextEncoding.IsWordMaiActive;
        Dictionary<int, byte[]>? rawStrings = checkCp932Fallback ? new Dictionary<int, byte[]>() : null;
        var scriptAcc = default(ScriptCodePageDetector.ScoreAccumulator);

        while (i < codeEnd)
        {
            int op = (int)dw[i];
            int argc = table.Argc(op);
            if (argc < 0)
            {
                // Translation patch repackers (e.g. mai/sc/ and ZodGame CN patches) append new
                // strings past T1/T2/T3 (>= F8) and leave the original inline string pool orphaned
                // between the final bytecode terminator (0x01/0x02/0x05/0x09/0x8c) and F8. Native
                // AGE stops at control-flow terminators and never decodes orphaned dead string bytes.
                if (hasAppendedStrings && lastOp is 0x01 or 0x02 or 0x05 or 0x09 or 0x8c)
                    break;
                throw new Sys4OpcodeDecodeException(
                    Sys4OpcodeDecodeFailure.OpcodeAbsentFromAbi, table.AbiId, engineRevision,
                    scriptName, packedId, i, op);
            }
            int baseI = i + 1;
            if (baseI + 2 * argc > codeEnd)
            {
                if (hasAppendedStrings && lastOp is 0x01 or 0x02 or 0x05 or 0x09 or 0x8c)
                    break;
                throw new Sys4OpcodeDecodeException(
                    Sys4OpcodeDecodeFailure.TruncatedOperands, table.AbiId, engineRevision,
                    scriptName, packedId, i, op, argc);
            }
            var args = argc == 0 ? Array.Empty<Operand>() : new Operand[argc];
            for (int a = 0; a < argc; a++)
            {
                int atype = (int)dw[baseI + 2 * a];
                long aval = dw[baseI + 2 * a + 1];
                args[a] = new Operand(atype, aval);
                if (atype == 2 && aval >= 0 && aval < nbody)
                {
                    if (aval < codeEnd) codeEnd = (int)aval;
                    else if (aval >= fields[8]) hasAppendedStrings = true;
                    if (rawStrings != null)
                    {
                        if (!rawStrings.ContainsKey((int)aval))
                        {
                            var (raw, _) = Sys4StringCodec.DecodeRaw(dw, (int)aval);
                            if (raw != null)
                            {
                                rawStrings[(int)aval] = raw;
                                if (raw.Length > 0)
                                    ScriptCodePageDetector.ScoreRawString(raw, ref scriptAcc);
                            }
                        }
                    }
                    else if (!strings.ContainsKey((int)aval))
                    {
                        var (text, _) = isSys5
                            ? Sys4StringCodec.DecodeUtf16(dw, (int)aval)
                            : Sys4StringCodec.Decode(dw, (int)aval);
                        if (text != null) strings[(int)aval] = text;
                    }
                }
                else if (op == ArrayOpcode && a == 1 && aval >= 0 && aval < nbody)
                {
                    if (aval < codeEnd) codeEnd = (int)aval;
                }
            }
            idx[i] = instrs.Count;
            instrs.Add(new Instruction(i, op, args));
            lastOp = op;
            i = baseI + 2 * argc;
        }
        if (rawStrings != null)
        {
            // Rescue untranslated Shift-JIS archive scripts (e.g. DATA1.ALF scripts not covered by a CP936 or UTF-8
            // patch) without corrupting GBK extension characters (such as Traditional Chinese `僅僅` = 83 48 83 48)
            // or valid UTF-8 multi-byte strings.
            bool activeIsUtf8 = Sys4TextEncoding.ActiveCodePage == 65001;
            bool scriptIsSjis = activeIsUtf8
                ? (scriptAcc.Utf8InvalidCount > 0 && scriptAcc.SjisInvalidCount == 0 && IsScriptUntranslatedShiftJis(rawStrings, in scriptAcc))
                : IsScriptUntranslatedShiftJis(rawStrings, in scriptAcc);
            foreach (var (offset, raw) in rawStrings)
            {
                if (raw.Length == 0)
                {
                    strings[offset] = "";
                    continue;
                }
                var strAcc = default(ScriptCodePageDetector.ScoreAccumulator);
                ScriptCodePageDetector.ScoreRawString(raw, ref strAcc);
                bool useCp932;
                if (activeIsUtf8)
                {
                    if (strAcc.Utf8InvalidCount == 0 && strAcc.Utf8MultiByteCount > 0)
                    {
                        useCp932 = false;
                    }
                    else
                    {
                        useCp932 = strAcc.Utf8InvalidCount > 0
                            && strAcc.SjisInvalidCount == 0
                            && (scriptIsSjis || strAcc.SjisKanaCount > 0 || IsCleanShiftJisUiLabel(raw));
                    }
                }
                else
                {
                    useCp932 = scriptIsSjis;
                    if (useCp932)
                    {
                        // Even in a predominantly Shift-JIS script, keep CP936 for any individual string that shows
                        // concrete GBK evidence (partially translated mixed scripts).
                        if ((strAcc.GbkCommonCount > 0 && strAcc.GbkScore > strAcc.SjisScore)
                            || (strAcc.SjisInvalidCount > 0 && strAcc.GbkInvalidCount == 0))
                        {
                            useCp932 = false;
                        }
                    }
                    else
                    {
                        // In a GBK-majority script, only rescue unmistakably clean Shift-JIS UI labels
                        // (e.g. `セーブ` = 83 5A 81 5B 83 75): reject any half-width katakana bytes (0xA1..0xDF, which
                        // collide with GBK/4 lead bytes such as `設` = D4 4F) and any JIS L2/non-standard pairs (such as
                        // `測` = 9C 79), so Traditional Chinese GBK strings like `偵測設備` and `僅僅` stay in CP936.
                        if (strAcc.GbkCommonCount == 0
                            && strAcc.SjisInvalidCount == 0
                            && IsCleanShiftJisUiLabel(raw))
                        {
                            useCp932 = true;
                        }
                    }
                }
                strings[offset] = useCp932
                    ? Sys4TextEncoding.DecodeCp932Bytes(raw)
                    : Sys4TextEncoding.Strict.GetString(raw);
            }
        }
        return (instrs.ToArray(), idx, strings);
    }

    private static bool IsScriptUntranslatedShiftJis(
        Dictionary<int, byte[]> rawStrings,
        in ScriptCodePageDetector.ScoreAccumulator scriptAcc)
    {
        if (scriptAcc.SjisKanaCount < 2) return false;
        if (scriptAcc.SjisScore <= Math.Max(0L, scriptAcc.GbkScore) * 3 / 2) return false;
        if (scriptAcc.SjisKanaCount <= scriptAcc.GbkCommonCount * 2) return false;
        if (scriptAcc.GbkCommonCount > 0 && scriptAcc.SjisKanaCount < 4) return false;

        int hiraganaCount = 0;
        int regularKatakanaCount = 0;
        int prolongedMarkCount = 0;
        ushort distinct0 = 0, distinct1 = 0, distinct2 = 0;
        int distinctKanaCount = 0;
        foreach (byte[] raw in rawStrings.Values)
            AccumulateShiftJisKanaEvidence(
                raw, ref hiraganaCount, ref regularKatakanaCount, ref prolongedMarkCount,
                ref distinct0, ref distinct1, ref distinct2, ref distinctKanaCount);
        return MeetsStrongShiftJisKanaThreshold(hiraganaCount, regularKatakanaCount, prolongedMarkCount, distinctKanaCount);
    }

    private static bool IsCleanShiftJisUiLabel(ReadOnlySpan<byte> raw)
    {
        int hiraganaCount = 0;
        int regularKatakanaCount = 0;
        int smallKatakanaCount = 0;
        int prolongedMarkCount = 0;
        int nonAsciiUnits = 0;
        ushort distinct0 = 0, distinct1 = 0, distinct2 = 0;
        int distinctKanaCount = 0;
        for (int i = 0; i < raw.Length;)
        {
            byte b = raw[i];
            if (b < 0x80)
            {
                i++;
                continue;
            }
            // Reject single-byte half-width katakana (0xA1..0xDF), which frequently arise from GBK/4 lead bytes
            // (e.g. `設` = D4 4F -> `ﾔO` in Shift-JIS).
            if (b is >= 0xA1 and <= 0xDF)
                return false;
            if ((b is >= 0x81 and <= 0x9F or >= 0xE0 and <= 0xFC) && i + 1 < raw.Length)
            {
                byte b2 = raw[i + 1];
                if (b2 is >= 0x40 and <= 0x7E or >= 0x80 and <= 0xFC)
                {
                    nonAsciiUnits++;
                    if (b == 0x82 && b2 is >= 0x9F and <= 0xF1)
                    {
                        hiraganaCount++;
                        RecordDistinctKana((ushort)((b << 8) | b2), ref distinct0, ref distinct1, ref distinct2, ref distinctKanaCount);
                    }
                    else if (b == 0x83 && b2 is >= 0x40 and <= 0x96 && b2 != 0x7F)
                    {
                        bool isSmallKatakana = b2 is 0x40 or 0x42 or 0x44 or 0x46 or 0x48
                            or 0x62 or 0x83 or 0x85 or 0x87 or 0x8E or 0x95 or 0x96;
                        if (isSmallKatakana)
                        {
                            smallKatakanaCount++;
                        }
                        else
                        {
                            regularKatakanaCount++;
                            RecordDistinctKana((ushort)((b << 8) | b2), ref distinct0, ref distinct1, ref distinct2, ref distinctKanaCount);
                        }
                    }
                    else if (b == 0x81 && b2 == 0x5B)
                    {
                        prolongedMarkCount++;
                    }
                    else if (b == 0x81 && b2 is >= 0x40 and <= 0xAC && b2 != 0x7F)
                    {
                        // Standard JIS punctuation & symbols.
                    }
                    else if (b == 0x82 && (b2 is >= 0x4F and <= 0x58 or >= 0x60 and <= 0x79 or >= 0x81 and <= 0x9A))
                    {
                        // Full-width digits and Latin.
                    }
                    else if ((b == 0x88 && b2 >= 0x9F) || (b is >= 0x89 and <= 0x97) || (b == 0x98 && b2 <= 0x72))
                    {
                        // JIS X 0208 Level-1 Kanji only; JIS L2 / GBK/3-4 pairs (such as `測` = 9C 79) fall through.
                    }
                    else
                    {
                        return false;
                    }
                    i += 2;
                    continue;
                }
            }
            return false;
        }
        int totalKanaAndProlonged = hiraganaCount + regularKatakanaCount + smallKatakanaCount + prolongedMarkCount;
        return nonAsciiUnits > 0
            && totalKanaAndProlonged * 2 >= nonAsciiUnits
            && MeetsStrongShiftJisKanaThreshold(hiraganaCount, regularKatakanaCount, prolongedMarkCount, distinctKanaCount);
    }

    private static void RecordDistinctKana(
        ushort code, ref ushort d0, ref ushort d1, ref ushort d2, ref int count)
    {
        if (count >= 3) return;
        if (count >= 1 && d0 == code) return;
        if (count >= 2 && d1 == code) return;
        if (count == 0) d0 = code;
        else if (count == 1) d1 = code;
        else d2 = code;
        count++;
    }

    private static bool MeetsStrongShiftJisKanaThreshold(
        int hiraganaCount, int regularKatakanaCount, int prolongedMarkCount, int distinctKanaCount)
        => (hiraganaCount >= 2 && distinctKanaCount >= 2)
           || (regularKatakanaCount >= 3 && distinctKanaCount >= 3)
           || (regularKatakanaCount >= 2 && prolongedMarkCount >= 1 && distinctKanaCount >= 2);

    private static void AccumulateShiftJisKanaEvidence(
        ReadOnlySpan<byte> raw,
        ref int hiraganaCount,
        ref int regularKatakanaCount,
        ref int prolongedMarkCount,
        ref ushort distinct0,
        ref ushort distinct1,
        ref ushort distinct2,
        ref int distinctKanaCount)
    {
        // Distinguish genuine Shift-JIS Japanese text from GBK/3 extension strings (e.g. `僅僅` = 83 48 83 48 -> small
        // katakana `ォォ`) by requiring Japanese Hiragana or multiple distinct regular Katakana / prolonged-mark pairs.
        for (int i = 0; i < raw.Length;)
        {
            byte b = raw[i];
            if (b < 0x80 || b is >= 0xA1 and <= 0xDF)
            {
                i++;
                continue;
            }
            if ((b is >= 0x81 and <= 0x9F or >= 0xE0 and <= 0xFC) && i + 1 < raw.Length)
            {
                byte b2 = raw[i + 1];
                if (b2 is >= 0x40 and <= 0x7E or >= 0x80 and <= 0xFC)
                {
                    if (b == 0x82 && b2 is >= 0x9F and <= 0xF1)
                    {
                        hiraganaCount++;
                        RecordDistinctKana((ushort)((b << 8) | b2), ref distinct0, ref distinct1, ref distinct2, ref distinctKanaCount);
                    }
                    else if (b == 0x83 && b2 is >= 0x40 and <= 0x96 && b2 != 0x7F)
                    {
                        // Exclude small katakana (ァィゥェォッャュョヮヵヶ) from standalone katakana evidence.
                        bool isSmallKatakana = b2 is 0x40 or 0x42 or 0x44 or 0x46 or 0x48
                            or 0x62 or 0x83 or 0x85 or 0x87 or 0x8E or 0x95 or 0x96;
                        if (!isSmallKatakana)
                        {
                            regularKatakanaCount++;
                            RecordDistinctKana((ushort)((b << 8) | b2), ref distinct0, ref distinct1, ref distinct2, ref distinctKanaCount);
                        }
                    }
                    else if (b == 0x81 && b2 == 0x5B)
                    {
                        // Japanese katakana prolonged sound mark `ー`.
                        prolongedMarkCount++;
                    }
                    i += 2;
                    continue;
                }
            }
            i++;
        }
    }
}
