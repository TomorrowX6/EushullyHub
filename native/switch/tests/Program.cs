using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Ome.Engine.Sys4;
using Ome.NativeHost;

static void Check(bool ok, string message)
{
    if (!ok) throw new Exception(message);
}

static void Zip(string path, params (string Name, string Data)[] entries)
    => ZipEncoded(path, null, entries);

static void ZipEncoded(string path, Encoding? encoding, params (string Name, string Data)[] entries)
{
    using var archive = ZipFile.Open(path, ZipArchiveMode.Create, encoding);
    foreach (var (name, data) in entries)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name, CompressionLevel.NoCompression).Open());
        writer.Write(data);
    }
}

string root = args[0];
var saves = new SwitchSaves(root, "game");
string live = Path.Combine(root, "saves", "game");
string exchange = Path.Combine(root, "save-zips", "game");
Directory.CreateDirectory(Path.Combine(live, "slot"));
File.WriteAllText(Path.Combine(live, "slot", "SAVE.DAT"), "original");
File.WriteAllText(Path.Combine(live, "crash.log"), "diagnostics");
saves.Export();
using (var exported = ZipFile.OpenRead(Path.Combine(exchange, "export.zip")))
    Check(exported.Entries.Single().FullName == "slot/SAVE.DAT", "Export layout");
File.WriteAllText(Path.Combine(live, "slot", "SAVE.BAK"), "older");
saves.Delete("slot/SAVE.DAT");
Check(saves.List().Length == 0, "Save deletion");
saves.Import(restore: true);
Check(File.ReadAllText(Path.Combine(live, "slot", "SAVE.DAT")) == "original", "Backup restoration");
Check(File.ReadAllText(Path.Combine(live, "slot", "SAVE.BAK")) == "older", "Fallback backup restoration");
File.Delete(Path.Combine(live, "slot", "SAVE.BAK"));
string import = Path.Combine(exchange, "import.zip");
Zip(import, ("slot/SAVE.DAT", "new"), ("別.dat", "new slot"));
saves.Import(restore: false);
Check(saves.List().Length == 2 && File.ReadAllText(Path.Combine(live, "slot", "SAVE.DAT")) == "new", "Import");
saves.Import(restore: true);
Check(saves.List().Length == 1 && File.ReadAllText(Path.Combine(live, "slot", "SAVE.DAT")) == "original", "Snapshot replacement");
Check(File.Exists(Path.Combine(live, "crash.log")), "Logs must not be changed");

foreach (var bad in new[] { "../escape", "slot\\..\\escape", "\\absolute", "slot", "/absolute", "SLOT/save.dat" })
{
    File.Delete(import);
    Zip(import, (bad, "invalid"), ("slot/SAVE.DAT", "must not write"));
    try
    {
        saves.Import(restore: false);
        throw new Exception("Invalid archive was accepted: " + bad);
    }
    catch (InvalidDataException) { }
    Check(File.ReadAllText(Path.Combine(live, "slot", "SAVE.DAT")) == "original", "Invalid archive touched saves");
}
File.Delete(import);
Zip(import, ("slot/SAVE.DAT", "crc sentinel"));
byte[] corrupt = File.ReadAllBytes(import);
int offset = corrupt.AsSpan().IndexOf("crc sentinel"u8);
Check(offset >= 0, "Missing ZIP payload");
corrupt[offset] ^= 1;
File.WriteAllBytes(import, corrupt);
try
{
    saves.Import(restore: false);
    throw new Exception("Corrupt ZIP was accepted");
}
catch (InvalidDataException) { }
Check(File.ReadAllText(Path.Combine(live, "slot", "SAVE.DAT")) == "original", "Corrupt archive touched saves");

File.Delete(import);
Zip(import, ("SLOT/SAVE.BAK", "new backup"), ("SLOT/Nested/a.dat", "a"), ("SLOT/Nested/b.dat", "b"));
saves.Import(restore: false);
Check(File.ReadAllText(Path.Combine(live, "slot", "SAVE.BAK")) == "new backup", "Save import did not reuse parent casing");
Check(saves.List().Contains("slot/Nested/a.dat") && saves.List().Contains("slot/Nested/b.dat"),
    "Save import did not reuse the new nested target directory");
Check(Directory.GetDirectories(live).Select(Path.GetFileName).SequenceEqual(["slot"]), "Import created a case-variant directory");
if (!Directory.Exists(Path.Combine(live, "SLOT")))
{
    string ambiguous = Directory.CreateDirectory(Path.Combine(live, "SLOT")).FullName;
    try
    {
        saves.Import(restore: false);
        throw new Exception("Import accepted two differently cased target directories");
    }
    catch (InvalidDataException error) when (SwitchZip.ErrorKey(error) == "Conflicting save file or folder names.") { }
    finally { Directory.Delete(ambiguous); }
}

var cp932 = CodePagesEncodingProvider.Instance.GetEncoding(932)!;
string legacyZip = Path.Combine(root, "legacy.zip");
ZipEncoded(legacyZip, cp932, ("ソ/ソ.dat", "legacy"), ("win\\nested.dat", "backslash"));
string legacyExtract = Directory.CreateDirectory(Path.Combine(root, "legacy-extract")).FullName;
SwitchZip.Extract(legacyZip, legacyExtract, 1024, 10);
Check(File.ReadAllText(Path.Combine(legacyExtract, "ソ", "ソ.dat")) == "legacy", "CP932 ZIP entry names");
Check(File.ReadAllText(Path.Combine(legacyExtract, "win", "nested.dat")) == "backslash", "Windows backslash ZIP entry normalization");

var cp936 = CodePagesEncodingProvider.Instance.GetEncoding(936)!;
string gbkZip = Path.Combine(root, "gbk.zip");
ZipEncoded(gbkZip, cp936, ("汉化/说明.dat", "gbk"));
string gbkExtract = Directory.CreateDirectory(Path.Combine(root, "gbk-extract")).FullName;
SwitchZip.Extract(gbkZip, gbkExtract, 1024, 10);
Check(File.ReadAllText(Path.Combine(gbkExtract, "汉化", "说明.dat")) == "gbk", "CP936/GBK ZIP entry names");

if (OperatingSystem.IsLinux() && Environment.UserName != "root")
{
    string restoreLive = Directory.CreateDirectory(Path.Combine(root, "saves", "preserve")).FullName;
    string locked = Directory.CreateDirectory(Path.Combine(restoreLive, "locked")).FullName;
    File.WriteAllText(Path.Combine(locked, "old.dat"), "preserve me");
    var restoreSaves = new SwitchSaves(root, "preserve");
    restoreSaves.Delete("locked/old.dat");
    string backup = Path.Combine(root, "save-zips", "preserve", "backup.zip");
    byte[] before = File.ReadAllBytes(backup);
    UnixFileMode mode = File.GetUnixFileMode(locked);
    File.SetUnixFileMode(locked, mode & ~UnixFileMode.UserWrite);
    try
    {
        restoreSaves.Import(restore: true);
        throw new Exception("Restore unexpectedly wrote into a read-only folder");
    }
    catch (UnauthorizedAccessException) { }
    finally { File.SetUnixFileMode(locked, mode); }
    Check(File.ReadAllBytes(backup).SequenceEqual(before), "Failed restore overwrote its source backup");
    Check(!Directory.EnumerateFiles(Path.GetDirectoryName(backup)!, "recovery-*.zip").Any(), "Successful rollback left a recovery snapshot");
    restoreSaves.Import(restore: true);
    Check(File.ReadAllText(Path.Combine(locked, "old.dat")) == "preserve me", "Could not retry failed restore");

    string recoveryGame = "recover";
    string recoveryLive = Directory.CreateDirectory(Path.Combine(root, "saves", recoveryGame)).FullName;
    string recoveryExchange = Directory.CreateDirectory(Path.Combine(root, "save-zips", recoveryGame)).FullName;
    string blocked = Directory.CreateDirectory(Path.Combine(recoveryLive, "locked")).FullName;
    string latest = Path.Combine(recoveryLive, "zz-latest.dat");
    string oldBackup = Path.Combine(recoveryExchange, "backup.zip");
    File.WriteAllText(latest, "latest progress");
    File.WriteAllText(Path.Combine(blocked, "save.dat"), "current save");
    Zip(oldBackup, ("locked/save.dat", "previous save"));
    byte[] originalBackup = File.ReadAllBytes(oldBackup);
    mode = File.GetUnixFileMode(blocked);
    File.SetUnixFileMode(blocked, mode & ~UnixFileMode.UserWrite);
    try
    {
        new SwitchSaves(root, recoveryGame).Import(restore: true);
        throw new Exception("Expected both restore and rollback to fail");
    }
    catch (IOException error) when (error.InnerException is AggregateException failures)
    {
        Check(failures.InnerExceptions.Count == 2 && failures.InnerExceptions.All(ex => ex is UnauthorizedAccessException),
            "Restore did not encounter two I/O failures");
        string recovery = Directory.EnumerateFiles(recoveryExchange, "recovery-*.zip").Single();
        Check(SwitchZip.ErrorKey(error).Contains(recovery, StringComparison.Ordinal), "Error did not report the recovery ZIP path");
        Check(!File.Exists(latest), "Rollback failure fixture did not remove the live file");
        Check(File.ReadAllBytes(oldBackup).SequenceEqual(originalBackup), "Double failure overwrote the old backup");
        using var snapshot = ZipFile.OpenRead(recovery);
        using var entry = new StreamReader(snapshot.GetEntry(Path.GetFileName(latest))!.Open());
        Check(entry.ReadToEnd() == "latest progress", "Recovery ZIP did not preserve the original save");
    }
    finally { File.SetUnixFileMode(blocked, mode); }
}
Console.WriteLine("Switch save manager storage checks passed.");

var inbox = Directory.CreateDirectory(SwitchImport.Inbox(root)).FullName;
string folder = Path.Combine(inbox, "Folder");
Directory.CreateDirectory(folder);
File.WriteAllText(Path.Combine(folder, "Sys4Ini.bin"), "test");
File.WriteAllText(Path.Combine(folder, "SYSTEM4.BIN"), "game");
Zip(Path.Combine(inbox, "Game.zip"), ("Wrapped/SYS3INI.BIN", "test"), ("Wrapped/DATA.ALF", "game"));
Zip(Path.Combine(inbox, "Invalid.zip"), ("SYS4INI.BIN", "test"));
var phases = new HashSet<int>();
void Progress(int phase, long done, long total)
{
    phases.Add(phase);
    Check(done <= total, "Invalid progress");
}
void Validate(string path)
{
    Check(Directory.EnumerateFiles(path).Count() == 2, "Invalid staged file set");
}
Check(SwitchImport.Sources(root).Length == 3, "Import list");
Check(SwitchImport.Install(root, "Folder", Validate, Progress) == "Folder", "Folder import");
Check(SwitchImport.Install(root, "Game.zip", Validate, Progress) == "Wrapped", "Wrapped ZIP import");
Check(phases.SetEquals([0, 1, 2]), "Missing installation progress");
try
{
    SwitchImport.Install(root, "Invalid.zip", Validate, Progress);
    throw new Exception("Catalog-only ZIP accepted");
}
catch (InvalidDataException) { }
Check(!Directory.EnumerateDirectories(inbox).Any(path => Path.GetFileName(path).StartsWith('.')), "Leaked staging");
Check(Directory.EnumerateDirectories(Path.Combine(root, "games")).Count() == 2, "Invalid import was installed");
Console.WriteLine("Switch local import storage checks passed.");

var patches = new SwitchPatches(root, "Folder");
string installed = Path.Combine(root, "games", "Folder");
Directory.CreateDirectory(Path.GetDirectoryName(patches.Archive)!);
Zip(patches.Archive, ("Wrapper/system4.bin", "translated"), ("Wrapper/mai/img/TEST.AGF", "art"),
    ("Wrapper/legacy.dll", "ignored"), ("README.txt", "instructions"));
patches.Apply();
Check(patches.HasBackup && File.ReadAllText(Path.Combine(installed, "SYSTEM4.BIN")) == "translated", "Patch replacement");
Check(File.Exists(Path.Combine(installed, "mai", "img", "TEST.AGF")) && !File.Exists(Path.Combine(installed, "legacy.dll")),
    "Native patch only");
patches.Restore();
Check(!patches.HasBackup && File.ReadAllText(Path.Combine(installed, "SYSTEM4.BIN")) == "game" &&
    !Directory.Exists(Path.Combine(installed, "mai")), "Patch restore did not restore original state");
File.Delete(patches.Archive);
Zip(patches.Archive, ("hook.dll", "invalid"));
try
{
    patches.Apply();
    throw new Exception("Windows-only patch accepted");
}
catch (InvalidDataException) { }
Check(!patches.HasBackup, "Rejected patch left backup state");
Console.WriteLine("Switch patch and reversible restore checks passed.");

static byte[] BootScript(int codepage, string text)
{
    int argc = OpcodeTableJson.LoadEmbedded("SYS4415").Argc(0x6e);
    int codeLength = 2 + 2 * argc;
    byte[] encoded = CodePagesEncodingProvider.Instance.GetEncoding(codepage)!.GetBytes(text);
    byte[] script = new byte[0x3c + codeLength * 4 + ((encoded.Length + 4) & ~3)];
    "SYS4415 "u8.CopyTo(script);
    foreach (int field in new[] { 8, 10, 12 })
        BinaryPrimitives.WriteInt32LittleEndian(script.AsSpan(8 + field * 4), codeLength);
    BinaryPrimitives.WriteInt32LittleEndian(script.AsSpan(0x3c), 0x6e);
    BinaryPrimitives.WriteInt32LittleEndian(script.AsSpan(0x40), 2);
    BinaryPrimitives.WriteInt32LittleEndian(script.AsSpan(0x44), codeLength);
    BinaryPrimitives.WriteInt32LittleEndian(script.AsSpan(0x3c + (codeLength - 1) * 4), 2);
    var pool = script.AsSpan(0x3c + codeLength * 4);
    encoded.CopyTo(pool);
    for (int i = 0; i < pool.Length; i++)
        pool[i] ^= 0xff;
    return script;
}

static byte[] BootCatalog(int scriptLength)
{
    byte[] data = new byte[352];
    BinaryPrimitives.WriteInt32LittleEndian(data, 1);
    "DATA.ALF"u8.CopyTo(data.AsSpan(4));
    BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(260), 1);
    "SYSTEM4.BIN"u8.CopyTo(data.AsSpan(264));
    BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(340), scriptLength);
    byte[] ini = new byte[0x138 + data.Length / 8 * 9];
    "S4IC415 "u8.CopyTo(ini);
    CodePagesEncodingProvider.Instance.GetEncoding(932)!.GetBytes("戦女神ZERO").CopyTo(ini, 8);
    BinaryPrimitives.WriteInt32LittleEndian(ini.AsSpan(0x12c), data.Length);
    BinaryPrimitives.WriteInt32LittleEndian(ini.AsSpan(0x134), ini.Length - 0x138);
    for (int i = 0; i < data.Length / 8; i++)
    {
        ini[0x138 + 9 * i] = 0xff;
        data.AsSpan(i * 8, 8).CopyTo(ini.AsSpan(0x139 + 9 * i));
    }
    return ini;
}

byte[] japaneseBoot = BootScript(932, "「これは日本語のスクリプトです。アイテムと周回。」");
byte[] chineseBoot = BootScript(936, "「这是简体中文汉化补丁脚本。道具装备、读取存档、开始游戏！」");
var onlineFiles = new Dictionary<string, byte[]> { ["SYS4INI.BIN"] = BootCatalog(japaneseBoot.Length), ["SYSTEM4.BIN"] = japaneseBoot };
string Digest(byte[] data) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)).ToLowerInvariant();
string Manifest() => System.Text.Json.JsonSerializer.Serialize(new
{
    files = onlineFiles.Select(file => new { path = file.Key, key = "space dir/" + file.Key,
        size = file.Value.Length, sha256 = Digest(file.Value) })
});
bool cancel = true, resumed = false, corruptDownload = false;
int Fetch(string url, string path, long offset, long limit, long done, long total)
{
    if (url.EndsWith("/manifest.json"))
        File.WriteAllText(path, Manifest());
    else
    {
        Check(url.Contains("/files/space%20dir/") && total == onlineFiles.Values.Sum(bytes => bytes.Length),
            "Online file request and progress totals");
        byte[] bytes = onlineFiles[url.Split('/')[^1]];
        using var file = new FileStream(path, offset > 0 ? FileMode.Append : FileMode.Create);
        if (cancel)
        {
            file.Write(bytes, 0, 2);
            return -2;
        }
        resumed |= offset == 2;
        if (corruptDownload)
            bytes = new byte[bytes.Length];
        file.Write(bytes, (int)offset, bytes.Length - (int)offset);
    }
    return 0;
}
int Hash(string path, byte[] expected) => Digest(File.ReadAllBytes(path)) ==
    Convert.ToHexString(expected).ToLowerInvariant() ? 0 : -1;
int peakBatch = 0;
void FetchBatch(SwitchOnline.Download[] batch, long done, long total)
{
    peakBatch = Math.Max(peakBatch, batch.Length);
    bool paused = false;
    foreach (var part in batch)
        paused |= Fetch(part.Url, part.Path, part.Offset, part.Limit, done, total) == -2;
    if (paused)
        throw new OperationCanceledException();
}
string OnlineRun(string id, int action, Action<int, int>? progress = null, int concurrency = 2) =>
    SwitchOnline.Run(root, id, action, concurrency, FetchBatch, Hash, progress ?? ((_, _) => { }),
        EngineSession.ValidateSwitchInstall, _ => "");
Check(OnlineRun("online-fixture", 0) == $"{onlineFiles.Values.Sum(bytes => bytes.Length)} 2", "Online manifest summary");
try
{
    OnlineRun("online-fixture", 1);
    throw new Exception("Cancelled download completed");
}
catch (OperationCanceledException) { }
Check(peakBatch == 2, "Selected concurrency did not batch both downloads");
Check(!Directory.Exists(Path.Combine(root, "games", "online-fixture")), "Partial download exposed in library");
Check(Directory.GetFiles(Path.Combine(root, "downloads", "online-fixture"), "*.part")
    .Select(path => new FileInfo(path).Length).SequenceEqual(new long[] { 2, 2 }),
    "Pausing must leave both partial files available for resume");
cancel = false;
string onlinePart = Path.Combine(root, "downloads", "online-fixture", Digest(onlineFiles["SYS4INI.BIN"]) + ".part");
bool cancelledAfterMove = false;
try
{
    OnlineRun("online-fixture", 1, (phase, _) =>
    {
        if (phase != 3 || File.Exists(onlinePart))
            return;
        cancelledAfterMove = true;
        throw new OperationCanceledException();
    });
}
catch (OperationCanceledException) { }
Check(cancelledAfterMove && File.ReadAllBytes(onlinePart).SequenceEqual(onlineFiles["SYS4INI.BIN"]),
    "Moving a verified download must not duplicate storage or discard it when cancelled");
Check(OnlineRun("online-fixture", 1) == "online-fixture" && resumed, "Resumed download did not install");
Check(File.ReadAllBytes(Path.Combine(root, "games", "online-fixture", "SYSTEM4.BIN")).SequenceEqual(onlineFiles["SYSTEM4.BIN"]),
    "Verified file did not install");
string encodingFixture = Path.Combine(root, "games", "online-fixture");
Check(EngineSession.DetectSwitchCodePage(encodingFixture) == 932, "Japanese game detected as GBK");
File.WriteAllBytes(Path.Combine(encodingFixture, "SYSTEM4.BIN"), chineseBoot);
Check(EngineSession.DetectSwitchCodePage(encodingFixture) == 936, "Unmarked GBK patch was not detected");
File.WriteAllBytes(Path.Combine(encodingFixture, "SYSTEM4.BIN"), japaneseBoot);
const string renamed = "Renamed local game";
string renamedGame = Path.Combine(root, "games", renamed);
Directory.Move(Path.Combine(root, "games", "online-fixture"), renamedGame);
string renamedSave = Directory.CreateDirectory(Path.Combine(root, "saves", renamed)).FullName;
File.WriteAllText(Path.Combine(renamedSave, "SAVE.DAT"), "saved progress");
SwitchOnline.RememberSaveFolder(root, renamed, "online-fixture");
Directory.Delete(renamedGame, recursive: true);
string canonicalSave = Directory.CreateDirectory(Path.Combine(root, "saves", "online-fixture")).FullName;
File.WriteAllText(Path.Combine(canonicalSave, "run.log"), "no saved progress");
string canonicalExchange = Directory.CreateDirectory(Path.Combine(root, "save-zips", "online-fixture")).FullName;
Zip(Path.Combine(canonicalExchange, "export.zip"), ("run.log", "no saved progress"));
File.WriteAllBytes(Path.Combine(canonicalExchange, "import.zip"), "not a valid zip"u8.ToArray());
Zip(Path.Combine(canonicalExchange, "backup.zip"), ("../SAVE.DAT", "invalid path"));
Check(OnlineRun("online-fixture", 1) == renamed && Directory.Exists(renamedGame) &&
    File.ReadAllText(Path.Combine(root, "saves", renamed, "SAVE.DAT")) == "saved progress",
    "Online reinstall must use the saved folder name without moving the save");
Directory.Delete(renamedGame, recursive: true);
File.Delete(Path.Combine(canonicalExchange, "export.zip"));
Zip(Path.Combine(canonicalExchange, "export.zip"), ("SAVE.DAT", "different saved progress"));
SwitchOnline.RememberSaveFolder(root, "online-fixture", "online-fixture");
Check(!Directory.Exists(Path.Combine(root, "preferences", "games", "online-fixture")),
    "Uninstalling a canonical install must not need to allocate a save marker");
try
{
    OnlineRun("online-fixture", 1);
    throw new Exception("Reinstall silently chose between two distinct sets of saves");
}
catch (IOException ex) when (ex.Message.Contains("Multiple save folders")) { }
corruptDownload = true;
peakBatch = 0;
try
{
    OnlineRun("corrupt-fixture", 1, concurrency: 1);
    throw new Exception("Corrupt download installed");
}
catch (InvalidDataException ex) when (ex.Message.Contains("SHA-256"))
{
    Check(SwitchZip.ErrorKey(ex) == "A file failed SHA-256 verification.", "Checksum error locale key");
}
Check(peakBatch == 1, "Concurrency of one launched a wider batch");
Check(!Directory.EnumerateFiles(Path.Combine(root, "downloads", "corrupt-fixture"), "*.part").Any(),
    "Corrupt download was retained for resume");
corruptDownload = false;
onlineFiles["SYSTEM4.BIN"] = japaneseBoot[..4];
onlineFiles["SYS4INI.BIN"] = BootCatalog(4);
try
{
    OnlineRun("truncated-boot", 1);
    throw new Exception("Checksum-valid truncated boot script installed");
}
catch (InvalidDataException ex) when (SwitchZip.ErrorKey(ex) == "No runnable AGE game was found.") { }
Check(!Directory.Exists(Path.Combine(root, "games", "truncated-boot")), "Malformed boot was exposed in library");

string onlinePatch = Path.Combine(root, "online-patch.zip");
Zip(onlinePatch, ("SYSTEM4.BIN", "online translation"));
byte[] onlinePatchBytes = File.ReadAllBytes(onlinePatch);
string translationManifest = System.Text.Json.JsonSerializer.Serialize(new
{
    files = new[] { new { path = "patch_cn.zip", key = "patch_cn.zip", size = onlinePatchBytes.Length,
        sha256 = Digest(onlinePatchBytes), extract = true } }
});
int FetchTranslation(string url, string path, long offset, long limit, long done, long total)
{
    if (url.EndsWith("/manifest.json", StringComparison.Ordinal))
        File.WriteAllText(path, translationManifest);
    else
        File.WriteAllBytes(path, onlinePatchBytes);
    return 0;
}
var translationPhases = new List<int>();
Check(SwitchOnline.Run(root, "catalog-fixture", 2, 8, (batch, done, total) =>
    {
        foreach (var part in batch)
            FetchTranslation(part.Url, part.Path, part.Offset, part.Limit, done, total);
    }, Hash, (phase, _) => translationPhases.Add(phase), _ => { },
    path => path == installed ? "catalog-fixture" : "") == "Folder" &&
    File.ReadAllText(Path.Combine(installed, "SYSTEM4.BIN")) == "online translation",
    "Catalog translation did not apply to a locally named installation");
Check(translationPhases.SequenceEqual(new[] { 3, 4 }), "Translation must transition from cancellable preparation to applying");
patches.Restore();
Console.WriteLine("Switch online manifest, cancellation, resume, and checksum checks passed.");

const string buildCommit = "0123456789012345678901234567890123456789";
const string newerCommit = "abcdef0123456789abcdef0123456789abcdef01";
int requests = 0;
(int Code, byte[] Body) SwitchPackage(string url)
{
    requests++;
    if (url.EndsWith("/actions/artifacts?name=EushullyHub-Switch&per_page=100&page=1", StringComparison.Ordinal))
        return (200, System.Text.Encoding.UTF8.GetBytes($$$"""
            {"artifacts":[
              {"name":"EushullyHub-Switch","expired":true},
              {"name":"EushullyHub-Android","expired":false},
              {"name":"EushullyHub-Switch","expired":false,"workflow_run":{"head_branch":"feature"}},
              {"name":"EushullyHub-Switch","expired":false,"workflow_run":{"head_branch":"main","repository_id":1,"head_repository_id":2}},
              {"name":"EushullyHub-Switch","expired":false,"workflow_run":{"id":41,"head_branch":"main","head_sha":"{{{buildCommit}}}","repository_id":1,"head_repository_id":1}},
              {"name":"EushullyHub-Switch","expired":false,"workflow_run":{"id":42,"head_branch":"main","head_sha":"{{{newerCommit}}}","repository_id":1,"head_repository_id":1}}
            ]}
            """));
    Check(url.EndsWith("/compare/" + newerCommit + "..." + buildCommit + "?per_page=1", StringComparison.Ordinal),
        "Update comparison direction");
    return (200, """{"status":"behind"}"""u8.ToArray());
}
Check(SwitchUpdates.Check(buildCommit, SwitchPackage) == (1, "42") && requests == 2, "Switch update available");
Check(SwitchUpdates.Check(newerCommit, SwitchPackage) == (0, "42") && requests == 3, "Current Switch build");
Check(SwitchUpdates.Check("local", SwitchPackage).Status == -1 && requests == 3, "Invalid build issued a request");
Check(SwitchUpdates.Check(buildCommit, _ => (200, """{"artifacts":[]}"""u8.ToArray())) == (0, ""), "Missing packages");
Check(SwitchUpdates.Check(buildCommit, _ => (-2, [])).Status == -2, "Canceled update check");
Check(SwitchUpdates.Check(buildCommit, _ => (403, [])).Status == -1, "Update endpoint error");
Check(SwitchUpdates.Check(buildCommit, _ => (200, """{"tag_name":"v1.2.3"}"""u8.ToArray())).Status == -1,
    "Release metadata was treated as a Switch build");
Console.WriteLine("Switch package update checks passed.");
