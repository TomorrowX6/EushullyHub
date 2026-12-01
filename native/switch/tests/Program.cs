using System.IO.Compression;
using Ome.NativeHost;

static void Check(bool ok, string message)
{
    if (!ok) throw new Exception(message);
}

static void Zip(string path, params (string Name, string Data)[] entries)
{
    using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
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
saves.Delete("slot/SAVE.DAT");
Check(saves.List().Length == 0, "Save deletion");
saves.Import(restore: true);
Check(File.ReadAllText(Path.Combine(live, "slot", "SAVE.DAT")) == "original", "Backup restoration");
string import = Path.Combine(exchange, "import.zip");
Zip(import, ("slot/SAVE.DAT", "new"), ("別.dat", "new slot"));
saves.Import(restore: false);
Check(saves.List().Length == 2 && File.ReadAllText(Path.Combine(live, "slot", "SAVE.DAT")) == "new", "Import");
saves.Import(restore: true);
Check(saves.List().Length == 1 && File.ReadAllText(Path.Combine(live, "slot", "SAVE.DAT")) == "original", "Snapshot replacement");
Check(File.Exists(Path.Combine(live, "crash.log")), "Logs must not be changed");

foreach (var bad in new[] { "../escape", "slot\\escape", "slot", "/absolute", "SLOT/save.dat" })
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
Console.WriteLine("Switch save manager storage checks passed.");
