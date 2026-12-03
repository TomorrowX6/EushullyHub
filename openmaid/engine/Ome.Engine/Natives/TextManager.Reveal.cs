using System;
using Ome.Engine.Hosting;
using Ome.Engine.Localization;
using Ome.Engine.Model;
using Ome.Engine.Text;

namespace Ome.Engine.Natives;

// Showing a run (ops 0x6e and 0x196) and its reveal (adv_text_reveal_service_tick@0x406fa0): the run is laid out, drawn
// and recorded in History, and its glyphs publish one tick at a time on the glyph timer, or at once under fast-forward,
// after a click, or when no delay is set. The input and waits native's reveal wait blocks the engine thread and calls
// ServiceReveal until it ends.
public sealed partial class TextManager
{
    // ctx+0x5f630, the reveal's glyph timer: op 0x6e arms it, op 0x196 keeps polling the previous arm.
    private readonly PeriodTimer _glyphTimer = new();

    /// <summary>The run being revealed: its presentation, its glyph range, the ticks that publish it and how many have
    /// passed.</summary>
    private sealed class RevealState
    {
        public required RetainedAdvTextLayoutPresentation Presentation;
        public int FirstGlyphIndex;
        public int GlyphCount;
        public int TickCount;
        public int Ticks;
    }

    /// <summary>AGE 4.48I's text batch (ctx+0x7796c): whether a run was appended since op 0x304 (bit 0x10000) and the
    /// layout the last one was (ctx+0x77774).</summary>
    private sealed class TextBatchState
    {
        public bool Appended;
        public int LayoutSlot;
    }

    /// <summary>Op 0x304 (op_0x304_begin_text_batch@0x419d60, AGE 4.48I): until op 0x305, ops 0x6e and 0x196 draw and
    /// append their runs but publish nothing, test no ReadTextSkip and arm no timer. Native also keeps the current
    /// layout's reveal index (window +0x128 = +0x84), which op 0x305 reveals from; the port's is the layout's published
    /// count, which nothing moves in a batch.</summary>
    public void BeginTextBatch() => _scene.TextBatch = new TextBatchState();

    /// <summary>Whether ops 0x6e and 0x196 append to a batch (<see cref="BeginTextBatch"/>).</summary>
    public bool TextBatchOpen => _scene.TextBatch != null;

    /// <summary>Whether the open batch has a run appended: op 0x305 then tests ReadTextSkip and reveals.</summary>
    public bool TextBatchAppended => _scene.TextBatch is { Appended: true };

    /// <summary>
    /// Op 0x305 (op_0x305_end_text_batch@0x41ab70, AGE 4.48I): the batch ends, and with a run appended its layout's
    /// glyphs from the reveal index on are revealed as one run's: at once with no glyph delay or under fast-forward,
    /// else on the glyph timer, armed here (run-state 0x20000000), which the input and waits native's reveal wait
    /// services. The caller has tested ReadTextSkip, as native's does before it.
    /// </summary>
    public void EndTextBatch(GfxState gfx)
    {
        TextBatchState? batch = _scene.TextBatch;
        _scene.TextBatch = null;
        if (batch is not { Appended: true }
            || !_scene.RetainedTextLayouts.TryGetValue(batch.LayoutSlot, out RetainedAdvTextLayoutPresentation? presentation))
            return;
        int first = presentation.PublishedGlyphCount;
        int delay = RevealDelay(null, _presenter);
        IsRevealing = delay > 0 && !_skip.FastForwardActive && !TextRevealsFinishedUntilWait;
        StartReveal(gfx, presentation, first, Math.Max(0, presentation.PublishableGlyphCount - first),
                    batch.LayoutSlot, delay, armsGlyphTimer: true, offset: null);
    }

    /// <summary>
    /// Run-state 0x20000000: a run is revealing. Set as a run that may reveal starts (a delay, no fast-forward, and the
    /// page's reveals not finished), so a click or a held skip key during its layout reaches the reveal as it reaches
    /// native's after the op; ended when the run publishes at once, by its last tick, a click, fast-forward or a layout
    /// reset.
    /// </summary>
    public bool IsRevealing
    {
        get => _scene.IsRevealing;
        private set => _scene.IsRevealing = value;
    }

    /// <summary>
    /// A show-text run (ops 0x6e and 0x196): drawn into its layout's surface and bound, then published at once, or armed
    /// for the reveal (<see cref="IsRevealing"/>), which the input and waits native's reveal wait runs through <see cref="ServiceReveal"/>.
    /// History records the run's source rows, so it holds what the source-language run would have recorded, and the
    /// layout's cursors move (localization spec §8). Without devices nothing is drawn: History records one row at the
    /// cursor, and the result is null.
    /// </summary>
    /// <param name="layoutSlot">The layout the op named (0: the current one).</param>
    /// <param name="script">The script that shows the run, for <see cref="Emitted"/>.</param>
    /// <param name="lookup">What was looked up for a run the presenter resolved: History keeps it so a later language
    /// presents the run again, and a presented run cut or narrowed to fit is reported against it (§7.3).</param>
    /// <param name="endsLookupSpan">False while a presented message has runs to come: its lookup span stays open.</param>
    public AdvRetainedTextRunResult? ShowRun(GfxState gfx, AdvLiveTextRun run, int layoutSlot, string script,
                                             TextLookup? lookup = null, bool endsLookupSpan = true)
    {
        RecordEmitted(run.SourceOffset, run.Text, script);
        TextPresenter? presenter = _presenter;
        if (lookup is { } asked && presenter != null) History.BeginLookupSpan(asked, presenter.Language.Tag);
        int delay = RevealDelay(run.Presented, presenter);
        IsRevealing = _scene.TextBatch == null && delay > 0 && !_skip.FastForwardActive && !TextRevealsFinishedUntilWait;
        foreach (ITextListener listener in _listeners) listener.RunShown(run, delay);
        AdvRetainedTextRunResult? retained = _sourceText != null
            ? DrawRun(gfx, History.GetLayoutObjectBinding(run.Layout.Slot), run, delay)
            : null;
        if (retained == null) IsRevealing = false;

        // History records the source rows (split at wraps), so it is written after layout but before the cursors move:
        // the drawn rows when the run drew the source text where native would, else its source layout pass (§8).
        AdvTextSourceLayout? source = retained is { } drawn
            ? drawn.Source ?? new AdvTextSourceLayout(drawn.Rows, drawn.Ruby, drawn.CursorX, drawn.CursorY)
            : null;
        History.AppendText(layoutSlot, run.SourceOffset, run.Text, Style, rows: source?.Rows, ruby: source?.Ruby);
        if (retained is { } result)
            History.SetRunCursors(result.LayoutSlot, source!.CursorX, source.CursorY, result.CursorX, result.CursorY);
        // Presented text that needs more rows than its window has is narrowed until it fits, or cut; either is
        // reported (§7.3).
        if (lookup is { } reported && presenter != null)
        {
            if (retained is { CutRows: > 0 } cut) presenter.ReportCut(reported, cut.CutRows);
            if (retained is { NarrowedToFitPercent: > 0 } narrowed)
                presenter.ReportNarrowed(reported, narrowed.NarrowedToFitPercent);
        }
        if (endsLookupSpan) History.EndLookupSpan();
        return retained;
    }

    /// <summary>A later run of a presented message (localization spec §6.2): its first run drew the sentence, so this
    /// one draws nothing. History records its source rows, and only the source cursor moves (§8).</summary>
    public void ShowHiddenRun(AdvLiveTextRun run, int layoutSlot, string script, bool endsLookupSpan)
    {
        RecordEmitted(run.SourceOffset, run.Text, script);
        foreach (ITextListener listener in _listeners) listener.HiddenRunShown(run);
        AdvTextSourceLayout? source = LayoutHiddenTextRun(History.GetLayoutObjectBinding(run.Layout.Slot), run);
        History.AppendText(layoutSlot, run.SourceOffset, run.Text, Style, rows: source?.Rows, ruby: source?.Ruby);
        if (source != null) History.SetSourceCursor(layoutSlot, source.CursorX, source.CursorY);
        if (endsLookupSpan) History.EndLookupSpan();   // the message's last run
    }

    /// <summary>SYS3 op 0x1c2: bind an ADV text layout directly to a DirectDraw surface slot.</summary>
    public void BindDirectLayoutSurface(int layoutSlot, int surfaceSlot)
    {
        int resolved = ResolveLayoutSlot(layoutSlot);
        _scene.DirectLayoutSurfaces[resolved] = surfaceSlot;
    }

    /// <summary>SYS3 op 0x1c3: associate a backup/restore surface slot with an ADV text layout.</summary>
    public void BindDirectLayoutBackupSurface(int layoutSlot, int surfaceSlot)
    {
        int resolved = ResolveLayoutSlot(layoutSlot);
        if (surfaceSlot <= 0) _scene.DirectLayoutBackupSurfaces.Remove(resolved);
        else _scene.DirectLayoutBackupSurfaces[resolved] = surfaceSlot;
    }

    /// <summary>SYS3 op 0x084: configure DirectDraw ADV text mode.</summary>
    public void SetDirectAdvTextMode(int mode) => _scene.DirectAdvTextMode = mode;

    /// <summary>The run drawn into its layout's surface and bound, then published at once or armed for the reveal.
    /// </summary>
    private AdvRetainedTextRunResult DrawRun(
        GfxState gfx,
        AdvTextLayoutPresentationBinding binding,
        AdvLiveTextRun run,
        int delay)
    {
        if (_graphics.DrawMode == 0
            && (binding.FirstObjectHandle < 0 || binding.ObjectCapacity <= 0))
            return DrawDirectRun(binding, run);
        if (binding.LayoutSlot != run.Layout.Slot
            || binding.FirstObjectHandle < 0
            || binding.ObjectCapacity <= 0)
            return new AdvRetainedTextRunResult(
                run.Layout.Slot, 0, 0, run.Layout.CursorX, run.Layout.CursorY);
        _runGeometry = null;
        _runCut = false;
        if (!PrepareRetainedTextRun(
            gfx, binding, run,
            out RetainedAdvTextLayoutPresentation? presentation,
            out AdvRetainedTextRunResult result))
            return new AdvRetainedTextRunResult(
                run.Layout.Slot, 0, 0, run.Layout.CursorX, run.Layout.CursorY);

        _locator?.Text(run.SourceOffset, run.Text, PresentsText ? run.Presented?.Text ?? run.Text : null, _runGeometry,
                       _runCut);
        _scene.ActiveRunLayout = run.Layout.Slot;
        _lastRunLayout = run.Layout.Slot;
        // In AGE 4.48I's batch the run is appended with the blocking builder and nothing is published (op 0x304).
        if (_scene.TextBatch is { } batch)
        {
            if (result.GlyphCount > 0) (batch.Appended, batch.LayoutSlot) = (true, run.Layout.Slot);
            _timeline?.State("text-batch-append", new()
            {
                ["offset"] = $"0x{run.SourceOffset:x}",
                ["layout"] = run.Layout.Slot,
                ["records"] = result.GlyphCount,
            });
            return result;
        }
        int revealGlyphCount = Math.Max(
            0, Math.Min(
                result.GlyphCount,
                presentation.PublishableGlyphCount - result.FirstGlyphIndex));
        StartReveal(gfx, presentation, result.FirstGlyphIndex, revealGlyphCount, run.Layout.Slot, delay,
                    run.ArmsGlyphTimer, run.SourceOffset, run.Layout, result.GlyphCount);
        return result;
    }

    // SYS3 DirectDraw (DrawMode=0): render the ADV text run straight onto the layout's bound surface slot (op 0x1c2,
    // defaulting to slot 0) with horizontal word-wrap, outline/shadow effects, and ruby.
    private AdvRetainedTextRunResult DrawDirectRun(AdvTextLayoutPresentationBinding binding, AdvLiveTextRun run)
    {
        TextPipeline text = ActiveText;
        string drawnText = run.Presented?.Text ?? run.Text;
        int targetSurface = _scene.DirectLayoutSurfaces.GetValueOrDefault(run.Layout.Slot, 0);
        int originX = run.Layout.OriginX;
        int originY = run.Layout.OriginY;
        GlyphTextLayoutResult laid = default!;
        IReadOnlyList<AdvRubyGlyph> ruby = [];

        bool RenderDirectInto(RgbaImage dest)
        {
            int rightBound = run.Layout.Right > 0 ? originX + run.Layout.Right : dest.Width;
            int bottomBound = run.Layout.Bottom > 0 ? originY + run.Layout.Bottom : dest.Height;
            laid = text.Layout.Render(
                dest,
                new GlyphTextLayoutOptions(
                    originX + run.Layout.CursorX,
                    originY + run.Layout.CursorY,
                    originX + binding.ResetCursorX,
                    rightBound,
                    bottomBound,
                    WrapHorizontally: true,
                    run.Style,
                    FontRealization: text.Realization),
                Requests(drawnText, run.Style, text));

            ruby = !string.IsNullOrEmpty(run.Ruby) && laid.Rows.Count > 0
                ? text.Layout.RenderRuby(
                    dest, drawnText, laid.Rows, run.Ruby, run.Style, text.Policy, _textAntialias, LiveRubyRules)
                : [];
            return true;
        }

        if (!_graphics.MutateSurface(targetSurface, RenderDirectInto, updateSize: false, requestPresentation: true))
        {
            int w = Math.Max(1, _graphics.Canvas.Width > 0 ? _graphics.Canvas.Width : 800);
            int h = Math.Max(1, _graphics.Canvas.Height > 0 ? _graphics.Canvas.Height : 600);
            var dest = new RgbaImage(w, h, _graphics.AllocatePixelBytes(checked(w * h * 4)));
            RenderDirectInto(dest);
            _graphics.PublishSurfacePixels(targetSurface, dest, updateSize: false);
            _graphics.RequestPresentation();
        }
        _scene.ActiveRunLayout = run.Layout.Slot;
        _lastRunLayout = run.Layout.Slot;
        IsRevealing = false;

        return new AdvRetainedTextRunResult(
            run.Layout.Slot, 0, laid.ConsumedGlyphs,
            laid.CursorX - originX, laid.CursorY - originY)
        {
            Rows = laid.Rows,
            Ruby = ruby,
        };
    }

    /// <summary>A run's reveal, or a batch's (op 0x305): glyphs [<paramref name="firstGlyph"/>,
    /// +<paramref name="glyphCount"/>) of the layout publish at once, or are armed for the glyph timer.</summary>
    private void StartReveal(GfxState gfx, RetainedAdvTextLayoutPresentation presentation, int firstGlyph, int glyphCount,
                             int layoutSlot, int delay, bool armsGlyphTimer, int? offset,
                             AdvTextLayoutSnapshot? layout = null, int? records = null)
    {
        // A tick publishes one record, or a chained group after a ruby (adv_text_publish_next_glyph@0x451220).
        int revealTicks = presentation.PublicationTicks(firstGlyph, glyphCount);
        // Read skip takes the blocking builder (no timer); a finished-until-wait reveal still arms it.
        bool incremental = glyphCount > 0 && delay > 0 && !_skip.FastForwardActive;
        if (incremental && armsGlyphTimer) _glyphTimer.Arm(_clock.NowMs, delay);
        _scene.AdvTextForceComplete = _skip.FastForwardActive || _scene.RevealsFinishedUntilWait;
        _scene.Reveal = new RevealState
        {
            Presentation = presentation,
            FirstGlyphIndex = firstGlyph,
            GlyphCount = glyphCount,
            TickCount = revealTicks,
        };
        IsRevealing = incremental && !_scene.AdvTextForceComplete;
        _timeline?.State("text-reveal", new()
        {
            ["offset"] = offset is int at ? $"0x{at:x}" : null,
            ["layout"] = layoutSlot,
            ["x"] = layout is { } drawn ? drawn.OriginX + drawn.CursorX : null,
            ["y"] = layout is { } drawnY ? drawnY.OriginY + drawnY.CursorY : null,
            ["glyphs"] = glyphCount,
            ["records"] = records ?? glyphCount,
            ["delay_ms"] = delay,
            ["presentation"] = offset == null ? "retained-glyphs-batch" : "retained-glyphs",
        });

        if (!IsRevealing)
        {
            _scene.Reveal = null;
            presentation.PublishThrough(gfx, checked(firstGlyph + glyphCount), TimedPublication);
            BindLineImages(gfx, presentation, animate: true);
            _graphics.RequestPresentation();
            _timeline?.State("running", new() { ["text_reveal_complete"] = true });
        }
    }

    /// <summary>What adv_text_publish_next_glyph does to each glyph, from the style and the paddings the text manager
    /// holds when it publishes. To a glyph that is not ruby: with op 0x261's paddings on (AGE 4.43B) it grows the cell
    /// by the four paddings and moves the object back by the left and top ones; else it adds the effect's vertical
    /// offset under the cell while an effect mode is on (4.33G, 4.38D, 4.43B); and in mode 3 with glyphs not
    /// antialiased it moves the object left and up by the effect offsets. A ruby character it raises by the top padding
    /// in AGE 4.43B's RubyShiftMode 2. In 4.43B it fades each glyph in, when MessageFade and the glyph delay are both
    /// above 0 (adv_text_publish_next_glyph@0x459440).</summary>
    private GlyphPublications TimedPublication
        => new(PrimaryPublication(Style, extraModeThreeGrowth: false), RubyPublication, GlyphFadeMs);

    /// <summary>What adv_text_publish_layout (op 0x20a) does, and op 0x82's redraw: the timed publisher's publications,
    /// with the effect's offset once more under the cell in mode 3 unless the build adds it once
    /// (<c>TextRules.LayoutPublishersGrowOnce</c>), and no fade; null on a build whose publishers bind the cells as they
    /// are.</summary>
    private GlyphPublications? LayoutPublication
        => !_publisherGrowsGlyphCells ? null
            : new GlyphPublications(PrimaryPublication(Style, extraModeThreeGrowth: !_layoutPublishersGrowOnce),
                                    RubyPublication);

    /// <summary>What text_history_render_records (op 0x1d1; 4.33G @0x456490, 4.38D @0x461ea0, 4.43B @0x4646d0) does to
    /// each History record's object (one per record, <see cref="HistoryObjects"/>): it binds the record's top plus the
    /// primary size, plus the effect's vertical offset in an effect mode and again in mode 3 on 4.33G and 4.38D, which
    /// is one offset more than the port's cell in mode 3; 4.43B adds it once, which is the cell, or with op 0x261's
    /// paddings on the four paddings. It makes the move, and raises a ruby character as the timed publisher does.
    /// 4.24J's renderer binds the records as they are.</summary>
    private GlyphPublications HistoryPublication(AdvTextStyle style)
    {
        (int shiftX, int shiftY) = AliasedEffectShiftOf(style);
        if (PaddingsOn)
            return new GlyphPublications(PaddedPublication(shiftX, shiftY), RubyPublication);
        bool grows = _publisherGrowsGlyphCells && !_layoutPublishersGrowOnce && style.RenderMode == 3;
        return new GlyphPublications(new GlyphPublication(grows ? style.EffectOffsetY : 0, shiftX, shiftY),
                                     RubyPublication);
    }

    // Op 0x261's bit 0: the publishers add op 0x260's paddings round a cell that is not ruby, in place of the effect's
    // offset.
    private bool PaddingsOn => (_glyphPaddingFlags & 1) != 0;

    // A glyph that is not ruby, as the timed and layout publishers bind it; the layout publisher of 4.33G and 4.38D adds
    // the effect's offset a second time in mode 3.
    private GlyphPublication PrimaryPublication(AdvTextStyle style, bool extraModeThreeGrowth)
    {
        (int shiftX, int shiftY) = AliasedEffectShiftOf(style);
        if (PaddingsOn) return PaddedPublication(shiftX, shiftY);
        int growth = _publisherGrowsGlyphCells && style.RenderMode > 0 ? style.EffectOffsetY : 0;
        if (_publisherGrowsGlyphCells && extraModeThreeGrowth && style.RenderMode == 3)
            growth = checked(growth + style.EffectOffsetY);
        return new GlyphPublication(growth, shiftX, shiftY);
    }

    private GlyphPublication PaddedPublication(int aliasedShiftX, int aliasedShiftY)
        => new(_glyphPaddings.Bottom, checked(_glyphPaddings.Left + aliasedShiftX),
               checked(_glyphPaddings.Top + aliasedShiftY))
        {
            GrowLeft = _glyphPaddings.Left, GrowTop = _glyphPaddings.Top, GrowRight = _glyphPaddings.Right,
        };

    // The rules the ADV builder, op 0x82's redraw and History draw a ruby with: in AGE 4.43B's RubyShiftMode 2, its ink
    // the top padding above its cells (adv_text_draw_ruby_over_row@0x462d70 at 0x4630c1,
    // text_redraw_retained_group@0x463310 at 0x46406c, History's renderer at 0x464f9c, which moves the ruby box's top
    // and bottom by it), the paddings on or not. Native's History and the port's show 魔導巧殻's ruby at the same
    // pixels (docs/engine-re.md, "Arterial against 魔導巧殻, triaged").
    private RubyLayoutRules LiveRubyRules
        => _rubyRules.PublisherRaisesByTopPadding && _glyphPaddings.Top != 0
            ? _rubyRules with { InkRaise = _glyphPaddings.Top }
            : _rubyRules;

    // A ruby character in AGE 4.43B's RubyShiftMode 2: its cell and object move up by the top padding, the paddings on
    // or not.
    private GlyphPublication RubyPublication
        => _rubyRules.PublisherRaisesByTopPadding && _glyphPaddings.Top != 0
            ? new GlyphPublication(-_glyphPaddings.Top, 0, _glyphPaddings.Top) { GrowTop = _glyphPaddings.Top }
            : default;

    // AGE 4.43B fades a glyph in over MessageFade percent of the glyph delay, when both are above 0.
    private int GlyphFadeMs
        => _messageFade > 0 && _messageGlyphDelayMilliseconds > 0
            ? (int)Math.Min(int.MaxValue, (long)_messageFade * _messageGlyphDelayMilliseconds / 100)
            : 0;

    // The publishers of 4.33G and 4.38D move the object by the effect offsets, over the text scale (1 in the port), in
    // effect mode 3 while message:UseAntiFont (their text manager's +0x548) is 0: the drawer then starts the string at
    // the offsets (text_draw_string_primary_or_ruby), and the move takes the glyph back to its place. So do History's
    // renderer and op 0x82's redraw, each as it binds a record that is not ruby.
    private (int X, int Y) AliasedEffectShiftOf(AdvTextStyle style)
        => _publisherMovesAliasedEffectGlyphs && style.RenderMode == 3 && !_textAntialias
            ? (style.EffectOffsetX, style.EffectOffsetY)
            : (0, 0);

    /// <summary>
    /// One engine tick of the reveal (adv_text_reveal_service_tick@0x406fa0, draw mode 1): poll the glyph timer and
    /// publish one tick when it succeeds, so the first tick also waits a full delay and a late poll drops missed
    /// boundaries; a forced reveal publishes the rest. Returns how long the waiting thread sleeps before the next tick, in
    /// real milliseconds, or null once the reveal has ended.
    /// </summary>
    public int? ServiceReveal(GfxState gfx)
    {
        if (!IsRevealing || _scene.Reveal is not { } reveal) return null;
        long? due;
        if (_scene.AdvTextForceComplete) reveal.Ticks = reveal.TickCount;
        else if (_glyphTimer.Poll(_clock.NowMs) >= 0) reveal.Ticks++;
        if (reveal.Ticks >= reveal.TickCount) IsRevealing = false;
        due = _glyphTimer.NextDueMs;
        RetainedAdvTextLayoutPresentation presentation = reveal.Presentation;
        int before = presentation.PublishedGlyphCount;
        presentation.PublishThrough(
            gfx, presentation.PublicationTarget(reveal.FirstGlyphIndex, reveal.GlyphCount, reveal.Ticks),
            TimedPublication);
        if (presentation.PublishedGlyphCount != before)
        {
            BindLineImages(gfx, presentation, animate: true);
            _graphics.RequestPresentation();
        }
        if (!IsRevealing)
        {
            _scene.Reveal = null;
            return null;
        }
        return due is long deadline ? _clock.RealMillisecondsUntil(deadline, 50) : 50;
    }

    /// <summary>A click while a run reveals: it publishes at once, and so does every later reveal of the page (ctx+0x55108,
    /// which adv_text_reveal_service_tick@0x406fa0 sets). False when nothing was revealing: the click is the page's.
    /// </summary>
    public bool FinishRevealOnClick()
    {
        if (!IsRevealing) return false;
        _scene.AdvTextForceComplete = _scene.RevealsFinishedUntilWait = true;
        _timeline?.State("text-reveal-forced-complete", new());
        return true;
    }

    /// <summary>Fast-forward started, or the engine is stopping: the reveal in progress publishes the rest.</summary>
    public void CompleteReveal()
    {
        _scene.AdvTextForceComplete = true;
    }

    /// <summary>A held action 4 (the VM's input latch): the page's reveals publish at once until op 0x72.</summary>
    public void FinishTextRevealsUntilWait()
    {
        _scene.RevealsFinishedUntilWait = true;
        _timeline?.State("text-reveal-finish-held", new());
    }

    /// <summary>Whether ctx+0x55108 is set: while it is, a reveal publishes without polling the input latch.</summary>
    public bool TextRevealsFinishedUntilWait
    {
        get { return _scene.RevealsFinishedUntilWait; }
    }
}
