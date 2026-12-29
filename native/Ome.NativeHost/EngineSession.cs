using System.Buffers;
using System.Buffers.Text;
using System.Diagnostics;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using Ome.Engine.Devices;
using Ome.Engine.Diagnostics;
using Ome.Engine.Hosting;
using Ome.Engine.Localization;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Persistence;
using Ome.Engine.Profiles;
using Ome.Engine.Sys4;
using Ome.Engine.Text;
using Ome.Engine.Vm;

namespace Ome.NativeHost;

[JsonSerializable(typeof(ProbeResultDto))]
internal sealed partial class NativeHostJsonContext : JsonSerializerContext;

internal sealed record ProbeResultDto(
    string ProfileId,
    string DisplayTitle,
    string EngineBuild,
    string EngineAbiId,
    string CatalogRevision,
    string CatalogTitle,
    int CanvasWidth,
    int CanvasHeight,
    bool IdentityMatched,
    string SaveSubdirectory);

/// <summary>
/// Full headless/SDL-backed AGE engine session wrapping OpenMaidEngine's VM, natives, and ReferenceRenderer.
/// </summary>
internal sealed unsafe class EngineSession : IDisposable
{
#if EUSHULLY_SWITCH
    // Mono on Switch runs in interpreter mode (managed frames live on Mono's heap-backed
    // interpreter stack). Keeping the native pthread stack at 2 MiB avoids carving 8 MiB
    // unmapped stack holes out of libnx's heap per session while leaving ample C stack.
    private const int EngineThreadStackBytes = 2 << 20;
#else
    private const int EngineThreadStackBytes = 8 << 20;
#endif
    internal const int MaxErrorChars = 3072;
    private const int MaxBatchCount = 16384;
    private const int MaxQueryItemSpan = 30000;
    private const int MaxScanCandidates = 100_000;
    private const int DefaultScanIntLimit = 0x400000;

    internal const int ScanModeReset = 0;
    internal const int ScanModeFirstExact = 1;
    internal const int ScanModeNextExact = 2;
    internal const int ScanModeNextChanged = 3;
    internal const int ScanModeNextUnchanged = 4;
    internal const int ScanModeNextIncreased = 5;
    internal const int ScanModeNextDecreased = 6;
    internal const int ScanModeRefresh = 7;
#if EUSHULLY_ANDROID || EUSHULLY_IOS
    private const long GpuDecodedImageBudgetBytes       = 48L << 20;
    private const long SoftwareDecodedImageBudgetBytes  = 80L << 20;
    private const long SoftwarePreparedPixelBudgetBytes = 32L << 20;
    private const long ColorKeyedImageBudgetBytes       = 8L << 20;
    private const long DecodedAlphaMaskBudgetBytes      = 4L << 20;
    private const long Live2DModelCacheBudgetBytes      = 32L << 20;
    private const long ScriptCacheBudgetBytes           = 32L << 20;
    private const int  MaxCachedScripts                 = 48;
    private const long SoundEffectCacheBudgetBytes      = ResourceAudioAssets.DefaultSoundEffectCacheBudgetBytes;
    private const long VoiceCacheBudgetBytes            = ResourceAudioAssets.DefaultVoiceCacheBudgetBytes;
    private const int  GlyphCacheCapacity               = 2048;
    private const long ManagedMemoryCapacityBytes       = 0;
#elif EUSHULLY_SWITCH
    private const long GpuDecodedImageBudgetBytes       = 32L << 20;
    private const long SoftwareDecodedImageBudgetBytes  = 256L << 20;
    private const long SoftwarePreparedPixelBudgetBytes = 96L << 20;
    private const long ColorKeyedImageBudgetBytes       = 32L << 20;
    private const long DecodedAlphaMaskBudgetBytes      = 8L << 20;
    private const long Live2DModelCacheBudgetBytes      = 32L << 20;
    private const long ScriptCacheBudgetBytes           = 48L << 20;
    private const int  MaxCachedScripts                 = 64;
    private const long SoundEffectCacheBudgetBytes      = 12L << 20;
    private const long VoiceCacheBudgetBytes            = 8L << 20;
    private const int  GlyphCacheCapacity               = 3072;
    private const long SwitchManagedMemoryCapacityBytes = 1536L << 20;
    private const long ManagedMemoryCapacityBytes       = SwitchManagedMemoryCapacityBytes;
#else
    private const long GpuDecodedImageBudgetBytes       = 64L << 20;
    private const long SoftwareDecodedImageBudgetBytes  = 128L << 20;
    private const long SoftwarePreparedPixelBudgetBytes = ReferenceRenderer.PreparedPixelBudgetBytes;
    private const long ColorKeyedImageBudgetBytes       = Graphics.ColorKeyedImageBudgetBytes;
    private const long DecodedAlphaMaskBudgetBytes      = Graphics.DecodedAlphaMaskBudgetBytes;
    private const long Live2DModelCacheBudgetBytes      = Graphics.Live2DModelCacheBudgetBytes;
    private const long ScriptCacheBudgetBytes           = Sys4ScriptProvider.DefaultCacheBudgetBytes;
    private const int  MaxCachedScripts                 = Sys4ScriptProvider.DefaultMaxCachedScripts;
    private const long SoundEffectCacheBudgetBytes      = ResourceAudioAssets.DefaultSoundEffectCacheBudgetBytes;
    private const long VoiceCacheBudgetBytes            = ResourceAudioAssets.DefaultVoiceCacheBudgetBytes;
    private const int  GlyphCacheCapacity               = 2048;
    private const long ManagedMemoryCapacityBytes       = 0;
#endif

    private static long ResolveGpuTextureBudgetBytes()
    {
        long availableBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        if (availableBytes <= 0) return 160L << 20;
        if (availableBytes <= (4L << 30)) return 96L << 20;
        if (availableBytes <= (6L << 30)) return 160L << 20;
        return 224L << 20;
    }

    private readonly long _gpuTextureBudgetBytes = ResolveGpuTextureBudgetBytes();

    private readonly OmeHostCallbacks _cbs;
    private readonly FrameClock _clock = FrameClock.StartRealTime();
    private readonly CallbackAudioDevice _audioDevice;
    private readonly CallbackGlyphRasterizer _glyphRasterizer;
    private readonly CallbackFrontEndDevices _frontEnd;

    private readonly Sys4LogicalCanvas _canvas;
    private readonly ReferenceRenderer? _renderer;
    private readonly object _softwareRenderGate = new();
    private readonly object _gpuGate = new();
    private volatile GpuFrameSubmitter? _gpuSubmitter;
    private volatile bool _trimRendererCachePending;
    private readonly GCHandle _pixelBufferHandle;

    private readonly SavesAndSettings _saves;
    private readonly ShellServices _shell;
    private readonly ResourceAudioAssets? _audioAssets;
    private readonly Audio _audio;
    private readonly Graphics _graphics;
    private readonly Movies _movies;
    private readonly TextManager _text;
    private readonly SkipAndAuto _skip;
    private readonly OpcodeTable _opcodeTable;
    private readonly InputAndWaits _waits;
    private readonly VirtualMachine _vm;
    private readonly PageLocatorState _locator;
    private readonly Sys4AssetStore? _assetStore;
    private readonly Sys4ScriptProvider? _scripts;
    private readonly AiCaptureTextListener _aiCaptureListener;
    private readonly NativeMessageIndex _aiMessageIndex;
    private volatile AiTranslateTextFilter? _aiTranslateFilter;
    // Packed bits: bit 0 = enabled, bit 1 = preferSc
    private int _aiInjectDesiredState;
    private int _aiInjectAppliedState;
    private int _aiInjectStateDirty;

    private readonly Thread _engineThread;
    private readonly bool _selftest;
    private volatile bool _done;
    private volatile Exception? _vmFailure;
    private volatile string _lastError = "";
    private volatile bool _disposed;
    private int _redrawPending;
    private int _redrawClearPending;
    private long _renderFrameCount;
    private int _pendingTrimLevel;
    private int _lastLowerUs;
    private int _lastDrawUs;
    private int _consecutiveGpuResidentMisses;
    private const int MaxConsecutiveGpuResidentMisses = 2;
    private readonly object _scanGate = new();
    private readonly List<int> _scanAddrs = new();
    private readonly List<int> _scanPrevVals = new();

    public int CanvasWidth => _canvas.Width;
    public int CanvasHeight => _canvas.Height;
    public string GameTitle { get; }
    public string ProfileId { get; }
    public int SavedIntLimit { get; }

    public static string ProbeGameJson(string gameRoot)
    {
        string sys4Ini = FindSys4Ini(gameRoot);
        GameCatalogIdentity detected = GameCatalogIdentity.ReadSys4IniHeader(sys4Ini);
        SelectedGameProfile selected = ResolveProfileWithFallback(null, detected, sys4Ini);
        Sys4AssetCatalog catalog = Sys4AssetCatalog.Load(sys4Ini);
        var dto = new ProbeResultDto(
            selected.Profile.Id,
            selected.Profile.DisplayTitle,
            selected.Profile.EngineBuildId,
            selected.Profile.EngineAbiId,
            detected.CatalogRevision,
            detected.Title,
            catalog.LogicalCanvas.Width,
            catalog.LogicalCanvas.Height,
            selected.IdentityMatched,
            ResolveSaveSubdirectory(catalog.StartupSettings));
        return JsonSerializer.Serialize(dto, NativeHostJsonContext.Default.ProbeResultDto);
    }

#if EUSHULLY_SWITCH
    public static void ValidateSwitchInstall(string gameRoot)
    {
        string ini = FindSys4Ini(gameRoot);
        GameCatalogIdentity detected = GameCatalogIdentity.ReadSys4IniHeader(ini);
        var profile = ResolveProfileWithFallback(null, detected, ini).Profile;
        var catalog = Sys4AssetCatalog.Load(ini);
        string boot = profile.NaturalBootScript;
        var entry = catalog.ResolveName(boot);
        if (entry == null || entry.IsPlaceholder)
            throw SwitchZip.UserError(new FileNotFoundException("No runnable AGE game was found.", boot), "No runnable AGE game was found.");
        var roots = FindScriptRoots(gameRoot, out _);
        using var store = new Sys4AssetStore(catalog, gameRoot, roots);
        var table = OpcodeTableJson.LoadEmbedded(EngineBuilds.ForProfile(profile).AbiId);
        try
        {
            _ = new Sys4ScriptProvider(table, catalog, store).RequireByName(boot);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            throw SwitchZip.UserError(ex, "No runnable AGE game was found.");
        }
    }

    public static string SwitchInstalledProfileId(string gameRoot)
    {
        string sys4Ini = FindSys4Ini(gameRoot);
        GameCatalogIdentity detected = GameCatalogIdentity.ReadSys4IniHeader(sys4Ini);
        SelectedGameProfile selected = ResolveProfileWithFallback(null, detected, sys4Ini);
        return selected.IdentityMatched ? selected.Profile.Id : "";
    }

    public static int DetectSwitchCodePage(string gameRoot)
    {
        string ini = FindSys4Ini(gameRoot);
        var profile = ResolveProfileWithFallback(null, GameCatalogIdentity.ReadSys4IniHeader(ini), ini).Profile;
        var catalog = Sys4AssetCatalog.Load(ini);
        var roots = FindScriptRoots(gameRoot, out _);
        using var store = new Sys4AssetStore(catalog, gameRoot, roots);
        var table = OpcodeTableJson.LoadEmbedded(EngineBuilds.ForProfile(profile).AbiId);
        return ScriptCodePageDetector.Detect(catalog, store, table, roots, profile.NaturalBootScript, ini).CodePage;
    }
#endif

    private static int NormalizeExplicitCodePage(int codePage) => codePage switch
    {
        936 => 936,
        65001 => 65001,
        _ => 932,
    };

    private static string FormatCodePage(int codePage) => codePage == 65001 ? "UTF-8 (CP65001)" : $"CP{codePage}";

    private static string ResolveSaveSubdirectory(Sys4StartupSettings startupSettings)
    {
        try
        {
            // Use a pure rooted virtual path rather than Path.GetFullPath("profile") so probing
            // never depends on process CWD (getcwd can fail or be restricted on iOS / LiveContainer).
            string fullRoot = OperatingSystem.IsWindows() ? @"C:\profile" : "/profile";
            Sys4PersistencePaths paths = Sys4PersistencePaths.ResolveProfileOverride(startupSettings, fullRoot);
            string relative = Path.GetRelativePath(fullRoot, paths.SaveDirectory);
            if (string.IsNullOrEmpty(relative) || relative == ".")
                return "";
            return relative.Replace(Path.DirectorySeparatorChar, '/');
        }
        catch (Exception)
        {
            return "";
        }
    }

    public EngineSession(OmeCreateConfig cfg, OmeHostCallbacks cbs, IAudioStreamDevice? movieAudio)
    {
        _cbs = cbs;
        _selftest = cfg.Selftest != 0;
        _audioDevice = new CallbackAudioDevice(cbs);
        _glyphRasterizer = new CallbackGlyphRasterizer(cbs, Log);
        _frontEnd = new CallbackFrontEndDevices(cbs, Log);

        // Clear any leftover word.mai mapping from a previous session; real games resolve exact codepage below.
        int codePage = NormalizeExplicitCodePage(cfg.CodePage);
        Sys4TextEncoding.SetActiveCodePage(codePage);
        if (_selftest)
            Log(0, $"[eushully] active text codepage = {FormatCodePage(Sys4TextEncoding.ActiveCodePage)}");

        float initialSpeed = float.IsFinite(cfg.InitialSpeed) && cfg.InitialSpeed > 0f
            ? Math.Clamp(cfg.InitialSpeed, 0.05f, 8.0f)
            : 1.0f;
        _clock.Speed = initialSpeed;

        string? fontDirsRaw = NativeUtf8.Read(cfg.FontDirs);
        var installedFonts = new Lazy<InstalledFontIndex>(() => ScanFonts(fontDirsRaw));

        try
        {
        if (_selftest)
        {
            GameProfileManifest profile = GameProfileRegistry.BuiltIn.Find("bg0")
                ?? GameProfileRegistry.BuiltIn.Profiles[0];
            EngineBuild engineBuild = EngineBuilds.ForProfile(profile);
            OpcodeTable table = OpcodeTableJson.LoadEmbedded(engineBuild.AbiId);

            GameTitle = $"{profile.DisplayTitle} (SelfTest)";
            ProfileId = profile.Id;
            SavedIntLimit = profile.Persistence.BankDimensions.IntegerGlobals;
            _frontEnd.SetTextEntryRule(profile.TextEntry);
            _canvas = new Sys4LogicalCanvas(Sys4LogicalCanvas.DefaultWidth, Sys4LogicalCanvas.DefaultHeight);
            long decodedBudgetBytes = _cbs.GpuSubmitFrame != null && _cbs.GpuTexUpload != null && _cbs.GpuTexDelete != null
                ? GpuDecodedImageBudgetBytes
                : SoftwareDecodedImageBudgetBytes;
            if (_cbs.GpuSubmitFrame != null && _cbs.GpuTexUpload != null && _cbs.GpuTexDelete != null)
            {
                _gpuSubmitter = new GpuFrameSubmitter(_cbs, _gpuTextureBudgetBytes, ShedRenderThreadCachesUnderMemoryPressure);
                Log(0, $"[render] GPU frame submitter enabled (texBudget={_gpuTextureBudgetBytes >> 20} MiB, decodedBudget={decodedBudgetBytes >> 20} MiB)");
            }
            else
            {
                _renderer = new ReferenceRenderer(_canvas, SoftwarePreparedPixelBudgetBytes);
                _pixelBufferHandle = GCHandle.Alloc(_renderer.Pixels, GCHandleType.Pinned);
            }

            var sharedProfile = new SharedProfile();
            var mixerSettings = new AudioMixerSettings();
            _saves = new SavesAndSettings(sharedProfile, store: null, settings: null, noSaveDat: true, log: m => Log(1, m));
            _shell = new ShellServices(settings: null, window: _frontEnd, dialogs: _frontEnd, print: m => Log(0, m));
            var skipAndAuto = SkipAndAuto.WithSystemClock(new SkipAndAutoSettings(
                CancelMessageSkipOnClick: 0, CoexistMessageSkip: false,
                FastForwardOpMicroseconds: SkipAndAutoSettings.NativeFastForwardOpMicroseconds,
                FastForwardPageMicroseconds: SkipAndAutoSettings.NativeFastForwardPageMicroseconds));
            _skip = skipAndAuto;
            _opcodeTable = table;
            _audio = new Audio(_audioDevice, NoAudioAssets.Instance, _clock, skipAndAuto, mixerSettings,
                               settings: null, timeline: null, rules: engineBuild.Rules.Audio);
            var tick = new EngineTick(_audio, timeline: null);
            _graphics = new Graphics(resources: null, _clock, _canvas, timeline: null, print: m => Log(0, m),
                                     decodedImageBudgetBytes: decodedBudgetBytes,
                                     managedMemoryCapacityBytes: ManagedMemoryCapacityBytes)
            {
                DeferDecodeOnLoad = true,
            };
            _graphics.SetAuxiliaryCacheBudgets(ColorKeyedImageBudgetBytes, DecodedAlphaMaskBudgetBytes);
            _graphics.SetLive2DModelCacheBudget(Live2DModelCacheBudgetBytes);
            if (_gpuSubmitter != null)
                _graphics.AttachGpuStaticTextureIndex(_gpuSubmitter);
            _movies = Movies.Headless(_graphics);
            _locator = PageLocatorState.Open("SELFTEST", null, out _);

            _text = new TextManager(
                _graphics, skipAndAuto, _clock,
                new TextDevices(
                    _glyphRasterizer, engineBuild.Rules.Text.GlyphCoverage,
                    GameplayCacheCapacity: GlyphCacheCapacity,
                    Presented: null,
                    PresentedCacheCapacity: GlyphCacheCapacity,
                    FontFamilies: () => FontFamilyCatalog.Build(
                        new OpenTypeFontFamilySource(installedFonts.Value), false, []),
                    FontMetrics: _glyphRasterizer),
                engineBuild.Rules.Text.Ruby.For(Sys4StartupSettings.Empty, null),
                blankExtentMode: false,
                settings: null, locator: _locator, timeline: null,
                lineEnd: engineBuild.Rules.Text.LineEnd.For(Sys4StartupSettings.Empty),
                extendedGlyphFace: engineBuild.Rules.Text.ExtendedGlyphFace,
                aspectCalibration: engineBuild.Rules.Text.AspectCalibration,
                publisherGrowsGlyphCells: engineBuild.Rules.Text.PublisherGrowsGlyphCells,
                publisherMovesAliasedEffectGlyphs: engineBuild.Rules.Text.PublisherMovesAliasedEffectGlyphs,
                layoutPublishersGrowOnce: engineBuild.Rules.Text.LayoutPublishersGrowOnce,
                dashStrip: engineBuild.Rules.Text.DashStrip,
                liveTextRedraw: engineBuild.Rules.Text.LiveTextRedraw,
                liveTextRedrawFirstLayout: engineBuild.Rules.Text.LiveTextRedrawFirstLayout,
                liveTextRedrawClearsEmptyLayouts: engineBuild.Rules.Text.LiveTextRedrawClearsEmptyLayouts,
                fontSizes: engineBuild.Rules.Text.FontSizes);

            _waits = new InputAndWaits(skipAndAuto, _audio, tick, _graphics, _movies, _shell, _text, _clock,
                                       _locator, timeline: null, synchronizeExplicitPresentation: false,
                                       settings: null, cursors: null, cursor: _frontEnd, saves: _saves);

            // Render a test text banner onto a visible surface so SDL2 displays real FreeType glyphs in selftest!
            _graphics.CreateSurface(0, _canvas.Width, _canvas.Height);
            _graphics.FillSurfaceRect(new SurfaceRectFill(0, 0, 0, _canvas.Width, _canvas.Height, 255, 0x161b26));
            var style = AdvTextStyle.Default with
            {
                PrimaryFontSize = 28,
                TextColor = 0xf4f6fb,
                EffectColor = 0x0b0e14,
                FontFace = ImmediateSurfaceTextRenderer.DefaultFontFace,
            };
            _text.DrawStringToSurface(0, 48, 80, "EushullyHub NativeAOT + SDL2 引擎自检通过", style);
            _text.DrawStringToSurface(0, 48, 130, "戦女神ZERO (AGE 4.15D / SYS4415) Ready", style);
            _text.DrawStringToSurface(0, 48, 180, $"Opcodes loaded: {table.Count} | CodePage: CP{Sys4TextEncoding.ActiveCodePage}", style);
            _graphics.State.BindDraw(1, 0, 0, 0, _canvas.Width, _canvas.Height, 0, 0);
            _graphics.RequestPresentation();

            var (script, provider) = BuildSelfTestScene(table);
            var vmOpts = new VmOptions(EmitCap: 10000, MaxSteps: 200_000)
            {
                ProfileId = profile.Id,
            };
            _vm = new VirtualMachine(script, table, _waits, vmOpts, provider,
                saves: _saves, shell: _shell, build: engineBuild, skipAndAuto: skipAndAuto,
                audio: _audio, tick: tick, graphics: _graphics, movies: _movies, text: _text);

            _aiCaptureListener = new AiCaptureTextListener(_cbs);
            _aiMessageIndex = new NativeMessageIndex(_opcodeTable);
            _text.Listen(_aiCaptureListener);

            _graphics.SetMemoryPressureHandler(() => ShedHostCachesUnderMemoryPressure(scripts: null));

            _engineThread = StartEngineThread();
            return;
        }

        string gameRoot = NativeUtf8.Read(cfg.GameRoot)
            ?? throw new ArgumentException("game_root is required when selftest=0");
        string saveDir = NativeUtf8.Read(cfg.SaveDir)
            ?? Path.Combine(gameRoot, "EushullyHubSaves");
        string? explicitGameId = NativeUtf8.Read(cfg.GameId);
        if (string.IsNullOrWhiteSpace(explicitGameId)) explicitGameId = null;

        Directory.CreateDirectory(saveDir);

        string sys4IniPath = FindSys4Ini(gameRoot);
        GameCatalogIdentity detectedIdentity = GameCatalogIdentity.ReadSys4IniHeader(sys4IniPath);
        SelectedGameProfile selectedProfile = ResolveProfileWithFallback(explicitGameId, detectedIdentity, sys4IniPath);
        EngineBuild build = EngineBuilds.ForProfile(selectedProfile.Profile);
        OpcodeTable opcodeTable = OpcodeTableJson.LoadEmbedded(build.AbiId);
        Sys4AssetCatalog catalog = Sys4AssetCatalog.Load(sys4IniPath);

        // Auto-detect open-file mai/ Chinese translation patch (mai/word.mai + mai/sc/ + mai/img/).
        var looseRoots = FindScriptRoots(gameRoot, out string? maiDir);
        bool wordMaiLoaded = false;
        if (maiDir != null)
        {
            string? wordMaiPath = FindFileCaseInsensitive(maiDir, "word.mai");
            if (wordMaiPath != null)
            {
                if (cfg.CodePage is 936 or 65001)
                {
                    Log(0, $"[eushully] explicit {FormatCodePage(cfg.CodePage)} requested; skipping mai/word.mai override");
                }
                else
                {
                    byte[] wordMaiBytes = File.ReadAllBytes(wordMaiPath);
                    if (wordMaiBytes.Length >= 0x10000)
                    {
                        bool usesMaiHhFloor = FindFileCaseInsensitive(gameRoot, "MaiHH.dll") != null
                            || selectedProfile.Profile.Id.Equals("fukan", StringComparison.OrdinalIgnoreCase);
                        int slotFloor = usesMaiHhFloor ? 0x889F : 0x8140;
                        int mapped = Sys4TextEncoding.SetWordMaiTable(wordMaiBytes, slotFloor);
                        codePage = 932;
                        wordMaiLoaded = true;
                        Log(0, $"[eushully] loaded mai/word.mai Chinese mapping table ({mapped} chars; slotFloor=0x{slotFloor:X4}; loose roots={looseRoots.Length - 1})");
                    }
                    else
                    {
                        Log(1, $"[eushully] ignoring truncated mai/word.mai ({wordMaiBytes.Length} bytes)");
                    }
                }
            }
            else if (looseRoots.Length > 1)
            {
                Log(0, $"[eushully] mounted mai/ loose roots ({looseRoots.Length - 1}) without word.mai");
            }
        }

        GameTitle = selectedProfile.Profile.DisplayTitle;
        ProfileId = selectedProfile.Profile.Id;
        SavedIntLimit = selectedProfile.Profile.Persistence.BankDimensions.IntegerGlobals;
        _frontEnd.SetTextEntryRule(selectedProfile.Profile.TextEntry);
        Log(0, $"[profile] id={selectedProfile.Profile.Id} title=\"{GameTitle}\" build={build.Id} abi={build.AbiId} " +
               $"catalog={detectedIdentity.Display} opcodes={opcodeTable.Count}");

        ResolvedGamePersistence persistence = ResolvedGamePersistence.Resolve(
            selectedProfile, build.Rules.Saves, catalog.StartupSettings, saveDir, saveDir);

        _canvas = catalog.LogicalCanvas;
        long gameDecodedBudgetBytes = _cbs.GpuSubmitFrame != null && _cbs.GpuTexUpload != null && _cbs.GpuTexDelete != null
            ? GpuDecodedImageBudgetBytes
            : SoftwareDecodedImageBudgetBytes;
        if (_cbs.GpuSubmitFrame != null && _cbs.GpuTexUpload != null && _cbs.GpuTexDelete != null)
        {
            _gpuSubmitter = new GpuFrameSubmitter(_cbs, _gpuTextureBudgetBytes, ShedRenderThreadCachesUnderMemoryPressure);
            Log(0, $"[render] GPU frame submitter enabled (texBudget={_gpuTextureBudgetBytes >> 20} MiB, decodedBudget={gameDecodedBudgetBytes >> 20} MiB)");
        }
        else
        {
            _renderer = new ReferenceRenderer(_canvas, SoftwarePreparedPixelBudgetBytes);
            _pixelBufferHandle = GCHandle.Alloc(_renderer.Pixels, GCHandleType.Pinned);
        }

        var rawAssetStore = new Sys4AssetStore(catalog, gameRoot, looseRoots);
        _assetStore = rawAssetStore;
        string bootName = selectedProfile.Profile.NaturalBootScript;

        // Content-based CP932 vs CP936 vs UTF-8 auto-detection when CodePage == 0 (Auto) and no mai/word.mai is active.
        // Must run BEFORE SharedProfile.LoadRecovering (SAVE.DAT string cells) and BEFORE loading bootScript!
        if (!wordMaiLoaded)
        {
            if (cfg.CodePage == 0)
            {
                CodePageDetectionResult detectedCp = ScriptCodePageDetector.Detect(
                    catalog, rawAssetStore, opcodeTable, looseRoots, bootName, sys4IniPath);
                codePage = detectedCp.CodePage;
                Sys4TextEncoding.SetActiveCodePage(codePage);
                Log(0, $"[eushully] auto-detected text codepage = {FormatCodePage(codePage)} " +
                       $"(scripts={detectedCp.ScriptsInspected}, sjisScore={detectedCp.SjisScore}, " +
                       $"sjisKana={detectedCp.SjisKanaCount}, sjisInvalid={detectedCp.SjisInvalidCount}, " +
                       $"gbkScore={detectedCp.GbkScore}, gbkCommon={detectedCp.GbkCommonCount}, " +
                       $"gbkInvalid={detectedCp.GbkInvalidCount}, utf8Score={detectedCp.Utf8Score}, " +
                       $"utf8Multi={detectedCp.Utf8MultiByteCount}, utf8Invalid={detectedCp.Utf8InvalidCount}, " +
                       $"reason={detectedCp.Reason})");
            }
            else
            {
                codePage = NormalizeExplicitCodePage(cfg.CodePage);
                Sys4TextEncoding.SetActiveCodePage(codePage);
                Log(0, $"[eushully] explicit text codepage = {FormatCodePage(codePage)}");
            }
        }

        var shared = new SharedProfile();
        var audioMixerSettings = new AudioMixerSettings();
        INativeDatStore? nativeSaveStore = null;
        Sys4RegIniStore? settingsStore = null;

        // Even if a Chinese patch altered SYS4INI's title (IdentityMatched == false), still enable saves cleanly
        // when the profile's own persistence policy allows writes!
        if (selectedProfile.Profile.Persistence.WritesEnabled)
        {
            NativeSaveIdentity saveIdentity = catalog.IsSys5
                ? persistence.NativeIdentity.WithAdditionalGameIds([catalog.Title])
                : persistence.NativeIdentity.WithCatalogTitleBytes(catalog.RawTitleBytes.Span);
            nativeSaveStore = new DirectoryNativeDatStore(persistence.NativePaths.SaveDirectory, saveIdentity);
            foreach (SharedProfileLoadFailure failure in shared.LoadRecovering(nativeSaveStore))
            {
                try
                {
                    IReadOnlyList<string> moved = nativeSaveStore.SetAsideUnreadable(failure.File);
                    string movedSuffix = moved.Count > 0 ? $" (set aside: {string.Join(", ", moved)})" : "";
                    Log(1, $"[persistence] {failure.File} unreadable, starting empty{movedSuffix}: {failure.Error.Message}");
                }
                catch (Exception ex)
                {
                    Log(1, $"[persistence] {failure.File} unreadable and could not be set aside ({ex.Message}): {failure.Error.Message}");
                }
            }
            try
            {
                settingsStore = Sys4RegIniStore.ForPath(
                    catalog.StartupSettings, persistence.NativePaths.Sys4RegIniPath, build.Rules.Settings);
                audioMixerSettings = settingsStore.Load();
                shared.ReadMessageSkipEnabled = settingsStore.LoadReadTextSkip();
            }
            catch (Exception ex)
            {
                Log(1, $"[settings] load failed, using defaults: {ex.Message}");
            }
            audioMixerSettings.Changed += snapshot =>
            {
                try { settingsStore?.Save(snapshot); }
                catch (Exception ex) { Log(1, $"[settings] save failed: {ex.Message}"); }
            };
        }

        _saves = new SavesAndSettings(shared, nativeSaveStore, settingsStore, noSaveDat: false, log: m => Log(1, m));
        _shell = new ShellServices(settingsStore, window: _frontEnd, dialogs: _frontEnd, print: m => Log(0, m));

        shared.ConfigureCatalogUnlockSlots(
            catalog.RawSlots.Count,
            catalog.AppendPacks.Select(pair => new KeyValuePair<int, int>(pair.Key, pair.Value.RawSlots.Count)));
        IAssetStore trackedStore = new CatalogTrackingAssetStore(
            rawAssetStore, entry => shared.MarkCatalogResourceOpened(entry.PackedId));

        var scripts = new Sys4ScriptProvider(opcodeTable, catalog, trackedStore,
            cacheBudgetBytes: ScriptCacheBudgetBytes, maxCachedScripts: MaxCachedScripts);
        _scripts = scripts;
        Script bootScript = scripts.RequireByName(bootName);
        var resources = new ResourceMap(scripts.Catalog, trackedStore, msg => Log(1, msg), allowBmpAsAgf: true);

        GameFont? gameFont = GameFont.Load(catalog, trackedStore, msg => Log(1, msg));
        if (gameFont != null)
        {
            try
            {
                gameFont.AddTo(_glyphRasterizer);
                Log(0, $"[text] registered catalog font {gameFont.FaceName} ({gameFont.FileName})");
            }
            catch (Exception ex)
            {
                Log(1, $"[text] catalog font warning: {ex.Message}");
            }
        }

        var skipAndAutoNative = SkipAndAuto.WithSystemClock(new SkipAndAutoSettings(
            CancelMessageSkipOnClick: catalog.StartupSettings.CancelMessageSkipOnClick,
            CoexistMessageSkip: catalog.StartupSettings.CoexistMessageSkip,
            FastForwardOpMicroseconds: SkipAndAutoSettings.NativeFastForwardOpMicroseconds,
            FastForwardPageMicroseconds: SkipAndAutoSettings.NativeFastForwardPageMicroseconds));
        if (settingsStore != null) skipAndAutoNative.ReadSettings(settingsStore);
        _skip = skipAndAutoNative;
        _opcodeTable = opcodeTable;

        _audioAssets = new ResourceAudioAssets(
            resources, m => Log(0, m),
            soundEffectCacheBudgetBytes: SoundEffectCacheBudgetBytes,
            voiceCacheBudgetBytes: VoiceCacheBudgetBytes);
        _audio = new Audio(_audioDevice, _audioAssets,
                           _clock, skipAndAutoNative, audioMixerSettings, settingsStore,
                           timeline: null, rules: build.Rules.Audio);
        var engineTick = new EngineTick(_audio, timeline: null);
        _graphics = new Graphics(resources, _clock, _canvas, timeline: null, print: m => Log(0, m),
                                 decodedImageBudgetBytes: gameDecodedBudgetBytes,
                                 managedMemoryCapacityBytes: ManagedMemoryCapacityBytes)
        {
            DrawMode = catalog.StartupSettings.DrawMode,
            SpriteAlphaTest = build.Rules.Gfx.SpriteAlphaTest,
            GuardsFrameSurface = build.Rules.Gfx.GuardsFrameSurface,
            CameraHandsEffectsTheView = build.Rules.Gfx.CameraHandsEffectsTheView,
            PixelShaderLevel = Graphics.PixelShaderLevelFor(settingsStore?.LoadInt("display", "PixelShader", -1) ?? -1),
            TextureBits = settingsStore?.LoadInt("display", "TextureBit", 32) ?? 32,
            DeferDecodeOnLoad = true,
        };
        _graphics.SetAuxiliaryCacheBudgets(ColorKeyedImageBudgetBytes, DecodedAlphaMaskBudgetBytes);
        _graphics.SetLive2DModelCacheBudget(Live2DModelCacheBudgetBytes);
        if (_gpuSubmitter != null)
            _graphics.AttachGpuStaticTextureIndex(_gpuSubmitter);
        _audioAssets.SetMemoryPressureHandler(_graphics.RecoverMemoryPressure);
        scripts.SetMemoryPressureHandler(_graphics.RecoverMemoryPressure);
#if EUSHULLY_SWITCH
        IMovieDecoderFactory? movieDecoders = null;
#else
        IMovieDecoderFactory? movieDecoders = movieAudio == null ? null : new FfmpegMovieDecoderFactory();
#endif
        _movies = new Movies(_graphics, new ResourceMovieAssets(resources), decoders: movieDecoders, sound: movieAudio,
                             catalog.StartupSettings.DependMovieSound, timeline: null, print: m => Log(0, m));
        _locator = PageLocatorState.Open(Path.GetFileNameWithoutExtension(bootName), null, out _);

        _text = new TextManager(
            _graphics, skipAndAutoNative, _clock,
            new TextDevices(
                _glyphRasterizer, build.Rules.Text.GlyphCoverage,
                GameplayCacheCapacity: GlyphCacheCapacity,
                Presented: null,
                PresentedCacheCapacity: GlyphCacheCapacity,
                FontFamilies: () => FontFamilyCatalog.Build(
                    new OpenTypeFontFamilySource(installedFonts.Value),
                    catalog.StartupSettings.UseProportionalFont,
                    catalog.StartupSettings.ValidFontCheckers),
                FontMetrics: _glyphRasterizer),
            build.Rules.Text.Ruby.For(catalog.StartupSettings, settingsStore?.RubyShiftMode),
            blankExtentMode: catalog.StartupSettings.BlankExtentMode == 1,
            settings: settingsStore, locator: _locator, timeline: null,
            lineEnd: build.Rules.Text.LineEnd.For(catalog.StartupSettings),
            extendedGlyphFace: build.Rules.Text.ExtendedGlyphFace,
            aspectCalibration: build.Rules.Text.AspectCalibration,
            publisherGrowsGlyphCells: build.Rules.Text.PublisherGrowsGlyphCells,
            publisherMovesAliasedEffectGlyphs: build.Rules.Text.PublisherMovesAliasedEffectGlyphs,
            layoutPublishersGrowOnce: build.Rules.Text.LayoutPublishersGrowOnce,
            dashStrip: build.Rules.Text.DashStrip,
            liveTextRedraw: build.Rules.Text.LiveTextRedraw,
            liveTextRedrawFirstLayout: build.Rules.Text.LiveTextRedrawFirstLayout,
            liveTextRedrawClearsEmptyLayouts: build.Rules.Text.LiveTextRedrawClearsEmptyLayouts,
            fontSizes: build.Rules.Text.FontSizes)
        {
            MaxEmittedEntries = 4096,
        };

        _waits = new InputAndWaits(
            skipAndAutoNative, _audio, engineTick, _graphics, _movies, _shell, _text, _clock, _locator,
            timeline: null, synchronizeExplicitPresentation: true,
            settings: settingsStore, cursors: resources, cursor: _frontEnd, saves: _saves)
        {
            SleepScale = 1.0,
            ClickOnUp = catalog.StartupSettings.ClickOnUp,
            WheelAdvanceBits = build.Rules.Input.WheelAdvanceBits,
            EffectSkipBits = build.Rules.Input.EffectSkipBits,
            WheelKeyDownAction = catalog.StartupSettings.WheelKeyDownAction,
        };

        var vmOptions = new VmOptions(
            EmitCap: int.MaxValue,
            MaxSteps: long.MaxValue,
            IgnoreExitRequests: false,
            CreateObject: catalog.StartupSettings.CreateObject,
            AutoFreeTex: catalog.StartupSettings.AutoFreeTex,
            WheelKeyUpAction: catalog.StartupSettings.WheelKeyUpAction,
            WheelKeyDownAction: catalog.StartupSettings.WheelKeyDownAction,
            GameVersion: ResolveGameVersion(catalog.StartupSettings),
            HWheelKeyUpAction: catalog.StartupSettings.HWheelKeyUpAction,
            HWheelKeyDownAction: catalog.StartupSettings.HWheelKeyDownAction,
            TransferMusicVolume: catalog.StartupSettings.TransferMusicVolume,
            NativeStringCodePage: codePage)
        {
            ProfileId = selectedProfile.Profile.Id,
            ProbeMode = false,
        };

#if EUSHULLY_ANDROID || EUSHULLY_IOS
        // Bound op 0xcf catch-up bursts on mobile so a heavy map/load frame never spirals into 127 catch-ups.
        VirtualMachine.MaxQueuedCatchUpsLimit = 8;
#endif
        _vm = new VirtualMachine(
            bootScript, opcodeTable, _waits, vmOptions, scripts,
            saves: _saves, shell: _shell, build: build,
            skipAndAuto: skipAndAutoNative, audio: _audio, tick: engineTick,
            graphics: _graphics, movies: _movies, text: _text);

        _aiCaptureListener = new AiCaptureTextListener(_cbs);
        _aiMessageIndex = new NativeMessageIndex(_opcodeTable);
        _text.Listen(_aiCaptureListener);

        _graphics.SetMemoryPressureHandler(() => ShedHostCachesUnderMemoryPressure(scripts));

        _engineThread = StartEngineThread();
        }
        catch
        {
            try { _movies?.Shutdown(); } catch { }
            try { _waits?.Dispose(); } catch { }
            try { _locator?.Dispose(); } catch { }
            try
            {
                lock (_gpuGate)
                {
                    _gpuSubmitter?.Dispose();
                    _gpuSubmitter = null;
                }
            }
            catch { }
            try { _assetStore?.Dispose(); } catch { }
            if (_pixelBufferHandle.IsAllocated)
                _pixelBufferHandle.Free();
            throw;
        }
    }

    private void ShedRenderThreadCachesUnderMemoryPressure()
    {
        // Thread-safe subset callable from the SDL render thread (GpuFrameSubmitter OOM recovery).
        _scripts?.ClearCache();
        _audioAssets?.ClearSoundEffectCache();
        _audioAssets?.ClearVoiceCache();
        _gpuSubmitter?.ReleaseIdleScratch();
        Interlocked.Exchange(ref _pendingTrimLevel, Math.Max(Volatile.Read(ref _pendingTrimLevel), 2));
    }

    private void ShedHostCachesUnderMemoryPressure(Sys4ScriptProvider? scripts)
    {
        // Keep this callback allocation-free so it can never throw OutOfMemoryException before GC.Collect runs.
        scripts?.ClearCache();
        _audioAssets?.ClearSoundEffectCache();
        _audioAssets?.ClearVoiceCache();
        _text.ClearGlyphCaches();
        _gpuSubmitter?.ReleaseIdleScratch();
        if (_renderer != null)
        {
            if (Monitor.TryEnter(_softwareRenderGate))
            {
                try
                {
                    _trimRendererCachePending = false;
                    _renderer.ForgetPreparedPixels();
                }
                finally { Monitor.Exit(_softwareRenderGate); }
            }
            else
            {
                _trimRendererCachePending = true;
            }
        }
    }

    private Thread StartEngineThread()
    {
        var thread = new Thread(() =>
        {
            try
            {
                NativeAcceleration.ConfigureEngineThread?.Invoke();
                _waits.RunEngine(() => _vm.Run());
            }
            catch (Exception ex)
            {
                _vmFailure = ex;
                string formatted;
                try
                {
                    formatted = FormatBoundedError(ex.ToString());
                }
                catch
                {
                    formatted = ex is OutOfMemoryException ? "Out of memory" : ex.GetType().Name;
                }
                _lastError = formatted;
                try { Log(2, $"[vm] exception: {formatted}"); } catch { }
            }
            finally
            {
                _done = true;
            }
        }, EngineThreadStackBytes)
        {
            Name = "ome-engine",
            IsBackground = true,
        };
        thread.Start();
        return thread;
    }

    public int StepFrame(int timeoutMs, out byte* outPixels, out int outW, out int outH)
    {
        outPixels = null;
        outW = _canvas.Width;
        outH = _canvas.Height;
        if (_disposed) return -1;
        // Check VM termination BEFORE RunFrameTurn: once the engine thread exits (_engineThreadId == 0),
        // RunFrameTurn runs PresentTurn synchronously on the caller thread, so any infinite cyclic
        // animation (ContinuousChannel) would return frame != null forever and mask a VM halt as a 60 FPS freeze.
        if (_done) return ResolveCompletedSessionStatus();

        int trimLevel = Interlocked.Exchange(ref _pendingTrimLevel, 0);
        if (trimLevel > 0)
        {
            if (!_waits.TryInvoke(() =>
            {
                _graphics.RecoverMemoryPressure();
                if (trimLevel >= 2)
                    _graphics.RequestPresentation();
                return true;
            }, 10, out _))
            {
                // Engine thread busy: preserve pending trim so it runs on the next available turn.
                int cur = Volatile.Read(ref _pendingTrimLevel);
                if (trimLevel > cur)
                    Interlocked.CompareExchange(ref _pendingTrimLevel, trimLevel, cur);
            }
        }
        if (Volatile.Read(ref _redrawPending) != 0 || Volatile.Read(ref _redrawClearPending) != 0)
        {
            _waits.TryInvoke(() =>
            {
                ApplyPendingRedrawOnEngineThread();
                return true;
            }, 10, out _);
        }
        if (Volatile.Read(ref _aiInjectStateDirty) != 0)
        {
            _waits.TryInvoke(() =>
            {
                ApplyPendingAiInjectStateOnEngineThread();
                return true;
            }, 10, out _);
        }
        _aiTranslateFilter?.FlushPendingHudPrefetchIfDue();

        _movies.ServiceFrame(++_renderFrameCount);
        long lowerT0 = Stopwatch.GetTimestamp();
        FrameDescription? frame = _waits.RunFrameTurn(null, null, null, Math.Clamp(timeoutMs, 1, 32), out _);
        Volatile.Write(ref _lastLowerUs, ElapsedMicroseconds(lowerT0));
        Volatile.Write(ref _lastDrawUs, 0);
        if (_trimRendererCachePending && _renderer != null)
        {
            lock (_softwareRenderGate)
            {
                if (_trimRendererCachePending)
                {
                    _trimRendererCachePending = false;
                    _renderer.ForgetPreparedPixels();
                }
            }
        }
        if (frame != null)
        {
            bool gpuSubmitted = false;
            bool gpuResidentMiss = false;
            bool frameClearedBackbuffer = !frame.PreserveExistingPixels;
            int frameW = frame.Width;
            int frameH = frame.Height;
            long drawT0 = Stopwatch.GetTimestamp();
            try
            {
                lock (_gpuGate)
                {
                    if (_gpuSubmitter != null)
                    {
                        gpuResidentMiss = _gpuSubmitter.Submit(frame);
                        gpuSubmitted = true;
                    }
                }
                if (!gpuSubmitted)
                {
                    if (_disposed || _renderer == null || !_pixelBufferHandle.IsAllocated)
                        return -1;
                    lock (_softwareRenderGate)
                    {
                        if (_trimRendererCachePending)
                        {
                            _trimRendererCachePending = false;
                            _renderer.ForgetPreparedPixels();
                        }
                        try
                        {
                            _renderer.Draw(frame);
                        }
                        catch (OutOfMemoryException)
                        {
                            _renderer.ForgetPreparedPixels();
                            ShedRenderThreadCachesUnderMemoryPressure();
                            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
                            RequestRedraw(clearBackbuffer: frameClearedBackbuffer);
                            return 0;
                        }
                    }
                }
            }
            finally
            {
                Volatile.Write(ref _lastDrawUs, ElapsedMicroseconds(drawT0));
                frame.Clear();
            }
            if (gpuSubmitted)
            {
                if (gpuResidentMiss)
                {
                    if (++_consecutiveGpuResidentMisses <= MaxConsecutiveGpuResidentMisses)
                    {
                        RequestRedraw(clearBackbuffer: frameClearedBackbuffer);
                        return 2;
                    }
                    Log(1, $"[render] GPU resident-miss redraw cap ({MaxConsecutiveGpuResidentMisses}) reached; presenting frame");
                }
                _consecutiveGpuResidentMisses = 0;
                outPixels = null;
                outW = frameW;
                outH = frameH;
                return 1;
            }
            if (_disposed || _renderer == null || !_pixelBufferHandle.IsAllocated)
                return -1;
            _consecutiveGpuResidentMisses = 0;
            outPixels = (byte*)_pixelBufferHandle.AddrOfPinnedObject();
            outW = _renderer.Width;
            outH = _renderer.Height;
            return 1;
        }

        if (_done) return ResolveCompletedSessionStatus();
        return _waits.IsScriptBurstActive ? 2 : 0;
    }

    private int ResolveCompletedSessionStatus()
    {
        if (_vmFailure != null)
        {
            if (string.IsNullOrEmpty(_lastError))
            {
                try { _lastError = FormatBoundedError(_vmFailure.ToString()); }
                catch { _lastError = _vmFailure is OutOfMemoryException ? "Out of memory" : _vmFailure.GetType().Name; }
            }
            return -2;
        }
        if (_vm.CompatibilityFailure is { } compat)
        {
            string formatted = FormatBoundedError(compat.ToString());
            _lastError = formatted;
            Log(2, $"[vm] compatibility failure: {formatted}");
            return -2;
        }
        if (_vm.HaltReason is { } halt && halt != "exit" && halt != "exit-request")
        {
            string formatted = FormatBoundedError(halt);
            _lastError = formatted;
            Log(2, $"[vm] halted: {formatted}");
            return -2;
        }
        return -1;
    }

    public void PointerMoved(int x, int y) => _waits.PointerMoved(x, y);
    public void MouseButton(int button, bool pressed, int x, int y) => _waits.MouseButton(button, pressed, x, y);
    public void TouchButton(int button, bool pressed, int x, int y) => _waits.TouchButton(button, pressed, x, y);
    public void CancelTouch() => _waits.CancelTouchInput();
    public void MouseWheel(int delta) => _waits.MouseWheel(delta);
    public void MouseHorizontalWheel(int delta) => _waits.MouseHorizontalWheel(delta);
    public void Key(int vk, bool pressed) => _waits.Key(vk, pressed);
    public void JoystickButton(int btn, bool pressed) => _waits.JoystickButton(btn, pressed);
    public void JoystickPov(int pov) => _waits.JoystickPov(pov);
    public void JoystickAxis(int axis, float value) => _waits.JoystickAxis(axis, value);

    public void SetSpeed(float speed)
    {
        if (float.IsFinite(speed) && speed > 0f)
            _clock.Speed = Math.Clamp(speed, 0.05, 8.0);
    }

    public float GetSpeed() => (float)_clock.Speed;

    public void SetCtrlSkip(bool held) => _waits.Key(0x11, held);

    public void SetAiCaptureEnabled(bool enabled)
    {
        if (_disposed) return;
        _aiCaptureListener.SetEnabled(enabled);
    }

    public void SetAiInjectEnabled(bool enabled, bool preferSc)
    {
        if (_disposed) return;
        int packed = (enabled ? 1 : 0) | (preferSc ? 2 : 0);
        Volatile.Write(ref _aiInjectDesiredState, packed);
        Interlocked.Exchange(ref _aiInjectStateDirty, 1);
        _waits.TryInvoke(() =>
        {
            ApplyPendingAiInjectStateOnEngineThread();
            return true;
        }, 100, out _);
    }

    private void ApplyPendingAiInjectStateOnEngineThread()
    {
        if (Interlocked.Exchange(ref _aiInjectStateDirty, 0) == 0) return;
        int desired = Volatile.Read(ref _aiInjectDesiredState);
        if (desired == _aiInjectAppliedState)
            return;

        _aiInjectAppliedState = desired;
        bool enabled = (desired & 1) != 0;
        bool preferSc = (desired & 2) != 0;

        _glyphRasterizer.SetPreferScOverride(enabled && preferSc);
        if (enabled && _cbs.AiTranslateSync != null)
        {
            var filter = new AiTranslateTextFilter(_cbs, _vm, _skip, _opcodeTable, _aiMessageIndex);
            _aiTranslateFilter = filter;
            var language = new TextLanguage("x-ai", [])
            {
                LineBreak = LineBreakMode.Words,
                Overflow = TextOverflow.Shrink,
                MinFitScale = 0.75,
            };
            _text.PresentsText = true;
            _text.Presenter = new TextPresenter(
                language,
                filters: [filter],
                misses: null,
                cacheCapacity: TextPresenter.DefaultCacheCapacity,
                messages: _aiMessageIndex,
                cacheMisses: false);
        }
        else
        {
            _aiTranslateFilter = null;
            _text.Presenter = null;
            _text.PresentsText = false;
        }
        _text.ClearGlyphCaches();
        _graphics.RequestPresentation();
    }

    public void RequestReturnToTitle() => _waits.InterruptForRootReload();

    public void RequestRedraw() => RequestRedraw(clearBackbuffer: false);

    private void RequestRedraw(bool clearBackbuffer)
    {
        if (clearBackbuffer)
            Interlocked.Exchange(ref _redrawClearPending, 1);
        Interlocked.Exchange(ref _redrawPending, 1);
        _waits.TryInvoke(() =>
        {
            ApplyPendingRedrawOnEngineThread();
            return true;
        }, 50, out _);
    }

    private void ApplyPendingRedrawOnEngineThread()
    {
        int pending = Interlocked.Exchange(ref _redrawPending, 0);
        int needClear = Interlocked.Exchange(ref _redrawClearPending, 0);
        if (pending == 0 && needClear == 0)
            return;
        if (needClear != 0)
            RearmBackbufferClearOnEngineThread();
        _graphics.RequestPresentation();
    }

    private void RearmBackbufferClearOnEngineThread()
    {
        _graphics.RestoreBackbufferClearPending();
    }

    /// <summary>Responds to OS memory-pressure / background trim notifications (safe to call from any thread).</summary>
    public void TrimMemory(int level)
    {
        if (_disposed || level <= 0) return;
        _scripts?.ClearCache();
        _audioAssets?.ClearSoundEffectCache();
        _audioAssets?.ClearVoiceCache();
        _gpuSubmitter?.ReleaseIdleScratch();
        _trimRendererCachePending = true;
        if (level >= 2)
        {
            _gpuSubmitter?.InvalidateStaticTextures();
            Interlocked.Exchange(ref _redrawPending, 1);
        }
        int prev;
        do
        {
            prev = Volatile.Read(ref _pendingTrimLevel);
            if (prev >= level) break;
        }
        while (Interlocked.CompareExchange(ref _pendingTrimLevel, level, prev) != prev);

        // Attempt immediate engine-thread recovery if idle; otherwise StepFrame retries on the next turn.
        _waits.TryInvoke(() =>
        {
            Interlocked.Exchange(ref _pendingTrimLevel, 0);
            _graphics.RecoverMemoryPressure();
            return true;
        }, 15, out _);
    }

    /// <summary>Flushes dirty shared-profile metadata (SAVE.DAT) to disk on the engine thread (safe from any thread).</summary>
    public void FlushSaves()
    {
        if (_disposed || _selftest) return;
        _waits.TryInvoke(() => _saves.FlushSharedProfileIfDirty(force: true), 500, out _);
    }

    public void ResetGpuTextures()
    {
        lock (_gpuGate)
        {
            if (_gpuSubmitter != null && !_disposed)
            {
                GpuFrameSubmitter old = _gpuSubmitter;
                // Allocate replacement BEFORE disposing old so an OOM cannot leave a permanently disposed submitter.
                var replacement = new GpuFrameSubmitter(_cbs, _gpuTextureBudgetBytes, ShedRenderThreadCachesUnderMemoryPressure);
                _gpuSubmitter = replacement;
                _graphics.AttachGpuStaticTextureIndex(replacement);
                old.ForgetStaticTextures();
                old.Dispose();
            }
        }
        RequestRedraw();
    }

    public void GetStepTimings(out int lowerUs, out int drawUs)
    {
        lowerUs = Volatile.Read(ref _lastLowerUs);
        drawUs = Volatile.Read(ref _lastDrawUs);
    }

    private static int ElapsedMicroseconds(long startTimestamp)
    {
        long ticks = Stopwatch.GetTimestamp() - startTimestamp;
        if (ticks <= 0) return 0;
        long us = (long)(ticks * (1_000_000.0 / Stopwatch.Frequency));
        return us >= int.MaxValue ? int.MaxValue : (int)us;
    }

    public bool IsWaiting => _waits.IsWaiting;
    public bool IsModalMoviePlaying => _waits.IsModalMovieWaiting;
    public void SetMoviesPaused(bool paused) => _movies.SetPaused(paused);
    public long Steps => _vm.Steps;
    public string LastError => _lastError;

    internal void SetLastError(string? text)
    {
        _lastError = FormatBoundedError(text);
    }

    internal static string FormatBoundedError(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return "";
        if (text.Length <= MaxErrorChars)
            return text;
        const string suffix = "\n... (truncated)";
        int limit = MaxErrorChars - suffix.Length;
        if (limit > 0 && char.IsHighSurrogate(text[limit - 1]))
            limit--;
        return string.Concat(text.AsSpan(0, Math.Max(0, limit)), suffix);
    }

    public bool TryReadGlobalInt(int addr, out long value)
    {
        if (_waits.TryInvoke(() => _vm.Memory.Integer(addr), 200, out long result))
        {
            value = result;
            return true;
        }
        value = 0;
        return false;
    }

    public bool TryWriteGlobalInt(int addr, long value)
    {
        return _waits.TryInvoke(() =>
        {
            if (string.Equals(ProfileId, "fukan", StringComparison.OrdinalIgnoreCase))
                FukanModifierSync.WriteGlobalInt(_vm.Memory, addr, value);
            else if (string.Equals(ProfileId, "ladea", StringComparison.OrdinalIgnoreCase))
                LadeaModifierSync.WriteGlobalInt(_vm.Memory, addr, value);
            else
                _vm.Memory.SetInteger(addr, value);
            _graphics.RequestPresentation();
            return true;
        }, 200, out _);
    }

    public int TryReadGlobalString(int addr, byte* outUtf8, int outCap)
    {
        if (outUtf8 == null || outCap <= 0)
            return -1;
        if (!_waits.TryInvoke(() => _vm.Memory.String(addr), 500, out string result))
        {
            outUtf8[0] = 0;
            return -1;
        }
        int nul = result.IndexOf('\0');
        if (nul >= 0)
            result = result[..nul];
        return NativeUtf8.Write(result, outUtf8, outCap);
    }

    public int TryReadGlobalIntBatch(int* addrs, int count, long* outVals)
    {
        int n = Math.Clamp(count, 0, MaxBatchCount);
        if (n == 0)
            return 0;
        if (addrs == null || outVals == null)
            return -1;

        nint addrsPtr = (nint)addrs;
        nint valsPtr = (nint)outVals;
        return _waits.TryInvoke(() =>
        {
            int* pAddrs = (int*)addrsPtr;
            long* pVals = (long*)valsPtr;
            ScriptMemory mem = _vm.Memory;
            for (int i = 0; i < n; i++)
                pVals[i] = mem.Integer(pAddrs[i]);
            return n;
        }, 500, out int read) ? read : -1;
    }

    public int TryWriteGlobalIntBatch(int* addrs, long* vals, int count)
    {
        int n = Math.Clamp(count, 0, MaxBatchCount);
        if (n == 0)
            return 0;
        if (addrs == null || vals == null)
            return -1;

        nint addrsPtr = (nint)addrs;
        nint valsPtr = (nint)vals;
        return _waits.TryInvoke(() =>
        {
            int* pAddrs = (int*)addrsPtr;
            long* pVals = (long*)valsPtr;
            ScriptMemory mem = _vm.Memory;
            bool isFukan = string.Equals(ProfileId, "fukan", StringComparison.OrdinalIgnoreCase);
            bool isLadea = !isFukan && string.Equals(ProfileId, "ladea", StringComparison.OrdinalIgnoreCase);
            for (int i = 0; i < n; i++)
            {
                if (isFukan)
                    FukanModifierSync.WriteGlobalInt(mem, pAddrs[i], pVals[i]);
                else if (isLadea)
                    LadeaModifierSync.WriteGlobalInt(mem, pAddrs[i], pVals[i]);
                else
                    mem.SetInteger(pAddrs[i], pVals[i]);
            }
            _graphics.RequestPresentation();
            return n;
        }, 1000, out int written) ? written : -1;
    }

    public int TryQueryItemsJson(
        int nameBase, int nameStride, int nameOffset,
        int stockBase, int catBase, int auxBase, int aux2Base,
        int minId, int maxId, byte* outJson, int outCap)
    {
        if (outJson == null || outCap < 3)
        {
            if (outJson != null && outCap > 0)
                outJson[0] = 0;
            return -1;
        }

        nint outPtr = (nint)outJson;
        if (!_waits.TryInvoke(() =>
        {
            byte* pOut = (byte*)outPtr;
            int maxContentLen = outCap - 2; // reserve closing ']' and NUL
            int pos = 0;
            pOut[pos++] = (byte)'[';

            if (minId <= maxId)
            {
                ScriptMemory mem = _vm.Memory;
                if (mem.Strings.Count > 0)
                {
                    long spanLong = (long)maxId - minId;
                    int span = spanLong > MaxQueryItemSpan ? MaxQueryItemSpan : (int)spanLong;
                    byte[] scratch = new byte[512];
                    int writtenItems = 0;

                    for (int offset = 0; offset <= span; offset++)
                    {
                        int id = minId + offset;
                        long nameAddrLong = (long)nameBase + (long)id * nameStride + nameOffset;
                        if (nameAddrLong < int.MinValue || nameAddrLong > int.MaxValue)
                            continue;

                        string name = mem.String((int)nameAddrLong);
                        if (name.Length == 0)
                            continue;
                        int nul = name.IndexOf('\0');
                        if (nul >= 0)
                            name = name[..nul];
                        if (string.IsNullOrWhiteSpace(name))
                            continue;

                        long cat = 0;
                        if (catBase >= 0)
                        {
                            long catAddrLong = (long)catBase + (long)id * nameStride + nameOffset;
                            if (catAddrLong >= int.MinValue && catAddrLong <= int.MaxValue)
                                cat = mem.Integer((int)catAddrLong);
                        }
                        long aux = 0;
                        if (auxBase >= 0)
                        {
                            long auxAddrLong = (long)auxBase + id;
                            if (auxAddrLong >= int.MinValue && auxAddrLong <= int.MaxValue)
                                aux = mem.Integer((int)auxAddrLong);
                        }
                        long aux2 = 0;
                        if (aux2Base >= 0)
                        {
                            long aux2AddrLong = (long)aux2Base + id;
                            if (aux2AddrLong >= int.MinValue && aux2AddrLong <= int.MaxValue)
                                aux2 = mem.Integer((int)aux2AddrLong);
                        }
                        long stock = 0;
                        if (stockBase >= 0)
                        {
                            long stockAddrLong = (long)stockBase + id;
                            if (stockAddrLong >= int.MinValue && stockAddrLong <= int.MaxValue)
                                stock = mem.Integer((int)stockAddrLong);
                        }

                        int entryLen = FormatItemJsonEntry(ref scratch, writtenItems > 0, id, name, cat, aux, aux2, stock);
                        if (pos + entryLen > maxContentLen)
                            break;

                        fixed (byte* pScratch = scratch)
                        {
                            Buffer.MemoryCopy(pScratch, pOut + pos, maxContentLen - pos, entryLen);
                        }
                        pos += entryLen;
                        writtenItems++;
                    }
                }
            }

            pOut[pos++] = (byte)']';
            pOut[pos] = 0;
            return pos;
        }, 1000, out int written))
        {
            outJson[0] = 0;
            return -1;
        }

        return written;
    }

    public int ScanGlobalInts(int mode, long targetValue, int maxAddr, int* outAddrs, long* outVals, int maxResults)
    {
        if (mode < ScanModeReset || mode > ScanModeRefresh)
            return -1;

        lock (_scanGate)
        {
            if (mode == ScanModeReset)
            {
                _scanAddrs.Clear();
                _scanAddrs.TrimExcess();
                _scanPrevVals.Clear();
                _scanPrevVals.TrimExcess();
                return 0;
            }

            bool hasIntTarget = targetValue >= int.MinValue && targetValue <= int.MaxValue;
            int intTarget = hasIntTarget ? (int)targetValue : 0;

            if (mode == ScanModeFirstExact)
            {
                int limit = maxAddr > 0
                    ? maxAddr
                    : (SavedIntLimit > 0 ? SavedIntLimit : DefaultScanIntLimit);
                if (limit > ScriptMemory.MaxPagedIntegerCapacity)
                    limit = ScriptMemory.MaxPagedIntegerCapacity;

                if (!_waits.TryInvoke(() =>
                {
                    _scanAddrs.Clear();
                    _scanPrevVals.Clear();
                    if (!hasIntTarget)
                        return 0;

                    int count = _vm.Memory.ScanIntegersExact(intTarget, limit, MaxScanCandidates, _scanAddrs);
                    if (count > 0)
                    {
                        CollectionsMarshal.SetCount(_scanPrevVals, count);
                        CollectionsMarshal.AsSpan(_scanPrevVals).Fill(intTarget);
                    }
                    return count;
                }, 1000, out int total))
                {
                    return -1;
                }

                CopyScanResults(total, outAddrs, outVals, maxResults);
                return total;
            }

            if (_scanAddrs.Count == 0)
                return 0;

            if (mode == ScanModeNextExact && !hasIntTarget)
            {
                _scanAddrs.Clear();
                _scanPrevVals.Clear();
                return 0;
            }

            if (!_waits.TryInvoke(() =>
            {
                ScriptMemory mem = _vm.Memory;
                int count = _scanAddrs.Count;
                Span<int> addrsSpan = CollectionsMarshal.AsSpan(_scanAddrs);
                Span<int> valsSpan = CollectionsMarshal.AsSpan(_scanPrevVals);
                int writeIdx = 0;

                for (int i = 0; i < count; i++)
                {
                    int addr = addrsSpan[i];
                    int prev = valsSpan[i];
                    int cur = unchecked((int)mem.Integer(addr));
                    bool keep = mode switch
                    {
                        ScanModeNextExact     => cur == intTarget,
                        ScanModeNextChanged   => cur != prev,
                        ScanModeNextUnchanged => cur == prev,
                        ScanModeNextIncreased => cur > prev,
                        ScanModeNextDecreased => cur < prev,
                        ScanModeRefresh       => true,
                        _                     => false,
                    };
                    if (keep)
                    {
                        addrsSpan[writeIdx] = addr;
                        valsSpan[writeIdx] = cur;
                        writeIdx++;
                    }
                }

                CollectionsMarshal.SetCount(_scanAddrs, writeIdx);
                CollectionsMarshal.SetCount(_scanPrevVals, writeIdx);
                return writeIdx;
            }, 1000, out int matched))
            {
                return -1;
            }

            CopyScanResults(matched, outAddrs, outVals, maxResults);
            return matched;
        }
    }

    private void CopyScanResults(int totalMatches, int* outAddrs, long* outVals, int maxResults)
    {
        if (maxResults <= 0 || totalMatches <= 0)
            return;
        if (outAddrs == null && outVals == null)
            return;

        int copyCount = Math.Min(totalMatches, maxResults);
        ReadOnlySpan<int> addrsSpan = CollectionsMarshal.AsSpan(_scanAddrs);
        ReadOnlySpan<int> valsSpan = CollectionsMarshal.AsSpan(_scanPrevVals);
        if (outAddrs != null)
        {
            for (int i = 0; i < copyCount; i++)
                outAddrs[i] = addrsSpan[i];
        }
        if (outVals != null)
        {
            for (int i = 0; i < copyCount; i++)
                outVals[i] = valsSpan[i];
        }
    }

    private static int FormatItemJsonEntry(
        ref byte[] buf, bool leadingComma, int id, string name,
        long cat, long aux, long aux2, long stock)
    {
        long neededLong = 128L + (long)name.Length * 6L;
        int maxNeeded = neededLong > int.MaxValue ? int.MaxValue : (int)neededLong;
        if (buf.Length < maxNeeded)
            buf = new byte[Math.Max(maxNeeded, buf.Length * 2)];

        Span<byte> span = buf;
        int p = 0;
        if (leadingComma)
            span[p++] = (byte)',';
        span[p++] = (byte)'[';

        Utf8Formatter.TryFormat(id, span[p..], out int n);
        p += n;
        span[p++] = (byte)',';
        span[p++] = (byte)'"';

        ReadOnlySpan<char> chars = name.AsSpan();
        while (!chars.IsEmpty)
        {
            OperationStatus status = Rune.DecodeFromUtf16(chars, out Rune rune, out int charsConsumed);
            chars = chars[charsConsumed..];
            if (status != OperationStatus.Done)
                rune = Rune.ReplacementChar;

            int v = rune.Value;
            switch (v)
            {
                case '"':
                    span[p++] = (byte)'\\';
                    span[p++] = (byte)'"';
                    break;
                case '\\':
                    span[p++] = (byte)'\\';
                    span[p++] = (byte)'\\';
                    break;
                case '\b':
                    span[p++] = (byte)'\\';
                    span[p++] = (byte)'b';
                    break;
                case '\f':
                    span[p++] = (byte)'\\';
                    span[p++] = (byte)'f';
                    break;
                case '\n':
                    span[p++] = (byte)'\\';
                    span[p++] = (byte)'n';
                    break;
                case '\r':
                    span[p++] = (byte)'\\';
                    span[p++] = (byte)'r';
                    break;
                case '\t':
                    span[p++] = (byte)'\\';
                    span[p++] = (byte)'t';
                    break;
                default:
                    if (v < 0x20)
                    {
                        span[p++] = (byte)'\\';
                        span[p++] = (byte)'u';
                        span[p++] = (byte)'0';
                        span[p++] = (byte)'0';
                        span[p++] = HexDigit(v >> 4);
                        span[p++] = HexDigit(v & 0xF);
                    }
                    else
                    {
                        p += rune.EncodeToUtf8(span[p..]);
                    }
                    break;
            }
        }

        span[p++] = (byte)'"';
        span[p++] = (byte)',';
        Utf8Formatter.TryFormat(cat, span[p..], out n);
        p += n;
        span[p++] = (byte)',';
        Utf8Formatter.TryFormat(aux, span[p..], out n);
        p += n;
        span[p++] = (byte)',';
        Utf8Formatter.TryFormat(aux2, span[p..], out n);
        p += n;
        span[p++] = (byte)',';
        Utf8Formatter.TryFormat(stock, span[p..], out n);
        p += n;
        span[p++] = (byte)']';
        return p;
    }

    private static byte HexDigit(int nibble)
        => (byte)(nibble < 10 ? ('0' + nibble) : ('a' + (nibble - 10)));

    internal void SignalShutdown()
    {
        _frontEnd.CancelPendingDialogs();
        _vm.RequestStop();
        _waits.Stop();
    }

    public void Dispose() => Dispose(allowMovieShutdown: true);

    internal void Dispose(bool allowMovieShutdown)
    {
        if (_disposed) return;
        _disposed = true;

        SignalShutdown();
        bool stopped = _engineThread.Join(TimeSpan.FromSeconds(5));
        if (!stopped)
        {
            Log(2, "[vm] engine thread did not exit within 5s");
        }

        if (!_selftest && stopped)
        {
            try
            {
                string? settingsError = _saves.FlushMessageSettingsOnShutdown(_text, _vm.SkipAndAuto);
                if (!string.IsNullOrEmpty(settingsError))
                    Log(1, $"[persistence] shutdown settings flush failed: {settingsError}");
                var flush = _saves.FlushSharedProfileOnShutdown();
                if (flush.Outcome == SharedProfileShutdownFlushOutcome.Failed)
                    Log(1, $"[persistence] shutdown flush failed: {flush.Error}");
                else
                    Log(0, $"[persistence] shutdown flush: {flush.Outcome}");
            }
            catch (Exception ex)
            {
                Log(1, $"[persistence] shutdown flush warning: {ex.Message}");
            }
        }

        lock (_gpuGate)
        {
            _gpuSubmitter?.Dispose();
            _gpuSubmitter = null;
        }
        lock (_scanGate)
        {
            _scanAddrs.Clear();
            _scanAddrs.TrimExcess();
            _scanPrevVals.Clear();
            _scanPrevVals.TrimExcess();
        }
        if (stopped)
        {
            if (allowMovieShutdown)
                _movies.Shutdown();
            _waits.Dispose();
            _locator.Dispose();
            _assetStore?.Dispose();
            if (_pixelBufferHandle.IsAllocated) _pixelBufferHandle.Free();
#if EUSHULLY_SWITCH
            _graphics.ForgetDecodedImages();
            ShedHostCachesUnderMemoryPressure(_scripts);
            AgfDecoder.ReleaseScratchBuffers();
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true);
#endif
        }
    }

    private void Log(int level, string msg)
    {
        if (_cbs.LogMsg == null) return;
        try
        {
            if (msg.Length <= 160)
            {
                byte* stackBuf = stackalloc byte[512];
                NativeUtf8.Write(msg, stackBuf, 512);
                _cbs.LogMsg(level, stackBuf);
                return;
            }
            byte[] bytes = Encoding.UTF8.GetBytes(msg + "\0");
            fixed (byte* p = bytes)
            {
                _cbs.LogMsg(level, p);
            }
        }
        catch
        {
            // Never let logging OOM propagate out of engine/host catch paths.
        }
    }

    private static string[] FindScriptRoots(string gameRoot, out string? maiDir)
    {
        var roots = new List<string>();
        maiDir = FindDirectoryCaseInsensitive(gameRoot, "mai");
        if (maiDir != null)
            foreach (string folder in new[] { "sc", "img" })
                if (FindDirectoryCaseInsensitive(maiDir, folder) is { } loose)
                    roots.Add(loose);
        roots.Add(gameRoot);
        return roots.ToArray();
    }

    private static string FindSys4Ini(string gameRoot)
    {
        return FindFileCaseInsensitive(gameRoot, "SYS5INI.BIN")
            ?? FindFileCaseInsensitive(gameRoot, "SYS4INI.BIN")
            ?? FindFileCaseInsensitive(gameRoot, "SYS3INI.BIN")
            ?? throw new FileNotFoundException($"SYS5INI.BIN / SYS4INI.BIN / SYS3INI.BIN not found in {gameRoot}");
    }

    private static string? FindFileCaseInsensitive(string dir, string fileName)
    {
        if (!Directory.Exists(dir)) return null;
        string direct = Path.Combine(dir, fileName);
        if (File.Exists(direct)) return direct;
        foreach (string entry in Directory.EnumerateFiles(dir))
        {
            if (Path.GetFileName(entry).Equals(fileName, StringComparison.OrdinalIgnoreCase))
                return entry;
        }
        return null;
    }

    private static string? FindDirectoryCaseInsensitive(string parent, string dirName)
    {
        if (!Directory.Exists(parent)) return null;
        string direct = Path.Combine(parent, dirName);
        if (Directory.Exists(direct)) return direct;
        foreach (string entry in Directory.EnumerateDirectories(parent))
        {
            if (Path.GetFileName(entry).Equals(dirName, StringComparison.OrdinalIgnoreCase))
                return entry;
        }
        return null;
    }

    private static SelectedGameProfile ResolveProfileWithFallback(string? explicitId, GameCatalogIdentity detected, string? iniPath = null)
    {
        string[] args = explicitId != null ? ["--game", explicitId] : [];
        try
        {
            return GameProfileSelection.Resolve(args, detected);
        }
        catch (ArgumentException) when (explicitId == null)
        {
            // Fallback for Chinese-patched SYS4INI.BIN/SYS3INI.BIN where title bytes were translated:
            // match by catalogRevision, disambiguating shared revisions (e.g. S4IC424) via savedPrefix bankDimensions (+0xf0).
            var revMatches = GameProfileRegistry.BuiltIn.Profiles
                .Where(p => p.CatalogIdentities.Any(c =>
                    c.CatalogRevision.Equals(detected.CatalogRevision, StringComparison.OrdinalIgnoreCase)))
                .ToArray();
            if (revMatches.Length == 1)
            {
                return new SelectedGameProfile(
                    revMatches[0], detected, GameProfileSelectionSource.Automatic,
                    IdentityMatched: true, ProbeMode: false);
            }
            if (revMatches.Length > 1 && iniPath != null && TryReadSavedBankPrefix(iniPath, out int[] dims))
            {
                var bankMatches = revMatches
                    .Where(p => p.Persistence.BankDimensions.ToArray().SequenceEqual(dims))
                    .ToArray();
                if (bankMatches.Length == 1)
                {
                    return new SelectedGameProfile(
                        bankMatches[0], detected, GameProfileSelectionSource.Automatic,
                        IdentityMatched: true, ProbeMode: false);
                }
            }
            throw;
        }
    }

    private static bool TryReadSavedBankPrefix(string iniPath, out int[] dims)
    {
        dims = [];
        try
        {
            using var fs = File.OpenRead(iniPath);
            if (fs.Length < 0x108) return false;
            Span<byte> head = stackalloc byte[8];
            if (fs.Read(head) < 8) return false;
            bool isSys5 = head[0] == (byte)'S' && head[1] == 0
                && head[2] == (byte)'5' && head[3] == 0
                && head[4] == (byte)'I' && head[5] == 0
                && (head[6] == (byte)'C' || head[6] == (byte)'N') && head[7] == 0;
            long bankOffset = isSys5 ? 0x1e0 : 0xf0;
            if (fs.Length < bankOffset + 24) return false;
            Span<byte> buf = stackalloc byte[24];
            fs.Position = bankOffset;
            if (fs.Read(buf) < 24) return false;
            dims = new int[6];
            for (int i = 0; i < 6; i++)
                dims[i] = BitConverter.ToInt32(buf.Slice(i * 4, 4));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string ResolveGameVersion(Sys4StartupSettings settings)
    {
        // Mirrors Ome.Engine.Frontend.Shell.GameVersionRule.Of (Ome.NativeHost does not reference Ome.Engine.Frontend).
        string guid = settings.GetValueOrDefault("VERREGPOS") ?? "";
        if (guid.Length == 0)
            return settings.GetValueOrDefault("GAMEVERSION") ?? "";
        return "1.00.0000";
    }

    private InstalledFontIndex ScanFonts(string? fontDirsRaw)
    {
        var files = new List<string>();
        var seenDirs = new HashSet<string>(StringComparer.Ordinal);

        void AddDir(string dir, bool recursive, Func<string, bool>? fileFilter = null)
        {
            if (string.IsNullOrWhiteSpace(dir) || !seenDirs.Add(dir) || !Directory.Exists(dir)) return;
            try
            {
                var opts = new EnumerationOptions
                {
                    RecurseSubdirectories = recursive,
                    IgnoreInaccessible = true,
                };
                foreach (string f in Directory.EnumerateFiles(dir, "*", opts))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext is not (".ttf" or ".otf" or ".ttc" or ".otc")) continue;
                    if (fileFilter != null && !fileFilter(Path.GetFileName(f))) continue;
                    files.Add(f);
                }
            }
            catch { /* ignore unreadable dirs */ }
        }

        if (!string.IsNullOrWhiteSpace(fontDirsRaw))
        {
            foreach (string dir in fontDirsRaw.Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                AddDir(dir, recursive: false);
            }
        }

        // On Android, /system/fonts holds 200+ unrelated Emoji/Arabic/Indic fonts. Only scan CJK/Gothic/Mincho/OEM
        // fallback fonts so startup/first-text never wastes time or LOH memory opening hundreds of irrelevant files.
        AddDir("/system/fonts", recursive: false, IsRelevantAndroidSystemFont);
        if (files.Count == 0)
        {
            foreach (string sysDir in SystemFontFiles.Directories())
            {
                AddDir(sysDir, recursive: true);
            }
        }

        if (files.Count == 0) return InstalledFontIndex.Empty;
        return InstalledFontIndex.Scan(files, m => Log(1, $"[font-scan] {m}"));
    }

    private static bool IsRelevantAndroidSystemFont(string fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return false;
        return fileName.Contains("CJK", StringComparison.OrdinalIgnoreCase)
            || fileName.Contains("Gothic", StringComparison.OrdinalIgnoreCase)
            || fileName.Contains("Mincho", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("DroidSansFallback", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("NotoSansJP", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("NotoSerifJP", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("NotoSansSC", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("NotoSerifSC", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("NotoSansTC", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("NotoSerifTC", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("SourceHan", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("MiSans", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("HarmonyOS", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("OPPOSans", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("OPlusSans", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("SysSans", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("HwChinese", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("MiLanPro", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("SEC_Serif", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("MTLc3m", StringComparison.OrdinalIgnoreCase)
            || fileName.StartsWith("wqy", StringComparison.OrdinalIgnoreCase)
            || fileName.Contains("SimHei", StringComparison.OrdinalIgnoreCase)
            || fileName.Contains("SimSun", StringComparison.OrdinalIgnoreCase);
    }

    private static (Script, IScriptProvider) BuildSelfTestScene(OpcodeTable table)
    {
        // Minimal synthetic SYS4415 script: sets a global integer, waits for input, then exits.
        Script script = ScriptAssembler.Assemble(
            table,
            "SELFTEST.BIN",
            [
                (0x55, [new Operand(3, 100), new Operand(0, 42)]),   // global[100] = 42
                (0x72, [new Operand(0, 0)]),                         // wait for input
                (0x2, []),                                           // exit
            ],
            []);
        return (script, new SingleScriptProvider(script));
    }

    private sealed class SingleScriptProvider(Script script) : IScriptProvider
    {
        public Script? GetById(long packedId) => packedId == 0 ? script : null;
        public Script? GetByName(string name)
            => name.Equals(script.Name, StringComparison.OrdinalIgnoreCase) ? script : null;
    }

    private sealed unsafe class AiCaptureTextListener(OmeHostCallbacks cbs) : ITextListener
    {
        private readonly OmeHostCallbacks _cbs = cbs;
        private volatile bool _enabled;
        private int _hasUnflushedText;

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            if (!enabled)
                Interlocked.Exchange(ref _hasUnflushedText, 0);
        }

        public void RunShown(AdvLiveTextRun run, int glyphDelayMilliseconds)
        {
            if (!_enabled || _cbs.AiTextCaptured == null) return;
            string text = run.Text;
            if (string.IsNullOrWhiteSpace(text)) return;
            byte[] utf8 = Encoding.UTF8.GetBytes(text);
            if (utf8.Length == 0) return;
            fixed (byte* ptr = utf8)
            {
                _cbs.AiTextCaptured('L', ptr, utf8.Length);
            }
            Volatile.Write(ref _hasUnflushedText, 1);
        }

        public void WaitIndicatorEnabled(bool enabled)
        {
            if (!enabled || !_enabled || _cbs.AiTextCaptured == null) return;
            if (Interlocked.Exchange(ref _hasUnflushedText, 0) != 0)
                _cbs.AiTextCaptured('F', null, 0);
        }

        public void LayoutCleared(int layoutSlot)
        {
            if (!_enabled || _cbs.AiTextCaptured == null) return;
            if (Interlocked.Exchange(ref _hasUnflushedText, 0) != 0)
                _cbs.AiTextCaptured('F', null, 0);
        }
    }

    private sealed class NativeMessageIndex : ITextMessageIndex
    {
        private readonly ConditionalWeakTable<Script, ScriptMessages> _tables = new();
        private readonly TextOpcodes? _opcodes;

        public NativeMessageIndex(OpcodeTable table)
        {
            try
            {
                _opcodes = TextOpcodes.FromTable(table);
            }
            catch (InvalidDataException)
            {
                int? showText = table.ByLabel("show-text");
                int? endTextLine = table.ByLabel("end-text-line");
                if (showText is { } show && endTextLine is { } end)
                {
                    var markers = new HashSet<int>();
                    if (table.ByLabel("comment") is { } comment) markers.Add(comment);
                    _opcodes = new TextOpcodes(show, table.ByLabel("display-furigana") ?? -1, end, markers);
                }
                else
                {
                    _opcodes = null;
                }
            }
        }

        public ScriptMessages? MessagesOf(Script script)
            => _opcodes is { } opcodes
                ? _tables.GetValue(script, loaded => MessageSegmenter.Segment(loaded, opcodes, ComputeBranchTargets(loaded)))
                : null;

        private static IReadOnlySet<int> ComputeBranchTargets(Script script)
        {
            var targets = new HashSet<int>();
            Instruction[] code = script.InstructionArray;
            for (int i = 0; i < code.Length; i++)
            {
                Instruction ins = code[i];
                Operand[] args = ins.ArgArray;
                switch (ins.Opcode)
                {
                    case 0x8c: // jmp(target)
                    case 0x8f: // call(target)
                    case 0xd5: // timed-callback-abort(target)
                        AddImmediateTarget(targets, args, 0);
                        break;
                    case 0x7b: // coroutine-save-yield-handlers(handlerA, handlerB)
                        AddImmediateTarget(targets, args, 0);
                        AddImmediateTarget(targets, args, 1);
                        break;
                    case 0xa0: // jcc(cond, trueTarget, falseTarget)
                    case 0xce: // timed-catchup-callback(interval, onTimeTarget, lateTarget)
                        AddImmediateTarget(targets, args, 1);
                        AddImmediateTarget(targets, args, 2);
                        break;
                    case 0x92:
                    case 0x95:
                    case 0xa2: // add-value-switch-case(value, target)
                    case 0xa3: // value-switch-jump(value, defaultTarget)
                    case 0xcc: // mouse_callback(mode, target)
                    case 0xfb: // joy_callback(mode, target)
                        AddImmediateTarget(targets, args, 1);
                        break;
                    case 0x102:
                        AddImmediateTarget(targets, args, 2);
                        break;
                    case 0xd4: // timed-callback(a, b, target1, target2)
                        AddImmediateTarget(targets, args, 2);
                        AddImmediateTarget(targets, args, 3);
                        break;
                    case 0x90: // hotspot(..., target5, target6, target7)
                        AddImmediateTarget(targets, args, 4);
                        AddImmediateTarget(targets, args, 5);
                        AddImmediateTarget(targets, args, 6);
                        break;
                }
            }
            targets.UnionWith(script.ScriptCallOffsets);
            targets.UnionWith(script.LocalCallOffsets);
            return targets;
        }

        private static void AddImmediateTarget(HashSet<int> targets, Operand[] args, int index)
        {
            if ((uint)index >= (uint)args.Length) return;
            Operand op = args[index];
            if (op.Type == 0 && op.Value is >= 0 and <= int.MaxValue)
                targets.Add((int)op.Value);
        }
    }

    private sealed unsafe class AiTranslateTextFilter : ITextFilter
    {
        private const int MaxLookaheadItems = 32;
        private const int MaxLookaheadScanMessages = 64;
        private const int MaxLookaheadScanInstructions = 512;
        private const int MaxPrefetchItemUtf8Bytes = 1500;
        private const int MaxHudSeenEntries = 2048;
        private const int HudBatchImmediateFlushCount = 12;
        private const long HudFlushIntervalMs = 80;
        private const long PrefetchDedupWindowMs = 3000;

        private readonly OmeHostCallbacks _cbs;
        private readonly VirtualMachine _vm;
        private readonly SkipAndAuto _skip;
        private readonly NativeMessageIndex _messages;
        private readonly int _showTextOp;
        private readonly int _displayFuriganaOp;
        private readonly int _drawStringOp;
        private readonly int _drawAdvStringOp;
        private readonly int _drawVerticalStringOp;

        // Engine-thread-only translation scratch & lookahead dedup state
        private readonly byte[] _translateOutBuf = new byte[16384];
        private Script? _lastPrefetchScript;
        private int _lastPrefetchKey = -1;
        private long _lastPrefetchMs;
        private Script? _lastFailedMsgScript;
        private int _lastFailedMsgIndex = -1;

        // Shared HUD prefetch queue (enqueued on engine thread, flushed on engine or SDL thread)
        private readonly object _hudLock = new();
        private readonly HashSet<string> _hudSeen = new(StringComparer.Ordinal);
        private readonly List<string> _hudPending = new(16);
        private volatile int _hudPendingCount;
        private long _lastHudFlushMs;

        public AiTranslateTextFilter(
            OmeHostCallbacks cbs, VirtualMachine vm, SkipAndAuto skip,
            OpcodeTable table, NativeMessageIndex messages)
        {
            _cbs = cbs;
            _vm = vm;
            _skip = skip;
            _messages = messages;
            _showTextOp = table.ByLabel("show-text") ?? 0x6e;
            _displayFuriganaOp = table.ByLabel("display-furigana") ?? 0x196;
            _drawStringOp = table.ByLabel("draw-string") ?? 0x204;
            _drawAdvStringOp = table.ByLabel("draw-adv-string") ?? 0x89;
            _drawVerticalStringOp = table.ByLabel("draw-vertical-string") ?? 0x221;
        }

        public bool CoalescesMessages => true;

        public string? Present(in TextFilterInput input)
        {
            string source = input.Source;
            if (!IsMeaningfulText(source)) return null;

            if (!input.Site.IsBaseScript)
            {
                // Backlog / save-restored history lookup: never stall on network.
                return TranslateSync(source, cacheOnly: true);
            }

            Script? script = _vm.CurrentScript;
            int pc = _vm.CurrentInstructionIndex;
            int curOp = (script != null && (uint)pc < (uint)script.InstructionArray.Length)
                ? script.InstructionArray[pc].Opcode
                : -1;

            if (curOp == _showTextOp || curOp == _displayFuriganaOp)
            {
                ScriptMessages? msgs = _messages.MessagesOf(script!);
                TextMessage? msg = null;
                int runIdx = -1;
                bool hasMsg = msgs != null && msgs.TryGetRun(pc, out msg, out runIdx);
                if (hasMsg && msg != null)
                {
                    if (!ReferenceEquals(script, _lastFailedMsgScript) || msg.Index != _lastFailedMsgIndex)
                    {
                        _lastFailedMsgScript = null;
                        _lastFailedMsgIndex = -1;
                    }
                    else if (msg.Runs.Count > 1)
                    {
                        // Coalesced lookup for this multi-run message just failed: do not stall on partial fragments.
                        return TranslateSync(source, cacheOnly: true);
                    }
                }

                PrefetchUpcoming(script!, pc, msgs, hasMsg ? msg : null);
                bool cacheOnly = _skip.FastForwardActive;
                string? translated = TranslateSync(source, cacheOnly);
                if (translated == null && !cacheOnly && hasMsg && msg != null && msg.Runs.Count > 1 && runIdx == 0)
                {
                    _lastFailedMsgScript = script;
                    _lastFailedMsgIndex = msg.Index;
                }
                else if (translated != null)
                {
                    _lastFailedMsgScript = null;
                    _lastFailedMsgIndex = -1;
                }
                return translated;
            }

            if (curOp == _drawStringOp || curOp == _drawAdvStringOp || curOp == _drawVerticalStringOp)
            {
                string? cached = TranslateSync(source, cacheOnly: true);
                if (cached != null) return cached;
                if (!_skip.FastForwardActive)
                    EnqueueHudPrefetch(source);
                return null;
            }

            // History redraw (op 0x1d1 / 0x82) or other non-dialogue lookups: cache-only.
            return TranslateSync(source, cacheOnly: true);
        }

        public void FlushPendingHudPrefetchIfDue()
        {
            if (_hudPendingCount == 0 || _cbs.AiPrefetchBatch == null) return;
            long nowMs = Environment.TickCount64;
            List<string>? batch = null;
            lock (_hudLock)
            {
                if (_hudPending.Count == 0)
                {
                    _hudPendingCount = 0;
                    return;
                }
                if (nowMs - _lastHudFlushMs < HudFlushIntervalMs)
                    return;
                batch = new List<string>(_hudPending);
                _hudPending.Clear();
                _hudPendingCount = 0;
                _lastHudFlushMs = nowMs;
            }
            if (batch.Count > 0)
                SendPrefetchBatch(batch, blocking: false);
        }

        private void EnqueueHudPrefetch(string source)
        {
            if (_cbs.AiPrefetchBatch == null || source.Length > 600) return;
            List<string>? immediateBatch = null;
            lock (_hudLock)
            {
                if (_hudSeen.Count >= MaxHudSeenEntries)
                    _hudSeen.Clear();
                if (!_hudSeen.Add(source))
                    return;
                _hudPending.Add(source);
                _hudPendingCount = _hudPending.Count;
                if (_hudPending.Count >= HudBatchImmediateFlushCount)
                {
                    immediateBatch = new List<string>(_hudPending);
                    _hudPending.Clear();
                    _hudPendingCount = 0;
                    _lastHudFlushMs = Environment.TickCount64;
                }
            }
            if (immediateBatch != null)
                SendPrefetchBatch(immediateBatch, blocking: false);
        }

        private void PrefetchUpcoming(Script script, int pc, ScriptMessages? messages, TextMessage? currentMsg)
        {
            if (_cbs.AiPrefetchBatch == null || _skip.FastForwardActive) return;

            int dedupKey = currentMsg != null ? currentMsg.Index : pc;
            long nowMs = Environment.TickCount64;
            if (ReferenceEquals(script, _lastPrefetchScript)
                && dedupKey == _lastPrefetchKey
                && (nowMs - _lastPrefetchMs) < PrefetchDedupWindowMs)
            {
                return;
            }
            _lastPrefetchScript = script;
            _lastPrefetchKey = dedupKey;
            _lastPrefetchMs = nowMs;

            var items = new List<string>(MaxLookaheadItems);
            if (messages != null && currentMsg != null)
            {
                IReadOnlyList<TextMessage> all = messages.Messages;
                int maxScan = Math.Min(all.Count, currentMsg.Index + 1 + MaxLookaheadScanMessages);
                for (int i = currentMsg.Index + 1; i < maxScan && items.Count < MaxLookaheadItems; i++)
                {
                    if (MessageSegmenter.TryGetLiteralKey(script, all[i], out string literal)
                        && IsPrefetchable(literal))
                    {
                        items.Add(literal);
                    }
                }
            }
            else
            {
                Instruction[] code = script.InstructionArray;
                int maxScan = Math.Min(code.Length, pc + 1 + MaxLookaheadScanInstructions);
                for (int i = pc + 1; i < maxScan && items.Count < MaxLookaheadItems; i++)
                {
                    Instruction ins = code[i];
                    if (ins.Opcode != _showTextOp && ins.Opcode != _displayFuriganaOp) continue;
                    Operand[] args = ins.ArgArray;
                    if (args.Length >= 2
                        && MessageSegmenter.TryGetLiteral(script, args[1], out string literal)
                        && IsPrefetchable(literal))
                    {
                        items.Add(literal);
                    }
                }
            }

            if (items.Count > 0)
                SendPrefetchBatch(items, blocking: false);
        }

        private string? TranslateSync(string source, bool cacheOnly)
        {
            if (_cbs.AiTranslateSync == null || string.IsNullOrWhiteSpace(source)) return null;
            byte[] srcBytes = Encoding.UTF8.GetBytes(source);
            if (srcBytes.Length == 0) return null;

            int written;
            fixed (byte* pIn = srcBytes)
            fixed (byte* pOut = _translateOutBuf)
            {
                written = _cbs.AiTranslateSync(pIn, srcBytes.Length, cacheOnly ? 1 : 0, pOut, _translateOutBuf.Length);
            }
            if (written <= 0) return null;
            if (written > _translateOutBuf.Length) written = _translateOutBuf.Length;
            string result = Encoding.UTF8.GetString(_translateOutBuf, 0, written);
            return string.IsNullOrWhiteSpace(result) ? null : result;
        }

        private void SendPrefetchBatch(List<string> items, bool blocking)
        {
            if (_cbs.AiPrefetchBatch == null || items.Count == 0) return;
            var sb = new StringBuilder();
            for (int i = 0; i < items.Count; i++)
            {
                string cleaned = items[i].Replace('\u001E', ' ').Trim();
                if (cleaned.Length == 0) continue;
                if (sb.Length > 0) sb.Append('\u001E');
                sb.Append(cleaned);
            }
            if (sb.Length == 0) return;
            byte[] payload = Encoding.UTF8.GetBytes(sb.ToString());
            if (payload.Length == 0) return;
            fixed (byte* ptr = payload)
            {
                _cbs.AiPrefetchBatch(ptr, payload.Length, blocking ? 1 : 0);
            }
        }

        private static bool IsPrefetchable(string text)
            => IsMeaningfulText(text)
               && text.Length <= MaxPrefetchItemUtf8Bytes
               && Encoding.UTF8.GetByteCount(text) <= MaxPrefetchItemUtf8Bytes;

        private static bool IsMeaningfulText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            foreach (char ch in text)
            {
                if (char.IsLetter(ch)
                    || ch is (>= '\u3040' and <= '\u30FF')
                    or (>= '\u4E00' and <= '\u9FFF')
                    or (>= '\uAC00' and <= '\uD7AF'))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
