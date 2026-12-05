using System.Collections.Immutable;
using System.Text;

namespace Ome.Engine.Profiles;

/// <summary>The minimal install identity available before a game frontend or VM is constructed.</summary>
public sealed record GameCatalogIdentity
{
    public GameCatalogIdentity(string catalogRevision, string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogRevision);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        CatalogRevision = catalogRevision.TrimEnd('\0', ' ');
        Title = title.TrimEnd('\0');
    }

    public string CatalogRevision { get; }
    public string Title { get; }

    public string Display => $"{CatalogRevision} / {Title}";

    public bool Matches(GameCatalogIdentity other)
        => string.Equals(CatalogRevision, other.CatalogRevision, StringComparison.Ordinal)
           && string.Equals(Title, other.Title, StringComparison.Ordinal);

    /// <summary>Read only the fixed SYS3INI/SYS4INI/SYS5INI identity header; no directory decompression occurs.</summary>
    public static GameCatalogIdentity ReadSys4IniHeader(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        const int sys5HeaderSize = 16 + 0x1D0;
        const int magicSize = 8;
        const int titleSize = 256;
        var header = new byte[sys5HeaderSize];
        int total = 0;
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            while (total < header.Length)
            {
                int read = stream.Read(header, total, header.Length - total);
                if (read == 0) break;
                total += read;
            }
        }

        // Detect UTF-16LE SYS5 catalog header ("S5IC" / "S5IN" / "S5AC")
        bool isSys5 = total >= 16
            && header[0] == (byte)'S' && header[1] == 0
            && header[2] == (byte)'5' && header[3] == 0
            && (header[4] == (byte)'I' || header[4] == (byte)'A') && header[5] == 0
            && (header[6] == (byte)'C' || header[6] == (byte)'N') && header[7] == 0;
        if (isSys5)
        {
            if (total < sys5HeaderSize)
                throw new InvalidDataException(
                    $"{Path.GetFileName(path)}: SYS5 catalog identity header is truncated");
            return new GameCatalogIdentity(
                DecodeFixedUtf16(header.AsSpan(0, 16)),
                DecodeFixedUtf16(header.AsSpan(16, 0x1D0)));
        }

        if (total < magicSize + titleSize)
            throw new InvalidDataException(
                $"{Path.GetFileName(path)}: catalog identity header is truncated");

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding cp932 = Encoding.GetEncoding(932);
        return new GameCatalogIdentity(
            DecodeFixed(header.AsSpan(0, magicSize), Encoding.ASCII),
            DecodeFixed(header.AsSpan(magicSize, titleSize), cp932));
    }

    private static string DecodeFixedUtf16(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.Length & ~1;
        for (int i = 0; i < end; i += 2)
        {
            if (bytes[i] == 0 && bytes[i + 1] == 0)
            {
                end = i;
                break;
            }
        }
        return Encoding.Unicode.GetString(bytes[..end]);
    }

    private static string DecodeFixed(ReadOnlySpan<byte> bytes, Encoding encoding)
    {
        int zero = bytes.IndexOf((byte)0);
        if (zero >= 0) bytes = bytes[..zero];
        return encoding.GetString(bytes);
    }
}

/// <summary>
/// Authored, content-free description of one supported game. Opcode semantics belong to the selected
/// engine ABI snapshot/layers, and engine behaviour to the engine build the profile names
/// (Ome.Engine.Vm/EngineBuilds.cs), not to this game manifest.
/// </summary>
public sealed record GameProfileManifest
{
    public GameProfileManifest(
        string id,
        string displayTitle,
        IEnumerable<GameCatalogIdentity> catalogIdentities,
        IEnumerable<string> scriptRevisions,
        string sysFrontendId,
        string engineBuildId,
        string engineAbiId,
        string naturalBootScript,
        IReadOnlyDictionary<string, string>? metadataReferences,
        GamePersistencePolicy persistence,
        DirectSceneDiagnosticPolicy? directSceneDiagnostics = null,
        DebugSceneLaunchPolicy? debugSceneLaunch = null,
        GameLauncherArt? launcher = null,
        GameSupport? support = null,
        GameTextEntry? textEntry = null)
    {
        RequireStableId(id, nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(displayTitle);
        ArgumentException.ThrowIfNullOrWhiteSpace(sysFrontendId);
        ArgumentException.ThrowIfNullOrWhiteSpace(engineBuildId);
        ArgumentException.ThrowIfNullOrWhiteSpace(engineAbiId);
        ArgumentException.ThrowIfNullOrWhiteSpace(naturalBootScript);
        ArgumentNullException.ThrowIfNull(catalogIdentities);
        ArgumentNullException.ThrowIfNull(scriptRevisions);
        ArgumentNullException.ThrowIfNull(persistence);

        ImmutableArray<GameCatalogIdentity> identities = catalogIdentities.ToImmutableArray();
        ImmutableArray<string> revisions = scriptRevisions.ToImmutableArray();
        if (identities.IsDefaultOrEmpty)
            throw new ArgumentException("a profile requires at least one catalog identity", nameof(catalogIdentities));
        if (revisions.IsDefaultOrEmpty || revisions.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("a profile requires at least one script revision", nameof(scriptRevisions));
        if (Path.GetFileName(naturalBootScript) != naturalBootScript
            || !naturalBootScript.EndsWith(".BIN", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("natural boot script must be a .BIN file name", nameof(naturalBootScript));

        Id = id;
        DisplayTitle = displayTitle;
        CatalogIdentities = identities;
        ScriptRevisions = revisions;
        SysFrontendId = sysFrontendId;
        EngineBuildId = engineBuildId;
        EngineAbiId = engineAbiId;
        NaturalBootScript = naturalBootScript;
        MetadataReferences = (metadataReferences ?? new Dictionary<string, string>())
            .ToImmutableDictionary(StringComparer.Ordinal);
        Persistence = persistence;
        DirectSceneDiagnostics = directSceneDiagnostics;
        DebugSceneLaunch = debugSceneLaunch;
        Launcher = launcher;
        Support = support ?? GameSupport.Supported;
        TextEntry = textEntry ?? GameTextEntry.NameEntry;
    }

    public string Id { get; }
    public string DisplayTitle { get; }
    public ImmutableArray<GameCatalogIdentity> CatalogIdentities { get; }
    public ImmutableArray<string> ScriptRevisions { get; }
    public string SysFrontendId { get; }
    /// <summary>The engine build the profile runs (<c>EngineBuilds.ForProfile</c>), one per profile.</summary>
    public string EngineBuildId { get; }
    /// <summary>The build's script ABI, kept in the manifest for the tools that read manifests; composition checks
    /// that it agrees with the build.</summary>
    public string EngineAbiId { get; }
    public string NaturalBootScript { get; }
    public ImmutableDictionary<string, string> MetadataReferences { get; }
    public GamePersistencePolicy Persistence { get; }
    public DirectSceneDiagnosticPolicy? DirectSceneDiagnostics { get; }
    public DebugSceneLaunchPolicy? DebugSceneLaunch { get; }
    /// <summary>The <c>launcher</c> entry, which only the launcher reads (launcher spec §8.7).</summary>
    public GameLauncherArt? Launcher { get; }
    /// <summary>How far the game has come (docs/adding-a-game.md §1). A manifest file must state it; a manifest
    /// built in code without one is a supported game's.</summary>
    public GameSupport Support { get; }
    /// <summary>The <c>textEntry</c> entry: the rule and words of the game's dialog 10, which op 0x144 opens;
    /// Himegari's when the manifest has none.</summary>
    public GameTextEntry TextEntry { get; }
    public string PersistenceNamespace => Persistence.StorageNamespace;
    public bool PersistenceWritesEnabled => Persistence.WritesEnabled;

    public bool Matches(GameCatalogIdentity identity)
        => CatalogIdentities.Any(expected => expected.Matches(identity));

    internal static void RequireStableId(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        if (!value.All(character => character is >= 'a' and <= 'z'
                                   or >= '0' and <= '9' or '-'))
            throw new ArgumentException(
                "profile ids and persistence namespaces use lowercase ASCII letters, digits, and '-'",
                parameterName);
    }
}
