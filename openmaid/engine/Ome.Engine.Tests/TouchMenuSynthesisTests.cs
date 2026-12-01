using Ome.Engine.Diagnostics;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Sys4;
using Ome.Engine.Vm;
using Xunit;

public class TouchMenuSynthesisTests
{
    private const int T_IMM = 0, T_GINT = 3, T_LINT = 9;
    private const long NoJump = 0xFFFFFFFF;
    private static readonly OpcodeTable Table = OpcodeTableJson.Load(Paths.OpcodesJson);
    private static Operand I(long v) => new(T_IMM, v);
    private static Operand G(int addr) => new(T_GINT, addr);
    private static Operand L(int addr) => new(T_LINT, addr);

    /// <summary>
    /// Helper that computes exact dword instruction offsets when assembling branching test scripts.
    /// </summary>
    private static Script AssembleWithLabels(string name, Func<Func<string, int>, List<(string? Label, int Op, Operand[] Args)>> build)
    {
        // Pass 1: measure offsets with placeholder target 0.
        var placeholder = build(_ => 0);
        var offsets = new Dictionary<string, int>(StringComparer.Ordinal);
        int off = 0;
        foreach (var (label, _, args) in placeholder)
        {
            if (label != null) offsets[label] = off;
            off += 1 + 2 * args.Length;
        }
        // Pass 2: build with real dword offsets.
        var resolved = build(lbl => offsets[lbl]);
        return ScriptAssembler.Assemble(
            Table,
            name,
            resolved.Select(entry => (entry.Op, entry.Args)).ToList(),
            []);
    }

    /// <summary>
    /// Models the exact AGE 0x0cc/0x0cd menu state machine (e.g. bg2 TITLE.BIN):
    /// - L[0] starts at 0 (default item: Game Start).
    /// - L[30] is the LMB-pressed latch (0 = idle, 1 = LMB held on L[0]).
    /// - Callback reads cursor (x, y) via 0x109 and raw buttons via 0x108:
    ///   - Records RMB seen in G[102] and LMB ever seen in G[103].
    ///   - If L[30] == 0:
    ///     - If LMB == 0 (hover): updates L[0] = (y >= 300 ? 1 : 0).
    ///     - If LMB == 1 (press): latches L[30] = 1 WITHOUT changing L[0] (reproducing TITLE.BIN's bug if hover didn't run first!).
    ///   - Else (L[30] == 1):
    ///     - If LMB == 0 (release): activates G[100] = L[0] and clears L[30] = 0.
    /// Main loop dispatches 0x0cd + 0xc8(10) until G[100] >= 0 or G[101] >= maxDispatches.
    /// </summary>
    private static Script BuildRawMenuScript(int maxDispatches = 30)
    {
        return AssembleWithLabels("TITLE.BIN", lbl =>
        [
            (null,       0x55, [G(100), I(-1)]),                       // G[100] = -1 (activated item)
            (null,       0x55, [G(101), I(0)]),                        // G[101] = 0  (callback dispatch count)
            (null,       0x55, [G(102), I(0)]),                        // G[102] = 0  (RMB observed)
            (null,       0x55, [G(103), I(0)]),                        // G[103] = 0  (LMB ever observed)
            (null,       0x55, [L(0), I(0)]),                          // L[0]   = 0  (default hovered item: New Game)
            (null,       0x55, [L(30), I(0)]),                         // L[30]  = 0  (click latch)
            (null,       0xcc, [I(10), I(lbl("cb"))]),                 // register 10ms mouse callback
            ("loop",     0xcd, []),                                    // dispatch callback if interval elapsed
            (null,       0x5f, [L(5), G(100), I(0)]),                  // L[5] = (G[100] >= 0)
            (null,       0xa0, [L(5), I(lbl("done")), I(NoJump)]),     // if activated -> exit
            (null,       0x5f, [L(5), G(101), I(maxDispatches)]),      // L[5] = (G[101] >= maxDispatches)
            (null,       0xa0, [L(5), I(lbl("done")), I(NoJump)]),     // if timeout -> exit
            (null,       0xc8, [I(10)]),                               // sleep 10ms
            (null,       0x8c, [I(lbl("loop"))]),
            ("done",     0x02, []),

            // Callback body:
            ("cb",       0x50, [G(101), G(101), I(1)]),                // G[101]++
            (null,       0x109, [L(1), L(2)]),                         // L[1]=x, L[2]=y
            (null,       0x108, [L(3)]),                               // L[3]=buttons
            (null,       0x56, [L(4), L(3), I(2)]),                    // L[4] = buttons & 2 (RMB)
            (null,       0xa0, [L(4), I(lbl("mark_rmb")), I(lbl("chk_lmb"))]),
            ("mark_rmb", 0x55, [G(102), I(1)]),
            ("chk_lmb",  0x56, [L(4), L(3), I(1)]),                    // L[4] = buttons & 1 (LMB)
            (null,       0xa0, [L(4), I(lbl("mark_lmb")), I(lbl("chk_latch"))]),
            ("mark_lmb", 0x55, [G(103), I(1)]),
            ("chk_latch",0xa0, [L(30), I(lbl("latched")), I(lbl("not_latched"))]),

            // Not latched (L[30] == 0):
            ("not_latched", 0xa0, [L(4), I(lbl("do_latch")), I(lbl("do_hover"))]),
            ("do_hover", 0x5f, [L(0), L(2), I(300)]),                  // L[0] = (y >= 300 ? 1 : 0)
            (null,       0x05, []),
            ("do_latch", 0x55, [L(30), I(1)]),                         // latch click on existing L[0]
            (null,       0x05, []),

            // Latched (L[30] == 1):
            ("latched",  0xa0, [L(4), I(lbl("still_held")), I(lbl("do_activate"))]),
            ("still_held", 0x05, []),
            ("do_activate", 0x55, [G(100), L(0)]),                     // activate selected L[0]
            (null,       0x55, [L(30), I(0)]),
            (null,       0x05, []),
        ]);
    }

    private static void RunOnEngineThread(InputAndWaits waits, FrameClock clock, VirtualMachine vm, Action<int>? onTick = null)
    {
        Task engine = Task.Run(() => waits.RunEngine(() => vm.Run()));
        int tick = 0;
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (!engine.IsCompleted && DateTime.UtcNow < deadline)
        {
            onTick?.Invoke(tick++);
            clock.Advance(0.012);
            waits.RunFrameTurn(null, null, null, 4, out _);
            Thread.Sleep(1);
        }
        Assert.True(engine.Wait(TimeSpan.FromSeconds(5)), "VM did not complete within timeout");
    }

    [Fact]
    public void TouchTapOn0x0ccRawMouseMenuSynthesizesHoverPressReleaseSequence()
    {
        var clock = new FrameClock();
        using var locator = new PageLocatorState("TITLE", null);
        HeadlessNativesTests.NativeSet natives = HeadlessNativesTests.Natives(locator, clock);
        Script script = BuildRawMenuScript();
        VirtualMachine vm = natives.Vm(script, Table);

        bool tapped = false;
        RunOnEngineThread(natives.Waits, clock, vm, tick =>
        {
            // Fast single-frame tap at (400, 360) ("Load Data", y >= 300) with ZERO prior hover!
            if (!tapped && tick == 2)
            {
                tapped = true;
                natives.Waits.PointerMoved(400, 360);
                natives.Waits.TouchButton(0, pressed: true, 400, 360);
                natives.Waits.TouchButton(0, pressed: false, 400, 360);
            }
        });

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(1, vm.Globals.GetValueOrDefault(100));   // Activated item 1 (Load Data), NOT 0 (Game Start)!
        Assert.True(vm.Globals.GetValueOrDefault(101) >= 3);  // Hover (#1) -> Press (#2) -> Release (#3)
        Assert.Equal(1, vm.Globals.GetValueOrDefault(103));   // LMB was observed on dispatch #2
    }

    [Fact]
    public void TouchTwoFingerRightClickCancelsPendingSyntheticLeftClick()
    {
        var clock = new FrameClock();
        using var locator = new PageLocatorState("TITLE", null);
        HeadlessNativesTests.NativeSet natives = HeadlessNativesTests.Natives(locator, clock);
        Script script = BuildRawMenuScript(maxDispatches: 8);
        VirtualMachine vm = natives.Vm(script, Table);

        bool gestured = false;
        RunOnEngineThread(natives.Waits, clock, vm, tick =>
        {
            if (!gestured && tick == 2)
            {
                gestured = true;
                // Emulate SDL_FINGERDOWN finger 1 -> immediately finger 2 (two-finger right click).
                natives.Waits.PointerMoved(400, 360);
                natives.Waits.TouchButton(0, pressed: true, 400, 360);
                natives.Waits.TouchButton(0, pressed: false, 400, 360);
                natives.Waits.MouseButton(1, pressed: true, 400, 360);
            }
            else if (tick == 5)
            {
                natives.Waits.MouseButton(1, pressed: false, 400, 360);
            }
        });

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(-1, vm.Globals.GetValueOrDefault(100));  // No menu item left-clicked
        Assert.Equal(1, vm.Globals.GetValueOrDefault(102));   // RMB was observed cleanly
        Assert.Equal(0, vm.Globals.GetValueOrDefault(103));   // ZERO phantom LMB press!
    }

    [Fact]
    public void TouchTapOutsideRawMenuAdvancesAdv0x72WaitImmediately()
    {
        var clock = new FrameClock();
        using var locator = new PageLocatorState("ADV", null);
        HeadlessNativesTests.NativeSet natives = HeadlessNativesTests.Natives(locator, clock);
        Script script = ScriptAssembler.Assemble(
            Table,
            "ADV.BIN",
            [
                (0x72, [I(0)]),                 // ADV text wait (not a 0x0cc menu)
                (0x55, [G(200), I(42)]),
                (0x02, []),
            ],
            []);
        VirtualMachine vm = natives.Vm(script, Table);

        bool tapped = false;
        RunOnEngineThread(natives.Waits, clock, vm, _ =>
        {
            if (!tapped && natives.Waits.IsWaiting)
            {
                tapped = true;
                natives.Waits.TouchButton(0, pressed: true, 400, 300);
                natives.Waits.TouchButton(0, pressed: false, 400, 300);
            }
        });

        Assert.True(tapped);
        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(42, vm.Globals.GetValueOrDefault(200));
    }

    [Fact]
    public void Unregistering0x0ccDuringSyntheticPressReleasesLmbCleanly()
    {
        var clock = new FrameClock();
        using var locator = new PageLocatorState("MENU", null);
        HeadlessNativesTests.NativeSet natives = HeadlessNativesTests.Natives(locator, clock);

        // Callback unregisters 0x0cc on the exact dispatch that observes LMB=1 (never reaching dispatch #3).
        // After leaving the loop, 0x108 MUST read 0 (synthetic LMB released, never stuck!).
        Script script = AssembleWithLabels("MENU.BIN", lbl =>
        [
            (null,     0x55, [G(300), I(0)]),                       // saw LMB=1 flag
            (null,     0x55, [G(301), I(-1)]),                      // post-unregister 0x108 state
            (null,     0xcc, [I(10), I(lbl("cb"))]),
            ("loop",   0xcd, []),
            (null,     0xa0, [G(300), I(lbl("after")), I(NoJump)]),
            (null,     0xc8, [I(10)]),
            (null,     0x8c, [I(lbl("loop"))]),
            ("after",  0x108, [G(301)]),                            // must be 0, NOT 1!
            (null,     0x02, []),

            ("cb",     0x108, [L(3)]),
            (null,     0x56, [L(4), L(3), I(1)]),
            (null,     0xa0, [L(4), I(lbl("pressed")), I(lbl("cb_ret"))]),
            ("pressed",0x55, [G(300), I(1)]),
            (null,     0xcc, [I(0), I(-1)]),                        // unregister callback immediately on press
            ("cb_ret", 0x05, []),
        ]);
        VirtualMachine vm = natives.Vm(script, Table);

        bool tapped = false;
        RunOnEngineThread(natives.Waits, clock, vm, tick =>
        {
            if (!tapped && tick == 2)
            {
                tapped = true;
                // Press WITHOUT release yet (finger held down while menu exits on press).
                natives.Waits.TouchButton(0, pressed: true, 400, 360);
            }
        });

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(1, vm.Globals.GetValueOrDefault(300));
        Assert.Equal(0, vm.Globals.GetValueOrDefault(301));         // Synthetic LMB cleanly released!
    }

    private sealed class MapScriptProvider(Dictionary<long, Script> scripts) : IScriptProvider
    {
        public Script? GetById(long id) => scripts.GetValueOrDefault(id);
    }

    [Fact]
    public void TouchUpAfterCanceledSynthesizedPressIsConsumedUnderClickOnUp()
    {
        var clock = new FrameClock();
        using var locator = new PageLocatorState("ROOT", null);
        HeadlessNativesTests.NativeSet natives = HeadlessNativesTests.Natives(locator, clock);
        var waits = new InputAndWaits(natives.Skip, natives.Audio, natives.Tick, natives.Graphics,
                                      natives.Movies, natives.Shell, natives.Text, clock, locator)
        {
            ClickOnUp = true,
        };

        // Child menu script registers 0x0cc and returns immediately on synthetic LMB press (before finger lifts).
        // Parent ROOT script then immediately enters an ADV 0x72 wait under CLICKONUP=1.
        // Lifting the original finger MUST be consumed and MUST NOT advance the 0x72 wait;
        // only a fresh tap (down + up) should advance it.
        Script menuScript = AssembleWithLabels("MENU.BIN", lbl =>
        [
            (null,     0x55, [G(400), I(0)]),                       // saw LMB=1 in menu
            (null,     0xcc, [I(10), I(lbl("cb"))]),
            ("loop",   0xcd, []),
            (null,     0xa0, [G(400), I(lbl("done")), I(NoJump)]),
            (null,     0xc8, [I(10)]),
            (null,     0x8c, [I(lbl("loop"))]),
            ("done",   0x02, []),                                   // exit MENU frame back to ROOT

            ("cb",     0x108, [L(3)]),
            (null,     0x56, [L(4), L(3), I(1)]),
            (null,     0xa0, [L(4), I(lbl("pressed")), I(lbl("cb_ret"))]),
            ("pressed",0x55, [G(400), I(1)]),
            (null,     0xcc, [I(0), I(-1)]),                        // unregister 0x0cc while finger still down
            ("cb_ret", 0x05, []),
        ]);
        Script rootScript = ScriptAssembler.Assemble(
            Table,
            "ROOT.BIN",
            [
                (0x55, [G(401), I(0)]),                             // entered ADV wait
                (0x55, [G(402), I(0)]),                             // exited ADV wait
                (0x03, [I(100)]),                                   // call MENU.BIN
                (0x55, [G(401), I(1)]),
                (0x72, [I(0)]),                                     // ADV wait in newly entered scene
                (0x55, [G(402), I(1)]),
                (0x02, []),
            ],
            []);
        var provider = new MapScriptProvider(new Dictionary<long, Script> { [100] = menuScript });
        var vm = new VirtualMachine(rootScript, Table, waits, provider: provider, skipAndAuto: natives.Skip,
                                    audio: natives.Audio, tick: natives.Tick, graphics: natives.Graphics,
                                    movies: natives.Movies, saves: natives.Saves, shell: natives.Shell,
                                    text: natives.Text);

        bool pressed = false;
        int advWaitTicks = 0;
        bool liftedOriginalFinger = false;
        bool advancedPrematurely = false;
        bool sentFreshTap = false;

        RunOnEngineThread(waits, clock, vm, t =>
        {
            if (!pressed && t == 2)
            {
                pressed = true;
                waits.TouchButton(0, pressed: true, 400, 360);
            }
            else if (vm.Globals.GetValueOrDefault(401) == 1 && waits.IsWaiting)
            {
                advWaitTicks++;
                if (!liftedOriginalFinger && advWaitTicks == 1)
                {
                    liftedOriginalFinger = true;
                    // Original finger lifts after menu already unregistered 0x0cc and entered ADV wait.
                    waits.TouchButton(0, pressed: false, 400, 360);
                }
                else if (liftedOriginalFinger && advWaitTicks == 4 && !sentFreshTap)
                {
                    // Must still be waiting (G[402] == 0) after original finger lift!
                    if (vm.Globals.GetValueOrDefault(402) != 0)
                        advancedPrematurely = true;
                    sentFreshTap = true;
                    // Now a brand new tap (down + up) should advance the CLICKONUP=1 wait cleanly.
                    waits.TouchButton(0, pressed: true, 400, 360);
                    waits.TouchButton(0, pressed: false, 400, 360);
                }
            }
        });

        Assert.True(liftedOriginalFinger);
        Assert.False(advancedPrematurely);
        Assert.True(sentFreshTap);
        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(1, vm.Globals.GetValueOrDefault(402));
    }
}
