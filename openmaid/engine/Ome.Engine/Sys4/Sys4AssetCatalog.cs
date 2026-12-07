using System.Buffers.Binary;
using System.Text;
using Ome.Engine.Model;

namespace Ome.Engine.Sys4;

/// <summary>One raw SYS4INI file record. Placeholder records remain addressable by
/// <see cref="RawIndex"/> but are excluded from scene and name views.</summary>
public sealed record AssetEntry(
    string Name,
    string Archive,
    long Offset,
    long Size,
    int RawIndex = -1,
    int ArchiveId = -1,
    int FileNumber = -1,
    bool IsPlaceholder = false,
    int PackId = 0)
{
    /// <summary>The exact packed SYS4INI/AAI id AGE uses to address this record.</summary>
    public int PackedId => checked((PackId << 24) | RawIndex);
}

/// <summary>A real catalog entry paired with the packed resource id AGE uses at runtime.</summary>
public sealed record PackedAssetEntry(long PackedId, AssetEntry Asset);

/// <summary>Runtime parser and lookup views for a base S4IC SYS4INI catalog and its S4AC append mounts.</summary>
public sealed class Sys4AssetCatalog
{
    private const int ArchiveNameSize = 256;
    private const int RecordSize = 80;
    private const int Sys5ArchiveNameSize = 512;
    private const int Sys5RecordSize = 144;
    private const int Sys5FileNameSize = 128;
    private static readonly Encoding Cp932 = CreateEncoding(932);
    private static readonly Encoding StrictCp932 = CreateStrictEncoding(932);
    private static readonly Encoding StrictCp936 = CreateStrictEncoding(936);

    private static Encoding CreateEncoding(int codePage)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(codePage);
    }

    private static Encoding CreateStrictEncoding(int codePage)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    }

    private readonly Dictionary<string, AssetEntry> _byName;
    private readonly Dictionary<string, (int Start, int End)> _sceneRanges;
    private readonly Dictionary<int, Sys4AssetCatalog> _appendPacks = new();

    public string Magic { get; }
    public bool IsSys5 => Magic.StartsWith("S5", StringComparison.Ordinal);
    public string Title { get; }
    /// <summary>Raw NUL-trimmed title bytes from catalog header offset +8 (up to 256 bytes).</summary>
    public ReadOnlyMemory<byte> RawTitleBytes { get; }
    /// <summary>The header title decoded strictly as CP936 (GBK) when valid, or null.</summary>
    public string? GbkTitle { get; }
    public int PackId { get; }
    public IReadOnlyList<string> Archives { get; }
    public IReadOnlyList<AssetEntry> RawSlots { get; }
    public IReadOnlyList<AssetEntry> Files { get; }
    public IReadOnlyDictionary<int, Sys4AssetCatalog> AppendPacks => _appendPacks;
    /// <summary>For an append catalog mounted from outside the game root (a mod layer): the directory its archive is
    /// opened from. Null for the base catalog and the install's own append catalogs, whose archives sit in the
    /// store's archive root.</summary>
    public string? ArchiveDirectory { get; private set; }
    public Sys4StartupSettings StartupSettings { get; }
    /// <summary>The font files the game ships in its catalog, with the face each provides (the trailer's font list,
    /// AGE 4.38D). Empty for a catalog without the list.</summary>
    public IReadOnlyList<Sys4CatalogFont> Fonts { get; }
    public Sys4LogicalCanvas LogicalCanvas { get; }

    private Sys4AssetCatalog(string magic, string title, byte[] rawTitleBytes, string? gbkTitle, int packId,
                             List<string> archives, List<AssetEntry> rawSlots,
                             Sys4StartupSettings startupSettings, IReadOnlyList<Sys4CatalogFont> fonts)
    {
        Magic = magic;
        Title = title;
        RawTitleBytes = rawTitleBytes;
        GbkTitle = gbkTitle;
        PackId = packId;
        Archives = archives;
        RawSlots = rawSlots;
        Files = rawSlots.Where(r => !r.IsPlaceholder).ToArray();
        _byName = new Dictionary<string, AssetEntry>(Files.Count, StringComparer.OrdinalIgnoreCase);
        foreach (AssetEntry entry in Files)
            _byName.TryAdd(entry.Name, entry);
        _sceneRanges = BuildSceneRanges(Files);
        StartupSettings = startupSettings;
        Fonts = fonts;
        LogicalCanvas = Sys4LogicalCanvas.FromSettings(startupSettings);
    }

    /// <param name="extraAppendDirectories">Directories of further <c>*.AAI</c> catalogs (the linked mod layer's
    /// <c>catalogs/</c>, mod loader spec §6.5), mounted after the install's own. Each one's archive is opened from its
    /// own directory. A selector the install or an earlier extra catalog already mounts is an error here, not the
    /// native silent replace: mod selectors are allocated to avoid them.</param>
    public static Sys4AssetCatalog Load(string path, IEnumerable<string>? extraAppendDirectories = null)
    {
        var catalog = Parse(File.ReadAllBytes(path), Path.GetFileName(path));
        if (!(catalog.Magic.StartsWith("S4IC", StringComparison.Ordinal)
              || catalog.Magic.StartsWith("S3IC", StringComparison.Ordinal)
              || catalog.Magic.StartsWith("S5IC", StringComparison.Ordinal)
              || catalog.Magic.StartsWith("S5IN", StringComparison.Ordinal))) return catalog;

        string? root = Path.GetDirectoryName(Path.GetFullPath(path));
        if (root == null) return catalog;
        // Whatever their case, in the order Windows lists them (InstallFileNames.Enumerate), on any file system.
        foreach (string appendPath in InstallFileNames.Enumerate(root, "*.AAI"))
            catalog.MountAppend(Parse(File.ReadAllBytes(appendPath), Path.GetFileName(appendPath)));
        foreach (string directory in extraAppendDirectories ?? [])
        {
            string full = Path.GetFullPath(directory);
            foreach (string appendPath in InstallFileNames.Enumerate(full, "*.AAI"))
            {
                var append = Parse(File.ReadAllBytes(appendPath), Path.GetFileName(appendPath));
                if (catalog._appendPacks.ContainsKey(append.PackId))
                    throw new InvalidDataException(
                        $"{appendPath}: selector {append.PackId} is already mounted; a mod catalog cannot replace it");
                append.ArchiveDirectory = full;
                catalog.MountAppend(append);
            }
        }
        return catalog;
    }

    public static Sys4AssetCatalog Parse(byte[] data, string name = "SYS4INI.BIN")
        => Parse(data, name, lenient: false, out _, out _);

    /// <summary>As <see cref="Parse(byte[], string)"/>, for a first look at an install the engine has no profile for
    /// (<see cref="InstallIntake"/>): what the settings trailer holds beyond what this reader knows comes back in
    /// <paramref name="unreadTrailer"/> with <paramref name="trailerProblem"/>, instead of being refused. A game is
    /// never run from this reading.</summary>
    internal static Sys4AssetCatalog ParseLeniently(
        byte[] data, string name, out byte[] unreadTrailer, out string? trailerProblem)
        => Parse(data, name, lenient: true, out unreadTrailer, out trailerProblem);

    private static Sys4AssetCatalog Parse(
        byte[] data, string name, bool lenient, out byte[] unreadTrailer, out string? trailerProblem)
    {
        unreadTrailer = [];
        trailerProblem = null;
        bool isSys5Base = data.Length >= 16
            && data[0] == (byte)'S' && data[1] == 0
            && data[2] == (byte)'5' && data[3] == 0
            && data[4] == (byte)'I' && data[5] == 0
            && (data[6] == (byte)'C' || data[6] == (byte)'N') && data[7] == 0;
        bool isSys5Append = data.Length >= 16
            && data[0] == (byte)'S' && data[1] == 0
            && data[2] == (byte)'5' && data[3] == 0
            && data[4] == (byte)'A' && data[5] == 0
            && data[6] == (byte)'C' && data[7] == 0;
        bool isSys5 = isSys5Base || isSys5Append;
        bool isSys5Uncompressed = isSys5Base && data[6] == (byte)'N';

        bool isBase = isSys5Base || (data.Length >= 4
            && (data.AsSpan(0, 4).SequenceEqual("S4IC"u8) || data.AsSpan(0, 4).SequenceEqual("S3IC"u8)));
        bool isAppend = isSys5Append || (data.Length >= 4
            && (data.AsSpan(0, 4).SequenceEqual("S4AC"u8) || data.AsSpan(0, 4).SequenceEqual("S3AC"u8)));
        if (!isBase && !isAppend)
            throw new InvalidDataException($"{name}: expected an S5IC/S4IC/S3IC or S5AC/S4AC/S3AC catalog");

        byte[] blob;
        if (isSys5Uncompressed)
        {
            if (data.Length < 0x204)
                throw new InvalidDataException($"{name}: uncompressed SYS5 catalog header is truncated");
            blob = data.AsSpan(0x200).ToArray();
        }
        else
        {
            int expandedSizeOffset = isSys5
                ? (isAppend ? 0x214 : 0x21c)
                : (isAppend ? 0x110 : 0x12c);
            int packedSizeOffset = isSys5
                ? (isAppend ? 0x21c : 0x224)
                : (isAppend ? 0x114 : 0x134);
            if (data.Length < packedSizeOffset + 4)
                throw new InvalidDataException($"{name}: catalog header is truncated");

            uint expandedSize = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(expandedSizeOffset, 4));
            uint packedSize = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(packedSizeOffset, 4));
            if (packedSize > data.Length - (packedSizeOffset + 4))
                throw new InvalidDataException($"{name}: packed directory is truncated");
            if (expandedSize == 0 || expandedSize > int.MaxValue)
                throw new InvalidDataException($"{name}: invalid expanded size {expandedSize}");

            blob = LzssDecoder.Decode(data.AsSpan(packedSizeOffset + 4, checked((int)packedSize)),
                                      checked((int)expandedSize), name);
        }

        int archiveNameSize = isSys5 ? Sys5ArchiveNameSize : ArchiveNameSize;
        int recordSize = isSys5 ? Sys5RecordSize : RecordSize;
        int fileNameSize = isSys5 ? Sys5FileNameSize : 64;

        int p = 0;
        uint ReadU32()
        {
            if (p > blob.Length - 4) throw new InvalidDataException($"{name}: directory is truncated");
            uint value = BinaryPrimitives.ReadUInt32LittleEndian(blob.AsSpan(p, 4));
            p += 4;
            return value;
        }

        uint archiveCount = ReadU32();
        if (archiveCount is 0 or >= 0x1000 || archiveCount > (blob.Length - p) / archiveNameSize)
            throw new InvalidDataException($"{name}: invalid archive count {archiveCount}");
        var archives = new List<string>(checked((int)archiveCount));
        for (int i = 0; i < archiveCount; i++, p += archiveNameSize)
            archives.Add(isSys5 ? ReadUtf16CString(blob.AsSpan(p, archiveNameSize)) : ReadCString(blob.AsSpan(p, archiveNameSize)));

        uint fileCount = ReadU32();
        if (fileCount is 0 or >= 0x400000 || fileCount > (blob.Length - p) / recordSize)
            throw new InvalidDataException($"{name}: invalid file count {fileCount}");
        int packIdOffset = isSys5 ? 0x210 : 0x108;
        int packId = isAppend
            ? checked((int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(packIdOffset, 4))) : 0;
        // AGE uses SAR 24 before indexing its mount table, so selectors with the sign bit set do
        // not address slots 0x80..0xff. Reject them instead of inventing unsigned behavior.
        if (isAppend && packId is not (> 0 and < 0x80))
            throw new InvalidDataException($"{name}: invalid append pack selector {packId}");

        var slots = new List<AssetEntry>(checked((int)fileCount));
        for (int i = 0; i < fileCount; i++, p += recordSize)
        {
            var row = blob.AsSpan(p, recordSize);
            string fileName = isSys5 ? ReadUtf16CString(row[..fileNameSize]) : ReadCString(row[..fileNameSize]);
            int archiveId = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(fileNameSize, 4)));
            int fileNumber = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(fileNameSize + 4, 4)));
            long offset = BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(fileNameSize + 8, 4));
            long size = BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(fileNameSize + 12, 4));
            string archive = archiveId >= 0 && archiveId < archives.Count ? archives[archiveId] : "";
            bool placeholder = fileName is "" or "@";
            slots.Add(new AssetEntry(fileName, archive, offset, size, i, archiveId, fileNumber,
                                     placeholder, packId));
        }

        string magic;
        byte[] rawTitleBytes;
        string title;
        string? gbkTitle;
        if (isSys5)
        {
            magic = ReadUtf16CString(data.AsSpan(0, Math.Min(16, data.Length))).TrimEnd(' ');
            title = ReadUtf16CString(data.AsSpan(16, Math.Min(0x1D0, Math.Max(0, data.Length - 16))));
            rawTitleBytes = Encoding.UTF8.GetBytes(title);
            gbkTitle = null;
        }
        else
        {
            magic = ReadCString(data.AsSpan(0, Math.Min(8, data.Length)));
            rawTitleBytes = ReadRawCStringBytes(data.AsSpan(8, Math.Min(256, data.Length - 8)));
            title = ReadCString(rawTitleBytes);
            gbkTitle = TryDecodeStrictGbk(rawTitleBytes);
        }
        IReadOnlyList<Sys4CatalogFont> fonts = [];
        Sys4StartupSettings startupSettings = !isBase ? Sys4StartupSettings.Empty
            : lenient ? Sys4StartupSettings.ParseTrailerLeniently(
                blob, ref p, name, out fonts, out unreadTrailer, out trailerProblem, wideStrings: isSys5)
            : Sys4StartupSettings.ParseTrailer(blob, ref p, name, out fonts, wideStrings: isSys5);
        return new Sys4AssetCatalog(magic, title, rawTitleBytes, gbkTitle, packId, archives, slots, startupSettings, fonts);
    }

    /// <summary>Mount an append catalog by its native header selector. A later mount of the same
    /// selector replaces the earlier one, matching AGE's FindNextFile/store loop.
    /// Chinese-patched installs frequently translate <c>SYS4INI.BIN</c>'s header title to GBK while official
    /// <c>APPEND*.AAI</c> packs retain the original Japanese Shift-JIS title; when the archive family matches and
    /// the raw header title bytes establish that one catalog carries a translated title, mounting succeeds unless
    /// <paramref name="strictTitle"/> is set.</summary>
    public void MountAppend(Sys4AssetCatalog append, bool strictTitle = false)
    {
        if (PackId != 0) throw new InvalidOperationException("append catalogs cannot own append mounts");
        bool isS5Family = (Magic.StartsWith("S5IC", StringComparison.Ordinal) || Magic.StartsWith("S5IN", StringComparison.Ordinal))
                          && append.Magic.StartsWith("S5AC", StringComparison.Ordinal);
        bool isS4Family = Magic.StartsWith("S4IC", StringComparison.Ordinal)
                          && append.Magic.StartsWith("S4AC", StringComparison.Ordinal);
        bool isS3Family = Magic.StartsWith("S3IC", StringComparison.Ordinal)
                          && append.Magic.StartsWith("S3AC", StringComparison.Ordinal);
        if (!(append.Magic.StartsWith("S5AC", StringComparison.Ordinal)
              || append.Magic.StartsWith("S4AC", StringComparison.Ordinal)
              || append.Magic.StartsWith("S3AC", StringComparison.Ordinal)) || append.PackId == 0)
            throw new InvalidDataException("mounted catalog is not an S5AC/S4AC/S3AC append pack");
        if (!string.Equals(Title, append.Title, StringComparison.Ordinal))
        {
            bool baseTranslated = isS5Family
                ? IsLikelyTranslatedUnicodeTitle(Title)
                : IsLikelyTranslatedTitle(RawTitleBytes.Span);
            bool appendTranslated = isS5Family
                ? IsLikelyTranslatedUnicodeTitle(append.Title)
                : IsLikelyTranslatedTitle(append.RawTitleBytes.Span);
            bool compatibleTranslatedMount = !strictTitle
                && (isS5Family || isS4Family || isS3Family)
                && (baseTranslated || appendTranslated);
            if (!compatibleTranslatedMount)
                throw new InvalidDataException($"append title mismatch: {append.Title}");
        }
        _appendPacks[append.PackId] = append;
    }

    /// <summary>Universal raw-id lookup. Placeholder slots are returned, not collapsed.</summary>
    public AssetEntry? ResolveRaw(long rawId)
        => rawId >= 0 && rawId < RawSlots.Count ? RawSlots[(int)rawId] : null;

    /// <summary>Native packed-id lookup: zero high byte selects SYS4INI; otherwise the high byte
    /// selects an S4AC mount and the low 24 bits index that pack.</summary>
    public AssetEntry? ResolvePacked(long id)
    {
        if (id < 0 || id > uint.MaxValue) return null;
        int pack = (int)((id >> 24) & 0xff);
        if (pack >= 0x80) return null;
        long index = id & 0xffffff;
        return pack == 0 ? ResolveRaw(index)
            : _appendPacks.TryGetValue(pack, out var append) ? append.ResolveRaw(index) : null;
    }

    /// <summary>
    /// What asset_open_indexed_entry@0x44f390 says when it cannot open the record a packed id selects, which it throws
    /// with flags 0x10007 before any loader reads the record. A base id (high byte 0) past the file table:
    /// 「ファイル番号 n は不正な値です．」. A record with no file: 「name を開くことが出来ません．」 with ERROR CODE 2, the
    /// code of the loose open that failed first. A high byte naming no mounted catalog: 「拡張ファイル情報ファイル n
    /// は読み込まれていません．」; an index past that catalog: 「拡張ファイル ERROR を開くことが出来ません．n」. Null when the
    /// record opens, and where the port cannot follow AGE: a high byte of 0x80 and up reads below native's table of
    /// catalogs.
    /// </summary>
    public AgeBoxMessage? OpenFailure(long id)
    {
        uint packed = unchecked((uint)id);
        int selector = (int)(packed >> 24);
        int index = (int)(packed & 0xffffff);
        string Number(long value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (selector >= 0x80) return null;
        Sys4AssetCatalog catalog = this;
        if (selector != 0)
        {
            if (!_appendPacks.TryGetValue(selector, out Sys4AssetCatalog? append))
                return AgeBoxMessage.Keyed(AgeBoxText.AppendCatalogMissing, Number(selector));
            if (index >= append.RawSlots.Count)
                return AgeBoxMessage.Keyed(AgeBoxText.AppendFileOpenFailed, "ERROR", Number(index));
            catalog = append;
        }
        else if (index >= catalog.RawSlots.Count)
            return AgeBoxMessage.Keyed(AgeBoxText.FileNumberInvalid, Number(unchecked((int)packed)));
        AssetEntry entry = catalog.RawSlots[index];
        if (entry.IsPlaceholder) return AgeBoxMessage.Keyed(AgeBoxText.FileOpenFailed, entry.Name, "2");
        return null;
    }

    /// <summary>Case-insensitive exact-name lookup over real records.</summary>
    public AssetEntry? ResolveName(string name)
        => _byName.TryGetValue(Path.GetFileName(name), out var entry) && Path.GetFileName(name) == name
            ? entry : null;

    /// <summary><see cref="ResolveName"/> over this catalog's real records, then those of the append catalogs mounted
    /// on it in selector order. An append record's name keeps its <c>$n$</c> prefix, the name AGE opens it by.</summary>
    public AssetEntry? ResolveMountedName(string name)
        => ResolveName(name) ?? _appendPacks.OrderBy(pair => pair.Key)
            .Select(pair => pair.Value.ResolveName(name)).FirstOrDefault(entry => entry != null);

    /// <summary>Resolve within the owning scene section; ids cannot spill into the next section.</summary>
    public AssetEntry? ResolveScene(string scene, long localId)
    {
        string key = Path.GetFileNameWithoutExtension(scene);
        if (!_sceneRanges.TryGetValue(key, out var range)) return null;
        long pos = range.Start + localId;
        return localId >= 0 && pos <= range.End ? Files[(int)pos] : null;
    }

    public IReadOnlyList<string> ScriptNames => Files
        .Where(f => f.Name.EndsWith(".BIN", StringComparison.OrdinalIgnoreCase))
        .Select(f => f.Name.ToUpperInvariant()).ToArray();

    /// <summary>Enumerate every real asset in native packed-id order, including mounted append packs.</summary>
    public IReadOnlyList<PackedAssetEntry> EnumerateAssets()
    {
        var assets = new List<PackedAssetEntry>();
        AddAssets(this, assets);
        foreach (var append in _appendPacks.OrderBy(pair => pair.Key).Select(pair => pair.Value))
            AddAssets(append, assets);
        return assets;
    }

    /// <summary>Enumerate every script in native packed-id order, including mounted append packs.
    /// Placeholder slots and non-script assets are excluded without collapsing raw indices.</summary>
    public IReadOnlyList<PackedAssetEntry> EnumerateScripts()
        => EnumerateAssets().Where(entry =>
            entry.Asset.Name.EndsWith(".BIN", StringComparison.OrdinalIgnoreCase)).ToArray();

    private static void AddAssets(Sys4AssetCatalog catalog, List<PackedAssetEntry> assets)
    {
        long selector = (long)catalog.PackId << 24;
        foreach (var entry in catalog.Files)
            assets.Add(new PackedAssetEntry(selector | (uint)entry.RawIndex, entry));
    }

    private static Dictionary<string, (int Start, int End)> BuildSceneRanges(IReadOnlyList<AssetEntry> files)
    {
        var ranges = new Dictionary<string, (int Start, int End)>(StringComparer.OrdinalIgnoreCase);
        int start = 0;
        for (int i = 1; i <= files.Count; i++)
        {
            bool end = i == files.Count || files[i].FileNumber <= files[i - 1].FileNumber;
            if (!end) continue;
            for (int k = start; k < i; k++)
                if (files[k].Name.Length == 10 && files[k].Name.StartsWith("SC", StringComparison.OrdinalIgnoreCase)
                    && files[k].Name.EndsWith(".BIN", StringComparison.OrdinalIgnoreCase)
                    && IsAllDigits(files[k].Name.AsSpan(2, 4)))
                {
                    ranges[Path.GetFileNameWithoutExtension(files[k].Name)] = (start, i - 1);
                    break;
                }
            start = i;
        }
        return ranges;
    }

    private static bool IsAllDigits(ReadOnlySpan<char> span)
    {
        for (int i = 0; i < span.Length; i++)
            if (!char.IsDigit(span[i])) return false;
        return true;
    }

    private static byte[] ReadRawCStringBytes(ReadOnlySpan<byte> bytes)
    {
        int zero = bytes.IndexOf((byte)0);
        if (zero >= 0) bytes = bytes[..zero];
        return bytes.ToArray();
    }

    private static string ReadCString(ReadOnlySpan<byte> bytes)
    {
        int zero = bytes.IndexOf((byte)0);
        if (zero >= 0) bytes = bytes[..zero];
        if (bytes.IsEmpty) return "";
        return Ascii.IsValid(bytes) ? Encoding.ASCII.GetString(bytes) : Cp932.GetString(bytes);
    }

    private static string ReadUtf16CString(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.Length & ~1;
        for (int i = 0; i < end; i += 2)
        {
            if (bytes[i] == 0 && bytes[i + 1] == 0)
            {
                end = i;
                break;
            }
        }
        if (end <= 0) return "";
        return Encoding.Unicode.GetString(bytes[..end]);
    }

    private static string? TryDecodeStrictGbk(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return "";
        try
        {
            return StrictCp936.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    /// <summary>Detects whether raw catalog header title bytes represent a Chinese-translated (GBK/UTF-8) title rather
    /// than a native Japanese Shift-JIS title. Returns true when strict CP932 decoding fails, OR when strict CP936
    /// decodes cleanly with CJK ideographs and byte scoring favors GBK over Shift-JIS (or CP932 produces half-width
    /// katakana/PUA gibberish with no Japanese Hiragana/Katakana).</summary>
    internal static bool IsLikelyTranslatedTitle(ReadOnlySpan<byte> rawBytes)
    {
        if (rawBytes.IsEmpty) return false;
        string cp932Text;
        try
        {
            cp932Text = StrictCp932.GetString(rawBytes);
        }
        catch (DecoderFallbackException)
        {
            return true;
        }

        var acc = default(ScriptCodePageDetector.ScoreAccumulator);
        ScriptCodePageDetector.ScoreRawString(rawBytes, ref acc);
        if (acc.Utf8InvalidCount == 0 && acc.Utf8CjkCount > 0 && acc.Utf8Score > acc.SjisScore)
            return true;

        string? gbk = TryDecodeStrictGbk(rawBytes);
        bool gbkHasCjk = false;
        if (!string.IsNullOrEmpty(gbk))
        {
            foreach (char c in gbk)
            {
                if (c is (>= '\u4e00' and <= '\u9fff') or (>= '\u3400' and <= '\u4dbf'))
                {
                    gbkHasCjk = true;
                    break;
                }
            }
        }
        if (!gbkHasCjk) return false;

        if (acc.GbkCommonCount > 0 && acc.GbkScore > acc.SjisScore)
            return true;

        bool hasHalfWidthOrPua = false;
        bool hasJapaneseKana = false;
        foreach (char c in cp932Text)
        {
            if (c is (>= '\uff61' and <= '\uff9f') or (>= '\ue000' and <= '\uf8ff'))
                hasHalfWidthOrPua = true;
            else if (c is >= '\u3041' and <= '\u30ff')
                hasJapaneseKana = true;
        }
        return hasHalfWidthOrPua && !hasJapaneseKana;
    }

    /// <summary>Detects whether a UTF-16LE SYS5 catalog header title is likely Chinese-translated rather than
    /// native Japanese (contains CJK ideographs and no Japanese Hiragana/Katakana).</summary>
    internal static bool IsLikelyTranslatedUnicodeTitle(string title)
    {
        if (string.IsNullOrEmpty(title)) return false;
        int cjkCount = 0;
        foreach (char c in title)
        {
            if (c is >= '\u3041' and <= '\u30ff')
                return false;
            if (c is (>= '\u4e00' and <= '\u9fff') or (>= '\u3400' and <= '\u4dbf'))
                cjkCount++;
        }
        return cjkCount >= 2;
    }

}
