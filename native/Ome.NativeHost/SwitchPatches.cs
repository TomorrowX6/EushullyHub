namespace Ome.NativeHost;

internal sealed class SwitchPatches
{
    private const string Journal = "restore.txt";
    private readonly string _game;
    private readonly string _work;
    private readonly string _originals;

    internal SwitchPatches(string root, string game)
    {
        SwitchZip.SafeRelativePath(game);
        if (game.Contains('/'))
            throw SwitchZip.UserError(new InvalidDataException("Invalid game name."));
        _game = Path.Combine(root, "games", game);
        _work = Path.Combine(root, "patches", game);
        _originals = Path.Combine(_work, "originals");
    }

    internal string Archive => Path.Combine(_work, "patch.zip");
    internal bool HasBackup => File.Exists(Path.Combine(_originals, Journal));
    internal bool HasArchive => File.Exists(Archive);

    internal void Apply(string? archive = null)
    {
        if (!Directory.Exists(_game))
            throw SwitchZip.UserError(new DirectoryNotFoundException("The game folder is missing."));
        if (HasBackup)
            throw SwitchZip.UserError(new IOException("Restore the original files before applying another patch."));
        if (Directory.Exists(_originals))
            Directory.Delete(_originals, recursive: true);
        string stage = Path.Combine(_work, ".stage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            SwitchZip.Extract(archive ?? Archive, stage, 8L * 1024 * 1024 * 1024, 50000);
            ApplyStaged(Unwrap(stage));
        }
        finally
        {
            Directory.Delete(stage, recursive: true);
        }
    }

    private string Unwrap(string directory)
    {
        for (int depth = 0; depth < 3; depth++)
        {
            string[] contents = Directory.GetFileSystemEntries(directory).Where(p => !Ignore(p)).ToArray();
            string[] folders = contents.Where(Directory.Exists).ToArray();
            if (folders.Length != 1 || contents.Any(p => p != folders[0] && !IsReadme(p)))
                break;
            string name = Path.GetFileName(folders[0]);
            if (name.ToLowerInvariant() is "mai" or "data" or "savedata" ||
                Directory.EnumerateDirectories(_game).Any(p => Path.GetFileName(p).Equals(name, StringComparison.OrdinalIgnoreCase)))
                break;
            directory = folders[0];
        }
        return directory;
    }

    private static bool Ignore(string path) => Path.GetFileName(path).ToLowerInvariant() is
        "__macosx" or ".ds_store" or "thumbs.db" or "desktop.ini";

    private static bool IsReadme(string path) =>
        Path.GetFileNameWithoutExtension(path).Equals("readme", StringComparison.OrdinalIgnoreCase) &&
        Path.GetExtension(path).ToLowerInvariant() is "" or ".txt" or ".md" or ".nfo" or ".html";

    private void ApplyStaged(string stage)
    {
        string[] sources = Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories)
            .Where(path =>
            {
                string rel = Path.GetRelativePath(stage, path);
                return !rel.Split('/').Any(Ignore) && Path.GetExtension(path).ToLowerInvariant() is not (".exe" or ".dll");
            }).ToArray();
        bool native = sources.Any(path => Path.GetExtension(path).ToLowerInvariant() is ".bin" or ".agf" or ".alf" or ".aai" ||
            Path.GetRelativePath(stage, path).StartsWith("mai/", StringComparison.OrdinalIgnoreCase));
        if (!native)
            throw SwitchZip.UserError(new InvalidDataException("No AGE patch files found. Windows executable-only patches are not supported."));

        var records = new List<string>();
        var outputs = new List<string>();
        var missingDirectories = new HashSet<string>(StringComparer.Ordinal);
        foreach (var source in sources)
        {
            string name = Path.GetRelativePath(stage, source);
            string target = ResolveTarget(name, missingDirectories);
            string relative = Path.GetRelativePath(_game, target);
            if (File.Exists(target))
            {
                CopyFile(target, Path.Combine(_originals, "files", relative));
                records.Add("=" + relative);
            }
            else
                records.Add("+" + relative);
            outputs.Add(target);
        }
        records.AddRange(missingDirectories.OrderByDescending(p => p.Length).Select(p => "/" + p));
        Directory.CreateDirectory(_originals);
        string pending = Path.Combine(_originals, Journal + ".new");
        File.WriteAllLines(pending, records);
        File.Move(pending, Path.Combine(_originals, Journal));
        try
        {
            for (int i = 0; i < sources.Length; i++)
                CopyFile(sources[i], outputs[i]);
        }
        catch
        {
            Restore();
            throw;
        }
    }

    private string ResolveTarget(string relative, HashSet<string> missingDirectories)
    {
        string current = _game;
        string[] parts = SwitchZip.SafeRelativePath(relative).Split('/');
        for (int i = 0; i < parts.Length; i++)
        {
            bool file = i + 1 == parts.Length;
            string[] matches = Directory.Exists(current)
                ? Directory.EnumerateFileSystemEntries(current).Where(p =>
                    Path.GetFileName(p).Equals(parts[i], StringComparison.OrdinalIgnoreCase)).Take(2).ToArray()
                : [];
            if (matches.Length > 1)
                throw SwitchZip.UserError(new InvalidDataException("Patch conflicts with differently cased game files."));
            current = matches.Length == 1 ? matches[0] : Path.Combine(current, parts[i]);
            if (matches.Length == 1)
            {
                var attrs = File.GetAttributes(current);
                if (attrs.HasFlag(FileAttributes.ReparsePoint) || attrs.HasFlag(FileAttributes.Directory) == file)
                    throw SwitchZip.UserError(new InvalidDataException("Patch conflicts with the game folder layout."));
            }
            else if (!file)
                missingDirectories.Add(Path.GetRelativePath(_game, current));
        }
        return current;
    }

    internal void Restore()
    {
        if (!HasBackup)
            throw SwitchZip.UserError(new IOException("No backup was created by the patch manager."));
        var operations = File.ReadAllLines(Path.Combine(_originals, Journal)).Select(line =>
        {
            if (line.Length < 2 || line[0] is not ('=' or '+' or '/'))
                throw SwitchZip.UserError(new InvalidDataException("The patch backup is invalid."));
            return (Kind: line[0], Path: SwitchZip.SafeRelativePath(line[1..]));
        }).ToArray();
        foreach (var (kind, path) in operations)
        {
            string target = Path.Combine(_game, path);
            if (kind == '=')
                CopyFile(Path.Combine(_originals, "files", path), target);
            else if (kind == '+' && File.Exists(target))
                File.Delete(target);
            else if (kind == '/' && Directory.Exists(target) && !Directory.EnumerateFileSystemEntries(target).Any())
                Directory.Delete(target);
        }
        File.Delete(Path.Combine(_originals, Journal));
        Directory.Delete(_originals, recursive: true);
    }

    private static void CopyFile(string source, string target)
    {
        string parent = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(parent);
        string next = Path.Combine(parent, ".patch-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var input = File.OpenRead(source))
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
