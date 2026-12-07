using System.IO.Compression;

namespace Ome.NativeHost;

internal sealed class SwitchSaves
{
    private const long MaxBytes = 512L * 1024 * 1024;
    private const int MaxEntries = 10000;
    private readonly string _live;
    private readonly string _exchange;
    private readonly string _backup;

    internal SwitchSaves(string root, string game)
    {
        SwitchZip.SafeRelativePath(game);
        if (game.Contains('/'))
            throw SwitchZip.UserError(new InvalidDataException("Invalid game name."));
        _live = Path.Combine(root, "saves", game);
        _exchange = Path.Combine(root, "save-zips", game);
        _backup = Path.Combine(_exchange, "backup.zip");
    }

    private static string[] Files(string directory) => Directory.Exists(directory)
        ? Directory.EnumerateFiles(directory, "*", new EnumerationOptions
            {
                RecurseSubdirectories = true, MaxRecursionDepth = 24,
                AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false,
            }).Where(path => !path.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
            .Select(path => SwitchZip.SafeRelativePath(Path.GetRelativePath(directory, path)))
            .Take(MaxEntries + 1).Order(StringComparer.Ordinal).ToArray()
        : [];

    internal string[] List() => Files(_live);

    internal bool HasData() => List().Length != 0 ||
        new[] { _backup, Path.Combine(_exchange, "export.zip"), Path.Combine(_exchange, "import.zip") }
            .Any(HasArchivedSaves);

    private static bool HasArchivedSaves(string path)
    {
        if (!File.Exists(path))
            return false;
        try
        {
            return SwitchZip.ContainsSaves(path, MaxBytes, MaxEntries);
        }
        catch (Exception ex) when (ex is InvalidDataException or System.Text.DecoderFallbackException)
        {
            return false;
        }
    }

    private static void Snapshot(string source, string output, string[] names)
    {
        if (names.Length > MaxEntries || names.Sum(name => new FileInfo(Path.Combine(source, name)).Length) > MaxBytes)
            throw SwitchZip.UserError(new InvalidDataException("Save data exceeds the backup limit."));
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        string next = output + ".new";
        try
        {
            using (var stream = new FileStream(next, FileMode.Create, FileAccess.Write))
            {
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
                    foreach (var name in names)
                        archive.CreateEntryFromFile(Path.Combine(source, name), SwitchZip.SafeRelativePath(name),
                            CompressionLevel.Fastest);
                stream.Flush(flushToDisk: true);
            }
            File.Move(next, output, overwrite: true);
        }
        finally
        {
            File.Delete(next);
        }
    }

    internal void Export() => Snapshot(_live, Path.Combine(_exchange, "export.zip"), List());

    internal void Delete(string name)
    {
        string[] names = List();
        if (!names.Contains(name, StringComparer.Ordinal))
            throw SwitchZip.UserError(new FileNotFoundException("Save file not found."));
        Snapshot(_live, _backup, names);
        File.Delete(Path.Combine(_live, name));
        if (Path.GetFileName(name).Equals("SAVE.DAT", StringComparison.OrdinalIgnoreCase))
            foreach (string backup in names.Where(path =>
                Path.GetDirectoryName(path) == Path.GetDirectoryName(name) &&
                Path.GetFileName(path).Equals("SAVE.BAK", StringComparison.OrdinalIgnoreCase)))
                File.Delete(Path.Combine(_live, backup));
    }

    internal void Import(bool restore)
    {
        Directory.CreateDirectory(_exchange);
        string stage = Path.Combine(_exchange, "stage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        bool rollbackFailed = false;
        try
        {
            SwitchZip.Extract(restore ? _backup : Path.Combine(_exchange, "import.zip"),
                stage, MaxBytes, MaxEntries);
            string[] incoming = Files(stage);
            if (incoming.Length == 0 && !restore)
                throw SwitchZip.UserError(new InvalidDataException("No saves found in the ZIP."));
            string[] originals = List();
            string[] targets = ResolveTargets(incoming, originals);
            string recoveryZip = Path.Combine(_exchange, "recovery-" + Guid.NewGuid().ToString("N") + ".zip");
            Snapshot(_live, recoveryZip, originals);
            try
            {
                if (restore)
                    foreach (var name in originals.Except(targets, StringComparer.Ordinal))
                        File.Delete(Path.Combine(_live, name));
                CopyFiles(stage, incoming, targets);
                File.Move(recoveryZip, _backup, overwrite: true);
            }
            catch (Exception writeError)
            {
                try
                {
                    foreach (var name in targets.Except(originals, StringComparer.Ordinal))
                    {
                        string target = Path.Combine(_live, name);
                        if (File.Exists(target))
                            File.Delete(target);
                    }
                    var rollback = Path.Combine(stage, "rollback-" + Guid.NewGuid().ToString("N"));
                    SwitchZip.Extract(recoveryZip, rollback, MaxBytes, MaxEntries);
                    CopyFiles(rollback, originals, originals);
                }
                catch (Exception rollbackError)
                {
                    rollbackFailed = true;
                    throw SwitchZip.UserError(new IOException(
                        $"Save operation and rollback failed. Recovery snapshot: {recoveryZip}",
                        new AggregateException(writeError, rollbackError)));
                }
                File.Delete(recoveryZip);
                throw;
            }
        }
        finally
        {
            try { Directory.Delete(stage, recursive: true); }
            catch (Exception error) when (rollbackFailed && error is IOException or UnauthorizedAccessException) { }
        }
    }

    private string[] ResolveTargets(string[] incoming, string[] originals)
    {
        var saved = originals.ToHashSet(StringComparer.Ordinal);
        var directories = new Dictionary<string, Dictionary<string, string?>>(StringComparer.Ordinal);
        return Array.ConvertAll(incoming, name =>
        {
            string[] parts = name.Split('/');
            string current = _live;
            for (int i = 0; i < parts.Length; i++)
            {
                if (!directories.TryGetValue(current, out var children))
                {
                    directories.Add(current, children = new(StringComparer.OrdinalIgnoreCase));
                    if (Directory.Exists(current))
                        foreach (string path in Directory.EnumerateFileSystemEntries(current))
                        {
                            string child = Path.GetFileName(path);
                            if (!children.TryAdd(child, child))
                                children[child] = null;
                        }
                }
                bool file = i == parts.Length - 1;
                if (!children.TryGetValue(parts[i], out string? match))
                {
                    current = Path.Combine(current, parts[i]);
                    if (!file)
                    {
                        directories.TryAdd(current, new(StringComparer.OrdinalIgnoreCase));
                        children.Add(parts[i], parts[i]);
                    }
                    continue;
                }
                if (match == null)
                    throw SwitchZip.UserError(new InvalidDataException("Conflicting save file or folder names."));
                current = Path.Combine(current, match);
                if (!file && directories.ContainsKey(current))
                    continue;
                var attributes = File.GetAttributes(current);
                if (attributes.HasFlag(FileAttributes.ReparsePoint) || attributes.HasFlag(FileAttributes.Directory) == file)
                    throw SwitchZip.UserError(new InvalidDataException(file
                        ? "A save file conflicts with an existing folder."
                        : "A save folder conflicts with an existing file."));
                if (file && !saved.Contains(Path.GetRelativePath(_live, current)))
                    throw SwitchZip.UserError(new InvalidDataException("Save data exceeds the backup limit."));
            }
            return Path.GetRelativePath(_live, current);
        });
    }

    private void CopyFiles(string source, string[] files, string[] targets)
    {
        for (int i = 0; i < files.Length; i++)
        {
            string target = Path.Combine(_live, targets[i]);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            string next = Path.Combine(Path.GetDirectoryName(target)!, ".save-" + Guid.NewGuid().ToString("N"));
            try
            {
                using (var input = File.OpenRead(Path.Combine(source, files[i])))
                using (var output = new FileStream(next, FileMode.CreateNew, FileAccess.Write))
                    input.CopyTo(output);
                File.Move(next, target, overwrite: true);
            }
            finally
            {
                File.Delete(next);
            }
        }
    }
}
