using Ome.Engine.Natives;
using Ome.Engine.Persistence;
using Ome.Engine.Sys4;

namespace Ome.Engine.Frontend.Shell;

/// <summary>When an option's edit reaches the engine: with the panel's 決定 (as 設定's OK), or at once while the panel
/// is open, its ｷｬﾝｾﾙ restoring the value it opened with (the ｻｳﾝﾄﾞ page's volumes and routes).</summary>
public enum ShellOptionApply { OnOk, Live }

/// <summary>
/// One option of the options panel (docs/superpowers/specs/2026-11-09-engine-shell-design.md, §5.3): a registry key
/// with the domain and step of the native 設定 control, so the panel can show every value native can write and writes
/// nothing native could not.
/// </summary>
/// <param name="Name">The stable name (the driver's <c>option</c> name).</param>
/// <param name="Section">The panel section that shows it.</param>
/// <param name="RegistrySection">The <c>SYS4REG.INI</c> section.</param>
/// <param name="RegistryKey">The <c>SYS4REG.INI</c> key. The sound routes' values go through the audio mixer's
/// encoding (sound:Music is -1 when off).</param>
/// <param name="Min">The smallest value native's control can write.</param>
/// <param name="Max">The largest.</param>
/// <param name="Step">The step between values (a trackbar position's worth).</param>
/// <param name="Apply">When an edit applies.</param>
public sealed record ShellOption(string Name, ShellSection Section, string RegistrySection, string RegistryKey, int Min,
                                 int Max, int Step, ShellOptionApply Apply)
{
    public string LabelKey => $"option.{Name}";

    public bool IsSwitch => Min == 0 && Max == 1;

    /// <summary>Whether the profile shows the option; by default every profile does.</summary>
    public Func<Sys4StartupSettings, bool> VisibleRule { get; init; } = _ => true;

    /// <summary>Whether the engine build's 設定 has the option's control; by default every build's does.</summary>
    public Func<ShellRules, bool> BuildRule { get; init; } = _ => true;

    /// <summary>An option only 設定's ｵｰﾄﾒｯｾｰｼﾞ page has (<c>ShellRules.AutoMessagePage</c>).</summary>
    public bool AutoPageOnly { get; init; }

    /// <summary>The section that shows the option on a build with the ｵｰﾄﾒｯｾｰｼﾞ page, when that is not
    /// <see cref="Section"/>: the two Auto delays move there from ﾒｯｾｰｼﾞ.</summary>
    public ShellSection? AutoPageSection { get; init; }

    /// <summary>A switch option that disables this one while it is on, as 音声終了まで待つ disables the voice group's
    /// 文字単位時間.</summary>
    public string? DisabledWhile { get; init; }

    /// <summary>A switch option that disables this one while it is off, as AGE 4.48I's wheel check disables the check
    /// under it.</summary>
    public string? EnabledWhile { get; init; }

    /// <summary>The bit of the key a check is, on a build with <c>ShellRules.WheelSkipChecks</c>: the two checks of
    /// one key are its bits 0 and 1 there (AGE 4.48I). 0 is the whole key, as on every other build.</summary>
    public int Bit { get; init; }

    /// <summary>Whether a profile on an engine build with <paramref name="shell"/> (its <c>ShellRules</c>; null is a
    /// build without the ｵｰﾄﾒｯｾｰｼﾞ page and with every older control) shows the option, and on a build with
    /// <paramref name="boundKeys"/> (its <c>SettingsRules</c>) only if they bind the option's key: AGE 4.15D binds no
    /// message:AdvanceMesOnWheel, and its 設定 has no wheel check. Null checks no binding.</summary>
    public bool IsVisible(Sys4StartupSettings settings, ShellRules? shell = null, SettingsRules? boundKeys = null)
    {
        ShellRules rules = shell ?? ShellOptions.OldestShell;
        return (!AutoPageOnly || rules.AutoMessagePage) && BuildRule(rules) && VisibleRule(settings)
               && (boundKeys is null || boundKeys.Binds(RegistrySection, RegistryKey));
    }

    /// <summary>The section that shows the option.</summary>
    public ShellSection SectionWith(bool autoMessagePage) =>
        autoMessagePage && AutoPageSection is { } moved ? moved : Section;

    /// <summary>The value <paramref name="value"/> lands on: clamped to the domain, then down to a step.</summary>
    public int Snap(int value)
    {
        int clamped = Math.Clamp(value, Min, Max);
        return Min + (clamped - Min) / Step * Step;
    }
}

/// <summary>The options panel's option set (spec §5.3), and the order 設定's OK applies it in
/// (agerc_settings_apply@0x10005c20; docs/engine-re.md, "設定").</summary>
public static class ShellOptions
{
    private const ShellOptionApply OnOk = ShellOptionApply.OnOk, Live = ShellOptionApply.Live;

    /// <summary>The shell rules of a build without the ｵｰﾄﾒｯｾｰｼﾞ page and with none of the later controls, which
    /// <see cref="ShellOption.IsVisible"/> and the draft take when given none.</summary>
    public static ShellRules OldestShell { get; } = new(AutoMessagePage: false);

    /// <summary>Every option, in the panel's order within each section.</summary>
    public static IReadOnlyList<ShellOption> All { get; } =
    [
        // ﾒｯｾｰｼﾞ (page 100). MessageSpeed is ms per glyph, trackbar 0x414 at 100 - v; MesWinAlpha 0..16, 0x415 at
        // 16 - v; the Auto delays are trackbars 0x416/0x417 at ms / 100.
        new("message-speed", ShellSection.Message, "message", Sys4RegIniStore.MessageSpeedKey, 0, 100, 1, OnOk),
        new("window-opacity", ShellSection.Message, "message", Sys4RegIniStore.MesWinAlphaKey, 0, 16, 1, OnOk)
        {
            BuildRule = shell => shell.MessageWindowOpacity,
        },
        new("auto-wait-voice", ShellSection.Message, "message", Sys4RegIniStore.AutoMessageTime0Key, 0, 10000, 100,
            OnOk) { AutoPageSection = ShellSection.Auto },
        new("auto-wait-text", ShellSection.Message, "message", Sys4RegIniStore.AutoMessageTime1Key, 0, 10000, 100,
            OnOk) { AutoPageSection = ShellSection.Auto },
        // ｵｰﾄﾒｯｾｰｼﾞ (AGE 4.38D's page; docs/engine-re.md, "4.38D's menu bar and 設定 dialog"): the two delays above as
        // trackbars 0x415 and 0x417, the per-character times as 0x414 and 0x416 at ms / 10, and check 1000, 音声終了
        // まで待つ, which is on while message:AutoMessageOption is 0 and disables the voice group's per-character time.
        new("auto-pitch-voice", ShellSection.Auto, "message", Sys4RegIniStore.AutoMessagePitch0Key, 0, 1000, 10, OnOk)
        {
            AutoPageOnly = true, DisabledWhile = "auto-wait-voice-end",
        },
        new("auto-wait-voice-end", ShellSection.Auto, "message", Sys4RegIniStore.AutoMessageOptionKey, 0, 1, 1, OnOk)
        {
            AutoPageOnly = true,
        },
        new("auto-pitch-text", ShellSection.Auto, "message", Sys4RegIniStore.AutoMessagePitch1Key, 0, 1000, 10, OnOk)
        {
            AutoPageOnly = true,
        },
        // Check 1000, which exists only where ENABLEANTIFONT binds the key.
        new("smooth-text", ShellSection.Message, "message", Sys4RegIniStore.UseAntiFontKey, 0, 1, 1, OnOk)
        {
            VisibleRule = Sys4RegIniStore.BindsAntiFont,
        },
        // Check 0x3e9, which AGE 4.15D's page lacks, as its settings lack the key; AGE 4.48I's check 0x3ea under it is
        // the key's bit 1, and the two are enabled only while the first is on.
        new("wheel-advance", ShellSection.Message, "message", Sys4RegIniStore.AdvanceMesOnWheelKey, 0, 1, 1, OnOk)
        {
            Bit = 1,
        },
        new("wheel-skip", ShellSection.Message, "message", Sys4RegIniStore.AdvanceMesOnWheelKey, 0, 1, 1, OnOk)
        {
            BuildRule = shell => shell.WheelSkipChecks, Bit = 2, EnabledWhile = "wheel-advance",
        },
        // ｻｳﾝﾄﾞ (page 102, as set:NoSetMusic nonzero picks it). The volumes are basis points, trackbars at
        // 100 - v / 100.
        new("master-volume", ShellSection.Sound, "sound", "Volume0", 0, 10000, 100, Live),
        new("bgm-volume", ShellSection.Sound, "sound", "Volume1", 0, 10000, 100, Live),
        new("se-volume", ShellSection.Sound, "sound", "Volume2", 0, 10000, 100, Live),
        new("voice-volume", ShellSection.Sound, "sound", "Volume3", 0, 10000, 100, Live),
        new("bgm", ShellSection.Sound, "sound", "Music", 0, 1, 1, Live),
        new("se", ShellSection.Sound, "sound", "SE", 0, 1, 1, Live),
        new("voice", ShellSection.Sound, "sound", "Voice", 0, 1, 1, Live),
        new("lower-bgm-on-voice", ShellSection.Sound, "sound", "MusicFadeOnVoicePlaying", 0, 1, 1, OnOk),
        new("lower-bgm-level", ShellSection.Sound, "sound", "MusicFadeOnVoicePlayingVolume", 0, 100, 1, OnOk),
        // その他 (page 104): check 1000, and AGE 4.48I's check 0x3e9, the key's bit 1.
        new("effect-skip", ShellSection.Other, "system", "EffectSkipOnClick", 0, 1, 1, OnOk) { Bit = 1 },
        new("effect-skip-wheel", ShellSection.Other, "system", "EffectSkipOnClick", 0, 1, 1, OnOk)
        {
            BuildRule = shell => shell.WheelSkipChecks, Bit = 2,
        },
    ];

    /// <summary>agerc_settings_apply's order: MessageSpeed, MesWinAlpha, the Auto delays, UseAntiFont,
    /// AdvanceMesOnWheel, the three route enables, MusicFadeOnVoicePlaying, the four volumes, then
    /// MusicFadeOnVoicePlayingVolume and EffectSkipOnClick. (Its last write, mk:mksh, comes from a control page 104
    /// lacks, so it is always 0 and not persisted; the panel leaves it out, and AGE 4.48I's apply has no such write.)
    /// The ｵｰﾄﾒｯｾｰｼﾞ page's three follow the delays; 4.38D's own order was not read, and they go to the engine in one
    /// message-settings request. Where two checks are one key's bits (AGE 4.48I) the second follows the first and is
    /// written with it, the key once.</summary>
    public static IReadOnlyList<ShellOption> ApplyOrder { get; } =
    [
        .. new[]
        {
            "message-speed", "window-opacity", "auto-wait-voice", "auto-wait-text", "auto-pitch-voice",
            "auto-pitch-text", "auto-wait-voice-end", "smooth-text", "wheel-advance", "wheel-skip",
            "bgm", "se", "voice", "lower-bgm-on-voice", "master-volume", "bgm-volume", "se-volume", "voice-volume",
            "lower-bgm-level", "effect-skip", "effect-skip-wheel",
        }.Select(name => Find(name)!),
    ];

    public static ShellOption? Find(string name) =>
        All.FirstOrDefault(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase));
}
