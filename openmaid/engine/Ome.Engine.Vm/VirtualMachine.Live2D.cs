using Ome.Engine.Model;

namespace Ome.Engine.Vm;

// AGE 4.60B's Live2D ops (docs/engine-re.md, "4.60B's Live2D"): the slots' loads through the graphics native
// (Graphics.Live2D.cs) and the Live2D map's records (GfxState.Live2D.cs). Each handler reads its operands as native does
// and calls the worker once. The slots are indexed unchecked, as native indexes the manager's +0xda04; the port halts
// where native would read another field as a wrapper.
public sealed partial class VirtualMachine
{
    private StepResult? Live2DSlotRefused(Instruction ins, long slot)
        => IndexRefused(ins, "Live2D slot", slot, GfxState.Live2DSlotCount, IndexTest.Unchecked);

    // A slot that holds no model, where native calls the null wrapper's method.
    private StepResult EmptyLive2DSlot(Instruction ins, long slot)
    {
        HaltReason ??= $"live2d-slot-empty: {At(ins)}: Live2D slot {slot} holds no model, where AGE calls through a null "
                       + "wrapper";
        return StepResult.Halt;
    }

    // 0x341 (file)(slot): load a .MOC into a slot (op_0x341_load_live2d_model@0x427ba0). A file that does not load
    // throws 「L2Dモデルファイル %s の読み込みに失敗しました」 with flags 0x10007.
    private StepResult OpLoadLive2DModel(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long file = Read(a[0]);
        long slot = Read(a[1]);
        if (Live2DSlotRefused(ins, slot) is { } refused) return refused;
        if (!_graphics.LoadLive2DModel((int)slot, file, out string name))
            return StepResult.Jump(RaiseInstructionScriptError(
                AgeBoxMessage.Keyed(AgeBoxText.Live2DModelLoadFailed, name), pc));
        return StepResult.Next;
    }

    // 0x342 (slot): release a slot's model (op_0x342_release_live2d_model@0x427c70)
    private StepResult OpReleaseLive2DModel(Instruction ins, int pc)
    {
        long slot = Read(ins.ArgArray[0]);
        if (Live2DSlotRefused(ins, slot) is { } refused) return refused;
        Gfx.ReleaseLive2DSlot((int)slot);
        return StepResult.Next;
    }

    // 0x343: release all ten slots (op_0x343_release_all_live2d_models@0x41a4e0)
    private StepResult OpReleaseAllLive2DModels(Instruction ins, int pc)
    {
        Gfx.ReleaseLive2DSlots();
        return StepResult.Next;
    }

    // 0x344 (handle)(slot): the handle's Live2D record draws the slot's model (op_0x344_attach_live2d_model@0x427cb0);
    // the slot is kept as given.
    private StepResult OpAttachLive2DModel(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long slot = Read(a[1]);
        Gfx.SetLive2DModelSlot(Read(a[0]), unchecked((int)slot));
        return StepResult.Next;
    }

    // 0x345 (file)(slot)(number): load a .PNG as the model's texture of that number
    // (op_0x345_load_live2d_texture@0x427cf0). A file that does not load, or a slot with no model, throws
    // 「L2Dテクスチャファイル %s の読み込みに失敗しました」 with flags 0x10007. The number indexes the wrapper's ten
    // textures unchecked.
    private StepResult OpLoadLive2DTexture(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long file = Read(a[0]);
        long number = Read(a[2]);
        long slot = Read(a[1]);
        if (Live2DSlotRefused(ins, slot) is { } refused) return refused;
        if (IndexRefused(ins, "Live2D texture", number, GfxState.Live2DTextureCount, IndexTest.Unchecked) is { } bad)
            return bad;
        if (!_graphics.LoadLive2DTexture((int)slot, (int)number, file, out string name))
            return StepResult.Jump(RaiseInstructionScriptError(
                AgeBoxMessage.Keyed(AgeBoxText.Live2DTextureLoadFailed, name), pc));
        return StepResult.Next;
    }

    // 0x346 (handle): the Live2D record's transforms back to the identity
    // (op_0x346_reset_live2d_object_transform@0x427dd0)
    private StepResult OpResetLive2DTransform(Instruction ins, int pc)
    {
        Gfx.ResetLive2DModelTransform(Read(ins.ArgArray[0]));
        return StepResult.Next;
    }

    // 0x347 (handle)(x)(y)(z): the Live2D record's scaling in percent, each float read divided by 100 and rounded to a
    // float (op_0x347_set_live2d_object_scale@0x427e10)
    private StepResult OpSetLive2DScale(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        float x = Percent(a[1]), y = Percent(a[2]), z = Percent(a[3]);
        Gfx.SetLive2DModelScale(Read(a[0]), x, y, z);
        return StepResult.Next;
    }

    // A float operand over 100, as the handlers of ops 0x347 and 0x34b divide it on the x87 before they store a float.
    private float Percent(Operand operand) => (float)(ReadFloatExact(operand) / 100.0);

    // 0x348 (handle)(axis x)(axis y)(axis z)(degrees): the Live2D record's rotation about an axis
    // (op_0x348_set_live2d_object_rotation@0x427ea0)
    private StepResult OpSetLive2DRotation(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        float x = ReadFloat(a[1]), y = ReadFloat(a[2]), z = ReadFloat(a[3]), degrees = ReadFloat(a[4]);
        Gfx.SetLive2DModelRotation(Read(a[0]), x, y, z, degrees);
        return StepResult.Next;
    }

    // 0x349 (handle)(x)(y)(z): the Live2D record's translation (op_0x349_set_live2d_object_translation@0x427f30)
    private StepResult OpSetLive2DTranslation(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        float x = ReadFloat(a[1]), y = ReadFloat(a[2]), z = ReadFloat(a[3]);
        Gfx.SetLive2DModelTranslation(Read(a[0]), x, y, z);
        return StepResult.Next;
    }

    // 0x34a (handle)(x)(y)(z): the Live2D record's pivot (op_0x34a_set_live2d_object_pivot@0x427fb0)
    private StepResult OpSetLive2DPivot(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        float x = ReadFloat(a[1]), y = ReadFloat(a[2]), z = ReadFloat(a[3]);
        Gfx.SetLive2DModelPivot(Read(a[0]), x, y, z);
        return StepResult.Next;
    }

    // 0x34b (handle)(delay)(duration)(x)(y)(z): a timed scaling in percent of a Live2D record that has a slot
    // (op_0x34b_start_live2d_object_scale_tween@0x428030)
    private StepResult OpStartLive2DScaleTween(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        float x = Percent(a[3]), y = Percent(a[4]), z = Percent(a[5]);
        long duration = Read(a[2]), delay = Read(a[1]);
        Gfx.StartLive2DModelScaleTween(Read(a[0]), delay, duration, x, y, z);
        return StepResult.Next;
    }

    // 0x34c (handle)(delay)(duration)(axis x)(axis y)(axis z)(degrees): a timed rotation of a Live2D record that has a
    // slot (op_0x34c_start_live2d_object_rotation_tween@0x4280d0)
    private StepResult OpStartLive2DRotationTween(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        float x = ReadFloat(a[3]), y = ReadFloat(a[4]), z = ReadFloat(a[5]), degrees = ReadFloat(a[6]);
        long duration = Read(a[2]), delay = Read(a[1]);
        Gfx.StartLive2DModelRotationTween(Read(a[0]), delay, duration, x, y, z, degrees);
        return StepResult.Next;
    }

    // 0x34d (handle)(delay)(duration)(x)(y)(z): a timed translation of a Live2D record that has a slot
    // (op_0x34d_start_live2d_object_translation_tween@0x428170)
    private StepResult OpStartLive2DTranslationTween(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        float x = ReadFloat(a[3]), y = ReadFloat(a[4]), z = ReadFloat(a[5]);
        long duration = Read(a[2]), delay = Read(a[1]);
        Gfx.StartLive2DModelTranslationTween(Read(a[0]), delay, duration, x, y, z);
        return StepResult.Next;
    }

    // 0x34e (file)(which)(slot)(loop): load a .MTN as motion A (which 0, which loops when the loop operand is above 0,
    // age_live2d_model_set_loop@0x4784d0) or B, and start it (op_0x34e_load_live2d_motion@0x428200, which passes
    // operand 2 to gfx_live2d_slot_load_motion@0x4a19f0 as which and operand 3 as the slot). A file that does not load
    // throws 「L2Dモーションファイル %s の読み込みに失敗しました」 with flags 0x10007; so does a slot with no model, where
    // native faults on the null wrapper.
    private StepResult OpLoadLive2DMotion(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long file = Read(a[0]);
        long loop = Read(a[3]), slot = Read(a[2]), which = Read(a[1]);
        if (Live2DSlotRefused(ins, slot) is { } refused) return refused;
        if (!_graphics.LoadLive2DMotion((int)slot, file, which, unchecked((int)loop) > 0, out string name))
            return StepResult.Jump(RaiseInstructionScriptError(
                AgeBoxMessage.Keyed(AgeBoxText.Live2DMotionLoadFailed, name), pc));
        return StepResult.Next;
    }

    // 0x34f (slot)(colour): each loaded texture's colour, its RGB over 255; a negative colour takes the colour of the
    // retained object whose handle is the slot's number (op_0x34f_set_live2d_color@0x428400)
    private StepResult OpSetLive2DColor(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int color = unchecked((int)Read(a[1]));
        if (color < 0) color = unchecked((int)Gfx.ObjectColorOrMinusOne(Read(a[0])));
        float red = Channel(color >> 16), green = Channel(color >> 8), blue = Channel(color);
        long slot = Read(a[0]);
        if (Live2DSlotRefused(ins, slot) is { } refused) return refused;
        if (!Gfx.SetLive2DTextureColor((int)slot, red, green, blue)) return EmptyLive2DSlot(ins, slot);
        return StepResult.Next;

        static float Channel(int value) => (value & 0xff) / 255f;
    }

    // 0x350 (slot): stop the slot's motions (op_0x350_stop_live2d_motions@0x4282e0)
    private StepResult OpStopLive2DMotions(Instruction ins, int pc)
    {
        long slot = Read(ins.ArgArray[0]);
        if (Live2DSlotRefused(ins, slot) is { } refused) return refused;
        if (!Gfx.StopLive2DMotions((int)slot)) return EmptyLive2DSlot(ins, slot);
        return StepResult.Next;
    }

    // 0x351 (slot)(part id)(opacity): a part's opacity, the operand clamped to 0 to 255 and over 255
    // (op_0x351_set_live2d_part_opacity@0x428320)
    private StepResult OpSetLive2DPartOpacity(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int value = Math.Clamp(unchecked((int)Read(a[2])), 0, 255);
        float opacity = value / 255f;
        string part = ReadStr(a[1]);
        long slot = Read(a[0]);
        if (Live2DSlotRefused(ins, slot) is { } refused) return refused;
        if (!Gfx.SetLive2DPartOpacity((int)slot, part, opacity)) return EmptyLive2DSlot(ins, slot);
        return StepResult.Next;
    }

    // 0x352 (slot)(which)(milliseconds): the fade-in (which 0) or fade-out of the next motion op 0x34e loads into the
    // slot (op_0x352_set_live2d_fade_override@0x4283b0)
    private StepResult OpSetLive2DFadeOverride(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long milliseconds = Read(a[2]), which = Read(a[1]), slot = Read(a[0]);
        if (Live2DSlotRefused(ins, slot) is { } refused) return refused;
        if (!Gfx.SetLive2DFadeOverride((int)slot, which, unchecked((int)milliseconds))) return EmptyLive2DSlot(ins, slot);
        return StepResult.Next;
    }
}
