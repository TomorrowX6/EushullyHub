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
        RunOnEngineThread(natives.Waits, clock, vm, _ =>
        {
            // Fast single-frame tap at (400, 360) ("Load Data", y >= 300) with ZERO prior hover!
            if (!tapped && vm.IsRawInputCallbackActive)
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
        int gesturedTick = -1;
        RunOnEngineThread(natives.Waits, clock, vm, tick =>
        {
            if (!gestured && vm.IsRawInputCallbackActive)
            {
                gestured = true;
                gesturedTick = tick;
                // Emulate SDL_FINGERDOWN finger 1 -> immediately finger 2 (two-finger right click).
                natives.Waits.PointerMoved(400, 360);
                natives.Waits.TouchButton(0, pressed: true, 400, 360);
                natives.Waits.TouchButton(0, pressed: false, 400, 360);
                natives.Waits.MouseButton(1, pressed: true, 400, 360);
            }
            else if (gestured && tick == gesturedTick + 3)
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
        RunOnEngineThread(natives.Waits, clock, vm, _ =>
        {
            if (!tapped && vm.IsRawInputCallbackActive)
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

        RunOnEngineThread(waits, clock, vm, _ =>
        {
            if (!pressed && vm.IsRawInputCallbackActive)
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

    [Fact]
    public void HoverCallingTooltipHelperScriptDuringDispatch1DoesNotCancelTouchMenuTap()
    {
        // Models GAMESTART.BIN calling GSMES.BIN via 0x003 on hover (Dispatch #1) to draw a button tooltip.
        var clock = new FrameClock();
        using var locator = new PageLocatorState("GAMESTART", null);
        HeadlessNativesTests.NativeSet natives = HeadlessNativesTests.Natives(locator, clock);

        Script tooltipHelper = ScriptAssembler.Assemble(
            Table,
            "GSMES.BIN",
            [
                (0x50, [G(501), G(501), I(1)]), // G[501]++ (tooltip draw count)
                (0x02, []),
            ],
            []);

        Script menuScript = AssembleWithLabels("GAMESTART.BIN", lbl =>
        [
            (null,        0x55, [G(500), I(-1)]),                      // G[500] = activated item
            (null,        0x55, [G(501), I(0)]),                       // G[501] = tooltip helper invocations
            (null,        0x55, [G(502), I(0)]),                       // G[502] = dispatch count
            (null,        0x55, [L(0), I(0)]),                         // L[0]   = hovered item
            (null,        0x55, [L(30), I(0)]),                        // L[30]  = press latch
            (null,        0xcc, [I(10), I(lbl("cb"))]),
            ("loop",      0xcd, []),
            (null,        0x5f, [L(5), G(500), I(0)]),
            (null,        0xa0, [L(5), I(lbl("done")), I(NoJump)]),
            (null,        0x5f, [L(5), G(502), I(30)]),
            (null,        0xa0, [L(5), I(lbl("done")), I(NoJump)]),
            (null,        0xc8, [I(10)]),
            (null,        0x8c, [I(lbl("loop"))]),
            ("done",      0x02, []),

            ("cb",        0x50, [G(502), G(502), I(1)]),
            (null,        0x109, [L(1), L(2)]),
            (null,        0x108, [L(3)]),
            (null,        0x56, [L(4), L(3), I(1)]),
            (null,        0xa0, [L(30), I(lbl("latched")), I(lbl("not_latched"))]),
            ("not_latched", 0xa0, [L(4), I(lbl("do_latch")), I(lbl("do_hover"))]),
            ("do_hover",  0x5f, [L(0), L(2), I(300)]),
            (null,        0xa0, [L(0), I(lbl("draw_tip")), I(lbl("hover_ret"))]),
            ("draw_tip",  0x03, [I(200)]),                             // call GSMES.BIN during Dispatch #1 hover!
            ("hover_ret", 0x05, []),
            ("do_latch",  0x55, [L(30), I(1)]),
            (null,        0x05, []),
            ("latched",   0xa0, [L(4), I(lbl("still_held")), I(lbl("do_activate"))]),
            ("still_held",0x05, []),
            ("do_activate", 0x55, [G(500), L(0)]),
            (null,        0x55, [L(30), I(0)]),
            (null,        0x05, []),
        ]);

        var provider = new MapScriptProvider(new Dictionary<long, Script> { [200] = tooltipHelper });
        var vm = new VirtualMachine(menuScript, Table, natives.Waits, provider: provider, skipAndAuto: natives.Skip,
                                    audio: natives.Audio, tick: natives.Tick, graphics: natives.Graphics,
                                    movies: natives.Movies, saves: natives.Saves, shell: natives.Shell,
                                    text: natives.Text);

        bool tapped = false;
        RunOnEngineThread(natives.Waits, clock, vm, _ =>
        {
            if (!tapped && vm.IsRawInputCallbackActive)
            {
                tapped = true;
                natives.Waits.PointerMoved(400, 360);
                natives.Waits.TouchButton(0, pressed: true, 400, 360);
                natives.Waits.TouchButton(0, pressed: false, 400, 360);
            }
        });

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(1, vm.Globals.GetValueOrDefault(500));            // Item 1 activated on FIRST tap!
        Assert.True(vm.Globals.GetValueOrDefault(501) >= 1);           // GSMES.BIN ran during hover!
    }

    [Fact]
    public void AllmapPatternCallingPreloadedHelperEveryDispatchActivatesOnSingleTouchTap()
    {
        // Reproduces amayui/ALLMAP.BIN: a 0x0cc callback calls a preloaded helper script (DRAWORN.BIN via 0x006/0x008)
        // at the end of EVERY SINGLE DISPATCH (both Dispatch #1 Hover and Dispatch #2 Press!), latches LMB on Dispatch #2,
        // and activates the tapped city on Dispatch #3 release.
        var clock = new FrameClock();
        using var locator = new PageLocatorState("ALLMAP", null);
        HeadlessNativesTests.NativeSet natives = HeadlessNativesTests.Natives(locator, clock);

        Script drawOrn = ScriptAssembler.Assemble(
            Table,
            "DRAWORN.BIN",
            [
                (0x50, [G(511), G(511), I(1)]), // G[511]++ (DRAWORN.BIN run count)
                (0x02, []),
            ],
            []);

        Script allMap = AssembleWithLabels("ALLMAP.BIN", lbl =>
        [
            (null,        0x55, [G(510), I(-1)]),                      // G[510] = entered city id
            (null,        0x55, [G(511), I(0)]),                       // G[511] = DRAWORN.BIN calls
            (null,        0x55, [G(512), I(0)]),                       // G[512] = dispatch count
            (null,        0x55, [L(0), I(0)]),                         // L[0]   = hovered city (0 = none, 1 = city)
            (null,        0x55, [L(30), I(0)]),                        // L[30]  = LMB latched
            (null,        0x06, [I(201), I(0x1c)]),                    // preload DRAWORN.BIN into slot 0x1c
            (null,        0xcc, [I(16), I(lbl("cb"))]),                // register 16ms mouse callback
            ("loop",      0xcd, []),
            (null,        0x5f, [L(5), G(510), I(0)]),
            (null,        0xa0, [L(5), I(lbl("done")), I(NoJump)]),
            (null,        0x5f, [L(5), G(512), I(30)]),
            (null,        0xa0, [L(5), I(lbl("done")), I(NoJump)]),
            (null,        0xc8, [I(16)]),
            (null,        0x8c, [I(lbl("loop"))]),
            ("done",      0x02, []),

            // Callback runs hover/click logic, then ALWAYS calls preloaded DRAWORN.BIN (0x008 0x1c) before ret!
            ("cb",        0x50, [G(512), G(512), I(1)]),
            (null,        0x109, [L(1), L(2)]),
            (null,        0x108, [L(3)]),
            (null,        0x56, [L(4), L(3), I(1)]),
            (null,        0xa0, [L(30), I(lbl("latched")), I(lbl("not_latched"))]),

            ("not_latched", 0xa0, [L(4), I(lbl("do_latch")), I(lbl("do_hover"))]),
            ("do_hover",  0x5f, [L(0), L(2), I(300)]),                 // hover city 1 if y >= 300
            (null,        0x8c, [I(lbl("draw_orn"))]),
            ("do_latch",  0x55, [L(30), I(1)]),                        // latch LMB on hovered city L[0]
            (null,        0x8c, [I(lbl("draw_orn"))]),

            ("latched",   0xa0, [L(4), I(lbl("draw_orn")), I(lbl("do_activate"))]),
            ("do_activate", 0x55, [G(510), L(0)]),                     // enter hovered city!
            (null,        0x55, [L(30), I(0)]),

            ("draw_orn",  0x08, [I(0x1c)]),                            // call preloaded DRAWORN.BIN on EVERY tick!
            (null,        0x05, []),
        ]);

        var provider = new MapScriptProvider(new Dictionary<long, Script> { [201] = drawOrn });
        var vm = new VirtualMachine(allMap, Table, natives.Waits, provider: provider, skipAndAuto: natives.Skip,
                                    audio: natives.Audio, tick: natives.Tick, graphics: natives.Graphics,
                                    movies: natives.Movies, saves: natives.Saves, shell: natives.Shell,
                                    text: natives.Text);

        bool tapped = false;
        RunOnEngineThread(natives.Waits, clock, vm, _ =>
        {
            if (!tapped && vm.IsRawInputCallbackActive)
            {
                tapped = true;
                natives.Waits.PointerMoved(420, 360);
                natives.Waits.TouchButton(0, pressed: true, 420, 360);
                natives.Waits.TouchButton(0, pressed: false, 420, 360);
            }
        });

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(1, vm.Globals.GetValueOrDefault(510));            // City 1 entered on FIRST tap!
        Assert.True(vm.Globals.GetValueOrDefault(511) >= 3);           // DRAWORN.BIN ran on Dispatch #1, #2, and #3!
    }

    [Fact]
    public void ClickOnUpAdvHotspotDirectTouchTapActivatesOnFirstTapEvenWhenEnterRunsBeforeRelease()
    {
        // On CLICKONUP=1 games, touching down on an ADV hotspot (e.g. SAVE/LOAD/AUTO/SKIP/LOG/HIDE) queues its Enter
        // callback. Previously LMB=1 was set on touch-down, so when Enter dispatched before touch-up,
        // FlushActionTriggers() armed _clickSuppressorArmed and swallowed the touch-up click.
        var clock = new FrameClock();
        using var locator = new PageLocatorState("ADV", null);
        HeadlessNativesTests.NativeSet natives = HeadlessNativesTests.Natives(locator, clock);
        var waits = new InputAndWaits(natives.Skip, natives.Audio, natives.Tick, natives.Graphics,
                                      natives.Movies, natives.Shell, natives.Text, clock, locator)
        {
            ClickOnUp = true,
        };

        Script script = AssembleWithLabels("ADV.BIN", lbl =>
        [
            (null,       0x55, [G(600), I(0)]),                        // G[600] = Enter callback count
            (null,       0x55, [G(601), I(0)]),                        // G[601] = Activate callback count
            (null,       0x55, [G(602), I(0)]),                        // G[602] = Advanced past 0x72 wait
            // Hotspot rect (600..660, 540..580): enter, leave=-1, activate
            (null,       0x90, [I(600), I(540), I(60), I(40), I(lbl("on_enter")), I(-1), I(lbl("on_activate"))]),
            (null,       0x94, []),
            (null,       0x72, [I(0)]),
            (null,       0x55, [G(602), I(1)]),
            (null,       0x02, []),

            ("on_enter", 0x50, [G(600), G(600), I(1)]),
            (null,       0x05, []),

            ("on_activate", 0x50, [G(601), G(601), I(1)]),
            (null,       0x05, []),
        ]);

        var vm = new VirtualMachine(script, Table, waits, skipAndAuto: natives.Skip,
                                    audio: natives.Audio, tick: natives.Tick, graphics: natives.Graphics,
                                    movies: natives.Movies, saves: natives.Saves, shell: natives.Shell,
                                    text: natives.Text);

        bool touchedDown = false;
        bool touchedUp = false;
        bool finishedWait = false;
        RunOnEngineThread(waits, clock, vm, _ =>
        {
            if (!touchedDown && waits.IsWaiting)
            {
                touchedDown = true;
                // Touch down directly on SAVE hotspot from outside (pointer started elsewhere).
                waits.TouchButton(0, pressed: true, 630, 560);
            }
            else if (touchedDown && !touchedUp && vm.Globals.GetValueOrDefault(600) == 1 && waits.IsWaiting)
            {
                // Enter callback HAS ALREADY RUN while finger is still down!
                // Now lift finger — this MUST activate the hotspot on the FIRST tap!
                touchedUp = true;
                waits.TouchButton(0, pressed: false, 630, 560);
            }
            else if (touchedUp && !finishedWait && vm.Globals.GetValueOrDefault(601) == 1 && waits.IsWaiting)
            {
                // Hotspot activated on first tap! Now tap empty space to exit the 0x72 wait cleanly.
                finishedWait = true;
                waits.TouchButton(0, pressed: true, 100, 100);
                waits.TouchButton(0, pressed: false, 100, 100);
            }
        });

        Assert.True(touchedDown);
        Assert.True(touchedUp);
        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(1, vm.Globals.GetValueOrDefault(600));            // Enter ran once
        Assert.Equal(1, vm.Globals.GetValueOrDefault(601));            // Activate ran on FIRST tap!
        Assert.Equal(1, vm.Globals.GetValueOrDefault(602));            // Empty-space tap advanced wait
    }

    [Fact]
    public void CancelTouchInputReleasesHeldPressUnderClickOnUpWithoutFiringClick()
    {
        var clock = new FrameClock();
        using var locator = new PageLocatorState("ADV", null);
        HeadlessNativesTests.NativeSet natives = HeadlessNativesTests.Natives(locator, clock);
        var waits = new InputAndWaits(natives.Skip, natives.Audio, natives.Tick, natives.Graphics,
                                      natives.Movies, natives.Shell, natives.Text, clock, locator)
        {
            ClickOnUp = true,
        };

        // Test 1: Raw InputAndWaits + ADV wait under ClickOnUp=True.
        // Hold LMB (as happens on non-ADV touch-down or MouseButton down), then call CancelTouchInput():
        // MUST release LMB state WITHOUT advancing the CLICKONUP=1 ADV wait!
        Script advScript = ScriptAssembler.Assemble(
            Table,
            "ADV.BIN",
            [
                (0x55, [G(700), I(0)]),
                (0x72, [I(0)]),
                (0x55, [G(700), I(1)]),
                (0x108, [G(701)]),
                (0x02, []),
            ],
            []);
        var vm = new VirtualMachine(advScript, Table, waits, skipAndAuto: natives.Skip,
                                    audio: natives.Audio, tick: natives.Tick, graphics: natives.Graphics,
                                    movies: natives.Movies, saves: natives.Saves, shell: natives.Shell,
                                    text: natives.Text);

        int waitTicks = 0;
        bool advancedOnCancel = false;
        RunOnEngineThread(waits, clock, vm, _ =>
        {
            if (!waits.IsWaiting) return;
            waitTicks++;
            if (waitTicks == 1)
            {
                // Hold physical LMB down, then cancel touch without releasing via RouteMouseButton.
                waits.MouseButton(0, pressed: true, 400, 300);
                waits.CancelTouchInput();
            }
            else if (waitTicks == 4)
            {
                if (vm.Globals.GetValueOrDefault(700) != 0)
                    advancedOnCancel = true;
                // Now send a real click to finish the test.
                waits.TouchButton(0, pressed: true, 400, 300);
                waits.TouchButton(0, pressed: false, 400, 300);
            }
        });

        Assert.False(advancedOnCancel);
        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(1, vm.Globals.GetValueOrDefault(700));
        Assert.Equal(0, vm.Globals.GetValueOrDefault(701));            // LMB is cleanly released (0)

        // Test 2: Active 0x0cc menu — CancelTouchInput() cancels in-flight synthesized tap with ZERO click.
        var clock2 = new FrameClock();
        using var locator2 = new PageLocatorState("TITLE", null);
        HeadlessNativesTests.NativeSet natives2 = HeadlessNativesTests.Natives(locator2, clock2);
        Script menuScript = BuildRawMenuScript(maxDispatches: 8);
        VirtualMachine vm2 = natives2.Vm(menuScript, Table);

        bool canceled = false;
        RunOnEngineThread(natives2.Waits, clock2, vm2, _ =>
        {
            if (!canceled && vm2.IsRawInputCallbackActive)
            {
                canceled = true;
                natives2.Waits.TouchButton(0, pressed: true, 400, 360);
                natives2.Waits.CancelTouchInput();
            }
        });

        Assert.Equal("exit", vm2.HaltReason);
        Assert.Equal(-1, vm2.Globals.GetValueOrDefault(100));          // No item activated
        Assert.Equal(0, vm2.Globals.GetValueOrDefault(103));           // No synthetic LMB press fired
    }

    [Fact]
    public void CancelTouchInputReleasesHeldRightButtonUnderClickOnUpWithoutFiringAction()
    {
        var clock = new FrameClock();
        using var locator = new PageLocatorState("ADV_RMB", null);
        HeadlessNativesTests.NativeSet natives = HeadlessNativesTests.Natives(locator, clock);
        var waits = new InputAndWaits(natives.Skip, natives.Audio, natives.Tick, natives.Graphics,
                                      natives.Movies, natives.Shell, natives.Text, clock, locator)
        {
            ClickOnUp = true,
        };

        // Map physical mouse button 1 (RMB) to logical action 5 via op 0x101, and bind action 5 to a hotspot callback
        // via 0x90 + 0x97 + 0x94. Holding RMB and canceling via CancelTouchInput() MUST clear held RMB (0x108 == 0)
        // WITHOUT dispatching the CLICKONUP=1 right-click callback, whereas a normal RMB click DOES fire it.
        Script script = AssembleWithLabels("ADV_RMB.BIN", lbl =>
        [
            (null,        0x55, [G(750), I(0)]),                       // G[750] = RMB action callback count
            (null,        0x55, [G(751), I(-1)]),                      // G[751] = raw mouse bitmask after exit
            (null,        0x10b, [I(1), I(1)]),                        // map button slot 1 (logical action 5) -> physical button 1 (RMB)
            (null,        0x90, [I(10), I(20), I(20), I(20), I(-1), I(-1), I(lbl("on_rmb"))]),
            (null,        0x97, [I(10), I(20), I(20), I(20), I(5)]),
            (null,        0x94, []),
            (null,        0x72, [I(0)]),                               // ADV wait
            (null,        0x108, [G(751)]),                            // inspect raw mouse bitmask after wait
            (null,        0x02, []),

            ("on_rmb",    0x50, [G(750), G(750), I(1)]),
            (null,        0x05, []),
        ]);

        var vm = new VirtualMachine(script, Table, waits, skipAndAuto: natives.Skip,
                                    audio: natives.Audio, tick: natives.Tick, graphics: natives.Graphics,
                                    movies: natives.Movies, saves: natives.Saves, shell: natives.Shell,
                                    text: natives.Text);

        int ticks = 0;
        long rmbCountAfterCancel = -1;
        RunOnEngineThread(waits, clock, vm, _ =>
        {
            if (!waits.IsWaiting) return;
            ticks++;
            if (ticks == 1)
            {
                // Simulate two-finger gesture pressing synthetic RMB, then gesture being canceled (ACTION_CANCEL / background).
                waits.MouseButton(1, pressed: true, 400, 300);
                waits.CancelTouchInput();
            }
            else if (ticks == 3)
            {
                rmbCountAfterCancel = vm.Globals.GetValueOrDefault(750);
                // Now send a real completed RMB click to verify the action binding itself is live!
                waits.MouseButton(1, pressed: true, 400, 300);
                waits.MouseButton(1, pressed: false, 400, 300);
            }
            else if (ticks == 6)
            {
                // Advance cleanly with LMB click to finish the wait and read 0x108.
                waits.TouchButton(0, pressed: true, 400, 300);
                waits.TouchButton(0, pressed: false, 400, 300);
            }
        });

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(0, rmbCountAfterCancel);                           // RMB callback MUST NOT have fired on cancel!
        Assert.Equal(1, vm.Globals.GetValueOrDefault(750));             // Completed RMB click DID fire the action!
        Assert.Equal(0, vm.Globals.GetValueOrDefault(751));             // Raw RMB bitmask (0x2) MUST be cleared!
    }

    [Fact]
    public void TouchTapOn0x0ce0x0cfTimedCatchUpMenuSynthesizesHoverPressReleaseSequence()
    {
        var clock = new FrameClock();
        using var locator = new PageLocatorState("CATCHUP_MENU", null);
        HeadlessNativesTests.NativeSet natives = HeadlessNativesTests.Natives(locator, clock);

        Script script = AssembleWithLabels("CATCHUP_MENU.BIN", lbl =>
        [
            (null,        0x55, [G(800), I(-1)]),                      // G[800] = activated item
            (null,        0x55, [G(801), I(0)]),                       // G[801] = dispatch count
            (null,        0x55, [G(802), I(0)]),                       // G[802] = LMB ever seen
            (null,        0x55, [L(0), I(0)]),                         // L[0]   = hovered item
            (null,        0x55, [L(30), I(0)]),                        // L[30]  = press latch
            (null,        0xce, [I(10), I(lbl("cb")), I(lbl("cb"))]),  // 10ms timed catch-up callback
            ("loop",      0xcf, []),
            (null,        0x5f, [L(5), G(800), I(0)]),
            (null,        0xa0, [L(5), I(lbl("done")), I(NoJump)]),
            (null,        0x5f, [L(5), G(801), I(30)]),
            (null,        0xa0, [L(5), I(lbl("done")), I(NoJump)]),
            (null,        0xc8, [I(10)]),
            (null,        0x8c, [I(lbl("loop"))]),
            ("done",      0x02, []),

            ("cb",        0x50, [G(801), G(801), I(1)]),
            (null,        0x109, [L(1), L(2)]),
            (null,        0x108, [L(3)]),
            (null,        0x56, [L(4), L(3), I(1)]),
            (null,        0xa0, [L(4), I(lbl("mark_lmb")), I(lbl("chk_latch"))]),
            ("mark_lmb",  0x55, [G(802), I(1)]),
            ("chk_latch", 0xa0, [L(30), I(lbl("latched")), I(lbl("not_latched"))]),
            ("not_latched", 0xa0, [L(4), I(lbl("do_latch")), I(lbl("do_hover"))]),
            ("do_hover",  0x5f, [L(0), L(2), I(300)]),
            (null,        0x05, []),
            ("do_latch",  0x55, [L(30), I(1)]),
            (null,        0x05, []),
            ("latched",   0xa0, [L(4), I(lbl("still_held")), I(lbl("do_activate"))]),
            ("still_held",0x05, []),
            ("do_activate", 0x55, [G(800), L(0)]),
            (null,        0x55, [L(30), I(0)]),
            (null,        0x05, []),
        ]);

        VirtualMachine vm = natives.Vm(script, Table);

        bool tapped = false;
        RunOnEngineThread(natives.Waits, clock, vm, _ =>
        {
            if (!tapped && vm.Globals.GetValueOrDefault(801) >= 1)
            {
                tapped = true;
                natives.Waits.PointerMoved(400, 360);
                natives.Waits.TouchButton(0, pressed: true, 400, 360);
                natives.Waits.TouchButton(0, pressed: false, 400, 360);
            }
        });

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(1, vm.Globals.GetValueOrDefault(800));            // Activated item 1 on FIRST tap!
        Assert.True(vm.Globals.GetValueOrDefault(801) >= 3);
        Assert.Equal(1, vm.Globals.GetValueOrDefault(802));
    }
}
