using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ome.Engine.Devices;
using Ome.Engine.Diagnostics;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Modding;
using Ome.Engine.Natives;
using Ome.Engine.Persistence;
using Ome.Engine.Sys4;
using Ome.Engine.Vm;
using Ome.Scripting.Lua;
using Xunit;

namespace Ome.Engine.Tests;

using Script = Ome.Engine.Model.Script;

/// <summary>
/// Regression tests for verified P0/P1/P2 VM, script loader, ABI, and input/waits fixes.
/// </summary>
public sealed class VmAuditFixesTests
{
    private const int Imm = 0, Float = 1, Str = 2, GlobalInt = 3, GlobalFloat = 4, GlobalString = 5;
    private const int LocalInt = 9, LocalFloat = 10, LocalString = 11;

    private static Operand I(long value) => new(Imm, value);
    private static Operand F(float value) => new(Float, unchecked((uint)BitConverter.SingleToInt32Bits(value)));
    private static Operand S(int index) => new(Str, index);
    private static Operand G(int address) => new(GlobalInt, address);
    private static Operand GF(int address) => new(GlobalFloat, address);
    private static Operand GStr(int address) => new(GlobalString, address);
    private static Operand L(int index) => new(LocalInt, index);
    private static Operand LF(int index) => new(LocalFloat, index);
    private static Operand LStr(int index) => new(LocalString, index);

    private static float FloatAt(VirtualMachine vm, int address)
        => BitConverter.Int32BitsToSingle(unchecked((int)vm.GlobalFloats.GetValueOrDefault(address)));

    private static Script AssembleWithId(
        OpcodeTable table, string name, IReadOnlyList<(int, Operand[])> ops, IReadOnlyList<string> strings, uint packedId)
        => Sys4Loader.Parse(ScriptAssembler.AssembleBytes(ops, strings, table.AbiId), table, name, packedId: packedId);

    // =========================================================================
    // 1. [P0] tenmei Battle Crash: opcode 0x251 present in SYS4482 & SYS4485
    // =========================================================================

    [Theory]
    [InlineData("SYS4482")]
    [InlineData("SYS4485")]
    public void LateSys4AbiTablesDefineOpcode0x251RadialBlurRangeTransition(string abiId)
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded(abiId);
        Assert.True(table.TryGetDefinition(0x251, out OpcodeDefinition def));
        Assert.Equal(12, def.Argc);
        Assert.Equal("queue-radial-blur-range-transition", def.CanonicalLabel);

        Script script = ScriptAssembler.Assemble(table, "RESULT.BIN",
        [
            (0x251, [I(90000), I(14), I(70010), I(23), I(100), I(512), I(204), I(0), I(512), I(204), I(100), I(500)]),
            (0x002, []),
        ], []);
        var vm = new VirtualMachine(script, table, new RecordingWaits());
        vm.Run();
        Assert.Equal("exit", vm.HaltReason);
    }

    // =========================================================================
    // 2. [P0] SYS3 Modal Movie Cancel (0x1c0) Unbinds Slot 0 & Stops Decoder
    // =========================================================================

    [Fact]
    public async Task Sys3ModalMovieCancelUnbindsSlot0StopsDecoderAndClearsToOpaqueBlack()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS3288");
        var clock = new FrameClock();
        var skip = SkipAndAuto.WithSystemClock();
        var audio = Audio.Silent(skip);
        var tick = new EngineTick(audio);
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(16, 16)) { DrawMode = 0 };
        graphics.FillSurfaceRect(new SurfaceRectFill(0, 0, 0, 16, 16, 255, 0xff0000));

        var decoder = new FakeMovieDecoder
        {
            StopTimeMs = 10_000,
            Frame = new RgbaImage(16, 16, Enumerable.Repeat((byte)0x40, 16 * 16 * 4).ToArray()),
        };
        var movieAssets = new FakeMovieAssets();
        var movies = new Movies(graphics, movieAssets, new FakeMovieDecoderFactory(_ => decoder),
            sound: null, dependMovieSound: 0);
        using var locator = new PageLocatorState("OP", null);
        using var waits = new InputAndWaits(skip, audio, tick, graphics, movies, ShellServices.Headless(),
            TextManager.Headless(graphics, skip), clock, locator, synchronizeExplicitPresentation: false);

        Script script = ScriptAssembler.Assemble(table, "OP.BIN",
        [
            (0x1c0, [I(0x42)]),
            (0x002, []),
        ], []);
        var vm = new VirtualMachine(script, table, waits, skipAndAuto: skip, audio: audio, tick: tick,
            graphics: graphics, movies: movies, build: EngineBuilds.Age337C);

        Task run = Task.Run(() => waits.RunEngine(() => vm.Run()));
        Assert.True(SpinWait.SpinUntil(() => waits.IsModalMovieWaiting, TimeSpan.FromSeconds(5)));

        // Deliver one decoded movie frame to slot 0, then cancel the modal movie.
        movies.ServiceFrame(1);
        Assert.True(SpinWait.SpinUntil(() => ((IGraphicsMovies)movies).TryResolveSurface(0, out _), TimeSpan.FromSeconds(5)));

        waits.SignalInput();
        await run.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("exit", vm.HaltReason);

        // Next frame service must observe the stop request and dispose the decoder.
        movies.ServiceFrame(2);
        Assert.True(decoder.Disposed);
        Assert.False(((IGraphicsMovies)movies).IsBound(0));
        Assert.False(movies.IsSurfaceActive(0));

        RgbaImage? slot0 = graphics.SurfacePixels(0);
        Assert.NotNull(slot0);
        Assert.Equal((16, 16), (slot0!.Width, slot0.Height));
        for (int i = 0; i < slot0.Pixels.Length; i += 4)
        {
            Assert.Equal((byte)0, slot0.Pixels[i]);
            Assert.Equal((byte)0, slot0.Pixels[i + 1]);
            Assert.Equal((byte)0, slot0.Pixels[i + 2]);
            Assert.Equal((byte)255, slot0.Pixels[i + 3]);
        }
    }

    // =========================================================================
    // 3. [P0] WaitForScreenTransition Headless Non-Deadlock & Fast-Forward No-Stall
    // =========================================================================

    [Fact]
    public async Task WaitForScreenTransitionDoesNotDeadlockInHeadlessMode()
    {
        var clock = new FrameClock();
        var skip = SkipAndAuto.WithSystemClock();
        var audio = Audio.Silent(skip);
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(32, 32));
        using var locator = new PageLocatorState("SC0000", null);
        using var waits = new InputAndWaits(skip, audio, new EngineTick(audio), graphics, Movies.Headless(graphics),
            ShellServices.Headless(), TextManager.Headless(graphics, skip), clock, locator,
            synchronizeExplicitPresentation: false);

        Task transition = Task.Run(() => waits.RunEngine(() =>
            waits.FadeSurfaceWithBlack(graphics.State, 0, 1, SurfaceBlackFadeDirection.ToBlack, forceEndpoint: true)));

        await transition.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.False(graphics.ScreenTransitionPending);
    }

    [Fact]
    public async Task WaitForScreenTransitionDoesNotStallWhenThrottledUnderFastForward()
    {
        var clock = new FrameClock();
        var skip = SkipAndAuto.WithSystemClock();
        var audio = Audio.Silent(skip);
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(32, 32));
        using var locator = new PageLocatorState("SC0000", null);
        using var waits = new InputAndWaits(skip, audio, new EngineTick(audio), graphics, Movies.Headless(graphics),
            ShellServices.Headless(), TextManager.Headless(graphics, skip), clock, locator,
            synchronizeExplicitPresentation: true);

        // Prime _lastSynchronizedPresentationTimestamp via one real synchronized presentation.
        using var primed = new ManualResetEventSlim(false);
        using var proceed = new ManualResetEventSlim(false);
        Task engine = Task.Run(() => waits.RunEngine(() =>
        {
            waits.PresentFrame();
            primed.Set();
            proceed.Wait();
            // Now inside throttled fast-forward with NO front-end frame turns running.
            waits.FadeSurfaceWithBlack(graphics.State, 0, 1, SurfaceBlackFadeDirection.ToBlack, forceEndpoint: true);
        }));

        var primeDeadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!primed.IsSet && DateTime.UtcNow < primeDeadline)
        {
            waits.RunFrameTurn(null, null, null, 10, out _);
            Thread.Sleep(1);
        }
        Assert.True(primed.IsSet);

        skip.SetScriptFastForward(true);
        var sw = Stopwatch.StartNew();
        proceed.Set();
        await engine.WaitAsync(TimeSpan.FromSeconds(2));
        sw.Stop();
        Assert.False(graphics.ScreenTransitionPending);
    }

    // =========================================================================
    // 4. [P0] Full Numbered Save Load (0x1a1) Clears Transient Scene State
    // =========================================================================

    [Fact]
    public void FullNumberedSaveLoadResetsTransientSceneStateAndD2DPoolBeforeCallbackLoad()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("AGE-catalog");
        var clock = new FrameClock();
        var skip = SkipAndAuto.WithSystemClock();
        var audio = Audio.Silent(skip);
        var tick = new EngineTick(audio);
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(64, 64));
        string tempDir = Path.Combine(Path.GetTempPath(), "ome-audit-save-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
        var identity = new NativeSaveIdentity(
            NativeSaveMagic.S4SD, 0x4a343234, "audit-save-test", 3, 10,
            new NativeSaveBankDimensions(512, 16, 64, 1, 1, 1));
        var saves = new SavesAndSettings(store: new DirectoryNativeDatStore(tempDir, identity));

        // SCENE.BIN:
        //   0: 0xae (restore rendezvous)
        //   1: 0x71 (read-message marker, recorded in T1[0])
        //   2: 0x1ad (mark save resume frame)
        //   3: jcc G(0) == 1 -> jump to restored branch
        //   First run:
        //     - save slot 1 (0x19e)
        //     - set G(0) = 1 (transient pre-load marker; save holds G(0) == 0, wait: we want restored branch to know it restored!)
        //   Better: save while G(1) == 0; CALLBACK_LOAD.BIN sets G(1) = 77 and checks clean state!
        Script callbackLoad = ScriptAssembler.Assemble(table, "CALLBACK_LOAD.BIN",
        [
            (0x364, [I(2), I(0), G(100)]), // query audio meter (route 2, slot 0) -> must be 0 after reset
            (0x10d, [G(101)]),             // mouse wheel delta -> must be 0
            (0x2e5, [G(102)]),             // horizontal mouse wheel delta -> must be 0
            (0x055, [G(103), I(77)]),      // record that CALLBACK_LOAD ran
            (0x002, []),
        ], []);

        Script periodicDummy = ScriptAssembler.Assemble(table, "PERIODIC.BIN",
        [
            (0x050, [G(200), G(200), I(1)]), // increment G(200) if periodic ever fired after load
            (0x002, []),
        ], []);

        // Build SCENE.BIN with explicit byte offsets for jumps:
        // Offsets:
        //  idx 0: 0xae ()                      -> 1 dword (off 0)
        //  idx 1: 0x1ad ()                     -> 1 dword (off 1)
        //  idx 2: 0x71 (I(0))                  -> 3 dwords (off 2)  <- T1[0] = 2
        //  idx 3: 0x5d (G(103), I(77))         -> actually use 0x5c eq + 0x04 jcc:
        // Let's assemble cleanly via labels by computing offsets:
        var sceneOps = new List<(int, Operand[])>
        {
            (0x0ae, []),                                                       // idx 0
            (0x1ad, []),                                                       // idx 1
            (0x071, [I(0)]),                                                   // idx 2 (T1[0])
            (0x05a, [L(0), G(103), I(77)]),                                    // idx 3: L0 = (G103 == 77)
            (0x0a0, [L(0), I(0), I(0xFFFFFFFFu)]),                             // idx 4: jcc patched below -> restored exit
            // First pass: save slot 1 (with G(103)==0), then dirty every transient field, then load slot 1!
            (0x19e, [G(10), I(1)]),                                            // idx 5: save slot 1
            (0x1f4, []),                                                       // idx 6: open statement block (must be cleared on load!)
            (0x384, [I(1), I(255), I(0x112233)]),                              // idx 7: D2D solid brush
            (0x390, [I(5000), I(1), F(10f), F(10f), F(4f), F(4f), F(0f)]),     // idx 8: D2D pool surface >= 2048
            (0x363, [I(2), I(0), I(1)]),                                       // idx 9: enable audio meter
            (0x006, [I(99), I(3)]),                                            // idx 10: preload PERIODIC.BIN into slot 3
            (0x0d8, [I(1), I(3)]),                                             // idx 11: arm periodic callback on slot 3
            (0x0cc, [I(100), I(0)]),                                           // idx 12: mouse callback target
            (0x0d3, []),                                                       // idx 13: timed callback sequence
            (0x103, [I(4)]),                                                   // idx 14: input callback steps
            (0x105, [I(3)]),                                                   // idx 15: input callback repeat mask
            (0x1a1, [G(11), I(1)]),                                            // idx 16: full numbered load of slot 1!
            (0x002, []),                                                       // idx 17: unreachable
            // Restored branch:
            (0x055, [G(104), I(999)]),                                         // idx 18: restored marker
            (0x002, []),                                                       // idx 19: exit
        };
        Script preliminary = AssembleWithId(table, "SCENE.BIN", sceneOps, [], packedId: 1);
        int restoredBranchOff = preliminary.Instructions[18].Offset;
        sceneOps[4] = (0x0a0, [L(0), I(restoredBranchOff), I(0xFFFFFFFFu)]);
        Script scene = AssembleWithId(table, "SCENE.BIN", sceneOps, [], packedId: 1);

        var provider = new MapProvider(
            new Dictionary<long, Script> { [1] = scene, [99] = periodicDummy },
            new Dictionary<string, Script>(StringComparer.OrdinalIgnoreCase)
            {
                ["CALLBACK_LOAD.BIN"] = callbackLoad,
                ["SCENE.BIN"] = scene,
                ["PERIODIC.BIN"] = periodicDummy,
            });

        bool statementBlockOpenInCallback = true;
        int d2dLivePoolSlotsInCallback = -1;
        var waits = new CallbackObservingWaits(() =>
        {
            // Triggered on EnterScriptContext("CALLBACK_LOAD.BIN")
            statementBlockOpenInCallback = tick.StatementBlockOpen;
            d2dLivePoolSlotsInCallback = graphics.LiveSurfaceSlots()
                .Count(s => s >= VirtualMachine.D2DSurfacePoolStart);
        });

        var vm = new VirtualMachine(scene, table, waits, provider: provider, saves: saves,
            skipAndAuto: skip, audio: audio, tick: tick, graphics: graphics);
        vm.QueueMouseWheelDelta(240);
        vm.ApplyMouseHorizontalWheel(120);
        vm.UpdateInputCallbackState(2, true);
        vm.QueueInputCallback(3);

        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(77L, vm.Globals[103]);
        Assert.Equal(999L, vm.Globals[104]);
        Assert.False(statementBlockOpenInCallback);
        Assert.Equal(0, d2dLivePoolSlotsInCallback);
        Assert.Equal(0L, vm.Globals[100]); // audio meter cleared
        Assert.Equal(0L, vm.Globals[101]); // vertical wheel cleared
        Assert.Equal(0L, vm.Globals[102]); // horizontal wheel cleared
        Assert.False(vm.Globals.ContainsKey(200)); // periodic callback cleared and never fired
        Assert.False(tick.StatementBlockOpen);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    // =========================================================================
    // 5. [P1] OpMov (0x55) String Source -> Int/Float Dest & 0x192 set-string
    // =========================================================================

    [Fact]
    public void OpMovConvertsStringSourceForIntAndFloatDestinationsAndPreservesSetString()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4438");
        Script script = ScriptAssembler.Assemble(table, "MOV.BIN",
        [
            (0x055, [G(1), S(0)]),              // "123" -> int 123
            (0x055, [G(2), S(1)]),              // "  -45xyz" -> int -45
            (0x055, [GF(3), S(2)]),             // "77" -> float 77.0f
            (0x192, [GStr(1), S(3)]),           // set-string literal -> "hello"
            (0x192, [GStr(2), G(1)]),           // set-string int -> "１２３"
            (0x055, [GStr(3), S(4)]),           // mov string -> string "world"
            (0x055, [G(4), GStr(1)]),           // non-numeric string -> 0
            (0x192, [GStr(4), S(0)]),           // store "123" in global string
            (0x055, [G(5), GStr(4)]),           // mov global string "123" -> int 123
            (0x002, []),
        ], ["123", "  -45xyz", "77", "hello", "world"]);

        var vm = new VirtualMachine(script, table, new RecordingWaits());
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(123L, vm.Globals[1]);
        Assert.Equal(-45L, vm.Globals[2]);
        Assert.Equal(77f, FloatAt(vm, 3));
        Assert.Equal("hello", vm.GlobalStrings[1]);
        Assert.Equal("１２３", vm.GlobalStrings[2]);
        Assert.Equal("world", vm.GlobalStrings[3]);
        Assert.Equal(0L, vm.Globals[4]);
        Assert.Equal(123L, vm.Globals[5]);
    }

    // =========================================================================
    // 6. [P1] LookupStore (0x61 / 0x12c) Float Array Value Integrity
    // =========================================================================

    [Fact]
    public void LookupArrayAndLookupArray2dPreserveFloatArrayValues()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4438");
        Script script = ScriptAssembler.Assemble(table, "LOOKUP_FLT.BIN",
        [
            (0x2d5, [GF(0x10), F(1.5f)]),
            (0x2d5, [GF(0x11), F(-3.75f)]),
            (0x2d5, [GF(0x27), F(42.5f)]),                  // 0x20 + 2 * 3 + 1
            (0x2d5, [LF(4), F(6.25f)]),
            (0x061, [GF(1), GF(0x10), I(0)]),               // global float array -> global float
            (0x061, [G(1), GF(0x10), I(1)]),                // global float array -> global int (truncates -3.75 -> -3)
            (0x12c, [GF(2), GF(0x20), I(2), I(3), I(1)]),   // 2D global float array -> global float
            (0x061, [GF(3), LF(3), I(1)]),                  // local float array -> global float
            (0x061, [G(2), LF(3), I(1)]),                   // local float array -> global int (truncates 6.25 -> 6)
            (0x002, []),
        ], []);

        var vm = new VirtualMachine(script, table, new RecordingWaits());
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(1.5f, FloatAt(vm, 1));
        Assert.Equal(-3L, vm.Globals[1]);
        Assert.Equal(42.5f, FloatAt(vm, 2));
        Assert.Equal(6.25f, FloatAt(vm, 3));
        Assert.Equal(6L, vm.Globals[2]);
    }

    // =========================================================================
    // 7. [P1] Preloaded Script Slot Re-Entrancy (0x08 + 0xd8) & _modCalls Guard
    // =========================================================================

    [Fact]
    public void PreloadedScriptSlotHandlesRecursive0x08WithoutClobberingOuterCallStackAndSkipsPeriodicReentrancy()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4472");

        // Build REC.BIN (preloaded into slot 5):
        //   0: eq L(1), G(10), 1
        //   1: jcc L(1), innerBranch, NoJump
        //   Outer activation:
        //   2: mov G(10), 1
        //   3: mov L(0), 100
        //   4: call localSub
        //   5: add G(11), L(0), 5
        //   6: exit
        //   localSub (idx 7):
        //   7: 0x08(5)            // recursive call into same preloaded slot!
        //   8: sleep 20           // advance clock past periodic interval while outer slot 5 is active!
        //   9: ret (0x005)        // MUST return to idx 5, NOT be clobbered!
        //   innerBranch (idx 10):
        //  10: mov G(10), 2
        //  11: add L(0), L(0), 23 // mutates shared Locals!
        //  12: exit
        var recOps = new List<(int, Operand[])>
        {
            (0x05a, [L(1), G(10), I(1)]),           // idx 0: eq
            (0x0a0, [L(1), I(0), I(0xFFFFFFFFu)]),  // idx 1 -> patched to innerBranch
            (0x055, [G(10), I(1)]),                 // idx 2
            (0x055, [L(0), I(100)]),                // idx 3
            (0x08f, [I(0)]),                        // idx 4 -> patched to localSub
            (0x050, [G(11), L(0), I(5)]),           // idx 5
            (0x002, []),                            // idx 6
            // localSub:
            (0x008, [I(5)]),                        // idx 7: recursive 0x08(5)
            (0x0c8, [I(20)]),                       // idx 8: advance clock past periodic interval
            (0x005, []),                            // idx 9: ret to idx 5
            // innerBranch:
            (0x055, [G(10), I(2)]),                 // idx 10
            (0x050, [L(0), L(0), I(23)]),           // idx 11
            (0x002, []),                            // idx 12
        };
        Script recPrelim = AssembleWithId(table, "REC.BIN", recOps, [], packedId: 50);
        recOps[1] = (0x0a0, [L(1), I(recPrelim.Instructions[10].Offset), I(0xFFFFFFFFu)]);
        recOps[4] = (0x08f, [I(recPrelim.Instructions[7].Offset)]);
        Script recScript = AssembleWithId(table, "REC.BIN", recOps, [], packedId: 50);

        Script root = ScriptAssembler.Assemble(table, "ROOT.BIN",
        [
            (0x006, [I(50), I(5)]),   // preload REC.BIN into slot 5
            (0x0d8, [I(5), I(5)]),    // arm periodic timer on slot 5 every 5ms
            (0x008, [I(5)]),          // invoke slot 5
            (0x0d9, []),              // disarm periodic timer
            (0x002, []),
        ], []);

        var provider = new MapProvider(new Dictionary<long, Script> { [50] = recScript });
        var clock = new FrameClock();
        var waits = new AdvancingClockWaits(clock);
        var vm = new VirtualMachine(root, table, waits, provider: provider, build: EngineBuilds.Age472);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(2L, vm.Globals[10]);
        Assert.Equal(128L, vm.Globals[11]); // 100 + 23 (shared locals) + 5 (after intact ret!)
    }

    [Fact]
    public void PeriodicCallbackDoesNotFireInsideLuaModCall()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4472");
        var clock = new FrameClock();
        var waits = new AdvancingClockWaits(clock);

        Script periodic = AssembleWithId(table, "PERIODIC.BIN",
        [
            (0x050, [G(300), G(300), I(1)]),
            (0x002, []),
        ], [], packedId: 70);

        Script modSub = AssembleWithId(table, "MODSUB.BIN",
        [
            (0x055, [G(301), I(1)]),
            (0x055, [G(302), I(2)]),
            (0x005, []),
        ], [], packedId: 71);

        Script root = ScriptAssembler.Assemble(table, "ROOT.BIN",
        [
            (0x006, [I(70), I(2)]),   // preload PERIODIC.BIN into slot 2
            (0x0d8, [I(1), I(2)]),    // arm periodic callback every 1ms
            (0x055, [G(303), I(10)]), // hooked site -> Lua calls MODSUB after clock already elapsed
            (0x002, []),
        ], []);

        var (stack, plan) = new LuaStackBuilder()
            .Mod("mod.periodic", """
                -- file: hooks.lua
                function on_step(ctx)
                    maid.vm.call("MODSUB")
                end
                """)
            .Calls("mod.periodic", "MODSUB")
            .Point(root, 2, "mod.periodic", "hooks.lua:on_step")
            .Build();

        using LazyModRuntime runtime = LuaModRuntime.Lazy();
        var memory = new ScriptMemory();
        using var scripting = new Ome.Engine.Natives.Scripting(memory, new ScriptingSetup { Runtime = runtime, Stack = stack, Plan = plan });
        var provider = new MapProvider(
            new Dictionary<long, Script> { [70] = periodic, [71] = modSub },
            new Dictionary<string, Script>(StringComparer.OrdinalIgnoreCase)
            {
                ["PERIODIC.BIN"] = periodic,
                ["MODSUB.BIN"] = modSub,
            });

        // Advance clock inside MODSUB's first op via hook/wait? Advance before entering MODSUB by seeding clock offset:
        var vm = new VirtualMachine(root, table, waits, provider: provider, memory: memory,
            scripting: scripting, build: EngineBuilds.Age472);
        // Hook EnterScriptContext("MODSUB.BIN") to advance the clock by 100ms while _modCalls > 0!
        waits.OnEnterScript = name =>
        {
            if (name == "MODSUB.BIN") clock.Advance(0.1);
        };

        // Snapshot G(300) right when MODSUB.BIN exits (still inside _modCalls > 0!):
        long periodicCountInsideModCall = -1;
        waits.OnExitScript = name =>
        {
            if (name == "MODSUB.BIN") periodicCountInsideModCall = vm.Globals.GetValueOrDefault(300);
        };

        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(0L, periodicCountInsideModCall); // MUST NOT fire while _modCalls > 0!
        Assert.True(vm.Globals.GetValueOrDefault(300) >= 1L); // Fires normally once back outside mod call!
    }

    // =========================================================================
    // 8. [P1] SYS3 OpFadeSurfaceInFromWhite (0x023) Fast-Forward Negative Slot
    // =========================================================================

    [Fact]
    public void Sys3FadeSurfaceInFromWhiteFastForwardNegativeSlotFinalizesToWhite()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS3288");
        var clock = new FrameClock();
        var skip = SkipAndAuto.WithSystemClock();
        skip.SetScriptFastForward(true);
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(8, 8));

        Script script = ScriptAssembler.Assemble(table, "FADE.BIN",
        [
            (0x023, [I(-1), I(10)]),
            (0x002, []),
        ], []);

        var vm = new VirtualMachine(script, table, new RecordingWaits(),
            skipAndAuto: skip, graphics: graphics, build: EngineBuilds.Age337C);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        RgbaImage? scratch = graphics.SurfacePixels(Graphics.ScratchSurface);
        Assert.NotNull(scratch);
        Assert.Equal((8, 8), (scratch!.Width, scratch.Height));
        for (int i = 0; i < scratch.Pixels.Length; i += 4)
        {
            Assert.Equal((byte)255, scratch.Pixels[i]);
            Assert.Equal((byte)255, scratch.Pixels[i + 1]);
            Assert.Equal((byte)255, scratch.Pixels[i + 2]);
            Assert.Equal((byte)255, scratch.Pixels[i + 3]);
        }
    }

    // =========================================================================
    // 9. [P1] Gamepad Advance Button Cancels Fast-Forward
    // =========================================================================

    [Fact]
    public void GamepadAdvanceButtonLatchesMessageSkipCancelClick()
    {
        var clock = new FrameClock();
        var skip = SkipAndAuto.WithSystemClock(new SkipAndAutoSettings(0, false, 0, 1));
        var audio = Audio.Silent(skip);
        var graphics = Graphics.Headless();
        using var locator = new PageLocatorState("SC0000", null);
        using var waits = new InputAndWaits(skip, audio, new EngineTick(audio), graphics, Movies.Headless(graphics),
            ShellServices.Headless(), TextManager.Headless(graphics, skip), clock, locator,
            synchronizeExplicitPresentation: false);

        var interpreter = new GamepadCancelProbeInterpreter
        {
            JoystickActionMask = 1 << InputBindings.AdvanceAction,
            CancelReturnsTrue = true,
        };
        waits.RouteInputTo(interpreter);

        waits.JoystickButton(0, pressed: true);

        Assert.Equal(1, interpreter.CancelLatchCalls);
        Assert.Equal(0, interpreter.HoldTriggerCalls);
        Assert.Equal(0, interpreter.ActivateActionCalls);
    }

    // =========================================================================
    // 10. [P1] TruncateToPixelWidth Surrogate Pairs & Zero-Alloc
    // =========================================================================

    [Fact]
    public void TruncateToPixelWidthDoesNotSplitUtf16SurrogatePairs()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4413");
        // UTF-8: 'A' = 1 byte, '😀' (U+1F600, surrogate pair) = 4 bytes, 'B' = 1 byte.
        // With fontSize=20 (halfWidth=10): 'A'=10px, '😀'=40px, 'B'=10px.
        // Budget 45px fits 'A' (10px), cannot fit '😀' (10+40=50 > 45) -> MUST clamp to "A", never lone high surrogate!
        // Budget 50px fits "A😀" (50px), cannot fit 'B' -> clamps to "A😀".
        string emoji = "A\U0001F600B\U0001F600C";
        Script script = ScriptAssembler.Assemble(table, "CLAMP.BIN",
        [
            (0x1c5, [GStr(1), I(45), I(0), I(20)]),            // clamp at 45px -> "A"
            (0x1c5, [GStr(2), I(50), I(0), I(20)]),            // clamp at 50px -> "A😀"
            (0x2c2, [GStr(3), I(60), I(0), I(20), I(0), S(0)]), // ellipsize at 60px with "..." (30px -> budget 30px -> "A...")
            (0x002, []),
        ], ["..."]);

        var memory = new ScriptMemory(codePage: 65001);
        var vm = new VirtualMachine(script, table, new RecordingWaits(), memory: memory, build: EngineBuilds.Age413C);
        vm.GlobalStrings[1] = emoji;
        vm.GlobalStrings[2] = emoji;
        vm.GlobalStrings[3] = emoji;
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal("A", vm.GlobalStrings[1]);
        Assert.Equal("A\U0001F600", vm.GlobalStrings[2]);
        Assert.Equal("A...", vm.GlobalStrings[3]);
        AssertWellFormedUtf16(vm.GlobalStrings[1]);
        AssertWellFormedUtf16(vm.GlobalStrings[2]);
        AssertWellFormedUtf16(vm.GlobalStrings[3]);
    }

    private static void AssertWellFormedUtf16(string s)
    {
        for (int i = 0; i < s.Length; i++)
        {
            if (char.IsHighSurrogate(s[i]))
            {
                Assert.True(i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]),
                    $"Unpaired high surrogate at index {i}");
                i++;
            }
            else
            {
                Assert.False(char.IsLowSurrogate(s[i]), $"Unpaired low surrogate at index {i}");
            }
        }
    }

    // =========================================================================
    // 11. [P1] Sys4AssetCatalog Duplicate Filename Guard (First-Wins)
    // =========================================================================

    [Fact]
    public void Sys4AssetCatalogToleratesDuplicateFilenamesFirstWins()
    {
        byte[] catalogBytes = BuildSyntheticCatalogWithEntries(
            "S4IC448 ", "DupTest",
            [
                ("DUP.BIN", 0, 1, 100, 16),
                ("UNIQUE.BIN", 0, 2, 200, 32),
                ("dup.bin", 0, 3, 300, 64),
            ]);

        Sys4AssetCatalog catalog = Sys4AssetCatalog.Parse(catalogBytes, "SYS4INI.BIN");

        Assert.Equal(3, catalog.Files.Count);
        AssetEntry? resolved = catalog.ResolveName("DUP.BIN");
        Assert.NotNull(resolved);
        Assert.Equal(100L, resolved!.Offset);
        Assert.Equal(16L, resolved.Size);
        Assert.Equal(0, resolved.RawIndex);
    }

    // =========================================================================
    // 14. [P2 PERF] InputAndWaits.Turns.cs Late-Frame Immediate Return
    // =========================================================================

    [Fact]
    public void RunFrameTurnReturnsAlreadyPublishedLateFrameImmediatelyWithoutWaitingForBlockedEngine()
    {
        var clock = new FrameClock();
        var skip = SkipAndAuto.WithSystemClock();
        var audio = Audio.Silent(skip);
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(16, 16));
        using var locator = new PageLocatorState("SC0000", null);
        using var waits = new InputAndWaits(skip, audio, new EngineTick(audio), graphics, Movies.Headless(graphics),
            ShellServices.Headless(), TextManager.Headless(graphics, skip), clock, locator,
            synchronizeExplicitPresentation: false);

        using var engineEntered = new ManualResetEventSlim(false);
        using var allowPublish = new ManualResetEventSlim(false);
        using var publishedLate = new ManualResetEventSlim(false);
        using var releaseEngine = new ManualResetEventSlim(false);

        Task engine = Task.Run(() => waits.RunEngine(() =>
        {
            engineEntered.Set();
            // Step 1: stay busy so the first RunFrameTurn times out and abandons its turn.
            allowPublish.Wait();
            // Step 2: service the abandoned turn (publishes _published with _publishedLate = true).
            graphics.RequestPresentation();
            waits.FrameYield();
            publishedLate.Set();
            // Step 3: block completely so any new turn request would have to wait the full timeout.
            releaseEngine.Wait();
        }));

        try
        {
            Assert.True(engineEntered.Wait(TimeSpan.FromSeconds(5)));

            // First turn times out while engine is busy -> leaves _turnAbandoned = true.
            FrameDescription? timedOut = waits.RunFrameTurn(null, null, null, timeoutMs: 10, out bool late1);
            Assert.Null(timedOut);
            Assert.False(late1);

            // Let the engine publish the abandoned turn, then immediately block again.
            allowPublish.Set();
            Assert.True(publishedLate.Wait(TimeSpan.FromSeconds(5)));

            // Now ask for a frame turn with a huge 5-second timeout while the engine is blocked:
            // Must return the already-published late frame IMMEDIATELY without waiting!
            var sw = Stopwatch.StartNew();
            FrameDescription? lateFrame = waits.RunFrameTurn(null, null, null, timeoutMs: 5_000, out bool late2);
            sw.Stop();

            Assert.NotNull(lateFrame);
            Assert.True(late2);
            Assert.True(sw.ElapsedMilliseconds < 500,
                $"RunFrameTurn waited {sw.ElapsedMilliseconds} ms instead of returning published late frame immediately.");
        }
        finally
        {
            allowPublish.Set();
            releaseEngine.Set();
            Assert.True(engine.Wait(TimeSpan.FromSeconds(5)));
        }
    }

    // =========================================================================
    // 12/13/15/17. [P2 PERF] Verification of Amortization, Lazy Frame, Agerc, D2D
    // =========================================================================

    [Fact]
    public void LazyFrameHandlesUnwrittenReadsAndWritesWithoutNullReference()
    {
        var frame = new Ome.Engine.Vm.Frame();
        Assert.Equal(0L, frame.GetFloat(0));
        Assert.Equal("", frame.GetString(0));
        Assert.Equal(VmAddress.Global(0), frame.GetPointer(0));
        Assert.Equal(VmAddress.Global(0), frame.GetStringPointer(0));
        Assert.False(frame.TryGetFloatPointer(0, out _));
        Assert.Equal(VmAddress.Global(0), frame.GetFloatPointerOrDefault(0));
        Assert.Equal(0L, frame.VectorElement(0));

        frame.SetFloat(3, BitConverter.SingleToInt32Bits(1.25f));
        frame.SetString(2, "ok");
        frame.SetPointer(1, VmAddress.LocalInteger(7));
        frame.SetStringPointer(4, VmAddress.LocalString(2));
        frame.SetFloatPointer(5, VmAddress.LocalFloat(3));

        Assert.Equal(BitConverter.SingleToInt32Bits(1.25f), frame.GetFloat(3));
        Assert.Equal("ok", frame.GetString(2));
        Assert.Equal(VmAddress.LocalInteger(7), frame.GetPointer(1));
        Assert.Equal(VmAddress.LocalString(2), frame.GetStringPointer(4));
        Assert.True(frame.TryGetFloatPointer(5, out VmAddress fp));
        Assert.Equal(VmAddress.LocalFloat(3), fp);

        List<long> vec = frame.IntegerVector(0, out int vecId);
        vec.Add(99);
        Assert.Equal(99L, frame.VectorElement(vecId * Ome.Engine.Vm.Frame.VectorStride));
    }

    [Fact]
    public void AgercSpanCallAndStackallocClashCheckWorkCleanly()
    {
        var map = new AgercMap();
        map.EnableExtendedLayout();

        Span<int> mapParams = stackalloc int[] { 1, 1, 0 };
        Assert.Equal(AgercCallStatus.Done, map.Call("_SetMapParams@20", mapParams).Status);

        int[] wallX = new int[1000 * 100];
        int[] wallY = new int[1000 * 100];
        int[] wallN = new int[1000];
        int[] wallCr = new int[1000];
        wallX[0] = 50; wallY[0] = 0;
        wallX[1] = 50; wallY[1] = 100;
        wallN[0] = 2;
        wallCr[0] = 1;
        Assert.Equal(AgercCallStatus.Done, map.Call("_SetMapWallPX@20", wallX.AsSpan()).Status);
        Assert.Equal(AgercCallStatus.Done, map.Call("_SetMapWallPY@20", wallY.AsSpan()).Status);
        Assert.Equal(AgercCallStatus.Done, map.Call("_SetMapWallPN@20", wallN.AsSpan()).Status);
        Assert.Equal(AgercCallStatus.Done, map.Call("_SetMapWallCr@20", wallCr.AsSpan()).Status);
        Assert.Equal(AgercCallStatus.Done, map.Call("_InitRect@20", Span<int>.Empty).Status);

        Span<int> ch = stackalloc int[] { 0, 50, 100, 50, 2 };
        Assert.Equal(AgercCallStatus.Done, map.Call("_SetChParams@20", ch).Status);
        Span<int> clash = stackalloc int[8];
        AgercCallResult res = map.Call("_FindClash@20", clash);
        Assert.Equal(AgercCallStatus.Done, res.Status);
        Assert.Equal(1, res.Value);
        Assert.Equal(50, clash[2]);
        Assert.Equal(50, clash[3]);
    }

    [Fact]
    public void FastLoopAmortizationStillServicesDeferredAudioAndCallbacksImmediatelyAfterNonFastOps()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4433");
        var rig = new AudioRig();
        rig.Audio.LoadSoundEffect(40, 2);

        // Open statement block -> schedule SFX delay 0 -> close statement block -> 100 FastOps (mov/add) -> query channel playing
        var ops = new List<(int, Operand[])>
        {
            (0x1f4, []),                      // stmt-begin
            (0x2bf, [I(2), I(0), I(0)]),      // schedule SFX 2 delay=0 (withheld while block is open)
            (0x1f5, []),                      // stmt-end (non-FastOp -> next instruction MUST service!)
        };
        for (int i = 0; i < 100; i++)
            ops.Add((0x050, [G(1), G(1), I(1)])); // 100 consecutive FastOps (tests stride > 64)
        ops.Add((0x1be, [G(2), I(2)]));           // is-channel-playing(2) -> must be 1!
        ops.Add((0x002, []));

        var vm = new VirtualMachine(ScriptAssembler.Assemble(table, "AMORT.BIN", ops, []), table,
            new RecordingWaits(), skipAndAuto: rig.Skip, audio: rig.Audio, tick: rig.Tick);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(100L, vm.Globals[1]);
        Assert.Equal(1L, vm.Globals[2]);
    }

    [Fact]
    public void LateSys4D2DSurfaceReuseClearsAndRedrawsCleanlyOnSameObject()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4485");
        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(64, 64));

        // Draw two ellipses of the same size onto the same gfxObj 7000 with different brush colors.
        // Second draw hits PrepareD2DSurface -> ClearSurfacePixels fast reuse path.
        Script script = ScriptAssembler.Assemble(table, "D2D_REUSE.BIN",
        [
            (0x384, [I(1), I(255), I(0xff0000)]),
            (0x384, [I(2), I(255), I(0x00ff00)]),
            (0x390, [I(7000), I(1), F(10f), F(10f), F(6f), F(6f), F(0f)]),
            (0x390, [I(7000), I(2), F(10f), F(10f), F(6f), F(6f), F(0f)]),
            (0x002, []),
        ], []);

        var vm = new VirtualMachine(script, table, new RecordingWaits(), graphics: graphics, build: EngineBuilds.Age485S);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.True(vm.Gfx.TryGetSourceSlot(7000, out int slot));
        RgbaImage? pixels = graphics.SurfacePixels(slot);
        Assert.NotNull(pixels);
        bool sawGreen = false;
        bool sawRed = false;
        for (int i = 0; i < pixels!.Pixels.Length; i += 4)
        {
            if (pixels.Pixels[i + 3] == 0) continue;
            if (pixels.Pixels[i] == 255 && pixels.Pixels[i + 1] == 0) sawRed = true;
            if (pixels.Pixels[i] == 0 && pixels.Pixels[i + 1] == 255) sawGreen = true;
        }
        Assert.True(sawGreen);
        Assert.False(sawRed);
    }

    // =========================================================================
    // Helpers
    // =========================================================================

    private static byte[] BuildSyntheticCatalogWithEntries(
        string magic, string title, (string Name, int ArchiveId, int FileNumber, uint Offset, uint Size)[] entries)
    {
        using var dir = new MemoryStream();
        using (var bw = new BinaryWriter(dir, Encoding.ASCII, leaveOpen: true))
        {
            bw.Write(1u); // archiveCount
            byte[] arc = new byte[256];
            Encoding.ASCII.GetBytes("DATA.ALF").CopyTo(arc, 0);
            bw.Write(arc);
            bw.Write((uint)entries.Length);
            foreach (var e in entries)
            {
                byte[] nameBytes = new byte[64];
                Encoding.ASCII.GetBytes(e.Name).CopyTo(nameBytes, 0);
                bw.Write(nameBytes);
                bw.Write((uint)e.ArchiveId);
                bw.Write((uint)e.FileNumber);
                bw.Write(e.Offset);
                bw.Write(e.Size);
            }
            bw.Write(0u); // empty trailer count
        }
        byte[] rawDir = dir.ToArray();
        byte[] packed = LzssEncoder.EncodeOrVerbatim(rawDir);

        byte[] header = new byte[0x138 + packed.Length];
        Encoding.ASCII.GetBytes(magic.PadRight(8, '\0')[..8]).CopyTo(header, 0);
        Encoding.ASCII.GetBytes(title).CopyTo(header, 8);
        BitConverter.TryWriteBytes(header.AsSpan(0x12c, 4), (uint)rawDir.Length);
        BitConverter.TryWriteBytes(header.AsSpan(0x134, 4), (uint)packed.Length);
        packed.CopyTo(header, 0x138);
        return header;
    }

    private sealed class CallbackObservingWaits(Action onCallbackLoadEnter) : IInputAndWaits
    {
        public void EnterScriptContext(string scriptName)
        {
            if (string.Equals(scriptName, "CALLBACK_LOAD.BIN", StringComparison.OrdinalIgnoreCase))
                onCallbackLoadEnter();
        }
        public void Sleep(long duration) { }
        public void FrameYield() { }
        public void WaitForInput() { }
    }

    private sealed class AdvancingClockWaits(FrameClock clock) : IInputAndWaits
    {
        public Action<string>? OnEnterScript;
        public Action<string>? OnExitScript;
        public long InputClockMilliseconds => clock.NowMs;
        public void EnterScriptContext(string scriptName) => OnEnterScript?.Invoke(scriptName);
        public void ExitScriptContext(string scriptName) => OnExitScript?.Invoke(scriptName);
        public void Sleep(long duration) => clock.Advance(duration / 1000.0);
        public void FrameYield() { }
        public void WaitForInput() { }
    }

    private sealed class GamepadCancelProbeInterpreter : IInterpreterInput
    {
        public int JoystickActionMask;
        public bool CancelReturnsTrue;
        public int CancelLatchCalls;
        public int HoldTriggerCalls;
        public int ActivateActionCalls;

        public void UpdatePointer(int x, int y) { }
        public void UpdateMouseButtonState(int bit, bool pressed) { }
        public int UpdatePhysicalMouseButtonState(int physicalButton, bool pressed) => -1;
        public int UpdateKeyboardVirtualKeyState(int virtualKey, bool pressed) => -1;
        public int UpdateJoystickButtonState(int physicalButton, bool pressed) => JoystickActionMask;
        public void UpdateJoystickAxisState(int axis, double value) { }
        public void UpdateJoystickPovState(int hundredthsOfDegree) { }
        public MouseWheelOutcome ApplyMouseWheel(int delta, bool advanceMessageOnWheel, bool textRevealing)
            => MouseWheelOutcome.Dropped;
        public MouseWheelOutcome ApplyMouseHorizontalWheel(int delta) => MouseWheelOutcome.Dropped;
        public bool IsRawInputCallbackActive => false;
        public bool IsAdvTextWaitPolling => false;
        public bool TryLatchAdvCoroutineYieldTrigger(int actionMask) => false;
        public bool TryLatchMessageSkipCancelClick()
        {
            CancelLatchCalls++;
            return CancelReturnsTrue;
        }
        public bool TryActivateInputActions(int actionMask)
        {
            ActivateActionCalls++;
            return false;
        }
        public bool TryActivatePointer(int x, int y) => false;
        public bool TryRequestAdvWaitCoroutineYield() => false;
        public bool TryConsumeClickSuppressor() => false;
        public void HoldTriggers(int actionMask) => HoldTriggerCalls++;
    }
}
