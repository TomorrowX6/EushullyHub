namespace Ome.Engine.Model;

/// <summary>
/// The input rules an engine build gives <see cref="InputBindings"/> (docs/superpowers/specs/2026-11-12-engine-layering-design.md
/// §7.3). The builds that differ are declared in <c>Ome.Engine.Vm/EngineBuilds.cs</c>.
/// </summary>
/// <param name="JoystickPovDirections">Whether the joystick's POV makes the four direction actions. AGE 4.45D's polls
/// (<c>input_poll_joystick_action_bits@0x474450</c> and <c>input_poll_joystick_action_edges@0x474660</c>) read
/// <c>dwPOV</c> when the caps have <c>JOYCAPS_POV4DIR</c>, and while it is pressed take the directions from it in place of
/// the axes; 4.43B's (<c>0x473ed0</c>, <c>0x473fe0</c>) and older read only the axes (docs/engine-re.md, "魔導巧殻 against
/// 天秤のLa DEA。, triaged").</param>
/// <param name="WheelAdvanceBits">Whether message:AdvanceMesOnWheel is two bits. AGE 4.48I's adv_input_service_poll
/// (<c>0x411750</c>) and reveal service (<c>0x408da0</c>) advance on a wheel turn down with bit 0 set, and with bit 1 a
/// wheel advance at a text wait fast-forwards to the next page (<see cref="Natives.SkipAndAuto.StartWheelFastForward"/>);
/// 4.46E's and older advance only on the value 1 (docs/engine-re.md, "神のラプソディ against 珊海王の円環,
/// triaged").</param>
/// <param name="EffectSkipBits">Whether system:EffectSkipOnClick is two bits. AGE 4.48I's engine_main_tick
/// (<c>0x411e30</c>) polls input in the effect services while it is nonzero, forces the effect on a click with bit 0 set
/// and on a wheel turn down (set:WheelKeyDown's action, or the accumulated wheel delta below 0) with bit 1; 4.46E's and
/// older poll only while it is 1, and only the click skips (docs/engine-re.md, "神のラプソディ against 珊海王の円環,
/// triaged").</param>
public sealed record InputRules(bool JoystickPovDirections = false, bool WheelAdvanceBits = false,
                                bool EffectSkipBits = false)
{
    /// <summary>The rules of every build before AGE 4.45D.</summary>
    public static InputRules AxesOnly { get; } = new();
}
