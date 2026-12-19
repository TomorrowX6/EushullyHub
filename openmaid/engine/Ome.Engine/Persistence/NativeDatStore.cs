using System.Globalization;
using System.Text;

namespace Ome.Engine.Persistence;

/// <summary>What AGE writes into, and checks in, the headers of SAVE.DAT, RT.DAT and numbered saves.</summary>
/// <param name="CompatibilityId">Header +0x04 of every file: the writing AGE.EXE's four-character engine version
/// (<c>ctx+0x53b74</c>; Himegari's current exe writes "424J" = 0x4a343234, its 2019 saves carry "422B"). AGE writes
/// it into every file and never checks it on read, so files from other engine builds load; the port does the same.</param>
/// <param name="LegacyGameIds">Further game ids accepted on read but never written: misspellings that earlier port
/// builds wrote, so their files load once and are rewritten with <paramref name="GameId"/>.</param>
/// <param name="AdditionalGameIds">Optional read-only alternate game ids (for example, the active install's
/// Chinese-patched <c>SYS4INI.BIN</c> header title decoded as CP936/CP932 so PC saves written by a translated exe
/// import cleanly while new saves keep writing <paramref name="GameId"/>).</param>
public sealed record NativeSaveIdentity(
    NativeSaveMagic Magic,
    uint CompatibilityId,
    string GameId,
    int SaveVersion1,
    int SaveVersion2,
    NativeSaveBankDimensions? BankDimensions = null,
    int NumberedGfxRecordSize = NativeGfxSaveLayout.BaseRecordSize,
    IReadOnlyList<string>? LegacyGameIds = null,
    bool NumberedSaveKeepsFloats = false,
    IReadOnlyList<string>? AdditionalGameIds = null)
{
    public NativeSaveMetadata CreateMetadata(NativeSystemTime timestamp, uint accumulatedPlaySeconds)
        => new(Magic, CompatibilityId, GameId, timestamp, accumulatedPlaySeconds, SaveVersion1, SaveVersion2);

    /// <summary>AGE's read check: the game id must equal its own (SYS4INI header +8), or an accepted legacy/alternate id.</summary>
    public bool AcceptsGameId(string gameId)
        => StringComparer.Ordinal.Equals(gameId, GameId)
           || (LegacyGameIds?.Contains(gameId, StringComparer.Ordinal) ?? false)
           || (AdditionalGameIds?.Contains(gameId, StringComparer.Ordinal) ?? false);

    /// <summary>Returns a copy accepting <paramref name="gameIds"/> on read without changing the written <see cref="GameId"/>.</summary>
    public NativeSaveIdentity WithAdditionalGameIds(IEnumerable<string> gameIds)
    {
        ArgumentNullException.ThrowIfNull(gameIds);
        var merged = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { GameId };
        if (LegacyGameIds != null)
            foreach (string id in LegacyGameIds) seen.Add(id);
        if (AdditionalGameIds != null)
            foreach (string id in AdditionalGameIds)
                if (!string.IsNullOrEmpty(id) && seen.Add(id)) merged.Add(id);
        foreach (string id in gameIds)
            if (!string.IsNullOrEmpty(id) && seen.Add(id)) merged.Add(id);
        return this with { AdditionalGameIds = merged.Count == 0 ? null : merged.ToArray() };
    }

    /// <summary>Returns a copy accepting any valid CP932/CP936 decoding of the active install's raw
    /// <c>SYS4INI.BIN</c> title bytes on read, so Chinese-patched PC saves import transparently.</summary>
    public NativeSaveIdentity WithCatalogTitleBytes(ReadOnlySpan<byte> rawTitleBytes)
        => WithAdditionalGameIds(DecodeAlternateGameIds(rawTitleBytes));

    /// <summary>Decodes raw catalog title bytes as strict CP932, replacing CP932, strict CP936 (GBK), and strict UTF-8,
    /// returning every distinct non-empty interpretation.</summary>
    public static IReadOnlyList<string> DecodeAlternateGameIds(ReadOnlySpan<byte> rawTitleBytes)
    {
        int nul = rawTitleBytes.IndexOf((byte)0);
        if (nul >= 0) rawTitleBytes = rawTitleBytes[..nul];
        if (rawTitleBytes.IsEmpty) return [];

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var results = new List<string>(4);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void TryAdd(Encoding encoding, ReadOnlySpan<byte> bytes)
        {
            try
            {
                string decoded = encoding.GetString(bytes);
                if (!string.IsNullOrEmpty(decoded) && seen.Add(decoded)) results.Add(decoded);
            }
            catch (DecoderFallbackException) { }
        }
        TryAdd(Encoding.GetEncoding(932, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback), rawTitleBytes);
        TryAdd(Encoding.GetEncoding(932, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback), rawTitleBytes);
        TryAdd(Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback), rawTitleBytes);
        TryAdd(new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true), rawTitleBytes);
        return results;
    }

    /// <summary>AGE's header check (<c>save_container_read_and_decode</c>): magic, game id, and the save versions.
    /// The compatibility id is not checked.</summary>
    public void Validate(NativeSaveMetadata metadata)
    {
        if (metadata.Magic != Magic)
            throw new InvalidDataException($"Native save generation mismatch: expected {Magic}, got {metadata.Magic}.");
        if (!AcceptsGameId(metadata.GameId))
            throw new InvalidDataException("Native save game id mismatch.");

        bool versionsMatch =
            metadata.SaveVersion1 == SaveVersion1 &&
            metadata.SaveVersion2 == SaveVersion2;
        bool layoutTwoCompatibility =
            metadata.SaveVersion1 == 2 &&
            SaveVersion1 == 2;
        if (!versionsMatch && !layoutTwoCompatibility)
            throw new InvalidDataException(
                $"Native save version mismatch: expected {SaveVersion1}.{SaveVersion2}, " +
                $"got {metadata.SaveVersion1}.{metadata.SaveVersion2}.");
    }
}

/// <summary>A numbered save as a load reads it: the save, its history tail, and the texts kept beside it, by file suffix
/// (<c>.mods.toml</c>, <c>.modstate.json</c>). A store that keeps none gives none.</summary>
public sealed record NativeNumberedSaveFile(NativeSaveDocument Document, byte[] HistoryTail)
{
    public IReadOnlyDictionary<string, string> Sidecars { get; init; } = NoSidecars;

    public static readonly IReadOnlyDictionary<string, string> NoSidecars = new Dictionary<string, string>();
}

public interface INativeDatStore
{
    NativeSaveIdentity Identity { get; }
    NativeSaveDocument? LoadShared();
    void SaveShared(ReadOnlySpan<byte> payload, NativeSystemTime timestamp, uint accumulatedPlaySeconds);
    ReadTextDatabaseSnapshot? LoadReadText();
    void SaveReadText(ReadTextDatabaseSnapshot snapshot);
    NativeSaveMetadata? QueryNumberedMetadata(int slot);
    NativeSaveDocument? LoadNumbered(int slot);
    void SaveNumbered(int slot, ReadOnlySpan<byte> payload, NativeSystemTime timestamp, uint accumulatedPlaySeconds);
    NativeNumberedSaveFile? LoadNumberedFile(int slot)
    {
        NativeSaveDocument? document = LoadNumbered(slot);
        return document == null ? null : new NativeNumberedSaveFile(document, []);
    }
    void SaveNumberedFile(
        int slot, ReadOnlySpan<byte> payload, ReadOnlySpan<byte> historyTail,
        NativeSystemTime timestamp, uint accumulatedPlaySeconds)
        => SaveNumbered(slot, payload, timestamp, accumulatedPlaySeconds);

    /// <summary>
    /// A numbered save with the texts kept beside it (Lua scripting spec §11), by file suffix: a text is written beside
    /// the save, and null deletes the file. A store that keeps no sidecars writes the save alone; a sidecar store
    /// (<see cref="SidecarNativeDatStore"/>) takes its own suffix's text and hands the rest on.
    /// </summary>
    void SaveNumberedFile(
        int slot, ReadOnlySpan<byte> payload, ReadOnlySpan<byte> historyTail,
        NativeSystemTime timestamp, uint accumulatedPlaySeconds, IReadOnlyDictionary<string, string?> sidecars)
        => SaveNumberedFile(slot, payload, historyTail, timestamp, accumulatedPlaySeconds);
    int DeleteNumberedPair(int slot);
    int CopyNumberedPair(int sourceSlot, int destinationSlot);
    byte[]? LoadNumberedThumbnail(int slot);

    /// <summary>Whether save <paramref name="slot"/> has a numbered save file on disk (AGE 4.72 op 0x354).</summary>
    bool HasNumberedSave(int slot) => QueryNumberedMetadata(slot) != null;

    /// <summary>Whether save <paramref name="slot"/> has a thumbnail to load: op 0x1af opens it before anything else
    /// (docs/engine-re.md, "The 28 ops' native tests").</summary>
    bool HasNumberedThumbnail(int slot) => LoadNumberedThumbnail(slot) != null;
    void SaveNumberedThumbnail(int slot, ReadOnlySpan<byte> data);

    /// <summary>
    /// Move a profile file set that failed to load (SAVE.DAT/SAVE.BAK or RT.DAT/RT.BAK) out of the way, so the
    /// next save cannot overwrite it. Returns the names it now has, or none when the store keeps no files.
    /// </summary>
    IReadOnlyList<string> SetAsideUnreadable(NativeProfileFile file) => [];
}

/// <summary>The shared profile's two files: SAVE.DAT (shared payload) and RT.DAT (read-text database).</summary>
public enum NativeProfileFile
{
    Shared,
    ReadText,
}

/// <summary>
/// Directory-backed native DAT lifecycle. Shared state uses $$SAVE.DAT -> SAVE.DAT with SAVE.BAK
/// fallback; numbered slots are written directly as SAVE##.DAT, matching AGE's separate behavior.
/// Payload ownership remains above this boundary.
/// </summary>
public sealed class DirectoryNativeDatStore : INativeDatStore
{
    public const string SharedFileName = "SAVE.DAT";
    public const string SharedTemporaryFileName = "$$SAVE.DAT";
    public const string SharedBackupFileName = "SAVE.BAK";
    public const string ReadTextFileName = "RT.DAT";
    public const string ReadTextTemporaryFileName = "$$RT.DAT";
    public const string ReadTextBackupFileName = "RT.BAK";

    private readonly string _root;
    private readonly NativeSaveIdentity _identity;
    public NativeSaveIdentity Identity => _identity;

    public DirectoryNativeDatStore(string root, NativeSaveIdentity identity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        _root = Path.GetFullPath(root);
        _identity = identity;
    }

    public IReadOnlyList<string> SetAsideUnreadable(NativeProfileFile file)
    {
        string[] names = file == NativeProfileFile.Shared
            ? [SharedFileName, SharedBackupFileName]
            : [ReadTextFileName, ReadTextBackupFileName];
        string suffix = ".unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        var moved = new List<string>();
        foreach (string name in names)
        {
            string path = Path.Combine(_root, name);
            if (!File.Exists(path)) continue;
            string target = path + suffix;
            for (int n = 1; File.Exists(target); n++)
                target = $"{path}{suffix}-{n}";
            File.Move(path, target);
            moved.Add(Path.GetFileName(target));
        }
        return moved;
    }

    public NativeSaveDocument? LoadShared()
    {
        string primary = Path.Combine(_root, SharedFileName);
        string backup = Path.Combine(_root, SharedBackupFileName);
        if (!File.Exists(primary))
            return File.Exists(backup) ? LoadAndValidate(backup) : null;

        try
        {
            return LoadAndValidate(primary);
        }
        catch (Exception primaryError) when (
            primaryError is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            if (!File.Exists(backup)) throw;
            try
            {
                return LoadAndValidate(backup);
            }
            catch (Exception backupError) when (
                backupError is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                throw new InvalidDataException(
                    "Both SAVE.DAT and SAVE.BAK failed native container validation.",
                    new AggregateException(primaryError, backupError));
            }
        }
    }

    public void SaveShared(
        ReadOnlySpan<byte> payload,
        NativeSystemTime timestamp,
        uint accumulatedPlaySeconds)
    {
        byte[] encoded = NativeSaveContainerCodec.Encode(
            payload, _identity.CreateMetadata(timestamp, accumulatedPlaySeconds));
        Directory.CreateDirectory(_root);

        string temporary = Path.Combine(_root, SharedTemporaryFileName);
        string primary = Path.Combine(_root, SharedFileName);
        string backup = Path.Combine(_root, SharedBackupFileName);
        CommitWithBackup(temporary, primary, backup, encoded);
    }

    public ReadTextDatabaseSnapshot? LoadReadText()
    {
        string primary = Path.Combine(_root, ReadTextFileName);
        string backup = Path.Combine(_root, ReadTextBackupFileName);
        if (!File.Exists(primary))
            return File.Exists(backup) ? LoadReadTextFile(backup) : null;

        try
        {
            return LoadReadTextFile(primary);
        }
        catch (Exception primaryError) when (
            primaryError is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            if (!File.Exists(backup)) throw;
            try
            {
                return LoadReadTextFile(backup);
            }
            catch (Exception backupError) when (
                backupError is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                throw new InvalidDataException(
                    "Both RT.DAT and RT.BAK failed read-text validation.",
                    new AggregateException(primaryError, backupError));
            }
        }
    }

    public void SaveReadText(ReadTextDatabaseSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        byte[] encoded = ReadTextDatabaseCodec.Encode(snapshot, _identity);
        Directory.CreateDirectory(_root);

        string temporary = Path.Combine(_root, ReadTextTemporaryFileName);
        string primary = Path.Combine(_root, ReadTextFileName);
        string backup = Path.Combine(_root, ReadTextBackupFileName);
        CommitWithBackup(temporary, primary, backup, encoded);
    }

    public NativeSaveDocument? LoadNumbered(int slot)
    {
        string path = Path.Combine(_root, NumberedFileName(slot));
        return File.Exists(path) ? LoadAndValidate(path) : null;
    }

    public NativeNumberedSaveFile? LoadNumberedFile(int slot)
    {
        string path = Path.Combine(_root, NumberedFileName(slot));
        if (!File.Exists(path)) return null;
        byte[] source = File.ReadAllBytes(path);
        NativeSaveDocument document = NativeSaveContainerCodec.Decode(source);
        _identity.Validate(document.Metadata);
        return new NativeNumberedSaveFile(
            document, source.AsSpan(document.BytesConsumed).ToArray());
    }

    public bool HasNumberedSave(int slot)
        => File.Exists(Path.Combine(_root, NumberedFileName(slot)));

    public NativeSaveMetadata? QueryNumberedMetadata(int slot)
    {
        string path = Path.Combine(_root, NumberedFileName(slot));
        if (!File.Exists(path)) return null;
        int headerSize = NativeSaveContainerCodec.HeaderSizeFor(_identity.Magic);
        using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read, headerSize,
            FileOptions.SequentialScan);
        byte[] header = new byte[headerSize];
        stream.ReadExactly(header);
        NativeSaveMetadata metadata = NativeSaveContainerCodec.ReadMetadata(header);
        _identity.Validate(metadata);
        return metadata;
    }

    public void SaveNumbered(
        int slot,
        ReadOnlySpan<byte> payload,
        NativeSystemTime timestamp,
        uint accumulatedPlaySeconds)
    {
        byte[] encoded = NativeSaveContainerCodec.Encode(
            payload, _identity.CreateMetadata(timestamp, accumulatedPlaySeconds));
        Directory.CreateDirectory(_root);
        WriteReplacing(Path.Combine(_root, NumberedFileName(slot)), encoded);
    }

    public void SaveNumberedFile(
        int slot,
        ReadOnlySpan<byte> payload,
        ReadOnlySpan<byte> historyTail,
        NativeSystemTime timestamp,
        uint accumulatedPlaySeconds)
    {
        byte[] container = NativeSaveContainerCodec.Encode(
            payload, _identity.CreateMetadata(timestamp, accumulatedPlaySeconds));
        Directory.CreateDirectory(_root);
        WriteReplacing(Path.Combine(_root, NumberedFileName(slot)), container, historyTail);
    }

    public int DeleteNumberedPair(int slot)
    {
        bool dataDeleted = TryDelete(Path.Combine(_root, NumberedFileName(slot)));
        bool thumbnailDeleted = TryDelete(Path.Combine(_root, NumberedThumbnailFileName(slot)));
        return !thumbnailDeleted ? 2 : !dataDeleted ? 1 : 0;
    }

    public int CopyNumberedPair(int sourceSlot, int destinationSlot)
    {
        Directory.CreateDirectory(_root);
        bool dataCopied = TryCopy(
            Path.Combine(_root, NumberedFileName(sourceSlot)),
            Path.Combine(_root, NumberedFileName(destinationSlot)));
        bool thumbnailCopied = TryCopy(
            Path.Combine(_root, NumberedThumbnailFileName(sourceSlot)),
            Path.Combine(_root, NumberedThumbnailFileName(destinationSlot)));
        return !thumbnailCopied ? 2 : !dataCopied ? 1 : 0;
    }

    public byte[]? LoadNumberedThumbnail(int slot)
    {
        string path = Path.Combine(_root, NumberedThumbnailFileName(slot));
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    public void SaveNumberedThumbnail(int slot, ReadOnlySpan<byte> data)
    {
        Directory.CreateDirectory(_root);
        WriteReplacing(Path.Combine(_root, NumberedThumbnailFileName(slot)), data);
    }

    /// <summary>
    /// Save <paramref name="slot"/>'s file, as native names it (<c>%s\SAVE%2.2d.DAT</c>): any slot names a file, so
    /// slot -1 is <c>SAVE-01.DAT</c> and slot 100 <c>SAVE100.DAT</c>, and native tests none (docs/engine-re.md, "The 28
    /// ops' native tests").
    /// </summary>
    public static string NumberedFileName(int slot) => NumberedName(slot) + ".DAT";

    /// <summary>Save <paramref name="slot"/>'s thumbnail (<c>%s\SAVE%2.2d.STH</c>), named as
    /// <see cref="NumberedFileName"/> names the save.</summary>
    public static string NumberedThumbnailFileName(int slot) => NumberedName(slot) + ".STH";

    /// <summary><c>SAVE%2.2d</c>: at least two digits, after the sign of a negative slot.</summary>
    private static string NumberedName(int slot) => "SAVE" + slot.ToString("00", CultureInfo.InvariantCulture);

    public bool HasNumberedThumbnail(int slot) => File.Exists(Path.Combine(_root, NumberedThumbnailFileName(slot)));

    private NativeSaveDocument LoadAndValidate(string path)
    {
        NativeSaveDocument document = NativeSaveContainerCodec.Decode(File.ReadAllBytes(path));
        _identity.Validate(document.Metadata);
        return document;
    }

    private ReadTextDatabaseSnapshot LoadReadTextFile(string path)
        => ReadTextDatabaseCodec.Decode(File.ReadAllBytes(path), _identity);

    /// <summary>
    /// Crash-safe rotation: write and fsync the new payload to <paramref name="temporary"/>, copy any existing
    /// <paramref name="primary"/> to <paramref name="backup"/> via a temp file + atomic move while
    /// <paramref name="primary"/> remains intact on disk, then atomically replace <paramref name="primary"/>.
    /// </summary>
    private static void CommitWithBackup(string temporary, string primary, string backup, ReadOnlySpan<byte> encoded)
    {
        WriteThrough(temporary, encoded);
        if (File.Exists(primary))
        {
            string backupTemporary = backup + ".tmp";
            CopyFileThrough(primary, backupTemporary, flushToDisk: true);
            File.Move(backupTemporary, backup, overwrite: true);
        }
        File.Move(temporary, primary, overwrite: true);
    }

    private static bool TryDelete(string path)
    {
        try
        {
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static bool TryCopy(string source, string destination)
    {
        try
        {
            CopyFileThrough(source, destination, flushToDisk: true);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>
    /// Stream-based file copy avoiding <see cref="File.Copy(string, string, bool)"/> (whose Unix native
    /// <c>SystemNative_CopyFile</c> can fail with <c>ENOSYS</c> on console filesystems such as Switch libnx).
    /// </summary>
    internal static void CopyFileThrough(string source, string destination, bool flushToDisk)
    {
        if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(destination), StringComparison.Ordinal))
        {
            if (!File.Exists(source))
                throw new FileNotFoundException("Source file does not exist.", source);
            return;
        }
        using var src = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 16384);
        using var dst = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 16384);
        src.CopyTo(dst, 16384);
        if (flushToDisk) dst.Flush(flushToDisk: true);
    }

    /// <summary>Write <paramref name="path"/> through a sibling temporary and replace it in one move, so a crash
    /// mid-save leaves the slot's previous file (native writes in place; the bytes written are the same).</summary>
    private static void WriteReplacing(string path, ReadOnlySpan<byte> data, ReadOnlySpan<byte> tail = default)
    {
        string temporary = path + ".tmp";
        WriteThrough(temporary, data, tail);
        File.Move(temporary, path, overwrite: true);
    }

    private static void WriteThrough(string path, ReadOnlySpan<byte> data, ReadOnlySpan<byte> tail = default)
    {
        using var stream = new FileStream(
            path, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.SequentialScan);
        stream.Write(data);
        if (!tail.IsEmpty) stream.Write(tail);
        stream.Flush(flushToDisk: true);
    }
}
