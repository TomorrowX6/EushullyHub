using Ome.Engine.Model;
using Ome.Engine.Natives;

namespace Ome.Engine.Vm;

/// <summary>
/// Classic AGE SYS3 (<c>SYS3INI.BIN</c> / <c>DrawMode=0</c> DirectDraw 2D surface) opcodes supporting
/// 戦女神2 (3.37C), 幻燐の姫将軍2 (3.09H), 空帝戦騎 (3.21F), 冥色の隷姫 (3.30D),
/// 峰深き瀬にたゆたう唄 (3.32I), and 魔法が世界を救います！ (3.32A).
/// </summary>
public sealed partial class VirtualMachine
{
    // 0x007 (u00417F90): (ms) — short frame/movement pacing wait
    private StepResult OpSys3SleepHint(Instruction ins, int pc)
    {
        long ms = Read(ins.ArgArray[0]);
        if (!AdvFastForwardActive && ms > 0)
            _waits.Sleep(ms);
        return StepResult.Next;
    }

    // 0x00a (u00424170): (resId)(slot) — load AGF image into DirectDraw surface slot (default #00FF00 colorkey)
    private StepResult OpSys3LoadSurface(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long slot = Read(a[1]);
        if (SurfaceSlotRefused(ins, slot) is { } refused) return refused;
        long resourceId = Read(a[0]);
        if (_graphics.LoadSurface((int)slot, resourceId, 0x00ff00) is { } loadFailure)
            return StepResult.Jump(RaiseInstructionScriptError(loadFailure, pc));
        return StepResult.Next;
    }

    // 0x00b (u00418090): (src)(dst)(sx)(sy)(sw)(sh)(dx)(dy)(dw)(dh)(opaqueFlag) — DirectDraw scaled blit
    // arg10 == 0 uses colorkey/alpha transparency; arg10 != 0 performs an opaque copy.
    private StepResult OpSys3ScaleBlitSurface(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int src = unchecked((int)Read(a[0]));
        int dst = unchecked((int)Read(a[1]));
        if (SurfaceSlotRefused(ins, src) is { } r1) return r1;
        if (SurfaceSlotRefused(ins, dst) is { } r2) return r2;
        _graphics.DirectScaleBlitSurfaceRect(
            src, dst,
            unchecked((int)Read(a[2])), unchecked((int)Read(a[3])),
            unchecked((int)Read(a[4])), unchecked((int)Read(a[5])),
            unchecked((int)Read(a[6])), unchecked((int)Read(a[7])),
            unchecked((int)Read(a[8])), unchecked((int)Read(a[9])),
            Read(a[10]) == 0);
        return StepResult.Next;
    }

    // 0x00c (u004149E0): () — DirectDraw flip/present sync
    private StepResult OpSys3FlipSync(Instruction ins, int pc)
    {
        _graphics.DirectFlipPrimarySurface();
        return StepResult.Next;
    }

    // 0x00d (u004181A0): (slot)(width)(height)(flags) — allocate blank DirectDraw surface (opaque black, default #00FF00 colorkey)
    private StepResult OpSys3CreateSurface(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int slot = unchecked((int)Read(a[0]));
        if (SurfaceSlotRefused(ins, slot) is { } refused) return refused;
        int w = unchecked((int)Read(a[1]));
        int h = unchecked((int)Read(a[2]));
        long flags = Read(a[3]);
        _graphics.CreateSurface(slot, w, h, flags);
        if (w > 0 && h > 0)
            _graphics.FillSurfaceRect(new SurfaceRectFill(slot, 0, 0, w, h, 255, 0));
        _graphics.SetSurfaceColorKey(slot, 0x00ff00);
        return StepResult.Next;
    }

    // 0x00f (u00418300): (slot) — release DirectDraw surface
    private StepResult OpSys3ReleaseSurface(Instruction ins, int pc)
    {
        long slot = Read(ins.ArgArray[0]);
        if (SurfaceSlotRefused(ins, slot) is { } refused) return refused;
        _graphics.ReleaseSurface((int)slot);
        return StepResult.Next;
    }

    // 0x011 (u00418330): (src)(dst)(sx)(sy)(sw)(sh)(dx)(dy)(opaqueFlag) — DirectDraw rect blit
    // arg8 == 0 uses colorkey/alpha transparency (matching 0x00b's arg10 == 0); arg8 != 0 performs an opaque copy
    // (or blends embedded ACIF alpha when the loaded AGF carries a non-opaque alpha channel).
    private StepResult OpSys3BlitSurface(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int src = unchecked((int)Read(a[0]));
        int dst = unchecked((int)Read(a[1]));
        if (SurfaceSlotRefused(ins, src) is { } r1) return r1;
        if (SurfaceSlotRefused(ins, dst) is { } r2) return r2;
        _graphics.DirectBlitSurfaceRect(
            src, dst,
            unchecked((int)Read(a[2])), unchecked((int)Read(a[3])),
            unchecked((int)Read(a[4])), unchecked((int)Read(a[5])),
            unchecked((int)Read(a[6])), unchecked((int)Read(a[7])),
            Read(a[8]) == 0);
        return StepResult.Next;
    }

    // 0x012 (u004183F0): (slot) — DirectDraw VRAM surface promotion / hardware cache hint
    // Called right after 0x00a in 戦女神2 FIELD.BIN (dungeon tiles, minimap, minimap cursor, SO037 before 0x016)
    // and OP.BIN (rapid animation frames). Must NOT clear the surface's #00FF00 colorkey.
    private StepResult OpSys3ClearColorKey(Instruction ins, int pc)
    {
        long slot = Read(ins.ArgArray[0]);
        if (SurfaceSlotRefused(ins, slot) is { } refused) return refused;
        return StepResult.Next;
    }

    // 0x013 (u00418420): (slot)(outW)(outH)(outBpp) — query DirectDraw surface dimensions and bit depth (GetSurfaceInfo)
    private StepResult OpSys3SetColorKeyRgb(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long slot = Read(a[0]);
        if (SurfaceSlotRefused(ins, slot) is { } refused) return refused;
        if (_graphics.TryGetSurfaceSize((int)slot, out var size) && size.W > 0 && size.H > 0)
        {
            Write(a[1], size.W);
            Write(a[2], size.H);
            if (a.Length >= 4) Write(a[3], 32);
        }
        else
        {
            Write(a[1], 0);
            Write(a[2], 0);
            if (a.Length >= 4) Write(a[3], 0);
        }
        return StepResult.Next;
    }

    // 0x014 (u00414A20): () — DirectDraw present primary surface (no slot 1 -> slot 0 copy)
    private StepResult OpSys3FlipPrimary(Instruction ins, int pc)
    {
        _graphics.RequestPresentation();
        return StepResult.Next;
    }

    // 0x015 (u00418490): (slot)(x)(y)(w)(h) — DirectDraw surface destination clip rect (IDirectDrawClipper)
    // Paired across 戦女神2 (FIELD/DRAWMAP diamond viewport 0x30,0x2a,0x2c0,0x160; OP letterbox 0,0x64,0x320,0x190),
    // 幻燐の姫将軍2 (BTL/DRAWMAP), and 冥色の隷姫 (AFSC/ALLMAP) before restoring (0,0,800,600).
    private StepResult OpSys3PresentRect(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int slot = unchecked((int)Read(a[0]));
        if (SurfaceSlotRefused(ins, slot) is { } refused) return refused;
        _graphics.SetSurfaceClipRect(
            slot,
            unchecked((int)Read(a[1])), unchecked((int)Read(a[2])),
            unchecked((int)Read(a[3])), unchecked((int)Read(a[4])));
        return StepResult.Next;
    }

    // 0x016 (u00418520): (slot)(rgb) — set DirectDraw surface colorkey by packed 24-bit RGB
    private StepResult OpSys3SetColorKeyPacked(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long slot = Read(a[0]);
        if (SurfaceSlotRefused(ins, slot) is { } refused) return refused;
        _graphics.SetSurfaceColorKey((int)slot, Read(a[1]));
        return StepResult.Next;
    }

    // 0x017 (u00418560): (slot)(flag) — DirectDraw surface mode/key helper
    private StepResult OpSys3SetSurfaceMode(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long slot = Read(a[0]);
        long flag = Read(a[1]);
        if ((uint)slot < GfxState.SurfaceRecordCount && flag == 0)
            _graphics.ForgetSurfaceColorKey((int)slot);
        return StepResult.Next;
    }

    // 0x01e (u004185B0): (src)(dst)(x)(y)(w)(h)(alpha16)(rgb) — DirectDraw tint/darken rect
    private StepResult OpSys3TintRect(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int src = unchecked((int)Read(a[0]));
        int dst = unchecked((int)Read(a[1]));
        if (SurfaceSlotRefused(ins, src) is { } r1) return r1;
        if (SurfaceSlotRefused(ins, dst) is { } r2) return r2;
        _graphics.DirectTintSurfaceRect(
            src, dst,
            unchecked((int)Read(a[2])), unchecked((int)Read(a[3])),
            unchecked((int)Read(a[4])), unchecked((int)Read(a[5])),
            unchecked((int)Read(a[6])), Read(a[7]) & 0x00ff_ffff);
        return StepResult.Next;
    }

    // 0x01f (u00418690): (src)(bg)(dst)(sx)(sy)(sw)(sh)(dx)(dy)(bw)(bh)(transparency16) — DirectDraw alpha-blended blit
    // Verified across bg2 (OP/BTL), genrin2 (BTL), and meishoku (AFSC MesWinAlpha): a[11] is transparency (0 = opaque src, 16 = bg only).
    private StepResult OpSys3AlphaBlendOver(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int src = unchecked((int)Read(a[0]));
        int bg = unchecked((int)Read(a[1]));
        int dst = unchecked((int)Read(a[2]));
        if (SurfaceSlotRefused(ins, src) is { } r1) return r1;
        if (SurfaceSlotRefused(ins, bg) is { } r2) return r2;
        if (SurfaceSlotRefused(ins, dst) is { } r3) return r3;
        _ = Read(a[9]);
        _ = Read(a[10]);
        int transparency = unchecked((int)Read(a[11]));
        int opacity = transparency <= 16
            ? 16 - Math.Clamp(transparency, 0, 16)
            : 255 - Math.Clamp(transparency, 0, 255);
        _graphics.DirectAlphaBlendSurfaceRect(
            src, bg, dst,
            unchecked((int)Read(a[3])), unchecked((int)Read(a[4])),
            unchecked((int)Read(a[5])), unchecked((int)Read(a[6])),
            unchecked((int)Read(a[7])), unchecked((int)Read(a[8])),
            opacity);
        return StepResult.Next;
    }

    // 0x020 (u004187C0): (slot)(x)(y)(w)(h)(rgb) — DirectDraw opaque solid rect fill
    private StepResult OpSys3FillRect(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int slot = unchecked((int)Read(a[0]));
        if (SurfaceSlotRefused(ins, slot) is { } refused) return refused;
        _graphics.FillSurfaceRect(new SurfaceRectFill(
            slot,
            unchecked((int)Read(a[1])), unchecked((int)Read(a[2])),
            unchecked((int)Read(a[3])), unchecked((int)Read(a[4])),
            255, Read(a[5]) & 0x00ff_ffff));
        return StepResult.Next;
    }

    // 0x023 (fade-surface-in-from-white): (surface_slot)(timing_argument) — mode-2 sibling of 0x21/0x24
    private StepResult OpFadeSurfaceInFromWhite(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long slot = Read(a[0]);
        if ((AdvFastForwardActive ? FinishedTransitionSurfaceRefused(ins, slot)
                                  : TransitionSurfaceSlotRefused(ins, slot)) is { } refused) return refused;
        if (AdvFastForwardActive)
        {
            if (slot < 0) _graphics.FinishTransitionOnColour(0xffffff);
        }
        else _graphics.UseFadeScratch((int)slot);
        FlushActionTriggersUnlessFastForward();
        _waits.FadeSurfaceFromWhite(Gfx, (int)slot, Read(a[1]), AdvFastForwardActive);
        return StepResult.Next;
    }

    // 0x02d (u004190A0): (aciResId)(src)(bg)(dst)(sx)(sy)(sw)(sh)(dx)(dy)(dw)(dh) — ACIF alpha-masked blit
    private StepResult OpSys3MaskedBlend(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long aciResId = Read(a[0]);
        int src = unchecked((int)Read(a[1]));
        int bg = unchecked((int)Read(a[2]));
        int dst = unchecked((int)Read(a[3]));
        if (SurfaceSlotRefused(ins, src) is { } r1) return r1;
        if (SurfaceSlotRefused(ins, bg) is { } r2) return r2;
        if (SurfaceSlotRefused(ins, dst) is { } r3) return r3;
        _ = Read(a[10]);
        _ = Read(a[11]);
        _graphics.DirectMaskedBlendSurfaceRect(
            aciResId, src, bg, dst,
            unchecked((int)Read(a[4])), unchecked((int)Read(a[5])),
            unchecked((int)Read(a[6])), unchecked((int)Read(a[7])),
            unchecked((int)Read(a[8])), unchecked((int)Read(a[9])));
        return StepResult.Next;
    }

    // 0x031 (u00419750): (slot)(p1)(p2)(p3) — DirectDraw minor transition/effect helper (tayuuta SHOPMAIN)
    private StepResult OpSys3Effect31(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long slot = Read(a[0]);
        _ = Read(a[1]);
        _ = Read(a[2]);
        _ = Read(a[3]);
        if ((uint)slot < GfxState.SurfaceRecordCount)
            _graphics.RequestPresentation();
        return StepResult.Next;
    }

    // 0x034 (u004199C0): (src)(bg)(dst)(sx)(sy)(sw)(sh)(dx)(dy)(bw)(bh)(intensity16) — DirectDraw additive-blended blit
    // Verified across bg2 (FORM SO034 glowing tiles, BTL SO048 white flare at alpha=16, CONFIG/CHMODE hover bars)
    // and genrin2 (BTL/CHANGEIT): adds src * intensity/16 onto bg, so black #000000 backgrounds leave bg untouched.
    private StepResult OpSys3AlphaBlend34(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int src = unchecked((int)Read(a[0]));
        int bg = unchecked((int)Read(a[1]));
        int dst = unchecked((int)Read(a[2]));
        if (SurfaceSlotRefused(ins, src) is { } r1) return r1;
        if (SurfaceSlotRefused(ins, bg) is { } r2) return r2;
        if (SurfaceSlotRefused(ins, dst) is { } r3) return r3;
        _ = Read(a[9]);
        _ = Read(a[10]);
        _graphics.DirectAdditiveBlendSurfaceRect(
            src, bg, dst,
            unchecked((int)Read(a[3])), unchecked((int)Read(a[4])),
            unchecked((int)Read(a[5])), unchecked((int)Read(a[6])),
            unchecked((int)Read(a[7])), unchecked((int)Read(a[8])),
            unchecked((int)Read(a[11])));
        return StepResult.Next;
    }

    // 0x038 (u00419DA0): (src)(dst)(sx)(sy)(sw)(sh)(...) — DirectDraw rotated/debug blit
    private StepResult OpSys3DebugBlit38(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int src = unchecked((int)Read(a[0]));
        int dst = unchecked((int)Read(a[1]));
        int sx = unchecked((int)Read(a[2]));
        int sy = unchecked((int)Read(a[3]));
        int sw = unchecked((int)Read(a[4]));
        int sh = unchecked((int)Read(a[5]));
        int dx = unchecked((int)Read(a[8]));
        int dy = unchecked((int)Read(a[9]));
        for (int i = 6; i < a.Length; i++) _ = Read(a[i]);
        if ((uint)src < GfxState.SurfaceRecordCount && (uint)dst < GfxState.SurfaceRecordCount)
            _graphics.DirectBlitSurfaceRect(src, dst, sx, sy, sw, sh, dx, dy, useKey: true);
        return StepResult.Next;
    }

    // 0x084 (u0041AFE0): (mode) — DirectDraw ADV text mode
    private StepResult OpSys3SetAdvTextMode(Instruction ins, int pc)
    {
        _text.SetDirectAdvTextMode(unchecked((int)Read(ins.ArgArray[0])));
        return StepResult.Next;
    }

    // 0x08a (u0041B330): (slot)(x)(y)(value)(fieldWidth)(flags) — DirectDraw formatted integer draw (sibling of 0x205)
    private StepResult OpSys3DrawFormattedInteger(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long slot = Read(a[0]);
        if (DrawSurfaceSlotRefused(ins, slot) is { } refused) return refused;
        int x = unchecked((int)Read(a[1]));
        string text = FormatIntegerForSurface(
            ref x, unchecked((int)Read(a[3])), unchecked((int)Read(a[4])), unchecked((int)Read(a[5])));
        _text.DrawStringToSurface((int)slot, x, unchecked((int)Read(a[2])), text, _text.Style);
        return StepResult.Next;
    }

    // 0x0b2 (u0041C590): (slot)(flags) — DirectDraw surface persistence flag (predecessor of 0x258)
    private StepResult OpSys3SetSurfacePersistence(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (SurfaceSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        Gfx.SetSurfacePersistenceFlags(unchecked((int)Read(a[0])), Read(a[1]));
        return StepResult.Next;
    }

    // 0x0b3 (u004154B0): () — clear DirectDraw surface reload policies (predecessor of 0x259)
    private StepResult OpSys3ClearSurfaceReloadPolicies(Instruction ins, int pc)
    {
        Gfx.ClearSurfaceReloadPolicies();
        return StepResult.Next;
    }

    // 0x0d6 (u004267D0): (startOrMode)(count)(durationMs)(step)(primaryPc)(catchUpPc) — SYS3 relative timed callback schedule
    private StepResult OpSys3AppendTimedCallbacks(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _ = Read(a[0]);
        int count = Math.Clamp(unchecked((int)Read(a[1])), 0, 1024);
        long totalMs = Math.Max(0, Read(a[2]));
        _ = Read(a[3]);
        int primaryOffset = unchecked((int)Read(a[4]));
        int catchUpOffset = unchecked((int)Read(a[5]));
        if (count > 0 && count <= MaxScriptRunLength - _scene.TimedCallbacks.Count)
        {
            long stepMs = Math.Max(1, totalMs / count);
            long deadlineMs = _scene.TimedCallbacks.Count == 0 ? 0 : _scene.TimedCallbacks[^1].DeadlineMs;
            for (int i = 0; i < count; i++)
            {
                deadlineMs += stepMs;
                _scene.TimedCallbacks.Add(new TimedCallback(deadlineMs, primaryOffset, catchUpOffset));
            }
        }
        return StepResult.Next;
    }

    // 0x0fd (u0041E2D0): (a)(b) — SYS3 startup/input configuration flag
    private StepResult OpSys3StartupFlag(Instruction ins, int pc)
    {
        _ = Read(ins.ArgArray[0]);
        _ = Read(ins.ArgArray[1]);
        return StepResult.Next;
    }

    // 0x13b (u0041F440): (styleIndex)(value)(dstSlot)(x)(y)(digitCapacity)(flags) — DirectDraw decimal atlas draw
    private StepResult OpSys3DrawDecimalGlyphs(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int styleIndex = unchecked((int)Read(a[0]));
        if (GlyphStyleRefused(ins, styleIndex) is { } refused) return refused;
        int dstSlot = unchecked((int)Read(a[2]));
        if (SurfaceSlotRefused(ins, dstSlot) is { } slotRefused) return slotRefused;
        if (!_graphics.DrawDecimalGlyphsToSurface(
                styleIndex, unchecked((int)Read(a[1])), dstSlot,
                unchecked((int)Read(a[3])), unchecked((int)Read(a[4])),
                unchecked((int)Read(a[5])), unchecked((int)Read(a[6]))))
        {
            _waits.ReportWarning($"{At(ins)}: glyph style {styleIndex} is not registered; skipped");
        }
        return StepResult.Next;
    }

    // 0x13c (u0041F7E0): (queue_id) — rewind integer queue peek cursor to current read head
    private StepResult OpSys3Helper13c(Instruction ins, int pc)
    {
        int queueId = unchecked((int)Read(ins.ArgArray[0]));
        if (CollectionIdRefused(ins, "queue", queueId, "ResetPeekQ") is { } refused) return refused;
        return CollectionStep(_memory.ResetQueuePeek(queueId), "queue", queueId);
    }

    // 0x13d (u0041F840): (queue_id, out_success, out_value) — non-destructively read next queued integer
    private StepResult OpSys3Helper13d(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        int queueId = unchecked((int)Read(a[0]));
        if (CollectionIdRefused(ins, "queue", queueId, "PeekQ") is { } refused) return refused;
        ScriptCollectionStatus status = _memory.TryPeekNextQueue(queueId, out bool taken, out int value);
        if (status != ScriptCollectionStatus.Done) return CollectionStep(status, "queue", queueId);
        if (taken)
        {
            Write(a[1], 1);
            Write(a[2], value);
        }
        else
        {
            Write(a[1], 0);
        }
        return StepResult.Next;
    }

    // 0x1c0 (u0041DB70): (resourceId) — SYS3 modal movie playback (OP.MPG)
    private StepResult OpSys3PlayModalMovie(Instruction ins, int pc)
    {
        long resourceId = Read(ins.ArgArray[0]);
        OfferHeldTriggersToModalMovie();
        if (_waits is ModCallWaits modWaits)
            modWaits.PlayModalMovieToSurface(resourceId, 0, movieFlags: 4, stopAndUnbindOnCancel: true);
        else if (_inputWaits != null)
            _inputWaits.PlayModalMovieToSurface(resourceId, 0, movieFlags: 4, stopAndUnbindOnCancel: true);
        else
            _waits.PlayModalMovieToSurface(resourceId, 0, movieFlags: 4);
        return StepResult.Next;
    }

    // 0x1c2 (u0041B860): (layoutSlot)(surfaceSlot) — bind ADV text backup/clean backdrop surface slot
    private StepResult OpSys3BindAdvTextSurface(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int layout = unchecked((int)Read(a[0]));
        int surface = unchecked((int)Read(a[1]));
        if ((uint)layout < AdvTextHistory.LayoutCount)
            _text.BindDirectLayoutBackupSurface(layout, surface);
        return StepResult.Next;
    }

    // 0x1c3 (u0041B8A0): (layoutSlot)(surfaceSlot) — bind ADV text layout to active DirectDraw draw target surface slot
    private StepResult OpSys3BindAdvTextBackupSurface(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        _text.BindDirectLayoutSurface(unchecked((int)Read(a[0])), unchecked((int)Read(a[1])));
        return StepResult.Next;
    }
}
