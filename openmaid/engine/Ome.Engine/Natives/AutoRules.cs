namespace Ome.Engine.Natives;

/// <summary>
/// The Auto rules an engine build gives <see cref="SkipAndAuto"/> (docs/superpowers/specs/2026-11-12-engine-layering-design.md
/// §7.3). The builds that differ are declared in <c>Ome.Engine.Vm/EngineBuilds.cs</c>.
/// </summary>
/// <param name="TimedDelaysFloorAt100">Whether a page's timed Auto delay below 101 ms runs as 100 ms: the unvoiced
/// delay (AutoMessageTime1 and its per-character part) and the voiced page's timer under AutoMessageOption bit 0
/// (AutoMessageTime0 and its part). AGE 4.46E's op_0x72_wait_for_input@0x41df10, its Auto toggle@0x4089b0 and its
/// adv_input_service_poll@0x411540 test <c>&lt; 0x65</c> where 4.45D's (0x41e670, 0x411cf0) test 0, so before it
/// only a delay of 0 runs as 100 ms (<see cref="Hosting.AdvAutoAdvanceTimer"/>). The delay after a voice's end,
/// AutoMessageTime0 alone, still runs 0 as 100 ms and keeps the rest (docs/engine-re.md, "天秤のLa DEA。 against
/// 神のラプソディ, triaged").</param>
/// <param name="PostVoicePitch">Whether the delay after a voice's end has the per-character part too: AGE 4.48I's
/// adv_input_service_poll@0x411750 arms AutoMessageTime0 + AutoMessagePitch0 × (the page's characters - op 0x2e9's
/// count) when the pending voice ends, and runs one below 101 ms as 100 ms (0x411d13), where 4.46E's arms
/// AutoMessageTime0 alone. Op 0x72 and the Auto toggle arm no delay after a voice in either build (docs/engine-re.md,
/// "神のラプソディ against 珊海王の円環, triaged").</param>
public sealed record AutoRules(bool TimedDelaysFloorAt100 = false, bool PostVoicePitch = false)
{
    /// <summary>The rules of every build before AGE 4.46E.</summary>
    public static AutoRules ZeroOnly { get; } = new();

    /// <summary>A timed delay as the build runs it.</summary>
    public long TimedDelay(long delayMs) => TimedDelaysFloorAt100 && delayMs < 101 ? 100 : delayMs;
}
