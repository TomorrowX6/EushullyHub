using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ome.Engine.Diagnostics;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Persistence;
using Ome.Engine.Sys4;
using Ome.Engine.Vm;
using Xunit;

/// <summary>
/// AGE 4.48I's input and audio changes (docs/engine-re.md, "神のラプソディ against 珊海王の円環, triaged"): the per-voice
/// volume of ops 0x2ff and 0x302, and the two keys that became bits, message:AdvanceMesOnWheel
/// (<see cref="InputRules.WheelAdvanceBits"/>) and system:EffectSkipOnClick (<see cref="InputRules.EffectSkipBits"/>),
/// each as /sankai/4.48I's handlers and services leave them, against 4.46E's.
/// </summary>
public class Age448IInputAndAudioTests
{
    private const int Exit = 0x2, PlayVoice = 0xc4, PlayVoiceN = 0x2f4, MuteNextVoiceN = 0x2f7;
    private const int ArmNextVoiceVolume = 0x2ff, SetVoiceVolume = 0x302;

    private static Operand I(long value) => new(0, value);

    // ---- the per-voice volume, ops 0x2ff and 0x302 ----

    private static string Db(int level) => RecordingAudioDevice.Db(NativeAudioVolume.ToDecibels(level));

    private static (VirtualMachine Vm, AudioRig Rig) RunVoices(params (int, Operand[])[] ops)
    {
        OpcodeTable table = OpcodeTableJson.Load(Paths.OpcodesJson, "SYS4448");
        var rig = new AudioRig(rules: EngineBuilds.Age448I.Rules.Audio);
        var waits = new RecordingWaits { Clock = rig.Clock };
        var all = ops.Append((Exit, Array.Empty<Operand>())).ToList();
        var vm = new VirtualMachine(ScriptAssembler.Assemble(table, "VOICES.BIN", all, []), table, waits,
                                    build: EngineBuilds.Age448I, skipAndAuto: rig.Skip, audio: rig.Audio, tick: rig.Tick);
        vm.Run();
        return (vm, rig);
    }

    // The volume changes of the three voice channels, 12 to 14.
    private static List<string> VoiceVolumes(AudioRig rig)
        => rig.Device.Commands.Where(command => command.StartsWith("volume 12 ") || command.StartsWith("volume 13 ")
                                                || command.StartsWith("volume 14 ")).ToList();

    [Fact]
    public void Op2ffArmsTheNextPlayOfItsVoiceAlone()
    {
        // op_0x2ff_arm_next_voice_volume@0x426160 sets the voice's flag to 1 and keeps its scale, in hundredths of a
        // percent; voice_play_indexed_asset@0x4ab4e0 promotes the flag and gives the channel the scale, and the voice's
        // play after it takes the flag back and plays at the voice's level. Each voice has its own.
        var (vm, rig) = RunVoices(
            (ArmNextVoiceVolume, [I(0), I(5000)]),
            (ArmNextVoiceVolume, [I(2), I(2500)]),
            (PlayVoiceN, [I(9), I(0), I(1)]),        // voice 1: nothing armed
            (PlayVoice, [I(10)]),                    // voice 0 at half its level
            (PlayVoice, [I(11)]),
            (PlayVoiceN, [I(12), I(0), I(2)]));

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(["play 13 voice:9 once 0.0dB", $"play 12 voice:10 once {Db(5000)}", "play 12 voice:11 once 0.0dB",
                      $"play 14 voice:12 once {Db(2500)}"],
            rig.Device.CommandsStartingWith("play"));
        Assert.Empty(VoiceVolumes(rig));
    }

    [Fact]
    public void Op302SetsThePlayingVoicesVolumeAtOnceAndNotTheNextPlays()
    {
        // op_0x302_set_voice_volume_now@0x426250 over voice_apply_volume_scale_now@0x4ab8d0: the channel the voice plays
        // on goes to the scale now, unless the voice was muted; a channel that holds no voice has nothing to set. A
        // scale above 10000 is the full level. Its flag, 0x10000, is taken back by the voice's next play.
        var (vm, rig) = RunVoices(
            (PlayVoice, [I(10)]),
            (SetVoiceVolume, [I(0), I(2500)]),
            (SetVoiceVolume, [I(0), I(15000)]),
            (PlayVoice, [I(11)]),
            (MuteNextVoiceN, [I(1)]),
            (PlayVoiceN, [I(12), I(0), I(1)]),
            (SetVoiceVolume, [I(1), I(2500)]),      // muted: it stays silent
            (SetVoiceVolume, [I(2), I(2500)]));     // voice 2 holds no voice

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal([$"volume 12 {Db(2500)}", "volume 12 0.0dB"], VoiceVolumes(rig));
        Assert.Equal(["play 12 voice:10 once 0.0dB", "play 12 voice:11 once 0.0dB", $"play 13 voice:12 once {Db(0)}"],
            rig.Device.CommandsStartingWith("play"));
    }

    [Theory]
    [InlineData(ArmNextVoiceVolume, 3)]
    [InlineData(ArmNextVoiceVolume, -1)]
    [InlineData(SetVoiceVolume, 3)]
    [InlineData(SetVoiceVolume, -1)]
    public void AVoiceOutsideTheBuildsThreeHaltsTheRun(int op, int voice)
    {
        // Native indexes the voice arrays with the operand unchecked (VoiceRefused, as ops 0x2f4 and 0x2f7 do).
        var (vm, rig) = RunVoices((op, [I(voice), I(5000)]));

        Assert.StartsWith("index-out-of-range", vm.HaltReason);
        Assert.Empty(rig.Device.Commands);
    }

    // ---- message:AdvanceMesOnWheel and system:EffectSkipOnClick ----

    private sealed class TempDirectory : IDisposable
    {
        public string Path { get; } =
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ome-448i-input-" + Guid.NewGuid().ToString("N"));

        public TempDirectory() => Directory.CreateDirectory(Path);

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }

    private static Sys4RegIniStore Settings(TempDirectory directory, EngineBuild build, string text)
    {
        string path = System.IO.Path.Combine(directory.Path, Sys4RegIniStore.FileName);
        File.WriteAllText(path, text);
        return new Sys4RegIniStore(path, 0, settingsRules: build.Rules.Settings);
    }

    /// <summary>Keeps the buttons, keys and wheel turns routed to it and the triggers held for later; the wheel advances
    /// whenever the routing says it advances, and a click and a key raise the actions given.</summary>
    private sealed class FakeInterpreter : IInterpreterInput
    {
        private readonly List<string> _calls = [];

        public List<string> Calls { get { lock (_calls) return [.. _calls]; } }

        private void Record(string call)
        {
            lock (_calls) _calls.Add(call);
        }

        public int MouseAction { get; init; } = -1;
        public int KeyAction { get; init; } = -1;
        public bool Polling { get; init; }

        public void UpdatePointer(int x, int y) { }
        public void UpdateMouseButtonState(int bit, bool pressed) { }
        public int UpdatePhysicalMouseButtonState(int physicalButton, bool pressed)
        {
            Record($"button {physicalButton} {(pressed ? "down" : "up")}");
            return MouseAction;
        }
        public int UpdateKeyboardVirtualKeyState(int virtualKey, bool pressed)
        {
            Record($"key 0x{virtualKey:x} {(pressed ? "down" : "up")}");
            return KeyAction;
        }
        public int UpdateJoystickButtonState(int physicalButton, bool pressed) => -1;
        public void UpdateJoystickAxisState(int axis, double value) { }
        public void UpdateJoystickPovState(int hundredthsOfDegree) { }
        public MouseWheelOutcome ApplyMouseWheel(int delta, bool advanceMessageOnWheel, bool textRevealing)
        {
            Record($"wheel {delta} advance={advanceMessageOnWheel}");
            return advanceMessageOnWheel && delta < 0 ? MouseWheelOutcome.Advance : MouseWheelOutcome.Dropped;
        }
        public MouseWheelOutcome ApplyMouseHorizontalWheel(int delta) => MouseWheelOutcome.Dropped;
        public bool IsRawInputCallbackActive => false;
        public bool IsAdvTextWaitPolling => Polling;
        public bool TryLatchAdvCoroutineYieldTrigger(int actionMask) => false;
        public bool TryLatchMessageSkipCancelClick() => false;
        public bool TryActivateInputActions(int actionMask) => false;
        public bool TryActivatePointer(int x, int y) => false;
        public bool TryRequestAdvWaitCoroutineYield() => false;
        public void HoldTriggers(int actionMask) => Record($"hold 0x{actionMask:x}");
        public bool TryConsumeClickSuppressor() => false;
    }

    // The input and waits native over headless natives, with the build's input rules as the front end gives them
    // (godot/Main.cs), reading its settings from the store given.
    private static InputAndWaits Routed(IInterpreterInput interpreter, EngineBuild build, Sys4RegIniStore settings,
                                        out SkipAndAuto skip, out Graphics graphics)
    {
        var clock = new FrameClock();
        skip = SkipAndAuto.WithSystemClock();
        Audio audio = Audio.Silent(skip);
        graphics = Graphics.Headless();
        var waits = new InputAndWaits(skip, audio, new EngineTick(audio), graphics, Movies.Headless(graphics),
                                      ShellServices.Headless(), TextManager.Headless(graphics, skip), clock,
                                      new PageLocatorState("SC0000", null), synchronizeExplicitPresentation: false,
                                      settings: settings)
        {
            WheelAdvanceBits = build.Rules.Input.WheelAdvanceBits,
            EffectSkipBits = build.Rules.Input.EffectSkipBits,
        };
        waits.RouteInputTo(interpreter);
        return waits;
    }

    [Fact]
    public void OnlyAge448ITakesTheTwoKeysAsBits()
    {
        Assert.Equal((true, true), (EngineBuilds.Age448I.Rules.Input.WheelAdvanceBits,
                                    EngineBuilds.Age448I.Rules.Input.EffectSkipBits));
        Assert.Equal((false, false), (EngineBuilds.Age446E.Rules.Input.WheelAdvanceBits,
                                      EngineBuilds.Age446E.Rules.Input.EffectSkipBits));
    }

    /// <summary>adv_input_service_poll@0x411750: a wheel turn down advances with message:AdvanceMesOnWheel's bit 0, and
    /// with bit 1 too, at a polling text wait, it sets the wheel's fast-forward up to the next page before it advances.
    /// 4.46E's advances only on the key's 1, and has no fast-forward of the wheel.</summary>
    [Theory]
    [InlineData("4.48I", 0, true, false, false)]
    [InlineData("4.48I", 1, true, true, false)]
    [InlineData("4.48I", 2, true, false, false)]   // bit 1 alone: no advance to fast-forward
    [InlineData("4.48I", 3, true, true, true)]
    [InlineData("4.48I", 3, false, true, false)]   // only a polling text wait's advance fast-forwards
    [InlineData("4.46E", 1, true, true, false)]
    [InlineData("4.46E", 2, true, false, false)]
    [InlineData("4.46E", 3, true, false, false)]   // the whole key is 1 or it is not
    public void TheWheelAdvancesWithBit0AndFastForwardsToTheNextPageWithBit1(
        string buildId, int setting, bool polling, bool advance, bool fastForward)
    {
        EngineBuild build = EngineBuilds.Find(buildId)!;
        using var directory = new TempDirectory();
        var interpreter = new FakeInterpreter { Polling = polling };
        InputAndWaits waits = Routed(interpreter, build,
            Settings(directory, build, $"[message]\r\nAdvanceMesOnWheel={setting}\r\n"), out SkipAndAuto skip, out _);

        waits.MouseWheel(-120);

        Assert.Equal($"wheel -120 advance={advance}", interpreter.Calls[^1]);
        Assert.Equal(fastForward, skip.FastForwardActive);
    }

    private static void Click(InputAndWaits waits)
    {
        waits.MouseButton(0, pressed: true, 1, 1);
        waits.MouseButton(0, pressed: false, 1, 1);
    }

    private static void WheelDown(InputAndWaits waits) => waits.MouseWheel(-120);

    // A key whose action is set:WheelKeyDown's (1, the registered default).
    private static void WheelKeyDownAction(InputAndWaits waits)
    {
        waits.Key(0x41, pressed: true);
        waits.Key(0x41, pressed: false);
    }

    /// <summary>Op 0x21c's effect wait over a one-shot colour animation that never ends by itself (the clock does not
    /// move), on an engine thread; <paramref name="input"/> reaches it there, and the result says whether it skipped the
    /// effect: it completed the animation, and the wait ended. A wait the input did not end is stopped.</summary>
    private static bool InputSkipsEffect(EngineBuild build, int setting, Action<InputAndWaits> input,
                                         out List<string> calls)
    {
        using var directory = new TempDirectory();
        var interpreter = new FakeInterpreter { MouseAction = InputBindings.AdvanceAction, KeyAction = 1 };
        InputAndWaits waits = Routed(interpreter, build,
            Settings(directory, build, $"[system]\r\nEffectSkipOnClick={setting}\r\n"), out _, out Graphics graphics);
        GfxState gfx = graphics.State;
        gfx.SetSurface(4, 0x25, -1);
        gfx.BindDraw(100, 4, 0, 0, 800, 600, 0, 0);
        gfx.SetAnimatedObjectColorResolved(100, 0, 100_000, 0, 0xffffff);
        Task engine = Task.Run(() => waits.RunEngine(() => waits.WaitForForegroundTransition(gfx)));
        Assert.True(SpinWait.SpinUntil(() => waits.IsTransitionWaiting, TimeSpan.FromSeconds(10)));

        bool skipped = waits.Invoke(() =>
        {
            input(waits);
            return !gfx.TryGet(100)!.OneShotColorEnabled;
        });

        if (!skipped)
        {
            Assert.True(waits.IsTransitionWaiting);
            waits.Stop();
        }
        Assert.True(engine.Wait(TimeSpan.FromSeconds(10)));
        calls = interpreter.Calls;
        return skipped;
    }

    /// <summary>engine_main_tick@0x411e30: the effect services poll input while system:EffectSkipOnClick is not 0; a
    /// click skips the effect with bit 0, and a wheel turn down, or set:WheelKeyDown's action, with bit 1. A trigger the
    /// effect polled is not held for later.</summary>
    [Theory]
    [InlineData(1, true, false)]
    [InlineData(2, false, true)]
    [InlineData(3, true, true)]
    public void OnAge448IAClickSkipsAnEffectWithBit0AndTheWheelWithBit1(int setting, bool click, bool wheel)
    {
        Assert.Equal(click, InputSkipsEffect(EngineBuilds.Age448I, setting, Click, out List<string> clickCalls));
        Assert.Contains("button 0 down", clickCalls);
        Assert.DoesNotContain(clickCalls, call => call.StartsWith("hold"));
        // The effect takes a wheel turn it polls; one it does not goes on to the wheel's own routing.
        Assert.Equal(wheel, InputSkipsEffect(EngineBuilds.Age448I, setting, WheelDown, out List<string> wheelCalls));
        Assert.Equal(!wheel, wheelCalls.Contains("wheel -120 advance=False"));
        Assert.Equal(wheel, InputSkipsEffect(EngineBuilds.Age448I, setting, WheelKeyDownAction, out List<string> keyCalls));
        Assert.Contains("key 0x41 down", keyCalls);
        Assert.DoesNotContain(keyCalls, call => call.StartsWith("hold"));
    }

    /// <summary>4.46E's effect services poll only while the key is 1, and then a click skips; another value leaves the
    /// click in native's input latch, and the wheel skips nothing.</summary>
    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    public void OnAge446EEffectSkipOnClickIsOneOrNotAndTheWheelSkipsNothing(int setting, bool click)
    {
        Assert.Equal(click, InputSkipsEffect(EngineBuilds.Age446E, setting, Click, out List<string> calls));
        Assert.Contains("button 0 down", calls);
        Assert.Equal(!click, calls.Contains("hold 0x10"));
        Assert.False(InputSkipsEffect(EngineBuilds.Age446E, setting, WheelDown, out List<string> wheelCalls));
        Assert.Contains("wheel -120 advance=False", wheelCalls);
    }
}
