using System.Text.Json;

namespace Ome.NativeHost;

internal static class SwitchOnline
{
    internal const int TermsVersion = 1;
    private const string ReinstallId = "reinstall-id";
    private const long MaxInstall = 64L * 1024 * 1024 * 1024;
    internal record Entry(string Path, string Key, long Size, string Hash, bool Extract)
    {
        internal bool Translation
        {
            get
            {
                string name = System.IO.Path.GetFileName(Path).ToLowerInvariant();
                return Extract && (name is "mai_cn_patch.zip" or "patch_cn.zip" || name.Contains("cn_patch"));
            }
        }
    }
    internal record Download(string Url, string Path, long Offset, long Limit);
    internal delegate void Fetch(Download[] downloads, long done, long total);

    internal static Entry[] Parse(string path)
    {
        using var stream = File.OpenRead(path);
        using var document = JsonDocument.Parse(stream);
        JsonElement files = document.RootElement.GetProperty("files");
        if (files.GetArrayLength() is < 1 or > 5000)
            throw SwitchZip.UserError(new InvalidDataException("Invalid manifest file count."));
        var entries = new List<Entry>();
        var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sizes = new Dictionary<string, long>(StringComparer.Ordinal);
        long total = 0;
        foreach (var item in files.EnumerateArray())
        {
            string name = SwitchZip.SafeRelativePath(item.GetProperty("path").GetString() ?? "");
            string key = SwitchZip.SafeRelativePath(item.GetProperty("key").GetString() ?? "");
            string hash = (item.GetProperty("sha256").GetString() ?? "").ToLowerInvariant();
            long size = item.GetProperty("size").GetInt64();
            bool extract = item.TryGetProperty("extract", out var property) && property.GetBoolean();
            if (!unique.Add(name) || size < 0 || size > MaxInstall - total || hash.Length != 64 ||
                !hash.All(Uri.IsHexDigit) || (!sizes.TryAdd(hash, size) && sizes[hash] != size))
                throw SwitchZip.UserError(new InvalidDataException("Invalid manifest file metadata."));
            entries.Add(new Entry(name, key, size, hash, extract));
            total += size;
        }
        return entries.ToArray();
    }

    internal static string Run(string root, string id, int action, int concurrency, Fetch fetch, Func<string, byte[], int> hash,
        Action<int, int> progress, Action<string> validate, Func<string, string> identify)
    {
        if (action is < 0 or > 2)
            throw new ArgumentOutOfRangeException(nameof(action));
        if (id.Length is < 1 or > 44 || !id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-'))
            throw SwitchZip.UserError(new InvalidDataException("Invalid catalog ID."));
        string? installed = action == 0 ? null : FindInstallation(root, id, identify);
        if (action == 1 && installed != null)
            throw SwitchZip.UserError(new IOException("This game is already installed."));
        if (action == 2 && installed == null)
            throw SwitchZip.UserError(new IOException("Install the base game before downloading its translation."));
        string installName = action == 1 ? ReinstallFolder(root, id) : id;
        string cdn = "https://eushully.000.moe/" + id;
        string cache = Directory.CreateDirectory(Path.Combine(root, "downloads", id)).FullName;
        string manifest = Path.Combine(cache, "manifest.json");
        fetch([new(cdn + "/manifest.json", manifest, 0, 1024 * 1024)], 0, 0);
        Entry[] entries = Parse(manifest);
        Entry[] selected = entries.Where(e => action == 2 ? e.Translation : !e.Translation).ToArray();
        long total = selected.Sum(entry => entry.Size);
        if (action == 0)
            return FormattableString.Invariant($"{total} {selected.Length}");
        if (selected.Length == 0)
            throw SwitchZip.UserError(new InvalidDataException("No downloadable files for this action."));
        if (action == 2 && selected.Length != 1)
            throw SwitchZip.UserError(new IOException("This translation is not distributed as a single patch ZIP."));

        var downloads = selected.Select(entry => (Entry: entry, Path: Path.Combine(cache, entry.Hash + ".part"))).ToArray();
        long done = 0;
        foreach (var batch in downloads.GroupBy(item => item.Path, StringComparer.Ordinal)
                     .Select(group => group.First()).Chunk(Math.Clamp(concurrency, 1, 16)))
        {
            var pending = new List<Download>();
            foreach (var (entry, part) in batch)
            {
                long offset = File.Exists(part) ? new FileInfo(part).Length : 0;
                if (offset > entry.Size)
                {
                    File.Delete(part);
                    offset = 0;
                }
                if (!File.Exists(part) || offset < entry.Size)
                {
                    string url = cdn + "/files/" + string.Join('/', entry.Key.Split('/').Select(Uri.EscapeDataString));
                    pending.Add(new(url, part, offset, entry.Size));
                }
            }
            if (pending.Count > 0)
                fetch(pending.ToArray(), done, total);
            foreach (var (entry, part) in batch)
            {
                VerifyEntry(entry, part, hash);
                done += entry.Size;
            }
        }

        progress(3, 0);
        if (action == 2)
        {
            progress(4, 0);
            new SwitchPatches(root, installed!).Apply(downloads[0].Path);
            File.Delete(downloads[0].Path);
            return installed!;
        }
        string stage = Path.Combine(cache, ".stage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        var moved = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            foreach (var (entry, part) in downloads.Where(item => item.Entry.Extract))
            {
                string extract = Path.Combine(cache, ".extract-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(extract);
                try
                {
                    SwitchZip.Extract(part, extract, MaxInstall, 100000, (bytes, size) =>
                        progress(3, size > 0 ? (int)(100 * bytes / size) : 0));
                    foreach (string file in Directory.EnumerateFiles(extract, "*", SearchOption.AllDirectories))
                    {
                        string target = Path.Combine(stage, Path.GetRelativePath(extract, file));
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        File.Move(file, target, overwrite: true);
                        progress(3, 0);
                    }
                }
                finally
                {
                    Directory.Delete(extract, recursive: true);
                }
            }
            foreach (var (entry, part) in downloads.Where(item => !item.Entry.Extract))
            {
                string target = Path.Combine(stage, entry.Path);
                if (File.Exists(target))
                    continue;
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (moved.TryGetValue(part, out string? source))
                    Copy(source, target, () => progress(3, 0));
                else
                {
                    File.Move(part, target);
                    moved.Add(part, target);
                    progress(3, 0);
                }
            }
            string game = SwitchImport.InstallStaged(root, stage, installName, validate,
                (_, bytes, size) => progress(3, size > 0 ? (int)(100 * bytes / size) : 0), keepName: true);
            foreach (string part in downloads.Select(item => item.Path).Distinct(StringComparer.Ordinal))
                File.Delete(part);
            return game;
        }
        catch
        {
            foreach (var (part, target) in moved)
                if (File.Exists(target))
                    File.Move(target, part);
            throw;
        }
        finally
        {
            if (Directory.Exists(stage))
                Directory.Delete(stage, recursive: true);
        }
    }

    internal static void RememberSaveFolder(string root, string game, string id)
    {
        SwitchZip.SafeRelativePath(game);
        if (game.Contains('/') || game.StartsWith('.'))
            throw SwitchZip.UserError(new InvalidDataException("Invalid game name."));
        if (!HasSaveFolder(root, game))
            return;
        string folder = Directory.CreateDirectory(Path.Combine(root, "preferences", "games", game)).FullName;
        File.WriteAllText(Path.Combine(folder, ReinstallId), id);
    }

    private static bool HasSaveFolder(string root, string game) =>
        Directory.Exists(Path.Combine(root, "saves", game)) || Directory.Exists(Path.Combine(root, "save-zips", game));

    private static string ReinstallFolder(string root, string id)
    {
        string preferences = Path.Combine(root, "preferences", "games");
        if (!Directory.Exists(preferences))
            return id;
        string? match = HasSaveFolder(root, id) ? id : null;
        foreach (DirectoryInfo folder in new DirectoryInfo(preferences).EnumerateDirectories())
        {
            string name = folder.Name;
            string marker = Path.Combine(folder.FullName, ReinstallId);
            if (name.StartsWith('.') || name.Equals(id, StringComparison.OrdinalIgnoreCase) ||
                folder.Attributes.HasFlag(FileAttributes.ReparsePoint) || !HasSaveFolder(root, name) ||
                !File.Exists(marker) || new FileInfo(marker).Length != id.Length || File.ReadAllText(marker) != id)
                continue;
            if (match is not null)
                throw SwitchZip.UserError(new IOException("Multiple save folders match this game; resolve them on the SD card before reinstalling."));
            match = name;
        }
        return match ?? id;
    }

    private static string? FindInstallation(string root, string id, Func<string, string> identify)
    {
        string library = Path.Combine(root, "games");
        if (!Directory.Exists(library))
            return null;
        string? match = null;
        bool ambiguous = false;
        foreach (var folder in new DirectoryInfo(library).EnumerateDirectories())
        {
            if (folder.Name.StartsWith('.') || folder.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                File.Exists(Path.Combine(folder.FullName, SwitchImport.Marker)))
                continue;
            if (folder.Name.Equals(id, StringComparison.OrdinalIgnoreCase))
                return folder.Name;
            try
            {
                if (identify(folder.FullName) != id)
                    continue;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException)
            {
                continue;
            }
            ambiguous |= match != null;
            match = folder.Name;
        }
        if (ambiguous)
            throw SwitchZip.UserError(new IOException("More than one installed game matches this catalog entry."));
        return match;
    }

    private static void VerifyEntry(Entry entry, string part, Func<string, byte[], int> hash)
    {
        if (!File.Exists(part) || new FileInfo(part).Length != entry.Size)
            throw SwitchZip.UserError(new IOException("Download is incomplete. Select the same game to resume."));
        int verified = hash(part, Convert.FromHexString(entry.Hash));
        if (verified == -2)
            throw SwitchZip.UserError(new OperationCanceledException("Download paused. Select the same game to resume."));
        if (verified != 0)
        {
            File.Delete(part);
            throw SwitchZip.UserError(new InvalidDataException("SHA-256 verification failed for " + entry.Path), "A file failed SHA-256 verification.");
        }
    }

    private static void Copy(string source, string target, Action progress)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var buffer = new byte[65536];
        using var input = File.OpenRead(source);
        using var output = new FileStream(target, FileMode.Create, FileAccess.Write);
        int bytes;
        while ((bytes = input.Read(buffer)) != 0)
        {
            output.Write(buffer, 0, bytes);
            progress();
        }
    }
}
