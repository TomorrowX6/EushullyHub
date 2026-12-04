using System.Text;
using Ome.Engine.Diagnostics;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Sys4;

namespace Ome.Engine.Vm;

/// <summary>
/// Extended SYS4 opcodes supporting Anastasia titles (soukai1 4.13C, soukai2 4.24J), Eien no Senki (4.24N),
/// and Late-SYS4 titles (Fukan no Gracesta 4.72+).
/// </summary>
public sealed partial class VirtualMachine
{
    // 0x2a: legacy-transition-black-scratch (surface_slot)(duration_ms)(parameter)(style)
    // Native screen_transition_begin mode 5 + style (style 0..2).
    private StepResult OpLegacyTransitionBlackScratch(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long style = Read(a[3]);
        if (style is < 0 or > 2)
        {
            ReportSkipped(ins, "transition style", style, "0..2", "関数：0x2a エラー：Styleは0から2の間にしてください");
            return StepResult.Next;
        }
        long slot = Read(a[0]);
        long duration = Read(a[1]);
        var dir = slot < 0 ? SurfaceBlackFadeDirection.ToBlack : SurfaceBlackFadeDirection.FromBlack;
        if (AdvFastForwardActive)
        {
            if (FinishedTransitionSurfaceRefused(ins, slot) is { } finishRefused) return finishRefused;
            FinishOnColourIfNegative(slot);
            _waits.FadeSurfaceWithBlack(Gfx, (int)slot, duration, dir, forceEndpoint: true);
            return StepResult.Next;
        }
        if (slot >= 0 && TransitionSurfaceSlotRefused(ins, slot) is { } refused) return refused;
        if (slot >= 0) _graphics.UseFadeScratch((int)slot);
        else _graphics.FinishTransitionOnColour(0);
        FlushActionTriggersUnlessFastForward();
        _waits.FadeSurfaceWithBlack(Gfx, (int)slot, duration, dir, forceEndpoint: false);
        return StepResult.Next;
    }

    // 0x2f (u004195A0): legacy blocking screen reveal (surface_slot)(interval_ms)(step)(style)
    private StepResult OpLegacyReveal2f(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long slot = Read(a[0]);
        long duration = Math.Clamp(Read(a[1]) * 16, 16, 1500);
        var dir = slot < 0 ? SurfaceBlackFadeDirection.ToBlack : SurfaceBlackFadeDirection.FromBlack;
        if (AdvFastForwardActive)
        {
            if (FinishedTransitionSurfaceRefused(ins, slot) is { } finishRefused) return finishRefused;
            FinishOnColourIfNegative(slot);
            _waits.FadeSurfaceWithBlack(Gfx, (int)slot, duration, dir, forceEndpoint: true);
            return StepResult.Next;
        }
        if (slot >= 0 && TransitionSurfaceSlotRefused(ins, slot) is { } refused) return refused;
        FlushActionTriggersUnlessFastForward();
        _waits.FadeSurfaceWithBlack(Gfx, (int)slot, duration, dir, forceEndpoint: false);
        return StepResult.Next;
    }

    // 0x30 (u00419670): legacy blocking screen reveal (surface_slot)(interval_ms)(p1)(p2)(style)
    // Sibling of 0x2b/0x2f sharing composite-surface worker 0x43ea90.
    private StepResult OpLegacyReveal30(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long slot = Read(a[0]);
        long duration = Math.Clamp(Read(a[1]) * 16, 16, 1500);
        var dir = slot < 0 ? SurfaceBlackFadeDirection.ToBlack : SurfaceBlackFadeDirection.FromBlack;
        if (AdvFastForwardActive)
        {
            if (FinishedTransitionSurfaceRefused(ins, slot) is { } finishRefused) return finishRefused;
            FinishOnColourIfNegative(slot);
            _waits.FadeSurfaceWithBlack(Gfx, (int)slot, duration, dir, forceEndpoint: true);
            return StepResult.Next;
        }
        if (slot >= 0 && TransitionSurfaceSlotRefused(ins, slot) is { } refused) return refused;
        FlushActionTriggersUnlessFastForward();
        _waits.FadeSurfaceWithBlack(Gfx, (int)slot, duration, dir, forceEndpoint: false);
        return StepResult.Next;
    }

    // 0x33 (u00419900): legacy 6-arg surface wipe/effect (surface_slot, ...)
    private StepResult OpLegacyEffect33(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long slot = Read(a[0]);
        long duration = Math.Clamp(Read(a[1]), 0, 1500);
        if (slot >= 0 && slot < GfxState.SurfaceRecordCount)
        {
            FlushActionTriggersUnlessFastForward();
            _waits.FadeSurfaceWithBlack(Gfx, (int)slot, duration, SurfaceBlackFadeDirection.FromBlack, AdvFastForwardActive);
        }
        return StepResult.Next;
    }

    // 0x37 (u00419C90): legacy 11-arg surface copy/blend effect (src, dst, sx, sy, sw, sh, dx, dy, ...)
    private StepResult OpLegacyEffect37(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int src = unchecked((int)Read(a[0]));
        int dst = unchecked((int)Read(a[1]));
        if ((uint)src < GfxState.SurfaceRecordCount && (uint)dst < GfxState.SurfaceRecordCount)
        {
            _graphics.CopySurfaceRect(new SurfaceRectCopy(
                src, dst,
                unchecked((int)Read(a[2])), unchecked((int)Read(a[3])),
                unchecked((int)Read(a[4])), unchecked((int)Read(a[5])),
                unchecked((int)Read(a[6])), unchecked((int)Read(a[7]))));
        }
        return StepResult.Next;
    }

    // 0xd8 (AGE 4.72): start-periodic-callback (intervalMs)(scriptSlot)
    // Arms periodic timer firing preloaded script slot (-arg2 or arg2) every intervalMs.
    private StepResult OpStartPeriodicCallback(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int intervalMs = unchecked((int)Read(a[0]));
        int slot = unchecked((int)Read(a[1]));
        if (intervalMs <= 0 || slot < 0 || slot >= ScriptFrameSlots)
        {
            _scene.PeriodicCallbackIntervalMs = 0;
            _scene.PeriodicCallbackSlot = -1;
        }
        else
        {
            _scene.PeriodicCallbackIntervalMs = intervalMs;
            _scene.PeriodicCallbackSlot = slot;
            _scene.PeriodicCallbackLastMs = _waits.InputClockMilliseconds;
        }
        return StepResult.Next;
    }

    private FrameOutcome ServicePeriodicCallbackIfDue()
    {
        if (_scene.PeriodicCallbackIntervalMs <= 0
            || _scene.PeriodicCallbackSlot < 0
            || _scene.PeriodicCallbackRunning
            || _modCalls > 0
            || _tick.StatementBlockOpen
            || _depth >= _o.CallDepthCap)
            return FrameOutcome.Returned;

        long now = _waits.InputClockMilliseconds;
        if (now - _scene.PeriodicCallbackLastMs < _scene.PeriodicCallbackIntervalMs)
            return FrameOutcome.Returned;

        _scene.PeriodicCallbackLastMs = now;
        if (!_scene.PreloadedScriptSlots.TryGetValue(_scene.PeriodicCallbackSlot, out var loaded))
            return FrameOutcome.Returned;
        if (_activeExecutionFrames.Contains(loaded.Frame))
            return FrameOutcome.Returned;

        _scene.PeriodicCallbackRunning = true;
        try
        {
            loaded.Frame.CallStack.Clear();
            loaded.Frame.ClearEmitSeen();
            loaded.Frame.Pc = loaded.Frame.Script.IndexByOffset.TryGetValue(0, out int loadedEntry)
                ? loadedEntry : 0;
            return RunFrame(loaded.Frame, FrameCause.CallScript, loaded.ScriptId);
        }
        finally
        {
            _scene.PeriodicCallbackRunning = false;
        }
    }

    // 0x1c5 (u00425800): in-place CP932/word.mai string width clamp (inout_str)(max_width_or_chars)(param)(font_size)
    private StepResult OpClampStringWidth(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        string text = ReadStr(a[0]);
        int maxPixels = unchecked((int)Read(a[1]));
        int fontSize = unchecked((int)Read(a[3]));
        if (maxPixels > 0 && fontSize > 0 && text.Length > 0)
        {
            string clamped = TruncateToPixelWidth(text, maxPixels, fontSize, suffix: "");
            if (!string.Equals(clamped, text, StringComparison.Ordinal))
                WriteStr(a[0], clamped);
        }
        return StepResult.Next;
    }

    // 0x2c2 (u00425CD0): in-place CP932/word.mai string ellipsis truncation
    // (inout_str)(max_width_px)(param)(font_size)(flags)(ellipsis_str)
    private StepResult OpEllipsizeStringWidth(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        string text = ReadStr(a[0]);
        int maxPixels = unchecked((int)Read(a[1]));
        int fontSize = unchecked((int)Read(a[3]));
        string suffix = ReadStr(a[5]);
        if (maxPixels > 0 && fontSize > 0 && text.Length > 0)
        {
            string clamped = TruncateToPixelWidth(text, maxPixels, fontSize, suffix);
            if (!string.Equals(clamped, text, StringComparison.Ordinal))
                WriteStr(a[0], clamped);
        }
        return StepResult.Next;
    }

    private string TruncateToPixelWidth(string text, int maxPixels, int fontSize, string suffix)
    {
        int halfWidth = Math.Max(1, fontSize / 2);
        Encoding encoding = _memory.Encoding;
        if ((long)encoding.GetByteCount(text) * halfWidth <= maxPixels) return text;
        long suffixPx = string.IsNullOrEmpty(suffix) ? 0L : (long)encoding.GetByteCount(suffix) * halfWidth;
        long budget = Math.Max(0L, maxPixels - suffixPx);
        long used = 0;
        int keepChars = 0;
        ReadOnlySpan<char> span = text.AsSpan();
        for (int i = 0; i < span.Length;)
        {
            char ch = span[i];
            int charLen;
            int charBytes;
            if (ch < 0x80)
            {
                charLen = 1;
                charBytes = 1;
            }
            else
            {
                charLen = char.IsHighSurrogate(ch) && i + 1 < span.Length && char.IsLowSurrogate(span[i + 1])
                    ? 2 : 1;
                charBytes = encoding.GetByteCount(span.Slice(i, charLen));
            }
            long w = (long)charBytes * halfWidth;
            if (used + w > budget) break;
            used += w;
            i += charLen;
            keepChars = i;
        }
        return string.Concat(span[..keepChars], suffix);
    }

    // 0x237 (u00422350): movie surface option/flag (surface_slot)(option)
    private StepResult OpSetMovieSurfaceOption(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (MovieSurfaceSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        _movies.SetSurfaceOption(unchecked((int)Read(a[0])), Read(a[1]));
        return StepResult.Next;
    }

    // 0x245 (u00422DA0): seek movie surface via IMediaPosition::put_CurrentPosition (surface_slot)(pos_ms)
    private StepResult OpSetMoviePositionMs(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (MovieSurfaceSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        _movies.SetPositionMs(unchecked((int)Read(a[0])), Read(a[1]));
        return StepResult.Next;
    }

    // 0x353 (AGE 4.72): resize-window-dpi-scaled (width)(height) — desktop window resize, no-op on fixed canvas
    private StepResult OpResizeWindowDpiScaled(Instruction ins, int pc)
    {
        _ = Read(ins.ArgArray[0]);
        _ = Read(ins.ArgArray[1]);
        return StepResult.Next;
    }

    // 0x354 (AGE 4.72): save-slot-exists (outInt)(slotNum)
    private StepResult OpSaveSlotExists(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int slot = unchecked((int)Read(a[1]));
        Write(a[0], _saves.HasNumberedSave(slot) ? 1 : 0);
        return StepResult.Next;
    }

    // 0x35b (AGE 4.72): Xa2Info::RemoveEffect (category)(channel)
    private StepResult OpXa2RemoveEffect(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _audio.RemoveXa2Effect(unchecked((int)Read(a[0])), unchecked((int)Read(a[1])));
        return StepResult.Next;
    }

    // 0x35c (AGE 4.72): Xa2Info::SetPlayRange (playBegin)(playLength)
    private StepResult OpXa2SetPlayRange(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _audio.SetBgmPlayRange(unchecked((int)Read(a[0])), unchecked((int)Read(a[1])));
        return StepResult.Next;
    }

    // 0x35d (AGE 4.72): Xa2Info::SetLoopRange (loopBegin)(loopLength)(loopCount)
    private StepResult OpXa2SetLoopRange(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _audio.SetBgmLoopRange(unchecked((int)Read(a[0])), unchecked((int)Read(a[1])), unchecked((int)Read(a[2])));
        return StepResult.Next;
    }

    // 0x35f (AGE 4.72): Xa2Info::AddFadeIn (category)(channel)(durationMs)
    private StepResult OpXa2AddFadeIn(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _audio.AddXa2FadeIn(unchecked((int)Read(a[0])), unchecked((int)Read(a[1])), Read(a[2]));
        return StepResult.Next;
    }

    // 0x360 (AGE 4.72): Xa2Info::AddFadeOut (category)(channel)(durationMs)
    private StepResult OpXa2AddFadeOut(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _audio.AddXa2FadeOut(unchecked((int)Read(a[0])), unchecked((int)Read(a[1])), Read(a[2]));
        return StepResult.Next;
    }

    // 0x361 (AGE 4.72): save-shared-global-int-range (firstGlobalVar)(count)
    private StepResult OpStoreSharedProfileIntRange(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (!TryResolveSharedProfileCell(a[0], isString: false, out int baseAddress))
        {
            HaltReason ??= $"shared-profile-int-range-lvalue-type:{a[0].Type}";
            return StepResult.Halt;
        }
        int count = Math.Clamp(unchecked((int)Read(a[1])), 0, 1_000_000);
        if (count > 0 && baseAddress >= 0)
        {
            int safeCount = Math.Min(count, int.MaxValue - baseAddress);
            for (int i = 0; i < safeCount; i++)
                _saves.Profile.StoreInteger(baseAddress + i, ReadIntCell(VmAddress.Global(baseAddress + i)));
        }
        return StepResult.Next;
    }
}
