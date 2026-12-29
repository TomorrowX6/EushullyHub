using System.Collections.Concurrent;
using Microsoft.Win32.SafeHandles;

namespace Ome.Engine.Sys4;

/// <summary>Read-only byte seam after catalog resolution.</summary>
public interface IAssetStore
{
    Stream Open(AssetEntry entry);
    byte[] ReadAll(AssetEntry entry);

    /// <summary>An image record's bytes, and whether they are a PNG that a language package supplied for it
    /// (localization spec §12; <see cref="LanguageAssetStore"/>). Every other image goes to the AGF decoder.</summary>
    (byte[] Bytes, bool Png) ReadImage(AssetEntry entry) => (ReadAll(entry), false);
}

/// <summary>Reports only successful catalog opens, matching AGE's profile unlock marker timing.</summary>
public sealed class CatalogTrackingAssetStore : IAssetStore
{
    private readonly IAssetStore _inner;
    private readonly Action<AssetEntry> _opened;

    public CatalogTrackingAssetStore(IAssetStore inner, Action<AssetEntry> opened)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _opened = opened ?? throw new ArgumentNullException(nameof(opened));
    }

    public Stream Open(AssetEntry entry)
    {
        Stream stream = _inner.Open(entry);
        _opened(entry);
        return stream;
    }

    public byte[] ReadAll(AssetEntry entry)
    {
        byte[] bytes = _inner.ReadAll(entry);
        _opened(entry);
        return bytes;
    }

    public (byte[] Bytes, bool Png) ReadImage(AssetEntry entry)
    {
        (byte[] Bytes, bool Png) image = _inner.ReadImage(entry);
        _opened(entry);
        return image;
    }
}

/// <summary>Where a store finds an entry's bytes: a loose file in one of its roots, or a range of an archive.</summary>
public sealed record AssetLocation(string Path, bool Loose, long Offset = 0, long Size = -1);

/// <summary>Native base-game precedence: exact-basename loose roots first, indexed ALF range second. An append
/// catalog mounted from outside the game root opens its archive from its own directory. A loose file or an archive
/// matches its name whatever the case, as on Windows (<see cref="InstallFileNames"/>).
/// <para>Enumerates each loose root and archive root once into a case-insensitive lookup table and caches read-only
/// <see cref="SafeFileHandle"/> instances per <c>.ALF</c> archive so asset reads perform zero directory scans and
/// zero repeated file open/close syscalls (critical on Android FUSE storage).</para></summary>
public sealed class Sys4AssetStore : IAssetStore, IDisposable
{
    private sealed class CachedArchive(SafeFileHandle handle, long length) : IDisposable
    {
        public SafeFileHandle Handle { get; } = handle;
        public long Length { get; } = length;
        public void Dispose() => Handle.Dispose();
    }

    /// <summary>Cached case-insensitive filename -> full path index for a single directory.</summary>
    private sealed class DirectoryIndex
    {
        private readonly string _root;
        private readonly Dictionary<string, string>? _files;
        private readonly HashSet<string>? _ambiguous;
        private readonly Dictionary<string, string>? _exactFiles;

        public DirectoryIndex(string root)
        {
            _root = root;
            if (!Directory.Exists(root)) return;

            var byIgnoreCase = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string>? ambiguous = null;
            Dictionary<string, string>? exact = null;
            try
            {
                foreach (string fullPath in Directory.EnumerateFiles(root))
                {
                    string fileName = Path.GetFileName(fullPath);
                    if (string.IsNullOrEmpty(fileName)) continue;
                    string normalized = Path.GetFullPath(fullPath);
                    if (!byIgnoreCase.TryAdd(fileName, normalized))
                    {
                        ambiguous ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        ambiguous.Add(fileName);
                        exact ??= new Dictionary<string, string>(StringComparer.Ordinal);
                        string existing = byIgnoreCase[fileName];
                        exact[Path.GetFileName(existing)] = existing;
                        exact[fileName] = normalized;
                    }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return;
            }

            if (byIgnoreCase.Count > 0)
            {
                _files = byIgnoreCase;
                _ambiguous = ambiguous;
                _exactFiles = exact;
            }
        }

        public string Root => _root;

        public string? Find(string name)
        {
            if (_files == null) return null;
            if (_ambiguous != null && _ambiguous.Contains(name))
            {
                if (_exactFiles!.TryGetValue(name, out string? exactPath))
                    return exactPath;
                // Two files differ only in case and none matches the requested spelling, matching InstallFileNames.Find.
                var matches = _exactFiles.Keys
                    .Where(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase))
                    .Order(StringComparer.Ordinal)
                    .ToArray();
                throw new InvalidDataException(
                    $"{_root}: {string.Join(" and ", matches)} differ only in case, which AGE could not tell apart; keep one of them");
            }
            return _files.TryGetValue(name, out string? path) ? path : null;
        }
    }

    private readonly string _archiveRoot;
    private readonly string[] _looseRoots;
    private volatile DirectoryIndex[] _looseIndices;
    private readonly ConcurrentDictionary<string, DirectoryIndex> _archiveDirIndices = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, CachedArchive> _archiveHandles = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<(int PackId, string Archive), CachedArchive> _archiveHandlesByKey = new();
    private volatile bool _disposed;

    public Sys4AssetCatalog Catalog { get; }

    public Sys4AssetStore(Sys4AssetCatalog catalog, string archiveRoot, params string[] looseRoots)
    {
        Catalog = catalog;
        _archiveRoot = Path.GetFullPath(archiveRoot);
        _looseRoots = looseRoots.Select(Path.GetFullPath).ToArray();
        _looseIndices = BuildLooseIndices(_looseRoots);
    }

    /// <summary>Re-scans all loose root directories to pick up files added or removed after construction.</summary>
    public void RefreshLooseRoots()
    {
        _looseIndices = BuildLooseIndices(_looseRoots);
    }

    private static DirectoryIndex[] BuildLooseIndices(string[] roots)
    {
        var indices = new DirectoryIndex[roots.Length];
        for (int i = 0; i < roots.Length; i++)
            indices[i] = new DirectoryIndex(roots[i]);
        return indices;
    }

    public Stream Open(AssetEntry entry)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidateBasename(entry.Name, "asset");
        if (entry.IsPlaceholder) throw new FileNotFoundException("SYS4INI placeholder has no payload", entry.Name);

        if (TryOpenLoose(_looseIndices, entry.Name) is { } looseStream)
            return looseStream;

        CachedArchive archive;
        try
        {
            archive = GetArchiveHandle(entry);
        }
        catch (FileNotFoundException)
        {
            RefreshLooseRoots();
            if (TryOpenLoose(_looseIndices, entry.Name) is { } refreshedStream)
                return refreshedStream;
            throw;
        }
        ValidateRange(entry, archive.Length);
        return new BoundedRandomAccessStream(archive.Handle, entry.Offset, entry.Size);
    }

    private static Stream? TryOpenLoose(DirectoryIndex[] looseIndices, string name)
    {
        for (int i = 0; i < looseIndices.Length; i++)
        {
            DirectoryIndex dir = looseIndices[i];
            if (dir.Find(name) is not { } candidate) continue;
            if (!IsDirectChild(dir.Root, candidate)) throw new InvalidDataException($"unsafe asset name: {name}");
            try
            {
                return new FileStream(candidate, FileMode.Open, FileAccess.Read, FileShare.Read,
                                      64 * 1024, FileOptions.SequentialScan);
            }
            // Native falls through on any INVALID_HANDLE_VALUE result from the loose CreateFileA.
            // Keep malformed payloads authoritative once open; only open failures reach the archive.
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return null;
    }

    /// <summary>Which root or archive would serve <paramref name="entry"/>, without opening it for reading (spec §6.5
    /// layer attribution). A loose file is reported when it exists; otherwise the archive range.</summary>
    public AssetLocation Locate(AssetEntry entry)
    {
        ValidateBasename(entry.Name, "asset");
        DirectoryIndex[] looseIndices = _looseIndices;
        for (int i = 0; i < looseIndices.Length; i++)
        {
            DirectoryIndex dir = looseIndices[i];
            if (dir.Find(entry.Name) is not { } candidate) continue;
            if (IsDirectChild(dir.Root, candidate) && File.Exists(candidate))
                return new AssetLocation(candidate, true);
        }
        return new AssetLocation(ArchivePath(entry), false, entry.Offset, entry.Size);
    }

    public byte[] ReadAll(AssetEntry entry)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidateBasename(entry.Name, "asset");
        if (entry.IsPlaceholder) throw new FileNotFoundException("SYS4INI placeholder has no payload", entry.Name);

        if (TryReadLoose(_looseIndices, entry.Name) is { } looseBytes)
            return looseBytes;

        CachedArchive archive;
        try
        {
            archive = GetArchiveHandle(entry);
        }
        catch (FileNotFoundException)
        {
            RefreshLooseRoots();
            if (TryReadLoose(_looseIndices, entry.Name) is { } refreshedBytes)
                return refreshedBytes;
            throw;
        }
        ValidateRange(entry, archive.Length);
        if (entry.Size > int.MaxValue) throw new InvalidDataException($"{entry.Name}: payload is too large");
        int size = (int)entry.Size;
        if (size == 0) return [];

        var bytes = new byte[size];
        int totalRead = 0;
        while (totalRead < size)
        {
            int read = RandomAccess.Read(archive.Handle, bytes.AsSpan(totalRead), entry.Offset + totalRead);
            if (read == 0)
                throw new EndOfStreamException($"{entry.Name}: unexpected end of archive {entry.Archive}");
            totalRead += read;
        }
        return bytes;
    }

    private static byte[]? TryReadLoose(DirectoryIndex[] looseIndices, string name)
    {
        for (int i = 0; i < looseIndices.Length; i++)
        {
            DirectoryIndex dir = looseIndices[i];
            if (dir.Find(name) is not { } candidate) continue;
            if (!IsDirectChild(dir.Root, candidate)) throw new InvalidDataException($"unsafe asset name: {name}");
            try
            {
                return File.ReadAllBytes(candidate);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return null;
    }

    private CachedArchive GetArchiveHandle(AssetEntry entry)
    {
        (int PackId, string Archive) key = (entry.PackId, entry.Archive);
        if (_archiveHandlesByKey.TryGetValue(key, out CachedArchive? fastExisting))
            return fastExisting;

        string archivePath = ArchivePath(entry);
        if (_archiveHandles.TryGetValue(archivePath, out CachedArchive? existing))
        {
            _archiveHandlesByKey.TryAdd(key, existing);
            return existing;
        }

        SafeFileHandle handle = File.OpenHandle(
            archivePath, FileMode.Open, FileAccess.Read, FileShare.Read, FileOptions.RandomAccess);
        CachedArchive created;
        try
        {
            long length = RandomAccess.GetLength(handle);
            created = new CachedArchive(handle, length);
        }
        catch
        {
            handle.Dispose();
            throw;
        }

        lock (_handleGate)
        {
            if (_disposed)
            {
                created.Dispose();
                throw new ObjectDisposedException(nameof(Sys4AssetStore));
            }
            if (_archiveHandles.TryGetValue(archivePath, out CachedArchive? raceWinner))
            {
                created.Dispose();
                _archiveHandlesByKey[key] = raceWinner;
                return raceWinner;
            }
            _archiveHandles[archivePath] = created;
            _archiveHandlesByKey[key] = created;
            return created;
        }
    }

    private readonly object _handleGate = new();

    private string ArchivePath(AssetEntry entry)
    {
        ValidateBasename(entry.Archive, "archive");
        string root = entry.PackId != 0 && Catalog.AppendPacks.TryGetValue(entry.PackId, out var pack)
                      && pack.ArchiveDirectory is { } own ? own : _archiveRoot;
        DirectoryIndex dirIndex = _archiveDirIndices.GetOrAdd(root, static r => new DirectoryIndex(r));
        string archivePath = dirIndex.Find(entry.Archive)
            ?? Path.GetFullPath(Path.Combine(root, entry.Archive));
        if (!IsDirectChild(root, archivePath))
            throw new InvalidDataException($"unsafe archive name: {entry.Archive}");
        return archivePath;
    }

    private static void ValidateRange(AssetEntry entry, long archiveLength)
    {
        if (entry.Offset < 0 || entry.Size < 0 || entry.Offset > archiveLength
            || entry.Size > archiveLength - entry.Offset)
            throw new InvalidDataException(
                $"{entry.Name}: ALF range {entry.Offset}+{entry.Size} exceeds {entry.Archive} ({archiveLength})");
    }

    public void Dispose()
    {
        lock (_handleGate)
        {
            if (_disposed) return;
            _disposed = true;
            _archiveHandlesByKey.Clear();
            foreach (KeyValuePair<string, CachedArchive> pair in _archiveHandles)
            {
                if (_archiveHandles.TryRemove(pair.Key, out CachedArchive? archive))
                    archive.Dispose();
            }
        }
    }

    private static void ValidateBasename(string value, string kind)
    {
        if (string.IsNullOrWhiteSpace(value) || Path.IsPathRooted(value)
            || value.Contains('/') || value.Contains('\\') || value is "." or "..")
            throw new InvalidDataException($"unsafe {kind} name: {value}");
    }

    private static bool IsDirectChild(string root, string child)
        => string.Equals(Path.GetDirectoryName(child)?.TrimEnd(Path.DirectorySeparatorChar),
                         root.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);

    /// <summary>Stateless-offset stream backed by a store-owned cached <see cref="SafeFileHandle"/>.
    /// Does not dispose the shared handle when closed.</summary>
    private sealed class BoundedRandomAccessStream(SafeFileHandle handle, long start, long length) : Stream
    {
        private long _position;

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => length;
        public override long Position { get => _position; set => Seek(value, SeekOrigin.Begin); }
        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count)
            => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            long remaining = length - _position;
            if (remaining <= 0 || buffer.IsEmpty) return 0;
            int wanted = (int)Math.Min(buffer.Length, remaining);
            int read = RandomAccess.Read(handle, buffer[..wanted], start + _position);
            _position += read;
            return read;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            long target = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => checked(_position + offset),
                SeekOrigin.End => checked(length + offset),
                _ => throw new ArgumentOutOfRangeException(nameof(origin)),
            };
            if (target < 0 || target > length) throw new IOException("seek outside asset range");
            return _position = target;
        }

        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
