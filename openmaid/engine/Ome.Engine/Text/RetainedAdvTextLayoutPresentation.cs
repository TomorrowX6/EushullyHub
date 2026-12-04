using Ome.Engine.Model;

namespace Ome.Engine.Text;

/// <summary>
/// Transient live-layout presentation state. History persistence owns neither this list nor its Gfx
/// bindings; saved-frame script reconstruction rebuilds both.
/// </summary>
public sealed class RetainedAdvTextLayoutPresentation
{
    private readonly List<AdvRetainedGlyphPlacement> _glyphs = new();
    // Per-row horizontal extent (MinLeft, MaxRight) across non-ruby placements, maintained incrementally so RowOffset is O(1).
    private readonly Dictionary<int, (int MinLeft, int MaxRight)> _rowExtents = new();
    // The glyphs each run's source text has in the source layout (localization spec §8), in drawing order, and for
    // each run the drawn glyph count after it and its source glyphs' end.
    private readonly List<AdvRetainedGlyphPlacement> _sourceGlyphs = new();
    private readonly List<(int DrawnEnd, int SourceEnd)> _sourceRuns = new();
    // For each run, what the publisher last did to its glyphs (the rows under their cells, the move), and whether to
    // every record alike or to ruby characters apart: its source glyphs are published as its drawn ones were.
    private readonly List<(GlyphPublications Publications, bool EveryRecord)> _sourceRunGrowth = new();

    public RetainedAdvTextLayoutPresentation(AdvTextLayoutPresentationBinding binding)
    {
        if (binding.LayoutSlot < 0)
            throw new ArgumentOutOfRangeException(nameof(binding));
        if (binding.SourceSurfaceSlot < 0)
            throw new ArgumentOutOfRangeException(nameof(binding));
        if (binding.FirstObjectHandle < 0 || binding.ObjectCapacity <= 0)
            throw new ArgumentException(
                "A retained ADV layout requires a nonnegative first handle and positive capacity.",
                nameof(binding));
        Binding = binding;
    }

    public AdvTextLayoutPresentationBinding Binding { get; }

    /// <summary>The layout's row alignment as it stands when a glyph is bound (AGE 4.48I's op 0x303,
    /// <see cref="AdvTextRowAlignment"/>); none when null.</summary>
    public Func<AdvTextRowAlignment>? RowAlignment { get; init; }

    public IReadOnlyList<AdvRetainedGlyphPlacement> Glyphs => _glyphs;
    public int PublishedGlyphCount { get; private set; }
    public int PublishableGlyphCount
        => (int)Math.Min(_glyphs.Count, Binding.ObjectCapacity);

    /// <summary>Whether a run drew something other than its source layout (localization spec §8), so the glyphs the
    /// source-language run would have published (<see cref="PublishedSourceGlyphs"/>) are not <see cref="Glyphs"/>.</summary>
    public bool SourceDiffers { get; private set; }

    public int Append(
        IReadOnlyList<AdvRetainedGlyphRecord> records,
        int layoutOriginX,
        int layoutOriginY)
    {
        ArgumentNullException.ThrowIfNull(records);
        int first = _glyphs.Count;
        foreach (AdvRetainedGlyphRecord record in records)
        {
            var placement = new AdvRetainedGlyphPlacement(record, layoutOriginX, layoutOriginY);
            _glyphs.Add(placement);
            RecordRowExtent(placement);
        }
        if (records.Count > 0) _lastAppendedIsRuby = false;
        AddSourceRun(records, layoutOriginX, layoutOriginY);
        return first;
    }

    /// <summary>
    /// Append one run's records in drawing order, marking which are ruby characters. AGE's builders always draw into
    /// the layout's last (pending) record and then push the next one. In SYS4422 the base builder pushes chain flag 0,
    /// the ruby builder (adv_text_draw_ruby_over_row@0x456b40) chain flag 1, and a layout reset starts over with 0, so a
    /// record's chain flag is 1 exactly when the record drawn before it, in this run or an earlier one, is a ruby
    /// character; the publisher then shows it in the same tick as that character's successor. In SYS4433
    /// (<paramref name="chainEveryRubyRecord"/>; adv_text_draw_ruby_over_row_sys4433@0x4590d0) every ruby record has
    /// chain flag 1 and the ruby builder resets the pending record to 0, so a record's flag is 1 exactly when it is a
    /// ruby character.
    /// <paramref name="sourceRecords"/> are the source layout's records when the run drew something else (localization
    /// spec §8), in the same drawing order; null when the run drew its source layout. <paramref name="rows"/> gives
    /// each record its text row since the layout's reset (<see cref="AdvRetainedGlyphPlacement.Row"/>), when the host
    /// counted them.
    /// </summary>
    public int AppendRun(
        IReadOnlyList<AdvRetainedGlyphRecord> records,
        IReadOnlyList<bool> isRuby,
        int layoutOriginX,
        int layoutOriginY,
        bool chainEveryRubyRecord = false,
        IReadOnlyList<AdvRetainedGlyphRecord>? sourceRecords = null,
        IReadOnlyList<int>? rows = null)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(isRuby);
        if (isRuby.Count != records.Count)
            throw new ArgumentException("Each record needs a ruby marker.", nameof(isRuby));
        if (rows != null && rows.Count != records.Count)
            throw new ArgumentException("Each record needs a row.", nameof(rows));
        int first = _glyphs.Count;
        var flagged = new AdvRetainedGlyphRecord[records.Count];
        for (int index = 0; index < records.Count; index++)
        {
            bool chained = chainEveryRubyRecord ? isRuby[index] : _lastAppendedIsRuby;
            AdvRetainedGlyphRecord record = records[index] with { PublicationChainFlag = chained ? 1 : 0 };
            flagged[index] = record;
            var placement = new AdvRetainedGlyphPlacement(record, layoutOriginX, layoutOriginY) { Row = rows?[index] ?? 0 };
            _glyphs.Add(placement);
            RecordRowExtent(placement);
            _lastAppendedIsRuby = !chainEveryRubyRecord && isRuby[index];
        }
        AddSourceRun(sourceRecords ?? flagged, layoutOriginX, layoutOriginY);
        SourceDiffers |= sourceRecords != null;
        return first;
    }

    /// <summary>A run that drew nothing (a hidden run of a presented message, localization spec §8): only its source
    /// layout's records, which the source-language run would have drawn.</summary>
    public void AppendSourceOnly(IReadOnlyList<AdvRetainedGlyphRecord> sourceRecords, int layoutOriginX, int layoutOriginY)
    {
        ArgumentNullException.ThrowIfNull(sourceRecords);
        AddSourceRun(sourceRecords, layoutOriginX, layoutOriginY);
        SourceDiffers |= sourceRecords.Count > 0;
    }

    private void AddSourceRun(IReadOnlyList<AdvRetainedGlyphRecord> records, int layoutOriginX, int layoutOriginY)
    {
        foreach (AdvRetainedGlyphRecord record in records)
            _sourceGlyphs.Add(new AdvRetainedGlyphPlacement(record, layoutOriginX, layoutOriginY));
        _sourceRuns.Add((_glyphs.Count, _sourceGlyphs.Count));
        _sourceRunGrowth.Add((default, false));
    }

    /// <summary>The glyphs the source-language run would have published by now (localization spec §8), up to the
    /// layout's capacity: all of every run whose drawn glyphs are published, and of a run still revealing, as many as it
    /// has published.</summary>
    public IReadOnlyList<AdvRetainedGlyphPlacement> PublishedSourceGlyphs()
    {
        int published = 0, drawnStart = 0, sourceStart = 0;
        var grown = new List<AdvRetainedGlyphPlacement>();
        for (int run = 0; run < _sourceRuns.Count; run++)
        {
            (int drawnEnd, int sourceEnd) = _sourceRuns[run];
            bool whole = PublishedGlyphCount >= drawnEnd;
            published = whole
                ? sourceEnd
                : Math.Min(sourceEnd, sourceStart + Math.Max(0, PublishedGlyphCount - drawnStart));
            (GlyphPublications publications, bool everyRecord) = _sourceRunGrowth[run];
            for (int index = sourceStart; index < published; index++)
            {
                AdvRetainedGlyphPlacement glyph = _sourceGlyphs[index];
                grown.Add(Published(glyph, publications, everyRecord));
            }
            if (!whole) break;
            (drawnStart, sourceStart) = (drawnEnd, sourceEnd);
        }
        return grown.Take((int)Math.Min(published, Binding.ObjectCapacity)).ToArray();
    }

    private bool _lastAppendedIsRuby;

    /// <summary>
    /// The glyph count published after <paramref name="ticks"/> publication ticks of a run's records
    /// [<paramref name="firstGlyph"/>, +<paramref name="glyphCount"/>). Each tick of
    /// adv_text_publish_next_glyph@0x451220 publishes one record and keeps going while the record it just published has
    /// chain flag 1, stopping at the run's end.
    /// </summary>
    public int PublicationTarget(int firstGlyph, int glyphCount, int ticks)
    {
        int index = firstGlyph;
        int end = Math.Min(_glyphs.Count, checked(firstGlyph + glyphCount));
        for (int tick = 0; tick < ticks && index < end; tick++)
        {
            bool chained;
            do
            {
                chained = _glyphs[index].Record.PublishesNextInSameTick;
                index++;
            }
            while (chained && index < end);
        }
        return index;
    }

    /// <summary>The number of publication ticks a run's records take (<see cref="PublicationTarget"/>).</summary>
    public int PublicationTicks(int firstGlyph, int glyphCount)
    {
        int ticks = 0;
        int end = Math.Min(_glyphs.Count, checked(firstGlyph + glyphCount));
        for (int index = firstGlyph; index < end; ticks++)
            index = PublicationTarget(index, end - index, 1);
        return ticks;
    }

    /// <summary>The text rows the published glyphs reach: the row of the last one published, 0 with none. AGE 4.43B
    /// shows that many of a window's line images (op 0x25c): its publishers read the row count of the record after the
    /// last one published, which the record took from the window's count when it was pushed.</summary>
    public int PublishedRowCount => PublishedGlyphCount == 0 ? 0 : _glyphs[PublishedGlyphCount - 1].Row;

    /// <summary>
    /// Publish newly revealed glyphs through a layout-global target count, as adv_text_publish_next_glyph does.
    /// <paramref name="publications"/> is what the build's publisher does to each glyph as it binds it: to a record that
    /// is not ruby (chain flag 0), the rows it adds under the cell while a text effect is on
    /// (<c>TextRules.PublisherGrowsGlyphCells</c>), the paddings and the object's move
    /// (<c>TextRules.PublisherMovesAliasedEffectGlyphs</c>); to a ruby character, its raise; and AGE 4.43B's fade of each
    /// glyph it binds. The default does nothing.
    /// </summary>
    public int PublishThrough(GfxState gfx, int targetGlyphCount, GlyphPublications publications = default)
    {
        ArgumentNullException.ThrowIfNull(gfx);
        int target = Math.Clamp(targetGlyphCount, 0, PublishableGlyphCount);
        for (int index = PublishedGlyphCount; index < target; index++)
        {
            Grow(index, publications, everyRecord: false);
            if (Bind(gfx, index) && publications.FadeMs > 0)
                FadeIn(gfx, Binding.FirstObjectHandle + index, publications.FadeMs);
        }
        PublishedGlyphCount = Math.Max(PublishedGlyphCount, target);
        return PublishedGlyphCount;
    }

    /// <summary>
    /// History's bind (op 0x1d1; text_history_render_records, 4.24J @0x4526c0, 4.33G @0x456490, 4.38D @0x461ea0, 4.43B
    /// @0x4646d0, 4.45D @0x464fa0): the run's glyphs from <paramref name="firstGlyph"/> are published as
    /// <paramref name="publications"/> says, but bound one object per entry of <paramref name="objects"/>, handles counting
    /// up from the run's first glyph's: a text record's object over all its glyphs, so neighbouring glyphs' paddings do
    /// not overlap within it, and a ruby character's over its own cell. An object whose grown rectangle is empty is left
    /// unbound, as native's blit draws nothing for one (gfx_object_blit_d3d9@0x4774c0). <see cref="Republish"/> and
    /// <see cref="RepublishEach"/> bind these objects again rather than the glyphs.
    /// </summary>
    public int PublishRecordObjects(GfxState gfx, int firstGlyph, IReadOnlyList<AdvTextRecordObject> objects,
                                    GlyphPublications publications, int layoutOriginX, int layoutOriginY)
    {
        ArgumentNullException.ThrowIfNull(gfx);
        ArgumentNullException.ThrowIfNull(objects);
        int end = firstGlyph;
        foreach (AdvTextRecordObject entry in objects)
            end = Math.Max(end, checked(firstGlyph + entry.FirstGlyph + entry.GlyphCount));
        end = Math.Min(end, _glyphs.Count);
        for (int index = Math.Max(PublishedGlyphCount, firstGlyph); index < end; index++)
            Grow(index, publications with { FadeMs = 0 }, everyRecord: false);
        PublishedGlyphCount = Math.Max(PublishedGlyphCount, end);
        _recordRuns.Add((firstGlyph, end));

        long handle = checked(Binding.FirstObjectHandle + firstGlyph);
        long limit = checked(Binding.FirstObjectHandle + Binding.ObjectCapacity);
        foreach (AdvTextRecordObject entry in objects)
        {
            if (handle >= limit) break;
            int glyph = checked(firstGlyph + entry.FirstGlyph);
            if (entry.GlyphCount > 0 && glyph + entry.GlyphCount > end) continue;
            AdvRetainedGlyphPlacement? empty = entry.GlyphCount > 0 || entry.Empty is not { } rectangle
                ? null
                : WithPublication(new AdvRetainedGlyphPlacement(rectangle, layoutOriginX, layoutOriginY),
                                  publications.Primary);
            var bound = new RecordObject(handle++, glyph, entry.GlyphCount, empty);
            _recordObjects.Add(bound);
            if (BindRecordObject(gfx, bound) && entry.RowOffset is int offset)
                gfx.SetCurrentTranslation(bound.Handle, (offset, 0, 0));
        }
        return PublishedGlyphCount;
    }

    // History's objects (PublishRecordObjects): each over glyphs [FirstGlyph, +GlyphCount), or over Empty with none.
    private readonly record struct RecordObject(long Handle, int FirstGlyph, int GlyphCount,
                                                AdvRetainedGlyphPlacement? Empty);
    private readonly List<RecordObject> _recordObjects = new();
    // The glyph ranges [From, To) History's runs bound as records: Bind leaves those glyphs to their objects.
    private readonly List<(int From, int To)> _recordRuns = new();

    private bool BoundAsRecord(int index)
    {
        foreach ((int from, int to) in _recordRuns)
            if (index >= from && index < to) return true;
        return false;
    }

    private void BindRecordObjects(GfxState gfx)
    {
        foreach (RecordObject bound in _recordObjects)
            if (bound.FirstGlyph < PublishedGlyphCount || bound.GlyphCount == 0)
                BindRecordObject(gfx, bound);
    }

    // A text record's object spans its glyphs, each grown as its first glyph was published. False for one with no area,
    // which the port leaves unbound.
    private bool BindRecordObject(GfxState gfx, RecordObject bound)
    {
        AdvRetainedGlyphPlacement placement;
        if (bound.Empty is { } empty) placement = empty;
        else
        {
            AdvRetainedGlyphPlacement first = _glyphs[bound.FirstGlyph];
            AdvRetainedGlyphPlacement last = _glyphs[bound.FirstGlyph + bound.GlyphCount - 1];
            int top = first.Record.Top, bottom = first.Record.Bottom;
            for (int index = bound.FirstGlyph + 1; index < bound.FirstGlyph + bound.GlyphCount; index++)
            {
                top = Math.Min(top, _glyphs[index].Record.Top);
                bottom = Math.Max(bottom, _glyphs[index].Record.Bottom);
            }
            placement = first with
            {
                Record = first.Record with { Top = top, Right = last.Record.Right, Bottom = bottom },
            };
        }
        (int x, int y, int width, int height) = placement.SourceRect;
        if (width <= 0 || height <= 0) return false;
        gfx.BindDraw(bound.Handle, Binding.SourceSurfaceSlot, x, y, width, height,
                     placement.ObjectPosition.X, placement.ObjectPosition.Y);
        return true;
    }

    /// <summary>AGE 4.43B's fade of a glyph its timed publisher binds (adv_text_publish_next_glyph@0x459440): the object's
    /// colour to white at alpha 0 (gfx_object_set_blend_and_color@0x49bba0, op 0x203's worker), then op 0x202's animation
    /// to opaque white over <paramref name="durationMs"/>.</summary>
    public static void FadeIn(GfxState gfx, long handle, int durationMs)
    {
        ArgumentNullException.ThrowIfNull(gfx);
        gfx.SetStaticObjectColorResolved(handle, 0, 0, 0xffffff);
        gfx.SetAnimatedObjectColorResolved(handle, 0, durationMs, 0xff, 0xffffff);
    }

    /// <summary>
    /// Recreate every currently revealed binding. With <paramref name="layout"/> it is op 0x20a's
    /// adv_text_publish_layout, which does one thing to every record, chosen by the chain flag of the record at the
    /// reveal index, not of the record it binds: <paramref name="layout"/>'s primary publication when that record is not
    /// ruby (the rows under the cell, the paddings, the move), else its ruby one. A ruby publication that changes nothing
    /// leaves each cell with what it had: AGE 4.33G's and 4.38D's chained case moves cells in effect mode 3 with
    /// RubyShiftMode 0, which the port does not model. Without it (a layout coming back from a suspension, a redraw)
    /// each glyph keeps what it was published with.
    /// </summary>
    public int Republish(GfxState gfx, GlyphPublications? layout = null)
    {
        ArgumentNullException.ThrowIfNull(gfx);
        GlyphPublication? every = layout is { } publications ? EveryRecordPublication(publications) : null;
        for (int index = 0; index < PublishedGlyphCount; index++)
        {
            if (every is { } applied) Grow(index, new GlyphPublications(applied), everyRecord: true);
            Bind(gfx, index);
        }
        BindRecordObjects(gfx);
        return PublishedGlyphCount;
    }

    // What op 0x20a does to every record: chosen by the chain flag of the record at the reveal index.
    private GlyphPublication? EveryRecordPublication(GlyphPublications layout)
    {
        bool chained = PublishedGlyphCount < _glyphs.Count
                       && _glyphs[PublishedGlyphCount].Record.PublicationChainFlag != 0;
        if (!chained) return layout.Primary;
        return layout.Ruby == default ? null : layout.Ruby;
    }

    // What op 0x20a last bound past the glyphs: the pending record's publication, while the layout still has the glyph
    // count it had then (a glyph drawn since fills that record).
    private (int GlyphCount, GlyphPublication Publication)? _pendingBound;

    /// <summary>
    /// Op 0x20a (adv_text_publish_layout; 4.24J @0x450c80, 4.33G @0x4503b0, 4.38D @0x453990, 4.43B @0x4583e0): the
    /// layout's objects are erased, then <see cref="Republish"/> with <paramref name="layout"/>, and the record at the
    /// reveal index too, since native binds records 0 to that index inclusive (docs/engine-re.md, "The glyph publisher
    /// grows a cell"). While a run reveals, that record is the next glyph. Once every glyph is shown it is the pending
    /// record, the cell the next glyph is drawn into: left and top <paramref name="cursor"/>, right and bottom 0, so it
    /// draws nothing, but a save keeps it. With no glyph published nothing is erased or bound, as native's publisher
    /// does nothing at reveal index 0.
    /// </summary>
    public int PublishLayout(GfxState gfx, GlyphPublications? layout, (int X, int Y) cursor)
    {
        ArgumentNullException.ThrowIfNull(gfx);
        if (PublishedGlyphCount == 0) return 0;
        gfx.EraseRange(Binding.FirstObjectHandle, Binding.ObjectCapacity);
        GlyphPublication? every = layout is { } publications ? EveryRecordPublication(publications) : null;
        int published = Republish(gfx, layout);
        if (published < _glyphs.Count)
        {
            if (every is { } applied) Grow(published, new GlyphPublications(applied), everyRecord: true);
            Bind(gfx, published);
            return published;
        }
        GlyphPublication pendingPublication = every ?? default;
        AdvRetainedGlyphPlacement pending = Pending(cursor, pendingPublication);
        BindPending(gfx, Binding.FirstObjectHandle + published, Binding.SourceSurfaceSlot, pending);
        AlignRow(gfx, Binding.FirstObjectHandle + published, pending.Row, pendingLeft: cursor.X);
        _pendingBound = (_glyphs.Count, pendingPublication);
        return published;
    }

    /// <summary>The pending record a source-language run would have had op 0x20a bind (localization spec §8), at the
    /// source layout's <paramref name="sourceCursor"/>: null unless op 0x20a bound the drawn one and no glyph was drawn
    /// since.</summary>
    public AdvRetainedGlyphPlacement? PendingSource((int X, int Y) sourceCursor)
        => _pendingBound is { } bound && bound.GlyphCount == _glyphs.Count
            ? Pending(sourceCursor, bound.Publication)
            : null;

    private AdvRetainedGlyphPlacement Pending((int X, int Y) cursor, GlyphPublication publication)
    {
        AdvRetainedGlyphPlacement last = _glyphs[^1];
        return WithPublication(
            new AdvRetainedGlyphPlacement(new AdvRetainedGlyphRecord(0, cursor.X, cursor.Y, 0, 0),
                                          last.LayoutOriginX, last.LayoutOriginY) { Row = last.Row },
            publication);
    }

    /// <summary>Bind a pending record as native does: its rectangle runs back from the cursor to 0, so it is empty.
    /// </summary>
    public static void BindPending(GfxState gfx, long handle, int surfaceSlot, AdvRetainedGlyphPlacement pending)
    {
        (int x, int y, int width, int height) = pending.SourceRect;
        gfx.BindDraw(handle, surfaceSlot, x, y, width, height, pending.ObjectPosition.X, pending.ObjectPosition.Y);
    }

    /// <summary>
    /// Recreate every currently revealed binding as op 0x82's redraw does on 4.33G, 4.38D and 4.43B
    /// (text_redraw_retained_group, @0x4553c0, @0x460cd0 and @0x463310): it binds each record again, doing to each
    /// what <paramref name="publications"/> says for its own chain flag, as <see cref="PublishThrough"/> does, unlike the
    /// layout publisher, which chooses by the record at the reveal index. It does not fade.
    /// </summary>
    public int RepublishEach(GfxState gfx, GlyphPublications publications)
    {
        ArgumentNullException.ThrowIfNull(gfx);
        for (int index = 0; index < PublishedGlyphCount; index++)
        {
            Grow(index, publications with { FadeMs = 0 }, everyRecord: false);
            Bind(gfx, index);
        }
        BindRecordObjects(gfx);
        return PublishedGlyphCount;
    }

    /// <summary>
    /// Op 0x82's redraw of the records leaves the glyph vector and the reveal index alone and binds one object per record
    /// instead (<see cref="BindRecord"/>). Each published glyph only takes what <paramref name="publications"/> does to
    /// a glyph of its kind, as <see cref="RepublishEach"/> would, for a later republish; with none published yet, the
    /// drawn glyphs count as published (a layout with no live text takes the redraw's cells as its glyphs).
    /// </summary>
    public void RedrawnAsRecords(GlyphPublications? publications)
    {
        if (PublishedGlyphCount == 0) PublishedGlyphCount = PublishableGlyphCount;
        if (publications is not { } applied) return;
        for (int index = 0; index < PublishedGlyphCount; index++)
            Grow(index, applied with { FadeMs = 0 }, everyRecord: false);
    }

    /// <summary>Bind one object over a record op 0x82 drew (text_redraw_retained_group, 4.45D @0x463b40): the record's
    /// rectangle grown by <paramref name="publication"/>, placed at the layout origin plus its corner less the
    /// publication's move. Native binds it whatever its size, a line break's empty rectangle included.</summary>
    public static void BindRecord(GfxState gfx, long handle, int surfaceSlot, AdvRetainedGlyphRecord record,
                                  int layoutOriginX, int layoutOriginY, GlyphPublication publication)
    {
        ArgumentNullException.ThrowIfNull(gfx);
        AdvRetainedGlyphPlacement placement = WithPublication(
            new AdvRetainedGlyphPlacement(record, layoutOriginX, layoutOriginY), publication);
        (int x, int y, int width, int height) = placement.SourceRect;
        gfx.BindDraw(handle, surfaceSlot, x, y, width, height, placement.ObjectPosition.X, placement.ObjectPosition.Y);
    }

    // Remember what the publisher does to glyph index, and give its run's source glyphs the same.
    private void Grow(int index, GlyphPublications publications, bool everyRecord)
    {
        _glyphs[index] = Published(_glyphs[index], publications, everyRecord);
        for (int run = 0; run < _sourceRuns.Count; run++)
            if (index < _sourceRuns[run].DrawnEnd)
            {
                _sourceRunGrowth[run] = (publications, everyRecord);
                break;
            }
    }

    // A glyph as the publisher binds it: the primary publication for a record that is not ruby (chain flag 0) or when
    // the publisher does the same to every record, else the ruby one.
    private static AdvRetainedGlyphPlacement Published(AdvRetainedGlyphPlacement glyph, GlyphPublications publications,
                                                       bool everyRecord)
        => WithPublication(glyph, everyRecord || glyph.Record.PublicationChainFlag == 0
                                      ? publications.Primary
                                      : publications.Ruby);

    private static AdvRetainedGlyphPlacement WithPublication(AdvRetainedGlyphPlacement glyph, GlyphPublication applied)
        => glyph with
        {
            CellGrowth = applied.CellGrowth, GrowLeft = applied.GrowLeft, GrowTop = applied.GrowTop,
            GrowRight = applied.GrowRight, ObjectShiftX = applied.ShiftX, ObjectShiftY = applied.ShiftY,
        };

    public void ErasePublished(GfxState gfx)
    {
        ArgumentNullException.ThrowIfNull(gfx);
        gfx.EraseRange(Binding.FirstObjectHandle, Binding.ObjectCapacity);
        _pendingBound = null;
    }

    /// <summary>AGE 4.48I's op 0x301 (adv_text_layout_clear_published@0x404fb0): the glyphs are erased and none counts as
    /// published, so the next publication binds them from the first again. The glyphs stay.</summary>
    public void RewindPublication(GfxState gfx)
    {
        ErasePublished(gfx);
        PublishedGlyphCount = 0;
    }

    /// <summary>
    /// The x AGE 4.48I's publishers move an object of row <paramref name="row"/> by (adv_text_row_alignment_offset@0x455f30;
    /// <see cref="AdvTextRowAlignment"/>): the row's extent is taken over the layout's glyphs that are not ruby, and over
    /// the pending record (left <paramref name="pendingLeft"/>, right 0) when it is on the row, which native's record
    /// vector ends with. A row that has a glyph extends past the pending record's left, so the glyphs' own offset leaves
    /// it out.
    /// </summary>
    private void RecordRowExtent(AdvRetainedGlyphPlacement placement)
    {
        if (placement.Record.PublicationChainFlag != 0) return;
        if (_rowExtents.TryGetValue(placement.Row, out var extent))
        {
            _rowExtents[placement.Row] = (
                Math.Min(extent.MinLeft, placement.Record.Left),
                Math.Max(extent.MaxRight, placement.Record.Right));
        }
        else
        {
            _rowExtents[placement.Row] = (placement.Record.Left, placement.Record.Right);
        }
    }

    public int RowOffset(AdvTextRowAlignment alignment, int row, int? pendingLeft = null)
    {
        int left = alignment.StartLeft, right = alignment.StartRight;
        if (_rowExtents.TryGetValue(row, out var extent))
        {
            left = Math.Min(left, extent.MinLeft);
            right = Math.Max(right, extent.MaxRight);
        }
        if (pendingLeft is int pending)
        {
            left = Math.Min(left, pending);
            right = Math.Max(right, 0);
        }
        return alignment.Offset(left, right);
    }

    // AGE 4.48I's timed and layout publishers (adv_text_publish_next_glyph@0x45aab0, adv_text_publish_layout@0x4599c0)
    // set each object's current translation to its row's offset as they bind it, a ruby character's and the pending
    // record's too, while the layout aligns its rows (gfx_object_set_current_translation@0x49d620, op 0x1ff's worker).
    private void AlignRow(GfxState gfx, long handle, int row, int? pendingLeft = null)
    {
        if (RowAlignment?.Invoke() is not { Aligns: true } alignment) return;
        gfx.SetCurrentTranslation(handle, (RowOffset(alignment, row, pendingLeft), 0, 0));
    }

    // Bind glyph index's object; false for an empty cell, which the port leaves unbound, and for a glyph History bound
    // as part of a record (PublishRecordObjects).
    private bool Bind(GfxState gfx, int index)
    {
        if (BoundAsRecord(index)) return false;
        AdvRetainedGlyphPlacement placement = _glyphs[index];
        AdvRetainedGlyphRecord cell = placement.Record;
        if (cell.Width <= 0 || cell.Height <= 0) return false;
        (int x, int y, int width, int height) = placement.SourceRect;
        gfx.BindDraw(
            checked(Binding.FirstObjectHandle + index),
            Binding.SourceSurfaceSlot,
            x,
            y,
            width,
            height,
            placement.ObjectPosition.X,
            placement.ObjectPosition.Y);
        AlignRow(gfx, checked(Binding.FirstObjectHandle + index), placement.Row);
        return true;
    }
}
