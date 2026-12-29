using System.Buffers.Binary;
using System.Collections.Concurrent;
using Ome.Engine.Model;

namespace Ome.Engine.Sys4;

/// <summary>
/// Typed facade over the runtime SYS4 catalog. Graphics, voice, movie, SFX, and cursor operands use
/// universal packed ids; BGM uses direct names.
/// See docs/asset-resolution-re.md.
/// </summary>
public sealed class ResourceMap
{
    private readonly Sys4AssetCatalog _catalog;
    private readonly IAssetStore _store;
    private readonly bool _allowBmpAsAgf;
    private readonly Action<string>? _diagnostic;
    private readonly HashSet<string> _reportedDiagnostics = new(StringComparer.Ordinal);
    private readonly object _diagnosticLock = new();
    private readonly ConcurrentDictionary<long, PictureLoadFailure?> _pictureCheckCache = new();
    private readonly ConcurrentDictionary<long, (int Width, int Height)> _pictureSizeCache = new();
    private readonly ConcurrentDictionary<long, AssetEntry> _textureEntryCache = new();

    private static readonly Func<AssetEntry, bool> IsAgfPredicate =
        static entry => entry.Name.EndsWith(".AGF", StringComparison.OrdinalIgnoreCase);
    private static readonly Func<AssetEntry, bool> IsAciPredicate =
        static entry => entry.Name.EndsWith(".ACI", StringComparison.OrdinalIgnoreCase);
    private static readonly Func<AssetEntry, bool> IsXMeshPredicate =
        static entry => entry.Name.EndsWith(".X", StringComparison.OrdinalIgnoreCase);
    private static readonly Func<AssetEntry, bool> IsLive2DModelPredicate =
        static entry => entry.Name.EndsWith(".MOC", StringComparison.OrdinalIgnoreCase)
                     || entry.Name.EndsWith(".MOC3", StringComparison.OrdinalIgnoreCase);
    private static readonly Func<AssetEntry, bool> IsLive2DMotionPredicate =
        static entry => entry.Name.EndsWith(".MTN", StringComparison.OrdinalIgnoreCase)
                     || entry.Name.EndsWith(".MOTION3.JSON", StringComparison.OrdinalIgnoreCase)
                     || entry.Name.EndsWith(".JSON", StringComparison.OrdinalIgnoreCase);

    public ResourceMap(Sys4AssetCatalog catalog, IAssetStore? store = null,
                       Action<string>? diagnostic = null, bool allowBmpAsAgf = false)
    {
        _catalog = catalog;
        _store = store ?? new Sys4AssetStore(catalog, Paths.GameDir, Paths.GameDir);
        _diagnostic = diagnostic;
        _allowBmpAsAgf = allowBmpAsAgf;
    }

    public static ResourceMap Load(Action<string>? diagnostic = null)
        => new(Sys4AssetCatalog.Load(Paths.Sys4Ini), diagnostic: diagnostic);

    /// <summary>Resolve a universal packed SYS4INI/AAI id to an AGF texture record.</summary>
    public AssetEntry? ResolveTexture(long resourceId)
    {
        if (_textureEntryCache.TryGetValue(resourceId, out AssetEntry? cached))
            return cached;
        AssetEntry? resolved = ResolveTypedPacked(resourceId, "texture", "an AGF record", IsAgfPredicate);
        if (resolved != null)
            _textureEntryCache[resourceId] = resolved;
        return resolved;
    }

    /// <summary>Resolve a universal packed SYS4INI/SYS3INI/AAI id to a standalone ACIF alpha mask (<c>.ACI</c>).</summary>
    public AssetEntry? ResolveAlphaMask(long resourceId)
        => ResolveTypedPacked(resourceId, "alpha mask", "an ACI record", IsAciPredicate);

    /// <summary>Decode a standalone ACIF alpha mask (<c>.ACI</c>).</summary>
    public AciMask DecodeAlphaMask(AssetEntry entry)
        => AciDecoder.Decode(_store.ReadAll(entry), entry.Name);

    /// <summary>Resolve a universal packed SYS4INI/AAI id to a voice audio record.</summary>
    public AssetEntry? ResolveVoice(long resourceId)
        => ResolveTypedPacked(resourceId, "voice", "an OGG/WAV record", IsAudio);

    /// <summary>Resolve a universal packed SYS4INI/AAI id to an AGF- or MPG-named movie record.
    /// ReadMovie validates the MPEG signature because still images also use AGF.</summary>
    public AssetEntry? ResolveMovie(long resourceId)
        => ResolveTypedPacked(resourceId, "movie", "an AGF/MPG record", IsMovie);

    /// <summary>Resolve a universal packed SYS4INI/AAI id to a Direct3D .X mesh record (AGE 4.38D, op 0x329).
    /// </summary>
    public AssetEntry? ResolveMesh(long resourceId)
        => ResolveTypedPacked(resourceId, "mesh", "an X record", IsXMeshPredicate);

    /// <summary>AGE 4.60B's Live2D files: op 0x341's <c>.MOC</c>, op 0x345's <c>.PNG</c> and op 0x34e's <c>.MTN</c>, by
    /// <paramref name="extension"/>.</summary>
    public AssetEntry? ResolveLive2DFile(long resourceId, string extension)
        => ResolveTypedPacked(resourceId, "Live2D", $"a {extension} record",
            entry => entry.Name.EndsWith(extension, StringComparison.OrdinalIgnoreCase));

    /// <summary>AGE 4.60B / 4.85S Live2D model file: accepts Cubism 2 (<c>.MOC</c>) and Cubism 3/4 (<c>.MOC3</c>).</summary>
    public AssetEntry? ResolveLive2DModelFile(long resourceId)
        => ResolveTypedPacked(resourceId, "Live2D", "a .MOC/.MOC3 record", IsLive2DModelPredicate);

    /// <summary>AGE 4.60B / 4.85S Live2D motion file: accepts Cubism 2 (<c>.MTN</c>) and Cubism 3/4 (<c>.MOTION3.JSON</c> / <c>.JSON</c>).</summary>
    public AssetEntry? ResolveLive2DMotionFile(long resourceId)
        => ResolveTypedPacked(resourceId, "Live2D", "a .MTN/.MOTION3.JSON record", IsLive2DMotionPredicate);

    /// <summary>Read a Live2D model record (<see cref="Moc.MocReader"/> or <see cref="Moc.Moc3Reader"/>). Throws
    /// <see cref="Moc.MocFormatException"/> for bytes that do not read to their end, where native's load fails.</summary>
    public Moc.MocModel DecodeLive2DModel(AssetEntry entry)
    {
        byte[] bytes = _store.ReadAll(entry);
        if (entry.Name.EndsWith(".MOC3", StringComparison.OrdinalIgnoreCase)
            || (bytes.Length >= 4 && bytes[0] == (byte)'M' && bytes[1] == (byte)'O'
                && bytes[2] == (byte)'C' && bytes[3] == (byte)'3'))
            return Moc.Moc3Reader.Read(bytes, entry.Name);
        return Moc.MocReader.Read(bytes, entry.Name);
    }

    /// <summary>Decode a Live2D texture record: a PNG, which age_live2d_model_load_texture@0x478370 hands to D3DX (a
    /// picture load's AGF reader never sees it). Throws <see cref="InvalidDataException"/> for bytes that are no
    /// PNG.</summary>
    public RgbaImage DecodeLive2DTexture(AssetEntry entry)
    {
        byte[] bytes = _store.ReadAll(entry);
        if (!bytes.AsSpan().StartsWith(PngSignature))
            throw new InvalidDataException($"{entry.Name}: a Live2D texture the port reads is a PNG");
        return PngDecoder.Decode(bytes, entry.Name);
    }

    /// <summary>Read a Live2D motion record (<see cref="Moc.MtnReader"/> or <see cref="Moc.Motion3JsonReader"/>).</summary>
    public Moc.MtnMotion DecodeLive2DMotion(AssetEntry entry)
    {
        byte[] bytes = _store.ReadAll(entry);
        if (entry.Name.EndsWith(".JSON", StringComparison.OrdinalIgnoreCase) || LooksLikeJsonObject(bytes))
            return Moc.Motion3JsonReader.Read(bytes, entry.Name);
        return Moc.MtnReader.Read(bytes);
    }

    private static bool LooksLikeJsonObject(ReadOnlySpan<byte> bytes)
    {
        int i = 0;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) i = 3;
        while (i < bytes.Length && bytes[i] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n') i++;
        return i < bytes.Length && bytes[i] == (byte)'{';
    }

    /// <summary>Decode a Direct3D .X record (<see cref="XMeshDecoder"/>). Throws <see cref="XMeshFormatException"/> for
    /// bytes that are no text .X file, as D3DX's load fails for a file it cannot read.</summary>
    public XMesh DecodeMesh(AssetEntry entry) => XMeshDecoder.Decode(_store.ReadAll(entry), entry.Name);

    /// <summary>The name of the record a packed id selects, for an error that names the file; null when it selects
    /// none.</summary>
    public string? RecordName(long resourceId) => _catalog.ResolvePacked(resourceId)?.Name;

    /// <summary>
    /// Why AGE's picture load (ops 0x1f9 and 0x249) fails for a packed id, in AGE's words; null when it reads the
    /// record. First the opener's box (<see cref="Sys4AssetCatalog.OpenFailure"/>), thrown before the slot is touched.
    /// Then gfx_surface_decode_and_create@0x474e90's header test, on any record whatever its name: one starting
    /// 「BM」 goes to the BMP reader, which refuses a depth other than 1, 4, 8, 24 or 32 bits; any other must hold the
    /// AGF type 1 or 2 at +4 and 0 at +8 (the 「ACGF」 tag is not read). Refused, the load releases the slot's texture,
    /// writes resource id -1 into its record, and throws 「画像ファイル name の読み込みに失敗しました」 with flags
    /// 0x10007. A file shorter than the header AGE reads is refused here: AGE would test stale heap bytes. A record that
    /// passes and the port cannot decode (a BMP without the BMP option, a damaged section) is no failure here, as AGE
    /// would draw it. Nor is a PNG: the store serves one only for a language package's picture (localization spec §12),
    /// which stands for a record AGE reads as it ships.
    /// </summary>
    /// <summary>Clears cached picture header verification and dimension probe results (e.g. after a language asset switch).</summary>
    public void ClearPictureCheckCache()
    {
        _pictureCheckCache.Clear();
        _pictureSizeCache.Clear();
        _textureEntryCache.Clear();
    }

    public PictureLoadFailure? CheckPictureLoad(long resourceId)
    {
        if (_catalog.OpenFailure(resourceId) is { } refused) return new PictureLoadFailure(refused, Opened: false);
        if (_pictureCheckCache.TryGetValue(resourceId, out PictureLoadFailure? cached)) return cached;
        if (_catalog.ResolvePacked(resourceId) is not { IsPlaceholder: false } entry) return null;
        Span<byte> header = stackalloc byte[BmpHeaderBytes];
        int read;
        try
        {
            using Stream stream = _store.Open(entry);
            read = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        }
        catch (IOException)
        {
            return null;   // a file the store cannot read: the port cannot say what AGE's open would report
        }
        PictureLoadFailure? result = IsAcceptedPictureHeader(header[..read])
            ? null
            : new PictureLoadFailure(AgeBoxMessage.Keyed(AgeBoxText.PictureLoadFailed, entry.Name), Opened: true);
        _pictureCheckCache[resourceId] = result;
        return result;
    }

    /// <summary>Lookup delegate for cached decoded textures (distinguishes a cache miss from a cached decode failure).</summary>
    public delegate bool TryGetCachedTexture(int packedId, out RgbaImage? image);

    /// <summary>
    /// Verifies AGE's picture load header and probes image dimensions using only a ~1 KiB header read (no RGBA LOH
    /// allocation), allowing <see cref="Natives.Graphics.LoadSurface"/> to defer full pixel decoding until the texture
    /// is actually drawn or read on the CPU.
    /// </summary>
    public PictureLoadFailure? TryCheckAndProbeTextureSize(
        long resourceId,
        TryGetCachedTexture? tryGetCached,
        out AssetEntry? asset,
        out int width,
        out int height)
    {
        asset = null;
        width = 0;
        height = 0;

        if (_catalog.OpenFailure(resourceId) is { } refused)
            return new PictureLoadFailure(refused, Opened: false);

        AssetEntry? entry = _catalog.ResolvePacked(resourceId);
        if (entry is not { IsPlaceholder: false })
        {
            ResolveTexture(resourceId);
            return null;
        }

        bool isAgf = entry.Name.EndsWith(".AGF", StringComparison.OrdinalIgnoreCase);

        if (_pictureCheckCache.TryGetValue(resourceId, out PictureLoadFailure? cachedFailure))
        {
            if (cachedFailure != null) return cachedFailure;
            if (!isAgf)
            {
                ResolveTexture(resourceId);
                return null;
            }
            asset = entry;
            if (_pictureSizeCache.TryGetValue(resourceId, out (int W, int H) cachedSize))
            {
                width = cachedSize.W;
                height = cachedSize.H;
                return null;
            }
            if (tryGetCached != null && tryGetCached(entry.PackedId, out RgbaImage? cachedImg) && cachedImg != null)
            {
                width = cachedImg.Width;
                height = cachedImg.Height;
                _pictureSizeCache[resourceId] = (width, height);
                return null;
            }
        }
        else if (!isAgf)
        {
            PictureLoadFailure? nonAgfFailure = CheckPictureLoad(resourceId);
            if (nonAgfFailure != null) return nonAgfFailure;
            ResolveTexture(resourceId);
            return null;
        }
        else
        {
            asset = entry;
            if (tryGetCached != null && tryGetCached(entry.PackedId, out RgbaImage? existingImg) && existingImg != null)
            {
                _pictureCheckCache[resourceId] = null;
                width = existingImg.Width;
                height = existingImg.Height;
                _pictureSizeCache[resourceId] = (width, height);
                return null;
            }
        }

        Span<byte> header = stackalloc byte[TextureProbeHeaderBytes];
        try
        {
            using Stream stream = _store.Open(entry);
            int read = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
            ReadOnlySpan<byte> prefix = header[..read];
            if (!IsAcceptedPictureHeader(prefix))
            {
                var failure = new PictureLoadFailure(
                    AgeBoxMessage.Keyed(AgeBoxText.PictureLoadFailed, entry.Name), Opened: true);
                _pictureCheckCache[resourceId] = failure;
                return failure;
            }
            _pictureCheckCache[resourceId] = null;
            if (AgfDecoder.TryProbeDimensions(prefix, stream, _allowBmpAsAgf, out width, out height))
            {
                _pictureSizeCache[resourceId] = (width, height);
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
        return null;
    }

    /// <summary>
    /// Combined picture header verification + single-read texture decode for <see cref="Natives.Graphics.LoadSurface"/>.
    /// Avoids opening and reading the AGF/BMP asset twice (once in <see cref="CheckPictureLoad"/> and again in
    /// <see cref="DecodeTexture"/>), and skips disk I/O completely when the image is already cached.
    /// </summary>
    public PictureLoadFailure? TryCheckAndDecodeTexture(
        long resourceId,
        TryGetCachedTexture? tryGetCached,
        out AssetEntry? asset,
        out RgbaImage? image,
        out Exception? decodeError,
        out bool fromCache)
    {
        asset = null;
        image = null;
        decodeError = null;
        fromCache = false;

        if (_catalog.OpenFailure(resourceId) is { } refused)
            return new PictureLoadFailure(refused, Opened: false);

        AssetEntry? entry = _catalog.ResolvePacked(resourceId);
        if (entry is not { IsPlaceholder: false })
        {
            // Preserve the one-time asset-resolution diagnostic if any.
            ResolveTexture(resourceId);
            return null;
        }

        bool isAgf = entry.Name.EndsWith(".AGF", StringComparison.OrdinalIgnoreCase);

        // Fast path: header was already verified before.
        if (_pictureCheckCache.TryGetValue(resourceId, out PictureLoadFailure? cachedFailure))
        {
            if (cachedFailure != null) return cachedFailure;
            if (!isAgf)
            {
                ResolveTexture(resourceId);
                return null;
            }
            asset = entry;
            if (tryGetCached != null && tryGetCached(entry.PackedId, out RgbaImage? cachedImg))
            {
                image = cachedImg;
                fromCache = true;
                return null;
            }
            try
            {
                image = DecodeTexture(entry);
            }
            catch (Exception ex)
            {
                decodeError = ex;
            }
            return null;
        }

        if (!isAgf)
        {
            PictureLoadFailure? nonAgfFailure = CheckPictureLoad(resourceId);
            if (nonAgfFailure != null) return nonAgfFailure;
            ResolveTexture(resourceId);
            return null;
        }

        asset = entry;
        // If already decoded into Graphics' image cache with valid pixels, skip I/O completely.
        if (tryGetCached != null && tryGetCached(entry.PackedId, out RgbaImage? existingImg) && existingImg != null)
        {
            _pictureCheckCache[resourceId] = null;
            image = existingImg;
            fromCache = true;
            return null;
        }

        // Guard against oversized non-picture entries (e.g., 50–250 MB MPEG movies sharing the .AGF extension):
        // check the 54-byte header before reading the full payload into RAM.
        if (entry.Size > 16L * 1024L * 1024L)
        {
            PictureLoadFailure? oversizedFailure = CheckPictureLoad(resourceId);
            if (oversizedFailure != null) return oversizedFailure;
        }

        // Single-read path: read the AGF/BMP/PNG bytes once, validate header in RAM, and decode immediately.
        byte[] bytes;
        bool png;
        try
        {
            (bytes, png) = _store.ReadImage(entry);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            decodeError = ex;
            return null;
        }

        if (!png && !IsAcceptedPictureHeader(bytes))
        {
            var failure = new PictureLoadFailure(
                AgeBoxMessage.Keyed(AgeBoxText.PictureLoadFailed, entry.Name), Opened: true);
            _pictureCheckCache[resourceId] = failure;
            return failure;
        }

        _pictureCheckCache[resourceId] = null;
        try
        {
            image = png ? PngDecoder.Decode(bytes, entry.Name)
                        : AgfDecoder.Decode(bytes, entry.Name, _allowBmpAsAgf);
        }
        catch (Exception ex)
        {
            decodeError = ex;
        }
        return null;
    }

    private static bool IsAcceptedPictureHeader(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(PngSignature)) return true;
        return header.Length >= 2 && header[0] == (byte)'B' && header[1] == (byte)'M'
            ? header.Length >= BmpHeaderBytes
              && BinaryPrimitives.ReadUInt16LittleEndian(header[BmpBitCountOffset..]) is 1 or 4 or 8 or 24 or 32
            : header.Length >= AgfHeaderBytes
              && BinaryPrimitives.ReadInt32LittleEndian(header[4..]) is 1 or 2
              && BinaryPrimitives.ReadInt32LittleEndian(header[8..]) == 0;
    }

    // The bytes the header test reads: a BMP's file and information headers (14 + 40), whose bit count is at 28, and
    // the AGF fields it tests, its type at 4 and the zero at 8.
    private const int BmpHeaderBytes = 54;
    private const int TextureProbeHeaderBytes = 1024;
    private const int BmpBitCountOffset = 28;
    private const int AgfHeaderBytes = 12;
    private static ReadOnlySpan<byte> PngSignature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0d, 0x0a, 0x1a, 0x0a];

    /// <summary>Decode an AGF directly from loose-first VFS bytes, or the PNG a language package supplied for it
    /// (localization spec §12).</summary>
    public RgbaImage DecodeTexture(AssetEntry entry)
    {
        (byte[] bytes, bool png) = _store.ReadImage(entry);
        return png ? PngDecoder.Decode(bytes, entry.Name) : AgfDecoder.Decode(bytes, entry.Name, _allowBmpAsAgf);
    }

    /// <summary>Resolve a native packed raw id to one of AGE's Windows cursor resources.</summary>
    public AssetEntry? ResolveCursor(long resourceId)
        => ResolveTypedPacked(resourceId, "cursor", "a CUR record",
            entry => entry.Name.EndsWith(".CUR", StringComparison.OrdinalIgnoreCase));

    public CursorImage DecodeCursor(AssetEntry entry)
    {
        if (!entry.Name.EndsWith(".CUR", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"not a CUR asset: {entry.Name}");
        return CurDecoder.Decode(_store.ReadAll(entry), entry.Name);
    }

    public AssetEntry? ResolveName(string name) => _catalog.ResolveName(name);

    /// <summary>
    /// Resolve a BGM id to its catalog entry by DIRECT LITERAL NAME (BGM{id:D3} with an audio extension),
    /// NOT the universal packed resource table used by voices/textures. Confirmed by ear (play-bgm 5->BGM005, 8->BGM008)
    /// and by the play-bgm 0x23->BGM035 case: BGM035 is a real standalone track (the BGM set skips 030-034),
    /// which the manifest mis-resolved to a graphics entry. See docs/asset-resolution-re.md.
    /// </summary>
    public AssetEntry? ResolveBgm(long id)
    {
        string name = $"BGM{id:D3}";
        var entry = _catalog.ResolveName(name + ".OGG")
                 ?? _catalog.ResolveName(name + ".XWM")
                 ?? _catalog.ResolveName(name + ".WAV");
        return entry is { IsPlaceholder: false } && IsAudio(entry) ? entry : null;
    }

    /// <summary>Resolve opcode 0xb4's universal packed SYS4INI/AAI id to an audio entry.</summary>
    public AssetEntry? ResolveSoundEffect(long packedRawId)
        => ResolveTypedPacked(packedRawId, "sound effect", "an OGG/WAV/XWM record", IsAudio);

    /// <summary>Read a catalog-resolved OGG/WAV/XWM payload through the loose-first ALF/AAI byte store.</summary>
    public AudioPayload ReadAudio(AssetEntry entry)
    {
        if (entry.IsPlaceholder || !IsAudio(entry))
            throw new InvalidDataException($"not an OGG/WAV/XWM asset: {entry.Name}");
        return new AudioPayload(entry.Name, _store.ReadAll(entry));
    }

    /// <summary>Opens a catalog-resolved OGG/WAV/XWM payload as a bounded seekable stream so native hosts can load
    /// large WAV BGM tracks directly into native memory without managed LOH allocations.</summary>
    public (string Name, Stream Stream, long ByteLength) OpenAudioStream(AssetEntry entry)
    {
        if (entry.IsPlaceholder || !IsAudio(entry))
            throw new InvalidDataException($"not an OGG/WAV/XWM asset: {entry.Name}");
        Stream stream = _store.Open(entry);
        try
        {
            long length = stream.CanSeek ? stream.Length : entry.Size;
            return (entry.Name, stream, length);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    /// <summary>Read a catalog-resolved MPEG program-stream movie through the same loose-first VFS as
    /// scripts, graphics, and audio. AGE games use both .AGF and .MPG basenames; the MPEG pack start
    /// code remains the authoritative payload check.</summary>
    public MoviePayload ReadMovie(AssetEntry entry)
    {
        if (entry.IsPlaceholder)
            throw new InvalidDataException($"placeholder movie asset: {entry.Name}");
        byte[] bytes = _store.ReadAll(entry);
        if (bytes.Length < 4 || bytes[0] != 0 || bytes[1] != 0 || bytes[2] != 1 || bytes[3] != 0xba)
            throw new InvalidDataException($"not an MPEG program stream: {entry.Name}");
        return new MoviePayload(entry.Name, bytes);
    }

    private static bool IsAudio(AssetEntry entry)
        => entry.Name.EndsWith(".OGG", StringComparison.OrdinalIgnoreCase)
        || entry.Name.EndsWith(".WAV", StringComparison.OrdinalIgnoreCase)
        || entry.Name.EndsWith(".XWM", StringComparison.OrdinalIgnoreCase);

    private static bool IsMovie(AssetEntry entry)
        => entry.Name.EndsWith(".AGF", StringComparison.OrdinalIgnoreCase)
        || entry.Name.EndsWith(".MPG", StringComparison.OrdinalIgnoreCase);

    private AssetEntry? ResolveTypedPacked(long resourceId, string kind, string expected,
                                            Func<AssetEntry, bool> matches)
    {
        AssetEntry? entry = _catalog.ResolvePacked(resourceId);
        if (entry == null)
        {
            ReportOnce($"[asset-resolution] {kind} resource {FormatResourceId(resourceId)} " +
                       "does not select a mounted SYS4INI/AAI record");
            return null;
        }
        if (entry.IsPlaceholder)
        {
            ReportOnce($"[asset-resolution] {kind} resource {FormatResourceId(resourceId)} " +
                       "selects a placeholder catalog record");
            return null;
        }
        if (!matches(entry))
        {
            ReportOnce($"[asset-resolution] {kind} resource {FormatResourceId(resourceId)} " +
                       $"selects {entry.Name}, expected {expected}");
            return null;
        }
        return entry;
    }

    private void ReportOnce(string message)
    {
        if (_diagnostic == null) return;
        bool report;
        lock (_diagnosticLock)
        {
            if (_reportedDiagnostics.Count >= 2048) return;
            report = _reportedDiagnostics.Add(message);
        }
        if (report) _diagnostic(message);
    }

    private static string FormatResourceId(long resourceId)
        => resourceId < 0 ? resourceId.ToString() : $"0x{resourceId:x}";
}

public sealed record AudioPayload(string Name, byte[] Bytes);
public sealed record MoviePayload(string Name, byte[] Bytes);

/// <summary>A picture load AGE refuses (<see cref="ResourceMap.CheckPictureLoad"/>): the box it throws, and whether it
/// had opened the record, so that the load released the slot's texture and wrote resource id -1 into its record.
/// </summary>
public sealed record PictureLoadFailure(AgeBoxMessage Box, bool Opened);
