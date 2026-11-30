using Ome.Engine.Hosting;
using Ome.Engine.Localization;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Text;

namespace Ome.Engine.Vm;

public sealed partial class VirtualMachine
{
    /// <summary>The message whose first run drew its presented sentence (localization spec §6.2), in the frame and
    /// script that run it, with the run that comes next. Its later runs, and the <c>end-text-line</c>s between them,
    /// draw nothing. It names the interpreter's frames, so it stays here; the presenter is the text native's.</summary>
    private sealed record PresentedMessage(ExecFrame Frame, Script Script, TextMessage Message, int NextRun)
    {
        public bool Holds(ExecFrame frame, Script script)
            => ReferenceEquals(frame, Frame) && ReferenceEquals(script, Script);
    }

    /// <summary>The presented form of a string the instruction at <paramref name="ins"/> draws from
    /// <paramref name="operand"/>, with the operand's origin (§5.2). Site entries bind to the running script's own
    /// offsets: the text loader keeps them only for scripts no mod patches (§6.1).</summary>
    private PresentedText? Present(string text, Instruction ins, Operand operand, bool logMiss = true)
        => _text.Presents ? _text.Present(text, new TextSite(_cur.Script.Name, ins.Offset), OriginOf(operand), logMiss) : null;

    /// <summary>
    /// What one show-text run draws (spec §6.2), and what was looked up for it (<paramref name="lookup"/>, which
    /// history keeps, §8). A run that starts a message of several runs resolves the whole message, its runs' texts
    /// joined: on an entry, it draws the presented sentence and the message's later runs draw nothing
    /// (<paramref name="hidden"/>); on a miss, each run resolves on its own and only the message is logged. A single run
    /// resolves with its operand's origin.
    /// </summary>
    private PresentedText? PresentRun(int pc, Instruction ins, Operand operand, string text, out bool hidden,
                                      out TextLookup? lookup)
    {
        hidden = false;
        lookup = null;
        if (!_text.Presents)
        {
            _scene.PresentedMessage = null;
            return null;
        }
        if (_scene.PresentedMessage is { } active && active.Holds(_cur, _cur.Script)
            && active.Message.Runs[active.NextRun].InstructionIndex == pc)
        {
            _scene.PresentedMessage = active.NextRun + 1 < active.Message.Runs.Count
                ? active with { NextRun = active.NextRun + 1 }
                : null;
            hidden = true;
            return null;
        }
        _scene.PresentedMessage = null;
        var site = new TextSite(_cur.Script.Name, ins.Offset);
        TextMessage? message = null;
        int run = -1;
        if (_text.TryGetMessageRun(_cur.Script, pc, out TextMessage found, out int index) && found.Runs.Count > 1)
            (message, run) = (found, index);
        bool inMessage = message != null;
        if (message != null && run == 0)
        {
            // Nothing executes between a message's runs, so every operand reads now as it will when its run executes.
            string key = string.Concat(message.Runs.Select(part => ReadStr(part.Text)));
            if (_text.Present(key, site) is { Entry: not null } sentence)
            {
                _scene.PresentedMessage = new PresentedMessage(_cur, _cur.Script, message, 1);
                lookup = new TextLookup(key, site, null);
                return sentence;
            }
        }
        lookup = new TextLookup(text, site, OriginOf(operand));
        return _text.Present(text, site, lookup.Value.Origin, logMiss: !inMessage);
    }

    /// <summary>Whether the <c>end-text-line</c> at <paramref name="pc"/> lies inside a presented message, which
    /// draws its own line breaks (§6.2).</summary>
    private bool InsidePresentedMessage(int pc)
        => _scene.PresentedMessage is { } active && active.Holds(_cur, _cur.Script)
           && pc > active.Message.Runs[active.NextRun - 1].InstructionIndex
           && pc < active.Message.Runs[active.NextRun].InstructionIndex;

    /// <summary>One show-text run (op 0x6e's string, or op 0x196's base text with its ruby). False when the
    /// runaway-line guard halted the VM.</summary>
    private bool ShowTextRun(Instruction ins, int pc, Operand[] a, Operand o, string? ruby)
    {
        int off = o.Type == T_STR ? (int)o.Value : ins.Offset;
        string text = ReadStr(o);
        // Inline strings identify one authored line, so repeated emission is a useful
        // runaway-loop guard. Dynamic string operands identify a reusable renderer site:
        // Kamidori SC2310@0x57b7 legitimately publishes every speaker name through the
        // same local-string-pointer instruction. MaxSteps remains the guard for dynamic
        // script loops.
        if (o.Type == T_STR)
        {
            _cur.EmitSeen.TryGetValue(off, out var c); c++; _cur.EmitSeen[off] = c;
            if (c > _o.EmitCap)
            {
                HaltReason = $"LOOP:line@0x{off:x}×{c}";
                return false;
            }
        }
        int layoutSlot = a.Length > 0 ? (int)Read(a[0]) : 0;
        string[] scriptStack;
        scriptStack = _activeFrameNames.ToArray();
        // Presented text carries no ruby: the catalog drops it, as the translators did (§18).
        PresentedText? presented = PresentRun(pc, ins, o, text, out bool hidden, out TextLookup? lookup);
        // The run draws from the presented cursor; its source layout pass starts at the source cursor (§8).
        AdvTextHistory history = _text.History;
        var liveRun = new AdvLiveTextRun(
            off, history.GetDrawSnapshot(layoutSlot), _text.Style, text, scriptStack)
        {
            Ruby = string.IsNullOrEmpty(ruby) || presented != null || hidden ? null : ruby,
            SourceRuby = string.IsNullOrEmpty(ruby) ? null : ruby,
            SourceCursor = history.SourceCursorApart(layoutSlot),
            ArmsGlyphTimer = ruby == null || _rules.Text.FuriganaArmsGlyphTimer,
            Presented = presented,
        };
        // A presented message's lookup span stays open until its last run.
        if (hidden)
        {
            _text.ShowHiddenRun(liveRun, layoutSlot, _cur.Script.Name, endsLookupSpan: _scene.PresentedMessage == null);
            return true;
        }
        // In AGE 4.48I's text batch (op 0x304) the run is only appended: op 0x305 reveals the batch.
        if (_text.TextBatchOpen)
        {
            _text.ShowRun(Gfx, liveRun, layoutSlot, _cur.Script.Name, lookup,
                          endsLookupSpan: _scene.PresentedMessage == null);
            return true;
        }
        StartRevealService();
        _text.ShowRun(Gfx, liveRun, layoutSlot, _cur.Script.Name, lookup, endsLookupSpan: _scene.PresentedMessage == null);
        if (_text.IsRevealing) _waits.WaitForTextReveal(Gfx, _text);
        return true;
    }

    // A reveal runs (run-state 0x20000000) unless fast-forward or a finished-until-wait page publishes at once. Its tick
    // tests a held action 6 before it polls the latch.
    private void StartRevealService()
    {
        bool reveals = _text.MessageGlyphDelayMilliseconds > 0 && !AdvFastForwardActive
                       && !_text.TextRevealsFinishedUntilWait;
        if (reveals) _skip.ServiceRevealStart(InputBindings);
        OfferHeldTriggersToReveal();
    }

    // 0x304: begin a text batch (AGE 4.48I's op_0x304_begin_text_batch@0x419d60): until op 0x305, ops 0x6e and 0x196
    // append their runs and publish nothing.
    private StepResult OpBeginAdvTextBatch(Instruction ins, int pc)
    {
        _text.BeginTextBatch();
        return StepResult.Next;
    }

    // 0x305: end the batch (op_0x305_end_text_batch@0x41ab70). With a run appended it tests message:ReadTextSkip as op
    // 0x6e does, then reveals the batch's glyphs as one run, which the reveal wait services.
    private StepResult OpEndAdvTextBatch(Instruction ins, int pc)
    {
        if (!_text.TextBatchAppended)
        {
            _text.EndTextBatch(Gfx);
            return StepResult.Next;
        }
        ApplyReadTextSkip();
        StartRevealService();
        _text.EndTextBatch(Gfx);
        if (_text.IsRevealing) _waits.WaitForTextReveal(Gfx, _text);
        return StepResult.Next;
    }

    // 0x303 (layout, mode, x): the layout's row alignment (AGE 4.48I's op_0x303_set_layout_row_alignment@0x4262b0 over
    // adv_text_layout_set_row_alignment@0x4552a0): mode 1 centres each row at x, 2 puts its right edge there, 0 leaves
    // it. The publishers move each glyph by its row's offset as they bind it. Layout 0 is the current one.
    private StepResult OpSetAdvTextRowAlignment(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        _text.History.SetRowAlignment((int)Read(a[0]), unchecked((int)Read(a[1])), unchecked((int)Read(a[2])));
        return StepResult.Next;
    }

    private StepResult OpShowText(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        // AGE 4.48I's op 0x6e tests no ReadTextSkip in a batch: op 0x305 does.
        if (!_text.TextBatchOpen) ApplyReadTextSkip();
        foreach (var o in a)
        {
            if (!IsStr(o)) continue;
            if (!ShowTextRun(ins, pc, a, o, ruby: null)) return StepResult.Halt;
        }
        return StepResult.Next;
    }

    // 0x196 (layout slot, base text, ruby)
    private StepResult OpDisplayFurigana(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        // op_0x196_handler@0x41f2a0 builds the base text like show-text with the ruby as the builder's third
        // argument. Unlike op 0x6e it does not re-read message:ReadTextSkip; whether it re-arms the glyph timer
        // is the build's rule (TextRules.FuriganaArmsGlyphTimer).
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        if (!ShowTextRun(ins, pc, a, a[1], ReadStr(a[2]))) return StepResult.Halt;
        return StepResult.Next;
    }

    // 0x70: configure layout and begin a logical retained group
    private StepResult OpDefineAdvTextLayout(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        _text.History.DefineLayout((int)Read(a[0]), (int)Read(a[1]), (int)Read(a[2]),
                                   (int)Read(a[3]), (int)Read(a[4]));
        // adv_text_layout_define@0x4550e0 (DrawMode 1) creates the layout's blank surface at slot layout+0x14, at the
        // layout's size, again on each define; the text native draws into it.
        AdvTextLayoutSnapshot layout = _text.History.GetLayoutSnapshot((int)Read(a[0]));
        _graphics.CreateSurface(layout.Slot + 0x14, layout.Width, layout.Height);
        return StepResult.Next;
    }

    // 0x71: reset layout and begin the next logical retained group
    private StepResult OpResetAdvTextLayout(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        int requestedSlot = (int)Read(a[0]);
        _text.History.ResetLayout(requestedSlot);
        var layout = _text.History.GetLayoutSnapshot(requestedSlot);
        AdvTextLayoutPresentationBinding binding =
            _text.History.GetLayoutObjectBinding(layout.Slot);
        if (binding.FirstObjectHandle >= 0 && binding.ObjectCapacity > 0)
            Gfx.EraseRange(binding.FirstObjectHandle, binding.ObjectCapacity);
        _text.SetAdvTextCursor(layout.Slot, layout.CursorX, layout.CursorY);
        _text.ResetRenderedAdvTextLayout(Gfx, binding);
        _cur.ReadMessageOffset = ins.Offset;
        Gfx.SnapshotSurfaceRecords();   // native page snapshot that numbered saves write
        _saves.Profile.ReadText.CommitPending();
        ApplyReadTextSkip();
        // AGE 4.48I's op 0x71 clears ctx+0x77968, which ends a wheel advance's fast-forward.
        _skip.EndWheelFastForward();
        return StepResult.Next;
    }

    // 0x79: configure cursor restored by a later 0x71
    private StepResult OpSetAdvTextResetCursor(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        _text.History.SetResetCursor((int)Read(a[0]), (int)Read(a[1]), (int)Read(a[2]));
        return StepResult.Next;
    }

    // 0x7a (layout slot, x, y); slot 0 means current natively
    private StepResult OpSetAdvTextCursor(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        _text.History.SetCursor((int)Read(a[0]), (int)Read(a[1]), (int)Read(a[2]));
        _text.SetAdvTextCursor((int)Read(a[0]), (int)Read(a[1]), (int)Read(a[2])); return StepResult.Next;
    }

    // 0x1c1: layout-local right/bottom overflow boundaries
    private StepResult OpSetAdvTextBounds(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        _text.History.SetBounds((int)Read(a[0]), (int)Read(a[1]), (int)Read(a[2]));
        return StepResult.Next;
    }

    // 0x73: per-layout animated input-wait marker
    private StepResult OpConfigureAdvWaitIndicator(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        if (DrawSurfaceSlotRefused(ins, Read(a[3])) is { } surfaceRefused) return surfaceRefused;
        _text.ConfigureAdvWaitIndicator(new AdvWaitIndicatorConfig(
            (int)Read(a[0]), (int)Read(a[1]), (int)Read(a[2]), (int)Read(a[3]),
            (int)Read(a[4]), (int)Read(a[5]), (int)Read(a[6]), (int)Read(a[7]),
            (int)Read(a[8]), Read(a[9])));
        return StepResult.Next;
    }

    // 0x2bc: grid-atlas form with separate column/frame counts
    private StepResult OpConfigureAdvWaitIndicatorGrid(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        if (DrawSurfaceSlotRefused(ins, Read(a[3])) is { } surfaceRefused) return surfaceRefused;
        _text.ConfigureAdvWaitIndicator(new AdvWaitIndicatorConfig(
            (int)Read(a[0]), (int)Read(a[1]), (int)Read(a[2]), (int)Read(a[3]),
            (int)Read(a[4]), (int)Read(a[5]), (int)Read(a[6]), (int)Read(a[7]),
            (int)Read(a[8]), (int)Read(a[9]), Read(a[10])));
        return StepResult.Next;
    }

    // 0x1ce: explicit marker service start/stop
    private StepResult OpSetAdvWaitIndicatorEnabled(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.SetAdvWaitIndicatorEnabled(Read(a[0]) != 0, Gfx);
        return StepResult.Next;
    }

    // 0x1b1: marker origin optionally follows the final glyph
    private StepResult OpSetAdvWaitIndicatorFollowLastGlyph(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.SetAdvWaitIndicatorFollowLastGlyph(Read(a[0]) != 0);
        return StepResult.Next;
    }

    // 0x20a: publish layout and current marker frame if active
    private StepResult OpPublishAdvTextLayout(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        int requestedSlot = (int)Read(a[0]);
        AdvTextLayoutPresentationBinding binding =
            _text.History.GetPresentationBinding(requestedSlot);
        _text.PublishAdvTextLayout(Gfx, binding);
        return StepResult.Next;
    }

    // 0x204 (surface slot, x, y, string)
    private StepResult OpDrawString(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (DrawSurfaceSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        int surface = (int)Read(a[0]), x = (int)Read(a[1]), y = (int)Read(a[2]);
        string text = ReadStr(a[3]);
        _text.DrawStringToSurface(surface, x, y, text, _text.Style, Present(text, ins, a[3]));
        return StepResult.Next;
    }

    // 0x221 (surface slot, x, y, string): the string down a column of the surface in the vertical font
    // (op_0x221_draw_vertical_text_to_surface@0x4237b0 in 4.48I, the same since 4.33G; docs/engine-re.md, "Vertical
    // strings").
    private StepResult OpDrawVerticalString(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (DrawSurfaceSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        int surface = (int)Read(a[0]), x = (int)Read(a[1]), y = (int)Read(a[2]);
        string text = ReadStr(a[3]);
        _text.DrawVerticalStringToSurface(surface, x, y, text, _text.Style, Present(text, ins, a[3]));
        return StepResult.Next;
    }

    // 0x89 (surface slot, x, y, string): the string drawn as the ADV glyph builders draw (text_draw_string_adv_route,
    // 4.24J 0x44fd70, 4.24N 0x450840). With AntiFont on it is op 0x204's draw; with it off, text_draw_string_primary_or_ruby
    // starts a string of render mode 1 to 3 at the effect offsets. It has no surface test of its own: its rasterizers
    // size the slot first, so an empty slot draws nothing and one outside 0..999 draws nothing with op 0x208's trace. Its
    // redirect of surface 0 to 30 needs flags of the draw-mode-0 backend that DrawMode 1 leaves 0, so the port has none
    // (docs/engine-re.md, "Op 0x89, a string drawn as the ADV text is").
    private StepResult OpDrawAdvString(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long slot = Read(a[0]);
        string text = ReadStr(a[3]);
        if (text.Length == 0) return StepResult.Next;
        if (TextureSizeRefuses(slot))
        {
            _waits.ReportWarning($"{At(ins)}: surface slot {slot} is outside 0..999; nothing is drawn, as AGE draws "
                                 + $"nothing with the trace 「{TextureSizeTrace(slot)}」");
            return StepResult.Next;
        }
        if (!_graphics.TryGetSurfaceSize((int)slot, out var size) || size.W <= 0 || size.H <= 0) return StepResult.Next;
        int x = (int)Read(a[1]), y = (int)Read(a[2]);
        AdvTextStyle style = _text.Style;
        if (!_text.TextAntialias && style.RenderMode != 0)
        {
            x = unchecked(x + style.EffectOffsetX);
            y = unchecked(y + style.EffectOffsetY);
        }
        _text.DrawStringToSurface((int)slot, x, y, text, style, Present(text, ins, a[3]));
        return StepResult.Next;
    }

    // 0x205 (surface slot, x, y, value, field width, flags)
    private StepResult OpDrawFormattedInteger(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (DrawSurfaceSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        int x = (int)Read(a[1]);
        string text = FormatIntegerForSurface(
            ref x, unchecked((int)Read(a[3])), (int)Read(a[4]), (int)Read(a[5]));
        _text.DrawStringToSurface((int)Read(a[0]), x, (int)Read(a[2]), text, _text.Style);
        return StepResult.Next;
    }

    private StepResult OpSetFontSize(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.Style = _text.Style with { PrimaryFontSize = (int)Read(a[0]) }; return StepResult.Next;
    }

    private StepResult OpSetRubyFontSize(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.Style = _text.Style with { RubyFontSize = (int)Read(a[0]) }; return StepResult.Next;
    }

    private StepResult OpSetTextLineSpacing(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.Style = _text.Style with { LineSpacing = (int)Read(a[0]) }; return StepResult.Next;
    }

    private StepResult OpSetFontBold(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.Style = _text.Style with { Bold = Read(a[0]) != 0 }; return StepResult.Next;
    }

    private StepResult OpSetTextColor(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.Style = _text.Style with { TextColor = Read(a[0]) }; return StepResult.Next;
    }

    private StepResult OpSetTextEffectColor(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.Style = _text.Style with { EffectColor = Read(a[0]) }; return StepResult.Next;
    }

    private StepResult OpSetTextRenderMode(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.Style = _text.Style with { RenderMode = (int)Read(a[0]) }; return StepResult.Next;
    }

    private StepResult OpSetTextAspectMode(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.Style = _text.Style with { AspectMode = (int)Read(a[0]) }; return StepResult.Next;
    }

    private StepResult OpGetFontFamilyCount(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        Write(a[0], _text.FontFamilyCount); return StepResult.Next;
    }

    private StepResult OpGetFontFamilyName(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        WriteStr(a[0], _text.GetFontFamilyName(unchecked((int)Read(a[1])))); return StepResult.Next;
    }

    private StepResult OpFindFontFamilyIndex(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        Write(a[0], _text.FindFontFamilyIndex(ReadStr(a[1]))); return StepResult.Next;
    }

    private StepResult OpSetTextEffectOffset(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.Style = _text.Style with
        {
            EffectOffsetX = (int)Read(a[0]),
            EffectOffsetY = (int)Read(a[1])
        };
        return StepResult.Next;
    }

    // 0x198; slot 0 selects the current layout
    private StepResult OpSetAdvTextLayoutOrigin(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        int x = (int)Read(a[1]), y = (int)Read(a[2]);
        _text.MoveAdvWaitIndicatorOrigin(_text.History.SetLayoutOrigin((int)Read(a[0]), x, y), x, y);
        return StepResult.Next;
    }

    // 0x7f
    private StepResult OpGetMessageGlyphDelay(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        Write(a[0], _text.MessageGlyphDelayMilliseconds); return StepResult.Next;
    }

    // 0x1b5
    private StepResult OpSetMessageGlyphDelay(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.SetMessageGlyphDelayMilliseconds((int)Read(a[0]));
        return StepResult.Next;
    }

    // 0x74 (milliseconds): the glyph delay, without the setting op 0x1b5 also writes
    private StepResult OpSetGlyphDelay(Instruction ins, int pc)
    {
        _text.SetMessageGlyphDelayOnly(unchecked((int)Read(ins.ArgArray[0])));
        return StepResult.Next;
    }

    // 0x2ee (percent): MessageFade and its setting (AGE 4.43B)
    private StepResult OpSetMessageFade(Instruction ins, int pc)
    {
        _text.SetMessageFade(unchecked((int)Read(ins.ArgArray[0])));
        return StepResult.Next;
    }

    // 0x260 (left)(right)(top)(bottom): the glyph paddings (AGE 4.43B)
    private StepResult OpSetGlyphPaddings(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.SetGlyphPaddings(unchecked((int)Read(a[0])), unchecked((int)Read(a[1])), unchecked((int)Read(a[2])),
                               unchecked((int)Read(a[3])));
        return StepResult.Next;
    }

    // 0x261 (flags): bit 0 turns the paddings on (AGE 4.43B)
    private StepResult OpSetGlyphPaddingFlags(Instruction ins, int pc)
    {
        _text.SetGlyphPaddingFlags(unchecked((int)Read(ins.ArgArray[0])));
        return StepResult.Next;
    }

    // 0x25c (layout)(x offset)(y offset)(surface)(source x)(source y)(width)(height): a layout's line images (AGE
    // 4.43B). Layout 0 is the current one; native indexes the window table unchecked.
    private StepResult OpSetTextLineImages(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        _text.History.SetLineImages((int)Read(a[0]), unchecked((int)Read(a[1])), unchecked((int)Read(a[2])),
                                    unchecked((int)Read(a[3])), unchecked((int)Read(a[4])), unchecked((int)Read(a[5])),
                                    unchecked((int)Read(a[6])), unchecked((int)Read(a[7])));
        return StepResult.Next;
    }

    // 0x25d (layout)(first handle)(count): the line images' handles. The op indexes the window table itself (layout 0 is
    // layout object 0) and skips a window that was never allocated, which every slot of the table is.
    private StepResult OpSetTextLineImageHandles(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        _text.History.SetLineImageHandles((int)Read(a[0]), unchecked((int)Read(a[1])), unchecked((int)Read(a[2])));
        return StepResult.Next;
    }

    // 0x25e (layout)(delay)(duration)(alpha)(rgb): the line images' colour animation
    private StepResult OpSetTextLineImagesFade(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        _text.History.SetLineImageFade((int)Read(a[0]), unchecked((int)Read(a[1])), unchecked((int)Read(a[2])),
                                       PackedCappedColor(Read(a[3]), Read(a[4])));
        return StepResult.Next;
    }

    // 0x25f (layout)(blend)(alpha)(rgb): the line images' blend mode and colour
    private StepResult OpSetTextLineImagesColor(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        _text.History.SetLineImageColor((int)Read(a[0]), unchecked((int)Read(a[1])),
                                        PackedCappedColor(Read(a[2]), Read(a[3])));
        return StepResult.Next;
    }

    /// <summary>An alpha and an RGB as ops 0x25e, 0x25f and 0x33f pack them: the alpha capped at 0xff (a negative one is
    /// not raised), its low byte over the RGB's three.</summary>
    private static uint PackedCappedColor(long alpha, long rgb)
    {
        int capped = unchecked((int)alpha) > 0xff ? 0xff : unchecked((int)alpha);
        return unchecked((uint)(capped << 24) | ((uint)rgb & 0xffffffu));
    }

    private StepResult OpEndTextLine(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        // The line break moves the layout's cursors; the wait indicator can follow the presented one.
        // Inside a presented message only the source cursor moves: the sentence draws its own breaks (§6.2).
        bool insideMessage = InsidePresentedMessage(pc);
        _text.History.EndLine((int)Read(a[0]), _text.Style, moveDrawCursor: !insideMessage);
        _text.LineEnded((int)Read(a[0]), drawnRow: !insideMessage);
        if (insideMessage) return StepResult.Next;
        var layout = _text.History.GetDrawSnapshot((int)Read(a[0]));
        _text.SetAdvTextCursor(layout.Slot, layout.CursorX, layout.CursorY);
        return StepResult.Next;
    }

    private StepResult OpSetFont(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _text.Style = _text.Style with { FontFace = ReadStr(a[0]) }; return StepResult.Next;
    }

    // 0x300 (layout, a, b): AGE 4.48I's op_0x300_set_layout_pair@0x4261b0 writes ctx+0x778f0[layout] = (its bit 0x10000)
    // | a and ctx+0x77918[layout] = b, unchecked, which nothing in the build reads and op 0x9's reset zeroes; 珊海王の円環's
    // CONFIG passes (9, 1, 1000) before its sample text and (9, 0, 0) as it leaves. The two arrays have ten entries,
    // so the port halts past layout 9 as for the layout ops (LayoutSlotRefused); it reads the other operands and keeps
    // nothing.
    private StepResult OpStoreLayoutPair(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        _ = Read(a[1]);
        _ = Read(a[2]);
        return StepResult.Next;
    }

    // 0x301 (layout): AGE 4.48I's op_0x301_clear_layout_glyphs@0x426210 zeroes ctx+0x77940[layout], which nothing reads,
    // and rewinds the layout's publication (TextManager.RewindPublishedAdvTextLayout), both unchecked: the port halts
    // past layout 9 (LayoutSlotRefused).
    private StepResult OpRewindAdvTextLayout(Instruction ins, int pc)
    {
        if (LayoutSlotRefused(ins, Read(ins.ArgArray[0])) is { } refused) return refused;
        _text.RewindPublishedAdvTextLayout(Gfx, unchecked((int)Read(ins.ArgArray[0])));
        return StepResult.Next;
    }

    // 0x2fe (face): the ruby font's face (AGE 4.48I's op_0x2fe_set_ruby_font_face@0x432050, text_set_ruby_font_face
    // @0x431b50), as op 0x1a5 sets the primary one. Native traces a face its font list does not have, unless it is
    // "AGE Extend", and uses it all the same; the port's raster backend resolves the face as it resolves op 0x1a5's.
    private StepResult OpSetRubyFont(Instruction ins, int pc)
    {
        _text.Style = _text.Style with { RubyFontFace = ReadStr(ins.ArgArray[0]) };
        return StepResult.Next;
    }

    private StepResult OpComment(Instruction ins, int pc)
    {
        return StepResult.Next;
    }

    // 0x13a: (style)(surface)(atlas x/y)(digit w/h)
    /// <summary>
    /// Native's ten ADV text layouts (text_manager+0x414, adv_text_layouts_allocate@0x44f6d0). No op tests a layout
    /// slot: slot 0 selects the current layout, and every other slot indexes the table (docs/engine-re.md, "Indices
    /// outside their tables"). The wait-indicator workers read (`0x72`) or write ten dwords (`0x73`, `0x2bc`)
    /// through `layout[slot]`, and `0x80` stores any value as the current layout, so the port halts past 9 where
    /// native would touch memory through a wild layout pointer.
    /// </summary>
    private StepResult? LayoutSlotRefused(Instruction ins, long slot)
        => IndexRefused(ins, "layout slot", slot, AdvTextHistory.LayoutCount, IndexTest.Unchecked);

    /// <summary>Ops 0x13a, 0x2da and 0x23b test a glyph style below 11, unsigned, and trace CGNumber's argument error
    /// for the rest (op_0x13a_register_numeric_glyph_style@0x421ab0). The ten styles are followed by the return-stack
    /// table, which style 10 reads and writes.</summary>
    private StepResult? GlyphStyleRefused(Instruction ins, int styleIndex)
        => IndexRefused(ins, "glyph style", styleIndex, GfxState.NumericGlyphStyleCount,
                        IndexTest.Traced(BadArgumentTrace("CGNumber"), 11));

    private StepResult OpRegisterNumericGlyphStyle(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int styleIndex = unchecked((int)Read(a[0]));
        if (GlyphStyleRefused(ins, styleIndex) is { } refused) return refused;
        Gfx.RegisterNumericGlyphStyle(styleIndex, unchecked((int)Read(a[1])),
            unchecked((int)Read(a[2])), unchecked((int)Read(a[3])),
            unchecked((int)Read(a[4])), unchecked((int)Read(a[5])));
        return StepResult.Next;
    }

    private StepResult OpRegisterExtendedNumericGlyphStyle(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int styleIndex = unchecked((int)Read(a[0]));
        if (GlyphStyleRefused(ins, styleIndex) is { } refused) return refused;
        Gfx.RegisterNumericGlyphStyle(styleIndex, unchecked((int)Read(a[1])),
            unchecked((int)Read(a[2])), unchecked((int)Read(a[3])),
            unchecked((int)Read(a[4])), unchecked((int)Read(a[5])),
            unchecked((int)Read(a[6])), unchecked((int)Read(a[7])));
        return StepResult.Next;
    }

    // 0x23b: retained decimal glyph draw
    private StepResult OpDrawDecimalGlyphs(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int styleIndex = unchecked((int)Read(a[1]));
        if (GlyphStyleRefused(ins, styleIndex) is { } refused) return refused;
        // An unregistered style gets the same trace, before anything is erased.
        if (!Gfx.DrawDecimalGlyphs(Read(a[0]), styleIndex, unchecked((int)Read(a[2])),
                unchecked((int)Read(a[3])), unchecked((int)Read(a[4])),
                unchecked((int)Read(a[5])), unchecked((int)Read(a[6]))))
            _waits.ReportWarning($"{At(ins)}: glyph style {styleIndex} is not registered; skipped, as AGE skips it "
                                 + $"with the trace 「{BadArgumentTrace("CGNumber")}」");
        return StepResult.Next;
    }

    // 0x212 (layout)(retained handle)
    private StepResult OpSetAdvWaitIndicatorHandle(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        int requestedSlot = (int)Read(a[0]);
        // Ops 0x212 and 0x213 index the layout table themselves: slot 0 is layout object 0, not the current layout.
        _text.History.SetWaitIndicatorObjectHandle(requestedSlot, Read(a[1]));
        AdvTextLayoutSnapshot layout =
            _text.History.GetLayoutObjectSnapshot(requestedSlot);
        _text.BindAdvWaitIndicator(
            _text.History.GetLayoutObjectBinding(layout.Slot),
            layout);
        return StepResult.Next;
    }

    // 0x213 (layout)(first handle)(count)
    private StepResult OpSetAdvTextObjectRange(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        if (LayoutSlotRefused(ins, Read(a[0])) is { } refused) return refused;
        _text.History.SetTextObjectRange((int)Read(a[0]), Read(a[1]), Read(a[2]));
        return StepResult.Next;
    }
}
