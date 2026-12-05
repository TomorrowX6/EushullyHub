namespace Ome.NativeHost;

internal static class SwitchImport
{
    private const long MaxBytes = 64L * 1024 * 1024 * 1024;
    private const int MaxEntries = 100000;
    internal const string Marker = ".eushully-installing";

    internal static string Inbox(string root) => Path.Combine(root, "imports");

    private static bool Visible(string path) => !Path.GetFileName(path).StartsWith('.');

    internal static string[] Sources(string root)
    {
        var inbox = Directory.CreateDirectory(Inbox(root));
        return inbox.EnumerateFileSystemInfos().Where(item =>
            Visible(item.FullName) && !item.Attributes.HasFlag(FileAttributes.ReparsePoint) &&
            (item is DirectoryInfo || item.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase)))
            .Select(item => SwitchZip.SafeRelativePath(item.Name)).Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    internal static string Install(string root, string name, Action<string> validate, Action<int, long, long> progress)
    {
        if (!Sources(root).Contains(name, StringComparer.Ordinal))
            throw SwitchZip.UserError(new FileNotFoundException("The selected import no longer exists."));
        string source = Path.Combine(Inbox(root), name);
        bool folder = Directory.Exists(source);
        string stage = Path.Combine(Inbox(root), ".stage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            progress(0, 0, 0);
            if (folder)
                CopyTree(source, stage, (done, total) => progress(0, done, total));
            else
                SwitchZip.Extract(source, stage, MaxBytes, MaxEntries, (done, total) => progress(0, done, total));
            progress(1, 0, 0);
            return InstallStaged(root, stage, folder ? name : Path.GetFileNameWithoutExtension(name), validate, progress);
        }
        finally
        {
            if (Directory.Exists(stage))
                Directory.Delete(stage, recursive: true);
        }
    }

    internal static string InstallStaged(string root, string stage, string name, Action<string> validate,
        Action<int, long, long> progress, bool keepName = false)
    {
        string? game = FindGame(stage, 3);
        if (game == null || !HasPayload(game))
            throw SwitchZip.UserError(new InvalidDataException("No runnable AGE game was found."));
        if (game != stage && !keepName)
            name = Path.GetFileName(game);
        SwitchZip.SafeRelativePath(name);
        if (!Visible(name) || name.Contains('/') || File.Exists(Path.Combine(game, Marker)))
            throw SwitchZip.UserError(new InvalidDataException("Invalid game folder name or reserved file."));
        validate(game);
        string library = Path.Combine(root, "games");
        Directory.CreateDirectory(library);
        string target = Path.Combine(library, name);
        if (Directory.EnumerateFileSystemEntries(library).Any(p =>
                Path.GetFileName(p).Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw SwitchZip.UserError(new IOException("A game folder with this name already exists."));
        progress(2, 0, 0);
        try
        {
            Directory.Move(game, target);
        }
        catch (IOException) when (Directory.Exists(game) && !Directory.Exists(target) && !File.Exists(target))
        {
            Directory.CreateDirectory(target);
            string marker = Path.Combine(target, Marker);
            try
            {
                File.WriteAllText(marker, "");
                MoveStagedTree(game, target, marker, (done, total) => progress(2, done, total));
            }
            catch
            {
                Directory.Delete(target, recursive: true);
                throw;
            }
        }
        return name;
    }

    private static void MoveStagedTree(string source, string target, string marker, Action<long, long> progress)
    {
        var files = Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)
            .Select(path => (Path: path, Size: new FileInfo(path).Length)).ToArray();
        long total = files.Sum(file => file.Size), done = 0;
        int moved = 0;
        try
        {
            foreach (var (path, size) in files)
            {
                string destination = Path.Combine(target, Path.GetRelativePath(source, path));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Move(path, destination);
                moved++;
                done += size;
                progress(done, total);
            }
            File.Delete(marker);
        }
        catch
        {
            while (moved > 0)
            {
                string path = files[--moved].Path;
                File.Move(Path.Combine(target, Path.GetRelativePath(source, path)), path);
            }
            throw;
        }
    }

    private static string? FindGame(string directory, int depth)
    {
        if (Directory.EnumerateFiles(directory).Any(path => IsIni(Path.GetFileName(path))))
            return directory;
        if (depth == 0)
            return null;
        string? found = null;
        foreach (var child in Directory.EnumerateDirectories(directory).Where(Visible))
        {
            var game = FindGame(child, depth - 1);
            if (game == null)
                continue;
            if (found != null)
                throw SwitchZip.UserError(new InvalidDataException("The import contains more than one game."));
            found = game;
        }
        return found;
    }

    private static bool IsIni(string name) =>
        name.Equals("sys5ini.bin", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("sys4ini.bin", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("sys3ini.bin", StringComparison.OrdinalIgnoreCase);

    private static bool HasPayload(string game)
    {
        static bool Payload(string path)
        {
            string name = Path.GetFileName(path).ToLowerInvariant();
            return name.EndsWith(".alf") || (name.EndsWith(".bin") && !IsIni(name) &&
                name is not ("sys5rk.bin" or "sys5ab.bin" or "sys4rk.bin" or "sys3rk.bin"));
        }
        if (Directory.EnumerateFiles(game).Any(Payload))
            return true;
        string? mai = Directory.EnumerateDirectories(game).FirstOrDefault(path =>
            Path.GetFileName(path).Equals("mai", StringComparison.OrdinalIgnoreCase));
        string? sc = mai == null ? null : Directory.EnumerateDirectories(mai).FirstOrDefault(path =>
            Path.GetFileName(path).Equals("sc", StringComparison.OrdinalIgnoreCase));
        return sc != null && Directory.EnumerateFiles(sc).Any(Payload);
    }

    private static void CopyTree(string source, string target, Action<long, long> progress)
    {
        var files = new List<(string Name, long Size)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        void Scan(string folder, int depth)
        {
            if (depth > 32)
                throw SwitchZip.UserError(new InvalidDataException("Import contains too many levels of folders."));
            foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos())
            {
                if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    throw SwitchZip.UserError(new InvalidDataException("Linked files are not supported."));
                string name = SwitchZip.SafeRelativePath(Path.GetRelativePath(source, entry.FullName));
                if (seen.Count >= MaxEntries || !seen.Add(name))
                    throw SwitchZip.UserError(new InvalidDataException("Too many files or conflicting file names."));
                if (entry is DirectoryInfo)
                    Scan(entry.FullName, depth + 1);
                else if (entry is FileInfo file)
                {
                    if (file.Length > MaxBytes - total)
                        throw SwitchZip.UserError(new InvalidDataException("Import exceeds the allowed size."));
                    files.Add((name, file.Length));
                    total += file.Length;
                }
            }
        }
        Scan(source, 0);
        var buffer = new byte[65536];
        long done = 0;
        foreach (var (name, size) in files)
        {
            string destination = Path.Combine(target, name);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            using var input = File.OpenRead(Path.Combine(source, name));
            using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write);
            int count;
            long copied = 0;
            while ((count = input.Read(buffer)) != 0)
            {
                copied += count;
                if (copied > size)
                    throw SwitchZip.UserError(new IOException("A source file changed during import."));
                output.Write(buffer, 0, count);
                done += count;
                progress(done, total);
            }
            if (copied != size)
                throw SwitchZip.UserError(new IOException("A source file changed during import."));
        }
    }
}
