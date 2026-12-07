using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Sys4;

namespace Ome.Engine.Vm;

public sealed partial class VirtualMachine
{
    // Under DRAWMODE=1 (every game), screen_transition_begin@0x439da0 creates scratch surface 0x20 for the black and
    // white fades (modes 0-3), whose tick releases it as the fade ends, and for modes 5-7 and 9, which keep it; the
    // create sets that record's created flag. The crossfade (mode 4) and the strip reveals 0x27/0x28 composite their
    // surfaces directly. screen_transition_finalize@0x4399c0, the fast-forward path, creates and fills 0x20 only for a
    // negative surface, the black or white endpoint, and keeps it (docs/engine-re.md, "Legacy transitions and scratch
    // surface 0x20").
    private void FinishOnColourIfNegative(long surface)
    {
        if (surface < 0) _graphics.FinishTransitionOnColour(0);
    }

    // 0x223: target surface crossfade over two object ranges
    private StepResult OpQueueSurfaceAlphaTransition(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (SurfaceSlotRefused(ins, Read(a[1])) is { } refused) return refused;
        _graphics.PrepareTransitionTarget((int)Read(a[1]));   // gfx_queue_surface_alpha_transition
        Gfx.QueueSurfaceAlphaTransition(Read(a[0]), (int)Read(a[1]), Read(a[2]), (int)Read(a[3]),
            Read(a[4]), (int)Read(a[5]), Read(a[6]), Read(a[7])); return StepResult.Next;
    }

    // 0x24f: type-2 two-range wipe/strip command
    private StepResult OpQueuePatternedSurfaceTransition(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (SurfaceSlotRefused(ins, Read(a[1])) is { } refused) return refused;
        _graphics.PrepareTransitionTarget((int)Read(a[1]));   // gfx_queue_patterned_surface_transition
        Gfx.QueuePatternedSurfaceTransition(
            Read(a[0]), (int)Read(a[1]), Read(a[2]), (int)Read(a[3]),
            Read(a[4]), (int)Read(a[5]), (int)Read(a[6]), (int)Read(a[7]),
            Read(a[8]), Read(a[9]));
        return StepResult.Next;
    }

    private StepResult OpQueueDirectionalBlurRangeTransition(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        Gfx.QueueDirectionalBlurRangeTransition(
            Read(a[0]), (int)Read(a[1]), Read(a[2]), (int)Read(a[3]),
            Read(a[4]), Read(a[5]), Read(a[6]), Read(a[7]), Read(a[8]), Read(a[9]));
        return StepResult.Next;
    }

    private StepResult OpQueueRadialBlurRangeTransition(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        Gfx.QueueRadialBlurRangeTransition(
            Read(a[0]), (int)Read(a[1]), Read(a[2]), (int)Read(a[3]),
            Read(a[4]), Read(a[5]), Read(a[6]),
            Read(a[7]), Read(a[8]), Read(a[9]), Read(a[10]), Read(a[11]));
        return StepResult.Next;
    }

    // 0x20c: read/message-skip path snaps a queued transition to its endpoint
    private StepResult OpPresentFrame(Instruction ins, int pc)
    {
        _waits.PresentFrame(Gfx); return StepResult.Next;
    }

    // 0x21: blocking black -> captured full-frame surface
    private StepResult OpFadeSurfaceInFromBlack(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        // Under fast-forward the handler finishes on the surface, where a negative slot is the black endpoint.
        if ((AdvFastForwardActive ? FinishedTransitionSurfaceRefused(ins, Read(a[0]))
                                  : TransitionSurfaceSlotRefused(ins, Read(a[0]))) is { } refused) return refused;
        // Begin (mode 0) fills 0x20 with black and the fade's end releases it; under fast-forward the handler
        // finalizes on the surface instead.
        if (AdvFastForwardActive) FinishOnColourIfNegative(Read(a[0]));
        else _graphics.UseFadeScratch((int)Read(a[0]));
        FlushActionTriggersUnlessFastForward();   // input_flush_action_triggers as the fade starts
        _waits.FadeSurfaceWithBlack(
            Gfx, (int)Read(a[0]), Read(a[1]), SurfaceBlackFadeDirection.FromBlack,
            AdvFastForwardActive);
        return StepResult.Next;
    }

    // 0x22: blocking captured full-frame surface -> black
    private StepResult OpFadeSurfaceOutToBlack(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        // Under fast-forward the handler finishes on black (finalize(-1)) and never reads the slot.
        if (!AdvFastForwardActive && TransitionSurfaceSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        // Begin (mode 1) fills 0x20 and the fade's end releases it; under fast-forward finalize(-1, 0) fills it black.
        if (AdvFastForwardActive) _graphics.FinishTransitionOnColour(0);
        else _graphics.UseFadeScratch((int)Read(a[0]));
        FlushActionTriggersUnlessFastForward();   // input_flush_action_triggers as the fade starts
        _waits.FadeSurfaceWithBlack(
            Gfx, (int)Read(a[0]), Read(a[1]), SurfaceBlackFadeDirection.ToBlack,
            AdvFastForwardActive);
        return StepResult.Next;
    }

    // 0x24: blocking captured full-frame surface -> white
    private StepResult OpFadeSurfaceOutToWhite(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        // Under fast-forward the handler finishes on white (finalize(-1)) and never reads the slot.
        if (!AdvFastForwardActive && TransitionSurfaceSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        // Begin (mode 3) fills 0x20 and the fade's end releases it; under fast-forward finalize(-1, 0xffffff) fills it
        // white.
        if (AdvFastForwardActive) _graphics.FinishTransitionOnColour(0xffffff);
        else _graphics.UseFadeScratch((int)Read(a[0]));
        FlushActionTriggersUnlessFastForward();   // input_flush_action_triggers as the fade starts
        _waits.FadeSurfaceToWhite(
            Gfx, (int)Read(a[0]), Read(a[1]),
            AdvFastForwardActive);
        return StepResult.Next;
    }

    // 0x25: legacy full-frame surface alpha transition
    private StepResult OpCrossfadeSurfaces(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        // Under fast-forward the handler finishes on the target alone, where a negative slot is the black endpoint;
        // otherwise mode 4 draws both.
        if (AdvFastForwardActive)
        {
            if (FinishedTransitionSurfaceRefused(ins, Read(a[1])) is { } finishRefused) return finishRefused;
        }
        else if ((TransitionSurfaceSlotRefused(ins, Read(a[0])) ?? TransitionSurfaceSlotRefused(ins, Read(a[1])))
                 is { } refused)
            return refused;
        // Mode 4 never touches 0x20; under fast-forward the handler finalizes on the target.
        if (AdvFastForwardActive) FinishOnColourIfNegative(Read(a[1]));
        FlushActionTriggersUnlessFastForward();   // input_flush_action_triggers as the fade starts
        _waits.CrossfadeSurfaces(
            Gfx, (int)Read(a[0]), (int)Read(a[1]), Read(a[2]),
            AdvFastForwardActive);
        return StepResult.Next;
    }

    /// <summary>
    /// Ops 0x26, 0x27 and 0x28 (modes <paramref name="firstMode"/> + their type): native's tests in its order, before the
    /// surface is drawn. A type outside 0 to 4 is traced and skipped. With no divisions or under fast-forward the
    /// handler finishes on the surface at once. Otherwise <c>pattern_surface_transition_begin</c> sizes the surface
    /// (tracing a slot past 999) and then refuses a mode or a division count the screen does not take, with a trace
    /// and nothing started, so the surface is never drawn; when it begins, its tick draws the slot unchecked
    /// (docs/engine-re.md, "The 28 ops' native tests").
    /// </summary>
    private StepResult? PatternRevealRefused(Instruction ins, string command, int firstMode)
    {
        var a = ins.ArgArray;
        long type = Read(a[3]), slot = Read(a[0]), divisions = Read(a[2]);
        if (type is < 0 or > 4)
        {
            ReportSkipped(ins, "transition type", type, "0..4", $"関数：{command} エラー：Typeは0から1の間にしてください");
            return StepResult.Next;
        }
        if (AdvFastForwardActive || divisions <= 0) return FinishedTransitionSurfaceRefused(ins, slot);
        Sys4LogicalCanvas screen = _graphics.Canvas;
        if (LegacyScreenTransitionTiming.PatternBeginRefusal(
                screen.Width, screen.Height, (int)divisions, (SurfacePatternTransitionMode)(firstMode + (int)type))
            is { } refusal)
        {
            if (TextureSizeRefuses(slot))
                _waits.ReportWarning($"{At(ins)}: surface slot {slot} is outside 0..999; AGE traces 「"
                                     + $"{TextureSizeTrace(slot)}」 as it sizes the transition");
            _waits.ReportWarning($"{At(ins)}: {refusal.Reason}; skipped, as AGE skips it with the trace "
                                 + $"「{refusal.Trace}」");
            return StepResult.Next;
        }
        return TransitionSurfaceSlotRefused(ins, slot);
    }

    // Ops 0x26, 0x27 and 0x28 (surface)(interval ms)(divisions)(type): the same handler but for the trace's command
    // name and the mode their type 0 is.
    private StepResult RevealSurfaceWithPattern(Instruction ins, string command, int firstMode)
    {
        var a = ins.ArgArray;
        if (PatternRevealRefused(ins, command, firstMode) is { } refused) return refused;
        // pattern_surface_transition_begin/_tick draw the surface itself; with no divisions or under fast-forward,
        // the handler finalizes on the surface.
        bool finishesAtOnce = AdvFastForwardActive || Read(a[2]) <= 0;
        if (finishesAtOnce) FinishOnColourIfNegative(Read(a[0]));
        _waits.RevealSurfaceWithPattern(
            Gfx,
            new SurfacePatternTransitionRequest(
                (int)Read(a[0]), Read(a[1]), (int)Read(a[2]),
                (SurfacePatternTransitionMode)(firstMode + (int)Read(a[3]))),
            finishesAtOnce);
        return StepResult.Next;
    }

    // 0x26 (native ComEfWp): one wipe from an edge, types 0 to 3; type 4 is op 0x27's type 0
    private StepResult OpRevealSurfaceWiped(Instruction ins, int pc) => RevealSurfaceWithPattern(ins, "ComEfWp", 0);

    // 0x27 (native ComEfBl): equal strips that grow together, types 0 to 3; type 4 is op 0x28's type 0
    private StepResult OpRevealSurfaceStriped(Instruction ins, int pc) => RevealSurfaceWithPattern(ins, "ComEfBl", 4);

    // 0x28 (native ComEfBl2): the strips started one period apart, types 0 to 3; type 4 is a mode begin refuses
    private StepResult OpRevealSurfaceStaggeredStrips(Instruction ins, int pc)
        => RevealSurfaceWithPattern(ins, "ComEfBl2", 8);

    // 0x2b (native ComEfRB) (surface)(interval ms)(tile)(step)(style): the surface's tiles show over the frame, step of
    // them a timer period, in the order the game's generator gives (op_0x2b_handler@0x41da20,
    // screen_tile_transition_begin@0x445d70, screen_tile_transition_tick@0x447810). A style outside 0 to 4 is traced and
    // skipped, and under fast-forward the handler finishes on the surface at once. Otherwise begin refuses a tile or a
    // step of 0 and a tile that divides neither side of the screen, with a trace and nothing started; then it sizes the
    // surface, tracing a slot past 999, and copies it unchecked. A native with no screen (Graphics.Headless) has no tile
    // to show, and finishes on the surface at once.
    private StepResult OpRevealSurfaceInTiles(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long style = Read(a[4]);
        if (style is < 0 or > 4)
        {
            ReportSkipped(ins, "transition type", style, "0..4", "関数：ComEfRB エラー：Typeは0から4の間にしてください");
            return StepResult.Next;
        }
        long slot = Read(a[0]), interval = Read(a[1]);
        int tile = unchecked((int)Read(a[2])), step = unchecked((int)Read(a[3]));
        var request = new SurfaceTileTransitionRequest((int)slot, interval, tile, step, (int)style);
        if (AdvFastForwardActive)
        {
            // screen_transition_finalize(surface, 0): a negative slot is the black endpoint.
            if (FinishedTransitionSurfaceRefused(ins, slot) is { } finishRefused) return finishRefused;
            FinishOnColourIfNegative(slot);
            _waits.RevealSurfaceInTiles(Gfx, request, forceEndpoint: true);
            return StepResult.Next;
        }
        Sys4LogicalCanvas screen = _graphics.Canvas;
        if (LegacyTileReveal.BeginRefusal(screen.Width, screen.Height, tile, step, (int)style) is { } refusal)
        {
            _waits.ReportWarning($"{At(ins)}: {refusal.Reason}; skipped, as AGE skips it with the trace "
                                 + $"「{refusal.Trace}」");
            return StepResult.Next;
        }
        if (TextureSizeRefuses(slot))
            _waits.ReportWarning($"{At(ins)}: surface slot {slot} is outside 0..999; AGE traces 「"
                                 + $"{TextureSizeTrace(slot)}」 as it sizes the transition");
        if (TransitionSurfaceSlotRefused(ins, slot) is { } refused) return refused;
        bool noScreen = screen.Width <= 0 || screen.Height <= 0;
        if (!noScreen && TileTransitionHalts(ins, screen, tile, step, (int)style) is { } halted) return halted;
        _waits.RevealSurfaceInTiles(Gfx, request, forceEndpoint: noScreen);
        return StepResult.Next;
    }

    // What begin lets through and native cannot run once it has copied the surface: a negative tile, whose lane counts
    // it cannot allocate; a negative step, whose tick copies no tile, so the transition never ends; and a side with no
    // lane, which the tick divides by.
    private StepResult? TileTransitionHalts(Instruction ins, Sys4LogicalCanvas screen, int tile, int step, int style)
    {
        string? reason = tile < 0
            ? $"a tile of {tile}, whose grid AGE's begin cannot allocate"
            : step < 0
                ? $"a step of {step} tiles, where AGE's tick copies none and the transition never ends"
                : LegacyTileReveal.Lanes(screen.Width, screen.Height, tile, style) == 0
                    ? $"a tile of {tile} leaves no {(style is 2 or 3 ? "row" : "column")}, which AGE's tick divides by"
                    : null;
        if (reason == null) return null;
        HaltReason ??= $"tile-transition-unrunnable: {At(ins)}: {reason}";
        return StepResult.Halt;
    }

    // 0x36: the mosaic transition between two captured surfaces (screen_transition_begin mode 9)
    private StepResult OpMosaicTransitionSurfaces(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (AdvFastForwardActive)
        {
            // The handler finishes on the target alone, where a negative slot is the black endpoint.
            if (FinishedTransitionSurfaceRefused(ins, Read(a[1])) is { } finishRefused) return finishRefused;
            FinishOnColourIfNegative(Read(a[1]));
        }
        else
        {
            // Begin copies both surfaces (to 0x24 and 0x25, which its end creates again as start-up did) through
            // gfx_copy_surface_rect, which tests neither slot, and creates 0x20 blank, which stays.
            if ((TransitionSurfaceSlotRefused(ins, Read(a[0])) ?? TransitionSurfaceSlotRefused(ins, Read(a[1])))
                is { } refused)
                return refused;
            _graphics.BeginMosaicScratch((int)Read(a[0]));
        }
        FlushActionTriggersUnlessFastForward();   // input_flush_action_triggers as the mosaic starts
        _waits.MosaicSurfaces(Gfx, (int)Read(a[0]), (int)Read(a[1]), Read(a[2]), AdvFastForwardActive);
        return StepResult.Next;
    }

    // 0x21c: normal foreground-transition scheduler/resume boundary
    private StepResult OpMarkFrameYield(Instruction ins, int pc)
    {
        _waits.WaitForForegroundTransition(Gfx); return StepResult.Next;
    }

    // 0x224: clear queued graphics transition commands (manager +0x418)
    private StepResult OpClearGfxCommandQueue(Instruction ins, int pc)
    {
        Gfx.ClearTransitionCommands();
        return StepResult.Next;
    }

    // 0x222: publish pending retained changes in the selected range
    private StepResult OpPresentGfxObjectRange(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _waits.PresentObjectRange(Gfx, Read(a[0]), Read(a[1])); return StepResult.Next;
    }

    // 0x21b
    private StepResult OpSetTickPresentation(Instruction ins, int pc)
    {
        _scene.TickPresentationEnabled = Read(ins.ArgArray[0]) != 0;
        return StepResult.Next;
    }

    // 0x247
    private StepResult OpQueryTickPresentation(Instruction ins, int pc)
    {
        Write(ins.ArgArray[0], _scene.TickPresentationEnabled ? 1 : 0);
        return StepResult.Next;
    }
}
