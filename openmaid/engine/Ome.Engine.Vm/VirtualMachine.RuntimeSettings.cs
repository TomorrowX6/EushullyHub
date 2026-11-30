using Ome.Engine.Model;

namespace Ome.Engine.Vm;

public sealed partial class VirtualMachine
{
    // 0x2cc (out): message:AdvanceMesOnWheel (op_0x2cc_read_advance_mes_on_wheel@0x42f8b0, AGE:reg's read)
    private StepResult OpGetAdvanceMesOnWheel(Instruction ins, int pc)
    {
        Write(ins.ArgArray[0], _saves.ReadSetting(Persistence.Sys4RegIniStore.MessageSection,
                                              Persistence.Sys4RegIniStore.AdvanceMesOnWheelKey, 0));
        return StepResult.Next;
    }

    // 0x2cd (value): write message:AdvanceMesOnWheel (op_0x2cd_write_advance_mes_on_wheel@0x425bb0); the wheel's input
    // routing reads it on each turn.
    private StepResult OpSetAdvanceMesOnWheel(Instruction ins, int pc)
    {
        _saves.WriteSetting(Persistence.Sys4RegIniStore.MessageSection, Persistence.Sys4RegIniStore.AdvanceMesOnWheelKey,
                            unchecked((int)Read(ins.ArgArray[0])));
        return StepResult.Next;
    }

    // 0x306 (out): system:EffectSkipOnClick (AGE 4.48I's op_0x306_read_effect_skip_on_click@0x430e90)
    private StepResult OpGetEffectSkipOnClick(Instruction ins, int pc)
    {
        Write(ins.ArgArray[0], _saves.ReadSetting("system", "EffectSkipOnClick", 0));
        return StepResult.Next;
    }

    // 0x307 (value): write system:EffectSkipOnClick (op_0x307_write_effect_skip_on_click@0x426300); the effect waits read
    // it on each trigger.
    private StepResult OpSetEffectSkipOnClick(Instruction ins, int pc)
    {
        _saves.WriteSetting("system", "EffectSkipOnClick", unchecked((int)Read(ins.ArgArray[0])));
        return StepResult.Next;
    }

    // 0x131: process-owned message:MesWinAlpha setting
    private StepResult OpGetMessageWindowAlpha(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        Write(a[0], _text.MessageWindowAlphaSetting);
        return StepResult.Next;
    }

    // 0x141: paired message:MesWinAlpha configuration setter
    private StepResult OpSetMessageWindowAlpha(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.SetMessageWindowAlphaSetting((int)Read(a[0]));
        return StepResult.Next;
    }

    // 0x142: native AGERC menu reentrancy guard
    private StepResult OpSetSystemMenuEnabled(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _shell.SystemMenuActionsEnabled = unchecked((int)Read(a[0]));
        return StepResult.Next;
    }

    // 0x148: paired TIMER_SHOWMENU getter
    private StepResult OpGetSystemMenuShowDelay(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        Write(a[0], unchecked((int)_shell.SystemMenuShowDelayMilliseconds));
        return StepResult.Next;
    }

    // 0x149: top-edge dwell threshold in milliseconds
    private StepResult OpSetSystemMenuShowDelay(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _shell.SystemMenuShowDelayMilliseconds = unchecked((uint)Read(a[0]));
        return StepResult.Next;
    }

    // 0x10f: op_0x10f_set_system_key_disable_mask@0x4217a0
    private StepResult OpSetSystemKeyDisableMask(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _shell.SystemKeyDisableMask = unchecked((int)Read(a[0]));
        return StepResult.Next;
    }
}
