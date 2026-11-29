using Ome.Engine.Natives;
using Ome.Engine.Persistence;
using Ome.Engine.Sys4;
using Ome.Engine.Vm;

namespace Ome.Engine.Frontend.Shell;

/// <summary>
/// What the options panel reads and changes in the engine (docs/superpowers/specs/2026-11-09-engine-shell-design.md,
/// §4.1): AGE:IAGEService on the audio mixer, the VM and the shell-services native, and the AGE:reg settings registry
/// that SYS4REG.INI stores, as AGERC's 設定 reached them.
/// </summary>
public interface IShellSettingsHost
{
    /// <summary>message:MessageSpeed, MesWinAlpha and AutoMessageTime0/1 as the engine holds them.</summary>
    MessageSettings MessageSettings { get; }

    /// <summary>AGE:reg +4 (get int), with the registered default.</summary>
    int LoadInt(string section, string key, int defaultValue);

    /// <summary>AGE:reg +0xc (set int).</summary>
    void SaveInt(string section, string key, int value);

    /// <summary>IAGEService +0x68 (iage_service_set_antialias_enabled): write message:UseAntiFont, then apply it to
    /// the text manager.</summary>
    void SetTextAntialias(bool enabled);

    /// <summary>IAGEService +0x40/+0x48/+0x50/+0x58: the live master, music, SE or voice level in basis points.
    /// </summary>
    int Volume(int category);

    /// <summary>IAGEService +0x3c/+0x44/+0x4c/+0x54: apply a level live, without writing sound:VolumeN.</summary>
    void ApplyVolume(int category, int basisPoints);

    /// <summary>sound:VolumeN.</summary>
    void SaveVolume(int category, int basisPoints);

    /// <summary>sound:Music &gt;= 0, sound:SE != 0, sound:Voice != 0 for categories 1..3.</summary>
    bool RouteEnabled(int category);

    /// <summary>IAGEService +0x24/+0x28/+0x2c: enable or disable a route live; they write sound:Music/SE/Voice.</summary>
    void SetRouteEnabled(int category, bool enabled);

    /// <summary>The ﾒｯｾｰｼﾞ values' registry writes (MessageSpeed also through IAGEService +0x10), then
    /// CALLBACK_SETTING.BIN, which IAGEService +0x20 launches.</summary>
    void ApplyMessageSettings(MessageSettings settings);
}

/// <summary>
/// The options panel's edit of the native options (spec §5.3), with 設定's commit model
/// (agerc_settings_dialog_proc@0x10006400; docs/engine-re.md, "設定"): it opens on the engine's values, the ｻｳﾝﾄﾞ
/// volumes and routes apply live while it is open, <see cref="Commit"/> applies every value in
/// agerc_settings_apply@0x10005c20's order and launches CALLBACK_SETTING.BIN once, and <see cref="Cancel"/> puts the
/// live ｻｳﾝﾄﾞ values back. While op 0x142's gate is 0 (CONFIG runs) the draft is read-only: it changes nothing and
/// commits nothing, so the script-shared settings cannot change under the script, as natively 設定 cannot open then.
/// </summary>
public sealed class ShellOptionsDraft
{
    private readonly IShellSettingsHost _host;
    private readonly Dictionary<ShellOption, int> _opened = [];
    private readonly Dictionary<ShellOption, int> _values = [];
    private readonly int[] _openedVolumes = new int[4];
    private readonly bool[] _openedRoutes = new bool[4];

    /// <param name="settings">The profile's SYS4INI keys, which decide the visible options.</param>
    /// <param name="readOnly">True while op 0x142's gate is 0.</param>
    /// <param name="shell">The engine build's <c>ShellRules</c>: the pages and controls its 設定 has. Null is
    /// <see cref="ShellOptions.OldestShell"/>.</param>
    /// <param name="boundKeys">The engine build's <c>SettingsRules</c>: an option whose key they do not bind is not
    /// shown. Null shows it.</param>
    public ShellOptionsDraft(IShellSettingsHost host, Sys4StartupSettings settings, bool readOnly,
                             ShellRules? shell = null, SettingsRules? boundKeys = null)
    {
        _host = host;
        ReadOnly = readOnly;
        Shell = shell ?? ShellOptions.OldestShell;
        Visible = ShellOptions.All.Where(o => o.IsVisible(settings, Shell, boundKeys)).ToArray();
        for (int category = 0; category < 4; category++) _openedVolumes[category] = host.Volume(category);
        for (int category = 1; category < 4; category++) _openedRoutes[category] = host.RouteEnabled(category);
        foreach (ShellOption option in ShellOptions.All)
        {
            int value = option.Snap(Read(option));
            _opened[option] = value;
            _values[option] = value;
        }
    }

    public bool ReadOnly { get; }

    /// <summary>The engine build's shell rules.</summary>
    public ShellRules Shell { get; }

    /// <summary>Whether the build's 設定 has the ｵｰﾄﾒｯｾｰｼﾞ page.</summary>
    public bool AutoMessagePage => Shell.AutoMessagePage;

    /// <summary>The options the profile shows, in the panel's order.</summary>
    public IReadOnlyList<ShellOption> Visible { get; }

    /// <summary>Whether 音声終了まで待つ checked disables the voice group's 文字単位時間 on this build.</summary>
    public bool VoiceEndDisablesVoicePitch => Shell.VoiceEndDisablesVoicePitch;

    /// <summary>Whether a switch that is on disables <paramref name="option"/> (<see cref="ShellOption.DisabledWhile"/>),
    /// on a build whose page does so, or a switch that is off (<see cref="ShellOption.EnabledWhile"/>).</summary>
    public bool Disabled(ShellOption option) =>
        option.DisabledWhile is { } name && (name != "auto-wait-voice-end" || VoiceEndDisablesVoicePitch)
        && SwitchOn(name) == true
        || option.EnabledWhile is { } needed && SwitchOn(needed) == false;

    /// <summary>A shown switch's value as a check, or null when the profile does not show it.</summary>
    private bool? SwitchOn(string name) =>
        ShellOptions.Find(name) is { } by && Visible.Contains(by) ? _values[by] != 0 : null;

    /// <summary>Whether <paramref name="option"/> is one bit of its key on this build.</summary>
    private bool IsBit(ShellOption option) => Shell.WheelSkipChecks && option.Bit != 0;

    /// <summary>A check's opening state from its key: the bit on a build whose checks are bits, else any nonzero value.
    /// </summary>
    private int Check(ShellOption option, int defaultValue)
    {
        int value = _host.LoadInt(option.RegistrySection, option.RegistryKey, defaultValue);
        return (IsBit(option) ? value & option.Bit : value) != 0 ? 1 : 0;
    }

    /// <summary>The value OK writes to a check's key: the check, or on a build whose checks are bits every shown check
    /// of the key at its bit.</summary>
    private int KeyValue(ShellOption option)
    {
        if (!IsBit(option)) return _values[option];
        return Visible.Where(o => IsBit(o) && o.RegistrySection == option.RegistrySection
                                  && o.RegistryKey == option.RegistryKey)
                      .Aggregate(0, (key, o) => _values[o] != 0 ? key | o.Bit : key);
    }

    public int Value(ShellOption option) => _values[option];

    public int Value(string name) => _values[ShellOptions.Find(name) ?? throw new ArgumentException(name)];

    public int Opened(ShellOption option) => _opened[option];

    /// <summary>Whether any value differs from the one the draft opened with.</summary>
    public bool HasChanges => _values.Any(v => v.Value != _opened[v.Key]);

    /// <summary>The volume categories and route categories (1 BGM, 2 SE, 3 voice) of the ｻｳﾝﾄﾞ options.</summary>
    private static int VolumeCategory(ShellOption option) => option.Name switch
    {
        "master-volume" => 0, "bgm-volume" => 1, "se-volume" => 2, "voice-volume" => 3, _ => -1,
    };

    private static int RouteCategory(ShellOption option) => option.Name switch
    {
        "bgm" => 1, "se" => 2, "voice" => 3, _ => -1,
    };

    // The page controls' opening states (agerc_settings_dialog_proc's WM_INITDIALOG for each page).
    private int Read(ShellOption option)
    {
        MessageSettings message = _host.MessageSettings;
        return option.Name switch
        {
            "message-speed" => message.MessageSpeed,
            "window-opacity" => message.MesWinAlpha,
            "auto-wait-voice" => (int)Math.Clamp(message.AutoMessageTime0, 0, int.MaxValue),
            "auto-wait-text" => (int)Math.Clamp(message.AutoMessageTime1, 0, int.MaxValue),
            "auto-pitch-voice" => message.AutoMessagePitch0,
            "auto-pitch-text" => message.AutoMessagePitch1,
            // The check is on while the option's bit 0 is clear: the page waits for its voice.
            "auto-wait-voice-end" => (message.AutoMessageOption & 1) == 0 ? 1 : 0,
            "smooth-text" => _host.LoadInt("message", Sys4RegIniStore.UseAntiFontKey, 1) != 0 ? 1 : 0,
            "wheel-advance" or "wheel-skip" or "effect-skip" or "effect-skip-wheel" => Check(option, 0),
            "lower-bgm-on-voice" => _host.LoadInt("sound", "MusicFadeOnVoicePlaying", 1) != 0 ? 1 : 0,
            "lower-bgm-level" => _host.LoadInt("sound", "MusicFadeOnVoicePlayingVolume", 50),
            _ when VolumeCategory(option) is >= 0 and int volume => _openedVolumes[volume],
            _ when RouteCategory(option) is > 0 and int route => _openedRoutes[route] ? 1 : 0,
            _ => throw new InvalidOperationException($"no engine value for option {option.Name}"),
        };
    }

    /// <summary>Edit one option: the value snaps to the option's domain, and a live option applies at once. False when
    /// the draft is read-only, the profile does not show the option, or a switch that is on disables it.</summary>
    public bool Set(ShellOption option, int value)
    {
        if (ReadOnly || !Visible.Contains(option) || Disabled(option)) return false;
        int snapped = option.Snap(value);
        _values[option] = snapped;
        if (option.Apply != ShellOptionApply.Live) return true;
        if (VolumeCategory(option) is >= 0 and int volume) _host.ApplyVolume(volume, snapped);   // WM_VSCROLL
        else if (RouteCategory(option) is > 0 and int route) _host.SetRouteEnabled(route, snapped != 0);   // BN_CLICKED
        return true;
    }

    public bool Set(string name, int value) => Set(ShellOptions.Find(name) ?? throw new ArgumentException(name), value);

    /// <summary>設定's OK: every value in agerc_settings_apply's order, the ﾒｯｾｰｼﾞ values last in one
    /// <see cref="IShellSettingsHost.ApplyMessageSettings"/>, which launches CALLBACK_SETTING.BIN once. Nothing applies
    /// while read-only. False when nothing was applied.</summary>
    public bool Commit()
    {
        if (ReadOnly) return false;
        foreach (ShellOption option in ShellOptions.ApplyOrder)
        {
            int value = _values[option];
            switch (option.Name)
            {
                case "message-speed" or "window-opacity" or "auto-wait-voice" or "auto-wait-text"
                    or "auto-pitch-voice" or "auto-wait-voice-end" or "auto-pitch-text":
                    break;   // with ApplyMessageSettings below
                case "smooth-text":
                    if (Visible.Contains(option)) _host.SetTextAntialias(value != 0);
                    break;
                case "wheel-advance":
                    // Shown only where the build binds the key: AGE 4.15D's 設定 has no wheel check, and its settings
                    // writer no such key (docs/engine-re.md, "戦女神ZERO's settings and 設定").
                    if (Visible.Contains(option))
                        _host.SaveInt("message", Sys4RegIniStore.AdvanceMesOnWheelKey, KeyValue(option));
                    break;
                case "wheel-skip" or "effect-skip-wheel":
                    break;   // a bit of the key its partner writes
                case "lower-bgm-on-voice":
                    _host.SaveInt("sound", "MusicFadeOnVoicePlaying", value);
                    break;
                case "lower-bgm-level":
                    _host.SaveInt("sound", "MusicFadeOnVoicePlayingVolume", value);
                    break;
                case "effect-skip":
                    _host.SaveInt("system", "EffectSkipOnClick", KeyValue(option));
                    break;
                default:
                    if (RouteCategory(option) is > 0 and int route) _host.SetRouteEnabled(route, value != 0);
                    else if (VolumeCategory(option) is >= 0 and int volume) _host.SaveVolume(volume, value);
                    break;
            }
        }
        // mk:mksh goes through AGE:reg +0x14, which never reaches SYS4REG.INI; page 104 has no control for it anyway.
        _host.ApplyMessageSettings(new MessageSettings(
            Value("message-speed"), Value("window-opacity"), Value("auto-wait-voice"), Value("auto-wait-text"),
            Value("auto-pitch-voice"), Value("auto-pitch-text"), Value("auto-wait-voice-end") != 0 ? 0 : 1,
            CommitsAutoPitch: AutoMessagePage, CommitsWindowAlpha: Shell.MessageWindowOpacity));
        foreach (ShellOption option in ShellOptions.All) _opened[option] = _values[option];
        return true;
    }

    /// <summary>設定's ｷｬﾝｾﾙ: the routes, then the volumes, back to their opening live states; nothing else had
    /// applied.</summary>
    public void Cancel()
    {
        if (ReadOnly) return;
        for (int category = 1; category < 4; category++) _host.SetRouteEnabled(category, _openedRoutes[category]);
        for (int category = 0; category < 4; category++) _host.ApplyVolume(category, _openedVolumes[category]);
        foreach (ShellOption option in ShellOptions.All) _values[option] = _opened[option];
    }
}
