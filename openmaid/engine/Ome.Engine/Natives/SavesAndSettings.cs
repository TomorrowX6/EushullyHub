using System.Runtime.InteropServices;
using System.Security;
using Ome.Engine.Persistence;

namespace Ome.Engine.Natives;

public enum SharedProfileShutdownFlushOutcome
{
    Saved,
    AlreadyHandled,
    Suppressed,
    StoreUnavailable,
    Failed,
}

public readonly record struct SharedProfileShutdownFlushResult(
    SharedProfileShutdownFlushOutcome Outcome,
    string? Error = null);

/// <summary>
/// The save and settings native (docs/superpowers/specs/2026-11-12-engine-layering-design.md §5.2; milestone 9): the
/// shared profile (SAVE.DAT's cells, catalog unlocks and playtime, and RT.DAT's read-text database), the numbered saves
/// (<c>SavesAndSettings.Numbered.cs</c>), the save container's playtime clock, and SYS4REG.INI, the settings registry.
/// It has no devices: the save store (<see cref="INativeDatStore"/>) and the settings store read and write files
/// through .NET (spec §6.4).
/// </summary>
/// <remarks>
/// <para>Engine thread only, apart from the shutdown flush, which the front end calls once the engine thread has
/// returned, so the two never run together, and the settings store, which the front end's shell also reads and writes (SYS4REG.INI keys native AGERC owned).</para>
/// <para>A numbered save holds other natives' records too; each writes and reads its own, in the order this native
/// decides (spec §5.1, rule 6; <see cref="NumberedSaveRecords"/>).</para>
/// </remarks>
public sealed partial class SavesAndSettings
{
    private const long SharedProfilePeriodicFlushIntervalMs = 2000;

    private readonly SharedProfile _profile;
    private readonly INativeDatStore? _store;
    private readonly Sys4RegIniStore? _settings;
    private readonly bool _noSaveDat;
    private readonly Action<string>? _log;
    private bool _shutdownHandled;
    private bool _pendingPostSaveProfileFlush;
    private long _lastSharedProfileFlushMs = long.MinValue;
    // The save container's playtime clock (docs/engine-re.md, "Playtime"): a save stores now + base - start in whole
    // seconds. Construction and op 0x9 zero it from now; reading a save container sets only the pending value, which
    // a full load's frame restores and op 0xad commit as the new base. Native's now is timeGetTime(), milliseconds
    // since Windows started; TimeProvider.System's timestamp has the same origin.
    private readonly TimeProvider _playClock;

    // Scene-lifetime state: op 0x9's reset rebuilds it (engine layering spec §5.1, rule 5). A new playtime clock has
    // base and pending 0 and counts from now (save_container_playtime_reset@0x42fa80, SYS4433 @0x4304c0).
    private sealed class Scene(long startSeconds)
    {
        public uint PlayBaseSeconds;
        public long PlayStartSeconds = startSeconds;
        public uint PendingPlaySeconds;
    }

    private Scene _scene;

    /// <param name="profile">The shared profile, already read from the store (empty when there is none).</param>
    /// <param name="store">The save store, or null when the run writes no saves (a numbered save then fails).</param>
    /// <param name="settings">SYS4REG.INI, or null when the run has none (self-test, read-only persistence).</param>
    /// <param name="playClock">The playtime clock; the system's by default.</param>
    /// <param name="noSaveDat">Native set:NoSaveDat: the clean-shutdown flush writes nothing.</param>
    /// <param name="log">Optional diagnostic sink for persistence errors (falls back to stderr when null).</param>
    public SavesAndSettings(SharedProfile? profile = null, INativeDatStore? store = null,
                            Sys4RegIniStore? settings = null, TimeProvider? playClock = null, bool noSaveDat = false,
                            Action<string>? log = null)
    {
        _profile = profile ?? new SharedProfile();
        _store = store;
        _settings = settings;
        _playClock = playClock ?? TimeProvider.System;
        _noSaveDat = noSaveDat;
        _log = log;
        // AGE constructs the container (base 0 from now) before it reads SAVE.DAT, whose playtime only lands pending.
        _scene = new(PlayClockSeconds()) { PendingPlaySeconds = _profile.AccumulatedPlaySeconds };
    }

    /// <summary>The shared profile: the cells ops 0x1a2/0x1a3/0x1a9/0x1aa store and load, the catalog unlocks, the
    /// read-text database and message:ReadTextSkip while the game runs.</summary>
    public SharedProfile Profile => _profile;

    /// <summary>SYS4REG.INI, or null when the run has none.</summary>
    public Sys4RegIniStore? Settings => _settings;

    // Settings a script wrote in a run with no SYS4REG.INI: AGE:reg keeps its values while the game runs, so a read
    // gives the last write back.
    private readonly Dictionary<(string Section, string Key), int> _unstoredSettings = new();

    /// <summary>An integer setting a script reads through AGE:reg (ctx+0xaa47c, vtable +4): ops 0x2cc and 0x306. With no
    /// SYS4REG.INI, the run's last write, else <paramref name="registeredDefault"/>.</summary>
    public int ReadSetting(string section, string key, int registeredDefault)
    {
        if (_settings is { } store)
        {
            try { return store.LoadInt(section, key, registeredDefault); }
            catch (Exception error) when (IsRecoverablePersistenceError(error))
            {
                LogPersistenceError($"ReadSetting({section}:{key})", error);
                return _unstoredSettings.TryGetValue((section, key), out int fallback) ? fallback : registeredDefault;
            }
        }
        return _unstoredSettings.TryGetValue((section, key), out int value) ? value : registeredDefault;
    }

    /// <summary>An integer setting a script writes through AGE:reg (vtable +0xc): ops 0x2cd and 0x307. AGE writes
    /// SYS4REG.INI when it quits; the port's store writes it at once, as its options panel writes the same keys
    /// (docs/engine-re.md, "Native menu bar — AGERC menu 110").</summary>
    public void WriteSetting(string section, string key, int value)
    {
        _unstoredSettings[(section, key)] = value;
        if (_settings is { } store)
        {
            try { store.SaveInt(section, key, value); }
            catch (Exception error) when (IsRecoverablePersistenceError(error))
            {
                LogPersistenceError($"WriteSetting({section}:{key})", error);
            }
        }
    }

    /// <summary>The save store, or null when the run writes no saves.</summary>
    public INativeDatStore? Store => _store;

    /// <summary>True when shared-profile cells (<c>SAVE.DAT</c>) have unsaved writes waiting to flush.</summary>
    public bool HasDirtySharedProfile => !_noSaveDat && _store != null && _profile.HasDirtyCells;

    /// <summary>op_0x9_reset_scene_and_reload_root: flush dirty shared cells, then save_container_playtime_reset after
    /// the hotspot resets.</summary>
    public void ResetScene()
    {
        FlushSharedProfileIfDirty(force: true);
        _scene = new(PlayClockSeconds());
    }

    /// <summary>
    /// Persist dirty shared-profile cells (<c>SAVE.DAT</c>) while the session is still running so save-slot metadata
    /// written via ops 0x1a2/0x1a9 after a numbered save (0x19e) or thumbnail write (0x1ae) survives crashes, power
    /// loss, or Switch HOME termination without waiting for clean shutdown. Does not set <see cref="_shutdownHandled"/>.
    /// </summary>
    public bool FlushSharedProfileIfDirty(bool force = true)
    {
        if (_noSaveDat || _store == null || !_profile.HasDirtyCells)
            return false;

        long nowMs = PlayClockMilliseconds();
        if (!force && !_pendingPostSaveProfileFlush
            && _lastSharedProfileFlushMs != long.MinValue
            && nowMs - _lastSharedProfileFlushMs < SharedProfilePeriodicFlushIntervalMs)
        {
            return false;
        }

        try
        {
            _profile.Save(_store, NativeSystemTime.FromLocalDateTime(DateTime.Now), AccumulatedPlaySeconds);
            _pendingPostSaveProfileFlush = false;
            _lastSharedProfileFlushMs = nowMs;
            return true;
        }
        catch (Exception error) when (IsRecoverablePersistenceError(error))
        {
            LogPersistenceError("FlushSharedProfileIfDirty", error);
            _lastSharedProfileFlushMs = nowMs;
            return false;
        }
    }

    /// <summary>save_container_encode_and_write@0x42fac0's playtime: timeGetTime() / 1000 + base - start, each
    /// truncated to whole seconds on its own.</summary>
    public uint AccumulatedPlaySeconds =>
        unchecked((uint)(PlayClockSeconds() + _scene.PlayBaseSeconds - _scene.PlayStartSeconds));

    /// <summary>save_container_playtime_commit_pending@0x4306c0 (SYS4433 @0x431090), which
    /// script_frame_restore_saved_layout runs for each frame a full load restores (layouts 2 and 3), and op 0xad: the
    /// loaded playtime becomes the base, counting from now.</summary>
    public void CommitLoadedPlayTime()
    {
        _scene.PlayBaseSeconds = _scene.PendingPlaySeconds;
        _scene.PlayStartSeconds = PlayClockSeconds();
    }

    /// <summary>
    /// Match AGE's accepted-WM_CLOSE shared-profile lifecycle. The native NoSaveDat setting gates only this shutdown
    /// write; numbered-save opcode 0x19e continues to flush shared state independently. Repeated front-end teardown
    /// notifications are handled without rotating backups more than once.
    /// </summary>
    public SharedProfileShutdownFlushResult FlushSharedProfileOnShutdown()
    {
        if (_shutdownHandled)
            return new(SharedProfileShutdownFlushOutcome.AlreadyHandled);
        _shutdownHandled = true;

        if (_noSaveDat)
            return new(SharedProfileShutdownFlushOutcome.Suppressed);
        if (_store == null)
            return new(SharedProfileShutdownFlushOutcome.StoreUnavailable);

        try
        {
            _profile.Save(_store, NativeSystemTime.FromLocalDateTime(DateTime.Now), AccumulatedPlaySeconds);
            return new(SharedProfileShutdownFlushOutcome.Saved);
        }
        catch (Exception error) when (IsRecoverablePersistenceError(error))
        {
            LogPersistenceError("FlushSharedProfileOnShutdown", error);
            return new(SharedProfileShutdownFlushOutcome.Failed, FormatPersistenceError(error));
        }
    }

    /// <summary>
    /// The shutdown write of the message settings into SYS4REG.INI, unconditional like AGE's on quit (the write also
    /// leaves every key AGE binds): the text native's MessageSpeed and MesWinAlpha, the skip and auto native's Auto
    /// delays, and message:ReadTextSkip, which the shared profile carried while the game ran. Null when written or when
    /// there is no SYS4REG.INI; otherwise why the write failed.
    /// </summary>
    public string? FlushMessageSettingsOnShutdown(TextManager text, SkipAndAuto skipAndAuto)
    {
        if (_settings is not { } store) return null;
        bool readTextSkip = _profile.ReadMessageSkipEnabled;
        try
        {
            store.RunBatch(() =>
            {
                text.WriteSettings(store);
                skipAndAuto.WriteSettings(store);
                store.SaveReadTextSkip(readTextSkip);
            });
            return null;
        }
        catch (Exception error) when (IsRecoverablePersistenceError(error))
        {
            LogPersistenceError("FlushMessageSettingsOnShutdown", error);
            return FormatPersistenceError(error);
        }
    }

    private static bool IsRecoverablePersistenceError(Exception error)
        => error switch
        {
            TypeInitializationException { InnerException: OutOfMemoryException } => false,
            IOException or UnauthorizedAccessException or SecurityException
                or InvalidDataException or ArgumentException or InvalidOperationException
                or OverflowException or FormatException or NotSupportedException
                or OutOfMemoryException
                or TypeInitializationException or TypeLoadException
                or ExternalException => true,
            _ => false,
        };

    private static string FormatPersistenceError(Exception error)
        => error.InnerException is { } inner
            ? $"{error.GetType().Name}: {error.Message} ({inner.GetType().Name}: {inner.Message})"
            : $"{error.GetType().Name}: {error.Message}";

    private void LogPersistenceError(string operation, Exception error)
    {
        string message = $"[save] {operation} failed: {FormatPersistenceError(error)}";
        if (_log != null) _log(message);
        else Console.Error.WriteLine(message);
    }

    private long PlayClockSeconds() => _playClock.GetTimestamp() / _playClock.TimestampFrequency;

    private long PlayClockMilliseconds()
    {
        long ts = _playClock.GetTimestamp();
        long freq = _playClock.TimestampFrequency;
        return (ts / freq) * 1000L + (ts % freq) * 1000L / freq;
    }
}
