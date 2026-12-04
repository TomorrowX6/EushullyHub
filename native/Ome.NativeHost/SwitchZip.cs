using System.IO.Compression;
using System.Text;

namespace Ome.NativeHost;

internal static class SwitchZip
{
    private sealed class LegacyNameEncoding() : UTF8Encoding(false, true)
    {
        private static readonly Encoding Cp932 = CodePagesEncodingProvider.Instance.GetEncoding(932,
            EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)!;
        private static readonly Encoding Cp936 = CodePagesEncodingProvider.Instance.GetEncoding(936,
            EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)!;

        public override string GetString(byte[] bytes, int index, int count)
        {
            try { return base.GetString(bytes, index, count); }
            catch (DecoderFallbackException) { }
            try { return Cp932.GetString(bytes, index, count); }
            catch (DecoderFallbackException) { return Cp936.GetString(bytes, index, count); }
        }
    }

    private static readonly Encoding EntryNames = new LegacyNameEncoding();

    internal static T UserError<T>(T error, string? key = null) where T : Exception
    {
        error.Data["SwitchLocaleKey"] = key ?? error.Message;
        return error;
    }

    internal static string ErrorKey(Exception error) =>
        error.Data["SwitchLocaleKey"] as string ?? (error switch
        {
            UnauthorizedAccessException => "Access denied. Check the SD card.",
            FileNotFoundException or DirectoryNotFoundException => "A required file or folder was not found.",
            InvalidDataException or System.Text.Json.JsonException => "The file contains invalid data.",
            IOException => "Could not read or write files on the SD card.",
            _ => "An unexpected error occurred.",
        });

    private static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(i =>
    {
        uint value = (uint)i;
        for (int bit = 0; bit < 8; bit++)
            value = (value >> 1) ^ ((value & 1) == 0 ? 0 : 0xedb88320u);
        return value;
    }).ToArray();

    internal static string SafeRelativePath(string value)
    {
        if (value.Length > 768 || value.Split('/').Any(part =>
                part.Length == 0 || part.Length > 255 || part is "." or ".." ||
                part.EndsWith('.') || part.EndsWith(' ') ||
                part.Any(c => char.IsControl(c) || "\\:*?\"<>|".Contains(c))))
            throw SwitchZip.UserError(new InvalidDataException("Unsafe archive path."));
        return value;
    }

    internal static void Extract(string source, string stage, long maxBytes, int maxEntries,
        Action<long, long>? progress = null) => ReadPayload(source, stage, maxBytes, maxEntries, progress);

    internal static bool ContainsSaves(string source, long maxBytes, int maxEntries)
    {
        using var archive = ZipFile.Open(source, ZipArchiveMode.Read, EntryNames);
        var (entries, _) = ValidateEntries(archive, maxBytes, maxEntries);
        foreach (var (_, name, file) in entries)
        {
            if (file && !name.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static (List<(ZipArchiveEntry Entry, string Name, bool File)> Entries, long TotalBytes)
        ValidateEntries(ZipArchive archive, long maxBytes, int maxEntries)
    {
        if (archive.Entries.Count > maxEntries)
            throw SwitchZip.UserError(new InvalidDataException("Too many archive entries."));
        var paths = new Dictionary<string, (string Name, bool File)>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<(ZipArchiveEntry Entry, string Name, bool File)>();
        long total = 0;
        foreach (var entry in archive.Entries)
        {
            string fullName = entry.FullName.Replace('\\', '/');
            bool file = !fullName.EndsWith('/');
            int type = (entry.ExternalAttributes >> 16) & 0xf000;
            if (type != 0 && type != (file ? 0x8000 : 0x4000))
                throw SwitchZip.UserError(new InvalidDataException("Unsupported archive entry type."));
            var name = SafeRelativePath(file ? fullName : fullName[..^1]);
            for (int index = name.IndexOf('/'); index >= 0; index = name.IndexOf('/', index + 1))
            {
                var parent = name[..index];
                if (paths.TryGetValue(parent, out var existing) && (existing.File || existing.Name != parent))
                    throw SwitchZip.UserError(new InvalidDataException("Conflicting archive paths."));
                paths.TryAdd(parent, (parent, false));
            }
            if (paths.TryGetValue(name, out var previous) && (file || previous.File || previous.Name != name))
                throw SwitchZip.UserError(new InvalidDataException("Conflicting archive paths."));
            paths.TryAdd(name, (name, file));
            if (entry.Length < 0 || entry.Length > maxBytes - total || (!file && entry.Length != 0))
                throw SwitchZip.UserError(new InvalidDataException("Archive exceeds the allowed size."));
            total += entry.Length;
            entries.Add((entry, name, file));
        }
        return (entries, total);
    }

    private static bool ReadPayload(string source, string? stage, long maxBytes, int maxEntries,
        Action<long, long>? progress)
    {
        using var archive = ZipFile.Open(source, ZipArchiveMode.Read, EntryNames);
        var (entries, total) = ValidateEntries(archive, maxBytes, maxEntries);

        byte[] buffer = new byte[65536];
        long done = 0;
        bool hasSaves = false;
        foreach (var (entry, name, file) in entries)
        {
            string? destination = stage is null ? null : Path.Combine(stage, name);
            if (!file)
            {
                if (destination is not null)
                    Directory.CreateDirectory(destination);
                continue;
            }
            if (destination is not null)
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            using var input = entry.Open();
            using var output = destination is null ? null : new FileStream(destination, FileMode.CreateNew, FileAccess.Write);
            long remaining = entry.Length;
            uint crc = uint.MaxValue;
            int size;
            while ((size = input.Read(buffer)) > 0)
            {
                remaining -= size;
                if (remaining < 0)
                    throw SwitchZip.UserError(new InvalidDataException("Invalid archive entry size."));
                for (int i = 0; i < size; i++)
                    crc = CrcTable[(crc ^ buffer[i]) & 255] ^ (crc >> 8);
                output?.Write(buffer, 0, size);
                done += size;
                progress?.Invoke(done, total);
            }
            if (remaining != 0 || ~crc != entry.Crc32)
                throw SwitchZip.UserError(new InvalidDataException("Archive entry failed its integrity check."));
            hasSaves |= !name.EndsWith(".log", StringComparison.OrdinalIgnoreCase);
        }
        return hasSaves;
    }
}
