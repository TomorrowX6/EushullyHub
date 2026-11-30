using System.Collections.Concurrent;
using Ome.Engine.Devices;
using Ome.Engine.Persistence;

namespace Ome.Engine.Natives;

/// <summary>The shell rules an engine build gives the front end (docs/superpowers/specs/2026-11-12-engine-layering-design.md
/// §7.3): what its AGERC menu and 設定 dialog have that the other builds' lack.</summary>
/// <param name="AutoMessagePage">Whether 設定 has the ｵｰﾄﾒｯｾｰｼﾞ page, with Auto's two delays, their per-character
/// times and the 音声終了まで待つ check, and the menu the command that opens it, with ﾒｯｾｰｼﾞの設定 beside it in 設定
/// (AGE 4.38D; docs/engine-re.md, "4.38D's menu bar and 設定 dialog"). Without it the two delays are on the ﾒｯｾｰｼﾞ
/// page and ﾒｯｾｰｼﾞの設定 is in the ﾒｯｾｰｼﾞ popup.</param>
/// <param name="VoiceEndDisablesVoicePitch">On the ｵｰﾄﾒｯｾｰｼﾞ page, whether 音声終了まで待つ checked disables the voice
/// group's 文字単位時間 (its trackbar `0x414`, edit `0x3ee` and labels): 4.38D's and 4.43B's page procedure does it at
/// WM_INITDIALOG and on the check's click (4.43B's AGERC `0x6ff24880`); 4.45D's (`0x6fea4d60`) has no WM_COMMAND
/// branch and only sets the check, so the row stays enabled (docs/engine-re.md, "魔導巧殻 against 天秤のLa DEA。,
/// triaged", the shell).</param>
/// <param name="MessageWindowOpacity">Whether the ﾒｯｾｰｼﾞ page has ﾒｯｾｰｼﾞｳｲﾝﾄﾞｳの透過 (trackbar `0x415`,
/// message:MesWinAlpha), which its OK writes. AGE 4.48I's page has none and its OK writes no MesWinAlpha; the menu bar's
/// 透過 submenu, where SYS4INI keeps it, still sets it (docs/engine-re.md, "神のラプソディ against 珊海王の円環,
/// triaged", the shell).</param>
/// <param name="WheelSkipChecks">Whether 設定 has AGE 4.48I's two wheel checks: on the ﾒｯｾｰｼﾞ page
/// ﾏｳｽﾎｲｰﾙでﾒｯｾｰｼﾞを進めたとき、次のﾒｯｾｰｼﾞまでｽｷｯﾌﾟ (`0x3ea`, message:AdvanceMesOnWheel's bit 1, enabled while the wheel
/// check `0x3e9` is on), and on その他 ｴﾌｪｸﾄ中にﾏｳｽﾎｲｰﾙでｴﾌｪｸﾄをｽｷｯﾌﾟ (`0x3e9`, system:EffectSkipOnClick's bit 1).
/// With them the older two checks read and write their key's bit 0, and OK writes each key once, both bits
/// together.</param>
/// <param name="NameLengthExport">Whether AGERC.DLL exports <c>_SetNameLenMax@20</c>, which sets the full-width
/// characters dialog 10's comment holds (AGE 4.60B's DLL, <c>+0x1b10</c> in the running game; docs/engine-re.md,
/// "珊海王の円環 against 天結いキャッスルマイスター, triaged", the shell). A build without it has no such export, and op
/// 0x14c's binding of it throws.</param>
public sealed record ShellRules(bool AutoMessagePage, bool VoiceEndDisablesVoicePitch = true,
                                bool MessageWindowOpacity = true, bool WheelSkipChecks = false,
                                bool NameLengthExport = false, bool ExtendedAgercMap = false);

/// <summary>message:MessageSpeed, MesWinAlpha and AutoMessageTime0/1, as the 設定 dialog reads and commits them, and
/// on a build with the ｵｰﾄﾒｯｾｰｼﾞ page message:AutoMessagePitch0/1 and AutoMessageOption too. A commit applies the
/// last three only with <paramref name="CommitsAutoPitch"/>, which the page's dialog sets, and MesWinAlpha only with
/// <paramref name="CommitsWindowAlpha"/>, which a ﾒｯｾｰｼﾞ page without the opacity trackbar clears
/// (<c>ShellRules.MessageWindowOpacity</c>).</summary>
public readonly record struct MessageSettings(int MessageSpeed, int MesWinAlpha, long AutoMessageTime0,
                                              long AutoMessageTime1, int AutoMessagePitch0 = 0,
                                              int AutoMessagePitch1 = 0, int AutoMessageOption = 0,
                                              bool CommitsAutoPitch = false, bool CommitsWindowAlpha = true);

/// <summary>A menu command the interpreter applies at its next safe point.</summary>
public enum ShellMenuRequestKind
{
    /// <summary>Menu 0x9c63 (IAGEService +0x88, adv_toggle_skip_mode@0x406c20).</summary>
    MessageSkipToggle,

    /// <summary>Menu 0x9c65 (IAGEService +0x84, adv_toggle_auto_mode@0x406b70).</summary>
    AutoMessageToggle,

    /// <summary>Menu 0x9c6f (IAGEService +0xd8 at 0x406cd0): toggle message:ReadTextSkip and refresh read skip.</summary>
    ReadMessageSkipToggle,

    /// <summary>The 設定 dialog's OK (agerc_settings_apply): <see cref="ShellMenuRequest.Settings"/>.</summary>
    MessageSettings,
}

/// <summary>One queued menu command, with the 設定 values for <see cref="ShellMenuRequestKind.MessageSettings"/>.
/// </summary>
public readonly record struct ShellMenuRequest(ShellMenuRequestKind Kind, MessageSettings Settings = default);

/// <summary>
/// The shell-services native (docs/superpowers/specs/2026-11-12-engine-layering-design.md §5.2, §8; plan §3.2,
/// addition 4; milestone 9): what the native menu and its dialogs, and the scripts, share. It owns the state a script
/// can read or change that the shell also reads (op 0x142's system-menu gate, op 0x148/0x149's strip delay, op 0x10f's
/// system-key mask), the menu commands queued for the interpreter, the callback scripts they and a screen-mode switch
/// launch, op 0x1b2 to 0x1b4's diagnostic text, the engine's dialogs (<c>ShellServices.Dialogs.cs</c>), the screen
/// mode (<c>ShellServices.ScreenMode.cs</c>) and the AGERC.DLL code scripts call, ops 0x14b to 0x14d
/// (<c>ShellServices.Agerc.cs</c>). Its devices are the window and the front end's dialogs.
/// </summary>
/// <remarks>
/// <para>The menu state the shell shows (VmMenuState) stays a composition at the VM, which asks each owner (plan §3.2,
/// addition 4).</para>
/// <para>Threads: the front end queues menu requests and reads the system-menu fields; the interpreter takes the requests
/// and the callbacks on the engine thread (spec §5.4: a native never runs a script, it records a request).</para>
/// </remarks>
public sealed partial class ShellServices
{
    private const string SettingCallbackScript = "CALLBACK_SETTING.BIN";
    private const string WindowCallbackScript = "CALLBACK_WINDOW.BIN";

    private enum QueuedKind { Menu, ScreenModeSwitched }

    private readonly record struct Queued(QueuedKind Kind, ShellMenuRequest Request = default);

    private readonly Sys4RegIniStore? _settings;
    private readonly DiagnosticOutputState _diagnostics;
    private readonly Action<string> _print;
    private Action _wake = static () => { };

    // Scene-lifetime state: op 0x9's reset rebuilds it (engine layering spec §5.1, rule 5).
    private sealed class Scene
    {
        // Queued from the front end's thread, taken on the engine thread.
        public readonly ConcurrentQueue<Queued> Requests = new();
        public volatile bool RequestsPending;
        // Engine thread: the callback scripts native's launch queue would hold.
        public bool SettingCallbackPending;   // CALLBACK_SETTING.BIN: a menu toggle, the 設定 OK, a mode-2 click cancel
        public bool WindowCallbackPending;    // CALLBACK_WINDOW.BIN: a screen-mode switch
        public bool DeviceSetupPending;       // a screen-mode switch sets the Direct3D device up again
        // EngineCtx +0xa0d10 (op 0x142): AGERC queries this through IAGEService to gray its native settings/save menu
        // actions while CONFIG owns the scripted settings screen.
        public int SystemMenuActionsEnabled = 1;
        // EngineCtx +0x5511c (ops 0x148/0x149): unsigned TIMER_SHOWMENU dwell threshold. Native op 0x148 returns the same
        // dword through the VM's signed integer-cell representation.
        public uint SystemMenuShowDelayMilliseconds;
        // EngineCtx +0x6da7c (op 0x10f): the window procedure's system-key disable mask. Bit 0 suppresses F1's screenshot
        // BMP, bit 9 (0x200) swallows F10's menu-bar focus.
        public int SystemKeyDisableMask;
        // Engine thread: the AGERC module op 0x14b loaded (EngineCtx +0x6dc18, Verita +0x6dc7c) and op 0x14c's export
        // slots (+0x6dc1c, Verita +0x6dc80; ShellServices.Agerc.cs). scene_context_init_reset frees the one and zeroes
        // the other.
        public bool AgercModuleLoaded;
        public readonly string?[] AgercExports = new string?[AgercExportSlots];
    }

    // Volatile: the front end reads the system-key mask and the show delay, and queues its requests, from its own
    // thread (spec §5.3's table).
    private volatile Scene _scene = new();

    /// <param name="settings">SYS4REG.INI: display:ScreenMode and ForceScreen. Null when the run has none.</param>
    /// <param name="window">The window a screen-mode switch shows; without one a switch changes only the state.</param>
    /// <param name="dialogs">The front end's dialogs; without them a dialog is never shown and waits for a stop.</param>
    /// <param name="diagnostics">Op 0x1b2's text, which a session shares across its scene VMs as native's EngineCtx
    /// keeps it across frames; a new one by default.</param>
    /// <param name="print">Where the display log lines go.</param>
    /// <param name="agercMap">AGERC.DLL's map, which lives as long as the program does: a session shares it across its
    /// scene VMs. A new one by default.</param>
    public ShellServices(Sys4RegIniStore? settings = null, IWindowDevice? window = null, IShellDialogs? dialogs = null,
                         DiagnosticOutputState? diagnostics = null, Action<string>? print = null,
                         AgercMap? agercMap = null)
    {
        _settings = settings;
        _window = window;
        _dialogs = dialogs;
        _diagnostics = diagnostics ?? new DiagnosticOutputState();
        _print = print ?? (_ => { });
        AgercMap = agercMap ?? new AgercMap();
    }

    /// <summary>A shell native without a window or dialogs (tests, tools, a headless session): a screen-mode switch
    /// changes only the state, and a dialog stays open until a stop. <paramref name="diagnostics"/> is op 0x1b2's text
    /// and <paramref name="agercMap"/> AGERC.DLL's map, new ones by default.</summary>
    public static ShellServices Headless(DiagnosticOutputState? diagnostics = null, AgercMap? agercMap = null)
        => new(diagnostics: diagnostics, agercMap: agercMap);

    /// <summary>What to call when a menu request is queued: the waits' wake, so a text wait takes it at once.</summary>
    public void WakeWaitsWith(Action wake) => _wake = wake ?? throw new ArgumentNullException(nameof(wake));

    // ---- the system menu ----

    /// <summary>Op 0x142's gate: 0 while CONFIG runs, when the native menu grays its settings commands.</summary>
    public int SystemMenuActionsEnabled
    {
        get => _scene.SystemMenuActionsEnabled;
        set => _scene.SystemMenuActionsEnabled = value;
    }

    /// <summary>Ops 0x148/0x149: how long the pointer must rest on the screen's top edge before the fullscreen
    /// strip shows (system_menu_top_edge_dwell_timer_tick@0x486280).</summary>
    public uint SystemMenuShowDelayMilliseconds
    {
        get => Volatile.Read(ref _scene.SystemMenuShowDelayMilliseconds);
        set => Volatile.Write(ref _scene.SystemMenuShowDelayMilliseconds, value);
    }

    /// <summary>Op 0x10f's system-key disable mask, read by the front end's F1 and F10 handling. Written on the engine
    /// thread; a front-end read sees the last completed write.</summary>
    public int SystemKeyDisableMask
    {
        get => Volatile.Read(ref _scene.SystemKeyDisableMask);
        set => Volatile.Write(ref _scene.SystemKeyDisableMask, value);
    }

    // ---- menu requests and the callbacks they launch ----

    /// <summary>Menu 0x9c63's Skip toggle. Safe from the front end's thread.</summary>
    public void RequestMessageSkipToggle() => QueueMenu(new(ShellMenuRequestKind.MessageSkipToggle));

    /// <summary>Menu 0x9c65's Auto toggle.</summary>
    public void RequestAutoMessageToggle() => QueueMenu(new(ShellMenuRequestKind.AutoMessageToggle));

    /// <summary>Menu 0x9c6f's read-skip toggle.</summary>
    public void RequestReadMessageSkipToggle() => QueueMenu(new(ShellMenuRequestKind.ReadMessageSkipToggle));

    /// <summary>The 設定 dialog's OK (agerc_settings_apply, then IAGEService +0x20 launching CALLBACK_SETTING.BIN):
    /// MessageSpeed as op 0x1b5 sets it (IAGEService +0x10 writes ctx+0x14e9c), MesWinAlpha as op 0x141 and the Auto
    /// delays as op 0x1b9.</summary>
    public void RequestMessageSettings(MessageSettings settings)
        => QueueMenu(new(ShellMenuRequestKind.MessageSettings, settings));

    /// <summary>True while requests wait for <see cref="TakeMenuRequests"/>.</summary>
    public bool HasMenuRequests => _scene.RequestsPending;

    /// <summary>The queued menu commands, oldest first, for the interpreter to apply on the engine thread; each is
    /// followed by CALLBACK_SETTING.BIN (<see cref="RequestSettingCallback"/>), as AGERC's command handler launches it
    /// after the service call. A screen-mode switch in the queue requests CALLBACK_WINDOW.BIN here.</summary>
    public IReadOnlyList<ShellMenuRequest> TakeMenuRequests()
    {
        if (!_scene.RequestsPending) return [];
        _scene.RequestsPending = false;
        List<ShellMenuRequest>? taken = null;
        while (_scene.Requests.TryDequeue(out Queued queued))
        {
            if (queued.Kind == QueuedKind.ScreenModeSwitched)
                _scene.WindowCallbackPending = _scene.DeviceSetupPending = true;
            else (taken ??= []).Add(queued.Request);
        }
        return taken ?? (IReadOnlyList<ShellMenuRequest>)[];
    }

    /// <summary>Whether a screen-mode switch draws the windows' live text again: display_toggle_screen_mode_and_menu_bar
    /// does so while display:VirtualFullScreenType is 2 (4.33G @0x4130f0 to 4.45D @0x413ac0; the build's
    /// <c>TextRules.LiveTextRedraw</c> says whether it redraws at all).</summary>
    public bool ScreenModeSwitchRedrawsText => _settings?.LoadInt("display", "VirtualFullScreenType", 0) == 2;

    /// <summary>Engine thread: whether a screen-mode switch was taken since the last call. Native's switch sets the
    /// Direct3D device up again (display_toggle_screen_mode_and_menu_bar calls gfx_setup_3d_transforms_and_lights@0x486260),
    /// which hands the 3D effects the camera's view (Graphics.SetUpDeviceTransforms).</summary>
    public bool TakeDeviceSetup()
    {
        bool pending = _scene.DeviceSetupPending;
        _scene.DeviceSetupPending = false;
        return pending;
    }

    /// <summary>Queue CALLBACK_SETTING.BIN (engine thread): after a menu command, or set:CancelMesSkipOnClick 2's
    /// cancel (script_launch_queue_enqueue@0x40f820).</summary>
    public void RequestSettingCallback() => _scene.SettingCallbackPending = true;

    /// <summary>The next queued callback script, in the order native's launch queue would hold them, or null. The
    /// interpreter runs it at its next instruction boundary outside a statement block, or from a text wait's input
    /// service.</summary>
    public string? TakeCallbackScript()
    {
        if (_scene.SettingCallbackPending)
        {
            _scene.SettingCallbackPending = false;
            return SettingCallbackScript;
        }
        if (_scene.WindowCallbackPending)
        {
            _scene.WindowCallbackPending = false;
            return WindowCallbackScript;
        }
        return null;
    }

    // ---- op 0x1b2 to 0x1b4's diagnostic text ----

    /// <summary>The text ops 0x1b2/0x1b3 have appended since op 0x1b4 last showed it.</summary>
    public string PendingDiagnosticText => _diagnostics.PendingText;

    public void AppendDiagnostic(string text) => _diagnostics.Append(text);

    public void ClearDiagnostic() => _diagnostics.Clear();

    // ---- scene reset ----

    /// <summary>scene_context_init_reset (op 0x9): the system-menu fields return to their defaults, and queued menu
    /// commands and callbacks go with the frames they were for; an open dialog is cancelled.</summary>
    public void ResetScene()
    {
        _scene = new();
        CancelDialogs();
    }

    private void QueueMenu(ShellMenuRequest request) => Queue(new Queued(QueuedKind.Menu, request));

    private void Queue(Queued queued)
    {
        _scene.Requests.Enqueue(queued);
        _scene.RequestsPending = true;
        _wake();
    }
}

/// <summary>
/// EngineCtx-lifetime accumulator used by opcodes 0x1b2 through 0x1b4. GameSession shares this
/// state across fresh scene VMs just as native AGE retains the embedded string across script frames.
/// </summary>
public sealed class DiagnosticOutputState
{
    private readonly System.Text.StringBuilder _text = new();

    public string PendingText => _text.ToString();

    internal void Append(string value) => _text.Append(value);
    internal void Clear() => _text.Clear();
}
