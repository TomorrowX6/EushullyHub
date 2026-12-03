namespace Ome.Engine.Model;

[Flags]
public enum AdvTextHistoryRecordFlags : uint
{
    None = 0,
    GroupStart = 0x00000001,
    NavigationFiltered = 0x00000002,
    /// <summary>One ruby character drawn over the record before it (adv_text_draw_ruby_over_row@0x456b40 appends one
    /// per character, flags | 4). History draws a run of these with the ruby font.</summary>
    Ruby = 0x00000004,
    /// <summary>An empty record that moves the redraw cursor to the next line: op 0x6f and every
    /// horizontal wrap (adv_text_append_line_break_horizontal@0x456fd0).</summary>
    LineBreak = 0x00000008,
    TypedMetadata = 0x20000000,
    VoicePair = 0x40000000,
}

public enum AdvTextHistoryRecordKind
{
    Text,
    Metadata,
    Voice,
}

/// <summary>The text raster state copied into each native retained text record.</summary>
public readonly record struct AdvTextStyle(
    int PrimaryFontSize,
    int RubyFontSize,
    bool Bold,
    long TextColor,
    long EffectColor,
    int RenderMode,
    int EffectOffsetX,
    int EffectOffsetY,
    int LineSpacing,
    string FontFace)
{
    /// <summary>
    /// SYS4433 glyph aspect/metric mode selected by opcode 0x2db. Mode zero is the native default;
    /// Kamidori selects mode one during SYSTEM4 startup.
    /// </summary>
    public int AspectMode { get; init; }

    /// <summary>The ruby font's face, which AGE 4.48I's op 0x2fe sets (text_set_ruby_font_face@0x431b50, window
    /// <c>+0x528</c>); null is the face text_manager_initialize gives it, <see cref="Text.RubyTextLayout.FontFace"/>.
    /// </summary>
    public string? RubyFontFace { get; init; }

    public static AdvTextStyle Default => new(0, 0, false, 0, 0, 0, 0, 0, 6, "");
}

/// <summary>A stable snapshot of the layout state associated with a retained record.</summary>
public readonly record struct AdvTextLayoutSnapshot(
    int Slot,
    int Width,
    int Height,
    int OriginX,
    int OriginY,
    int CursorX,
    int CursorY,
    int Right,
    int Bottom);

/// <summary>
/// One live show-text run with the layout and raster state captured when the opcode executes.
/// Unlike <see cref="AdvTextHistoryRecord"/>, this presentation record exists even while History
/// backlog recording is suppressed.
/// </summary>
public sealed record AdvLiveTextRun(
    int SourceOffset,
    AdvTextLayoutSnapshot Layout,
    AdvTextStyle Style,
    string Text,
    IReadOnlyList<string> ScriptStack)
{
    /// <summary>Op 0x196's ruby, drawn over <see cref="Text"/> (null for show-text, and for a presented run).</summary>
    public string? Ruby { get; init; }

    /// <summary>Op 0x196's ruby as the script gave it, drawn or not: the source layout pass lays it out
    /// (localization spec §8).</summary>
    public string? SourceRuby { get; init; }

    /// <summary>Where the layout's source cursor is, when the run draws from another one (localization spec §8):
    /// <see cref="Layout"/> holds the presented cursor the run draws from, and the source layout pass starts here.
    /// Null when the two cursors are one.</summary>
    public (int X, int Y)? SourceCursor { get; init; }

    /// <summary>Whether a timed reveal of this run restarts the glyph timer (<c>ctx+0x5f630</c>). Op 0x6e arms it;
    /// op 0x196 does not and keeps the previous run's phase (docs/engine-re.md, "The reveal clock").</summary>
    public bool ArmsGlyphTimer { get; init; } = true;

    /// <summary>What the presenter gives for <see cref="Text"/> (localization spec §5.2), or null to draw the source
    /// text. The host draws this, wrapped at its break opportunities, with no ruby; history, the page map and saves
    /// keep <see cref="Text"/>.</summary>
    public Localization.PresentedText? Presented { get; init; }

    public bool BelongsToScript(string scriptName)
    {
        foreach (string frame in ScriptStack)
            if (string.Equals(frame, scriptName, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}

/// <summary>
/// One semantic counterpart of AGE's 0x48-byte retained text record. Metadata uses
/// <see cref="Value"/> plus <see cref="AuxValue"/> as value/type; voice uses them as id/argument.
/// </summary>
public sealed record AdvTextHistoryRecord(
    AdvTextHistoryRecordKind Kind,
    AdvTextHistoryRecordFlags Flags,
    AdvTextLayoutSnapshot Layout,
    AdvTextStyle Style,
    string Text,
    long Value,
    long AuxValue,
    int SourceOffset)
{
    /// <summary>A text row's drawn rectangle edges (record +0x04..+0x10); zero for line breaks,
    /// metadata and voice records.</summary>
    public AdvTextHistoryRect Rect { get; init; }

    /// <summary>Text record +0x1c, copied from text manager +0x554 (unidentified; zero in every observed
    /// save). Kept so a native save's records round-trip.</summary>
    public int TextManager554 { get; init; }

    /// <summary>A voice record's +0x20: the voice it played on (AGE 4.45D's three voices; 0 before, whose records
    /// write 0 there). Op 0x1d4 finds voice 0's, op 0x2f3 any voice's.</summary>
    public int VoiceIndex { get; init; }

    /// <summary>A voice record's +0x1c: the voice's pan when it played (4.45D ctx+0x4e8c[N], which nothing writes, so
    /// 0). Op 0x2f3 returns it.</summary>
    public int VoicePan { get; init; }
}

/// <summary>Rectangle edges (not width/height) of one recorded text row.</summary>
public readonly record struct AdvTextHistoryRect(int Left, int Top, int Right, int Bottom);

/// <summary>One of a layout's live records (its window record's list at <c>+0xd0</c>, which
/// adv_text_append_segment_record fills and adv_text_layout_reset empties): <see cref="Record"/> as History has it, and
/// its index in <see cref="AdvTextHistory.Records"/>, or -1 when History was not recording.</summary>
public readonly record struct AdvTextLiveRecord(AdvTextHistoryRecord Record, int HistoryIndex);

/// <summary>AGE's logical 8-byte history index entry.</summary>
public readonly record struct AdvTextHistoryEntry(int LayoutSlot, int FirstRecordIndex);

/// <summary>
/// A run, or a message of several runs, that a presenter resolved in this session (localization spec §8): its records
/// [<see cref="FirstRecord"/>, <see cref="EndRecord"/>), what was looked up, and the language then selected. History
/// presents these records again from the lookup, not by matching their text. Not saved.
/// </summary>
public sealed record AdvTextLookupSpan(int FirstRecord, int EndRecord, Localization.TextLookup Lookup, string Language);

/// <summary>The host-facing result of rendering one retained history group into a target ADV layout.</summary>
public sealed record AdvTextHistoryRenderBatch(
    int LayoutSlot,
    int FirstRecordIndex,
    int Flags,
    AdvTextLayoutSnapshot Layout,
    string Text,
    AdvTextStyle Style)
{
    /// <summary>
    /// Set for op 0x1d1: the rows break only here, never at the layout's right edge. Each entry is a glyph
    /// (Unicode scalar) index into <see cref="Text"/> where a retained line-break record starts a new row at
    /// the layout's reset x, <see cref="Style"/>'s font height plus line spacing lower. Null wraps at the
    /// layout's edges as live text does.
    /// </summary>
    public IReadOnlyList<int>? RecordedLineBreaks { get; init; }

    /// <summary>The group's ruby runs (op 0x1d1 only), each over the text record drawn before it.</summary>
    public IReadOnlyList<AdvTextRubyAnnotation> Ruby { get; init; } = [];

    /// <summary>The group's text records that are not ruby, in order (op 0x1d1 only): History's renderer binds one object
    /// over each, an empty one and a line break's among them, and one over each character of a ruby run after the
    /// record it is over.</summary>
    public IReadOnlyList<AdvTextHistoryRenderRecord> Records { get; init; } = [];

    /// <summary>The group presented again (localization spec §8): drawn instead of <see cref="Text"/>, wrapped in the
    /// target layout at its break opportunities, with no ruby. Null draws the records as they are.</summary>
    public Localization.PresentedText? Presented { get; init; }
}

/// <summary>A ruby drawn over glyphs <see cref="BaseFirstGlyph"/>..+<see cref="BaseGlyphCount"/> of a History
/// batch's text (text_history_render_records@0x4526c0: consecutive flag-4 records over the preceding record).</summary>
public readonly record struct AdvTextRubyAnnotation(int BaseFirstGlyph, int BaseGlyphCount, string Text);

/// <summary>A text record of a History batch that is not ruby: glyphs [<see cref="FirstGlyph"/>, +
/// <see cref="GlyphCount"/>) of the batch's text, none for an empty record; whether it is a line break, which starts the
/// next row; and the ruby run over it, an index into <see cref="AdvTextHistoryRenderBatch.Ruby"/>, or -1.</summary>
public readonly record struct AdvTextHistoryRenderRecord(int FirstGlyph, int GlyphCount, bool LineBreak, int Ruby = -1)
{
    /// <summary>The record's index in <see cref="AdvTextHistory.Records"/>; -1 for one built apart from a history.</summary>
    public int HistoryIndex { get; init; } = -1;

    /// <summary>The indexes of the ruby records over it, one per ruby character; null with none.</summary>
    public IReadOnlyList<int>? RubyHistoryIndexes { get; init; }
}

/// <summary>One retained record that op 0x82 draws again: <see cref="Text"/> from the cell at <see cref="Rect"/>'s
/// top-left, in <see cref="Style"/>. A ruby record is one ruby character, drawn plain with the ruby font. A line-break
/// record has no text: it draws nothing, but native binds an object for it as for every text record.</summary>
public readonly record struct AdvTextRedrawRecord(string Text, AdvTextHistoryRect Rect, AdvTextStyle Style, bool IsRuby)
{
    /// <summary>The record's index in <see cref="AdvTextHistory.Records"/>, which op 0x82 writes the drawn right and
    /// bottom back to (<see cref="AdvTextHistory.SetRedrawnRect"/>); -1 for a record built apart from a history.</summary>
    public int HistoryIndex { get; init; } = -1;
}

/// <summary>Op 0x82's redraw of one retained group into its own layout (text_redraw_retained_group@0x451530; SYS4433
/// @0x4553c0). The host releases the layout's objects, clears its surface, draws <see cref="Records"/> and, unless
/// flag 4 is set, binds the objects again.</summary>
public sealed record AdvTextRedrawBatch(
    int LayoutSlot,
    int FirstRecordIndex,
    int Flags,
    AdvTextLayoutSnapshot Layout,
    IReadOnlyList<AdvTextRedrawRecord> Records)
{
    /// <summary>The group presented again (localization spec §8), drawn instead of <see cref="Records"/> from the
    /// first text record's top-left and wrapped in the layout as live presented text is, in that record's style.
    /// Null draws the records at their rectangles.</summary>
    public Localization.PresentedText? Presented { get; init; }
}

/// <summary>AGE 4.43B's line images of an ADV layout (its window record's +0xe0 to +0x118; ops 0x25c to 0x25f): while
/// <see cref="Enabled"/>, the publishers bind one object per text row the published glyphs reach, up to
/// <see cref="Count"/> from <see cref="FirstHandle"/>, each showing the surface rectangle at the layout's origin plus
/// the offsets and one row pitch (the font size and the line spacing) lower per row.</summary>
public readonly record struct AdvTextLineImages(
    bool Enabled, int Surface, int SourceLeft, int SourceTop, int SourceRight, int SourceBottom, int OffsetX, int OffsetY,
    int FadeDelayMs, int FadeDurationMs, int BlendMode, uint Color, uint FadeColor, long FirstHandle, long Count)
{
    /// <summary>A window op 0x25c has not set.</summary>
    public static AdvTextLineImages None { get; } = default;
}

/// <summary>
/// Engine-owned retained ADV backlog. Native numbered saves serialize this same model; live HISTORY.BIN
/// reads it directly, so restored history is immediately available to the script UI.
/// </summary>
public sealed class AdvTextHistory
{
    private sealed class LayoutState
    {
        public int Width;
        public int Height;
        public int OriginX;
        public int OriginY;
        public int ResetCursorX;
        public int ResetCursorY;
        public int CursorX;
        public int CursorY;
        // The presented cursor (localization spec §8): where presented text draws while it is apart from the source
        // cursor above, which the recorded rows follow. Not saved.
        public bool DrawCursorApart;
        public int DrawCursorX;
        public int DrawCursorY;
        public int Right;
        public int Bottom;
        public long WaitIndicatorObjectHandle = -1;
        public long TextObjectRangeFirst = -1;
        public long TextObjectRangeCount;
        public AdvTextLineImages LineImages = AdvTextLineImages.None;
        // AGE 4.48I's row alignment (op 0x303; window +0x120, +0x124). Not saved: SYSTEM4 sets it as it boots.
        public int RowAlignmentMode;
        public int RowAlignmentX;
        // What the layout drew since its last reset, whether History recorded it or not (LiveRecords).
        public readonly List<AdvTextLiveRecord> LiveRecords = new();
    }

    /// <summary>Native's ADV text layouts, slots 0 to 9 (text_manager+0x414, adv_text_layouts_allocate@0x44f6d0; 4.33G
    /// @0x44ed60). Slot 0 selects the current layout (<see cref="CurrentLayoutSlot"/>), except for ops 0x212, 0x213,
    /// 0x82 and 0x1d1, which index the table themselves: their slot 0 is layout object 0, which this class's
    /// LayoutObject methods and the batch builders address.</summary>
    public const int LayoutCount = 10;

    private readonly List<AdvTextHistoryRecord> _records = new();
    private readonly List<AdvTextHistoryEntry> _entries = new();
    private readonly Dictionary<int, LayoutState> _layouts = new();
    // AppendLiveRows: the records go to the layout's live list only.
    private bool _appendingLiveOnly;
    private readonly HashSet<int> _pendingGroupStarts = new();
    private int _navigationAnchorIndex = -1;
    private readonly Dictionary<int, AdvTextLookupSpan> _lookupSpans = new();
    private (int First, Localization.TextLookup Lookup, string Language)? _openLookupSpan;

    public IReadOnlyList<AdvTextHistoryRecord> Records => _records;
    public IReadOnlyList<AdvTextHistoryEntry> Entries => _entries;
    public bool RecordingSuppressed { get; private set; }
    /// <summary>The current layout, which slot 0 selects: text_manager+0x4c8 (EngineCtx+0x14e08; 4.33G +0x4cc). Only op
    /// 0x80 selects it (<see cref="SelectCurrentLayout"/>); adv_text_manager_initialize@0x456800 makes it 1, at
    /// construction and at op 0x9's reset. Defining, resetting or writing a layout does not select it.</summary>
    public int CurrentLayoutSlot { get; private set; } = InitialCurrentLayoutSlot;

    /// <summary>The current layout at construction and after op 0x9.</summary>
    public const int InitialCurrentLayoutSlot = 1;

    /// <summary>Op 0x80 (op_0x80_set_default_gfx_object_slot@0x41ed40): select the current layout. Native stores the
    /// operand as it is.</summary>
    public void SelectCurrentLayout(int slot) => CurrentLayoutSlot = slot;

    public void SetRecordingEnabled(bool enabled) => RecordingSuppressed = !enabled;

    public void DefineLayout(int requestedSlot, int width, int height, int originX, int originY)
    {
        int slot = ResolveLayout(requestedSlot);
        var layout = GetOrCreateLayout(slot);
        layout.Width = width;
        layout.Height = height;
        layout.OriginX = originX;
        layout.OriginY = originY;
        layout.Right = width;
        layout.Bottom = height;
        AppendBoundary(slot);
    }

    /// <summary>Op 0x71 (adv_text_layout_reset): the cursor back to the reset cursor, a group boundary, and the layout's
    /// live records gone (native erases its window record's list, <c>+0xd0</c> to <c>+0xd4</c>).</summary>
    public void ResetLayout(int requestedSlot)
    {
        int slot = ResolveLayout(requestedSlot);
        var layout = GetOrCreateLayout(slot);
        layout.CursorX = layout.ResetCursorX;
        layout.CursorY = layout.ResetCursorY;
        layout.DrawCursorApart = false;
        layout.LiveRecords.Clear();
        AppendBoundary(slot);
    }

    /// <summary>
    /// What layout object <paramref name="slot"/> drew since its last op 0x71, oldest first: its window record's list
    /// (<c>+0xd0</c>, 116-byte records from 4.38D on), which the text builders, the ruby drawer and History's renderer
    /// append to (adv_text_append_segment_record, 4.45D @0x45c870) and which the settings redraw draws again
    /// (adv_text_redraw_live_records). Kept whether or not History records; the records are History's.
    /// </summary>
    public IReadOnlyList<AdvTextLiveRecord> GetLiveRecords(int slot)
        => _layouts.TryGetValue(slot, out LayoutState? layout) ? layout.LiveRecords : [];

    /// <summary>Whether layout object <paramref name="slot"/> has state here (a definition, a binding, a record), without
    /// creating it as the layout queries do.</summary>
    public bool HasLayout(int slot) => _layouts.ContainsKey(slot);

    /// <summary>Every layout's live records gone, as op 0x9 starts the scene's layouts over.</summary>
    public void ClearLiveRecords()
    {
        foreach (LayoutState layout in _layouts.Values) layout.LiveRecords.Clear();
    }

    public void SetResetCursor(int requestedSlot, int x, int y)
    {
        int slot = ResolveLayout(requestedSlot);
        var layout = GetOrCreateLayout(slot);
        layout.ResetCursorX = x;
        layout.ResetCursorY = y;
    }

    public void SetBounds(int requestedSlot, int right, int bottom)
    {
        int slot = ResolveLayout(requestedSlot);
        var layout = GetOrCreateLayout(slot);
        layout.Right = right;
        layout.Bottom = bottom;
    }

    /// <summary>Op 0x7a: both cursors to (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public void SetCursor(int requestedSlot, int x, int y)
    {
        int slot = ResolveLayout(requestedSlot);
        var layout = GetOrCreateLayout(slot);
        layout.CursorX = x;
        layout.CursorY = y;
        layout.DrawCursorApart = false;
    }

    /// <summary>After a show-text run (localization spec §8): the source cursor to where the source layout ended, and
    /// the presented cursor to where the drawn text ended. They are one cursor again when they meet.</summary>
    public void SetRunCursors(int requestedSlot, int sourceX, int sourceY, int drawX, int drawY)
    {
        var layout = GetOrCreateLayout(ResolveLayout(requestedSlot));
        (layout.CursorX, layout.CursorY) = (sourceX, sourceY);
        (layout.DrawCursorX, layout.DrawCursorY) = (drawX, drawY);
        layout.DrawCursorApart = drawX != sourceX || drawY != sourceY;
    }

    /// <summary>After a run that draws nothing, a later run of a presented message (localization spec §6.2, §8): only
    /// the source cursor moves.</summary>
    public void SetSourceCursor(int requestedSlot, int x, int y)
    {
        var layout = GetOrCreateLayout(ResolveLayout(requestedSlot));
        if (!layout.DrawCursorApart) (layout.DrawCursorX, layout.DrawCursorY) = (layout.CursorX, layout.CursorY);
        (layout.CursorX, layout.CursorY) = (x, y);
        layout.DrawCursorApart = layout.DrawCursorX != x || layout.DrawCursorY != y;
    }

    /// <summary>The layout as a run draws it: <see cref="GetLayoutSnapshot"/> with the presented cursor
    /// (localization spec §8).</summary>
    public AdvTextLayoutSnapshot GetDrawSnapshot(int requestedSlot)
    {
        int slot = ResolveLayout(requestedSlot);
        var layout = GetOrCreateLayout(slot);
        AdvTextLayoutSnapshot snapshot = SnapshotLayout(slot);
        return layout.DrawCursorApart
            ? snapshot with { CursorX = layout.DrawCursorX, CursorY = layout.DrawCursorY }
            : snapshot;
    }

    /// <summary>The source cursor while the presented cursor is apart from it, else null.</summary>
    public (int X, int Y)? SourceCursorApart(int requestedSlot)
    {
        var layout = GetOrCreateLayout(ResolveLayout(requestedSlot));
        return layout.DrawCursorApart ? (layout.CursorX, layout.CursorY) : null;
    }

    /// <summary>Op 0x198: the layout's origin. Returns the layout it moved (slot 0 is the current layout).</summary>
    public int SetLayoutOrigin(int requestedSlot, int x, int y)
    {
        int slot = ResolveLayout(requestedSlot);
        var layout = GetOrCreateLayout(slot);
        layout.OriginX = x;
        layout.OriginY = y;
        return slot;
    }

    /// <summary>Op 0x212: layout object <paramref name="slot"/>'s wait-indicator handle (layout+0x64). The op indexes the
    /// table itself, so slot 0 is layout object 0, not the current layout.</summary>
    public void SetWaitIndicatorObjectHandle(int slot, long handle)
        => GetOrCreateLayout(slot).WaitIndicatorObjectHandle = handle;

    /// <summary>Op 0x213: layout object <paramref name="slot"/>'s retained glyph handles (layout+0x68, +0x6c). Slot 0
    /// is layout object 0, as for op 0x212.</summary>
    public void SetTextObjectRange(int slot, long firstHandle, long count)
    {
        var layout = GetOrCreateLayout(slot);
        layout.TextObjectRangeFirst = firstHandle;
        layout.TextObjectRangeCount = count;
    }

    /// <summary>Op 0x25c (text_window_set_line_images@0x454380): the layout's line images from surface
    /// <paramref name="surface"/>'s rectangle, placed at the origin plus the offsets, one row pitch lower each, in white
    /// with no animation (window +0xe0 to +0x110). Slot 0 is the current layout. The handles stay as op 0x25d set them.
    /// </summary>
    public void SetLineImages(int requestedSlot, int offsetX, int offsetY, int surface, int sourceX, int sourceY,
                              int width, int height)
    {
        LayoutState layout = GetOrCreateLayout(ResolveLayout(requestedSlot));
        layout.LineImages = layout.LineImages with
        {
            Enabled = true, Surface = surface, SourceLeft = sourceX, SourceTop = sourceY,
            SourceRight = unchecked(sourceX + width), SourceBottom = unchecked(sourceY + height),
            OffsetX = offsetX, OffsetY = offsetY, FadeDelayMs = 0, FadeDurationMs = 0, BlendMode = 0,
            Color = 0xffffffff, FadeColor = 0xffffffff,
        };
    }

    /// <summary>Op 0x25d (op_0x25d_set_text_window_line_image_handles@0x424f80): layout object <paramref name="slot"/>'s
    /// line image handles (window +0x114, +0x118). The op indexes the table itself, as op 0x213 does: slot 0 is layout
    /// object 0.</summary>
    public void SetLineImageHandles(int slot, long firstHandle, long count)
    {
        LayoutState layout = GetOrCreateLayout(slot);
        layout.LineImages = layout.LineImages with { FirstHandle = firstHandle, Count = count };
    }

    /// <summary>Op 0x25e (text_window_set_line_images_fade@0x454400): the colour animation a line image starts when the
    /// timed publisher binds it, which a duration of 0 turns off. Slot 0 is the current layout.</summary>
    public void SetLineImageFade(int requestedSlot, int delayMs, int durationMs, uint color)
    {
        LayoutState layout = GetOrCreateLayout(ResolveLayout(requestedSlot));
        layout.LineImages = layout.LineImages with { FadeDelayMs = delayMs, FadeDurationMs = durationMs, FadeColor = color };
    }

    /// <summary>Op 0x25f (text_window_set_line_images_color@0x454440): the blend mode and colour each line image is bound
    /// with. Slot 0 is the current layout.</summary>
    public void SetLineImageColor(int requestedSlot, int blendMode, uint color)
    {
        LayoutState layout = GetOrCreateLayout(ResolveLayout(requestedSlot));
        layout.LineImages = layout.LineImages with { BlendMode = blendMode, Color = color };
    }

    /// <summary>Op 0x303 (adv_text_layout_set_row_alignment@0x4552a0, AGE 4.48I): the layout's row alignment. Slot 0 is
    /// the current layout.</summary>
    public void SetRowAlignment(int requestedSlot, int mode, int x)
    {
        LayoutState layout = GetOrCreateLayout(ResolveLayout(requestedSlot));
        layout.RowAlignmentMode = mode;
        layout.RowAlignmentX = x;
    }

    /// <summary>Layout object <paramref name="slot"/>'s row alignment, with the bounds right and reset x a row's extent
    /// starts from as native reads them when it publishes (no current-layout selection).</summary>
    public AdvTextRowAlignment GetRowAlignment(int slot)
    {
        if (!_layouts.TryGetValue(slot, out LayoutState? layout)) return default;
        return new AdvTextRowAlignment(layout.RowAlignmentMode, layout.RowAlignmentX, layout.Right, layout.ResetCursorX);
    }

    /// <summary>
    /// AGE 4.48I's History form of the row alignment (text_history_row_alignment_offset@0x456350): the x op 0x82's
    /// redraw and History's renderer move record <paramref name="recordIndex"/>'s object by as they bind it, while layout
    /// object <paramref name="slot"/> aligns its rows (op 0x303); null while it does not. The row's least left runs back
    /// from the record to its group's start (the record with <see cref="AdvTextHistoryRecordFlags.GroupStart"/>, over
    /// line breaks), starting from the layout's width (window +0x14); its greatest right runs on from the record to the
    /// one before the next group start or line break, starting from 0. Navigation-filtered, ruby, line-break, metadata
    /// and voice records (flags 0x6000000e) count in neither. The rectangles are the records' as they stand, so a redraw
    /// sees its earlier records' new rights and its later ones' old.
    /// </summary>
    public int? RecordRowOffset(int slot, int recordIndex)
    {
        if (!_layouts.TryGetValue(slot, out LayoutState? layout) || layout.RowAlignmentMode == 0
            || (uint)recordIndex >= (uint)_records.Count)
            return null;
        const AdvTextHistoryRecordFlags leftOut = RowAlignmentLeavesOut;
        const AdvTextHistoryRecordFlags rowEnd = AdvTextHistoryRecordFlags.GroupStart | AdvTextHistoryRecordFlags.LineBreak;
        int left = layout.Width, right = 0;
        for (int index = recordIndex; index >= 0; index--)
        {
            AdvTextHistoryRecord record = _records[index];
            if ((record.Flags & leftOut) == 0) left = Math.Min(left, record.Rect.Left);
            if (record.Flags.HasFlag(AdvTextHistoryRecordFlags.GroupStart)) break;
        }
        for (int index = recordIndex; index < _records.Count; index++)
        {
            AdvTextHistoryRecord record = _records[index];
            if ((record.Flags & leftOut) == 0) right = Math.Max(right, record.Rect.Right);
            if (index < _records.Count - 1 && (_records[index + 1].Flags & rowEnd) != 0) break;
        }
        return new AdvTextRowAlignment(layout.RowAlignmentMode, layout.RowAlignmentX).Offset(left, right);
    }

    /// <summary>
    /// AGE 4.48I's live-record form of the row alignment (FUN_00456130), which the settings redraw
    /// (adv_text_redraw_live_records@0x467b60) calls after it binds each object: the x the object of live record
    /// <paramref name="liveIndex"/> of layout object <paramref name="slot"/> moves by while the layout aligns its rows;
    /// null while it does not. The row's extent is the least left and the greatest right of the layout's live records on
    /// the record's row (segment +0x74, the window's row counter +0x11c as the record was appended), starting from the
    /// bounds right (+0x24) and the reset x (+0x1c) as the publishers' form does (<see cref="GetRowAlignment"/>);
    /// navigation-filtered, ruby, line-break, metadata and voice records count in none. A layout reset empties the live
    /// records and starts the counter again, and each wrap and op 0x6f append a line break as the counter moves on, so a
    /// record's row is the number of line breaks before it; a line break is taken to end its row.
    /// </summary>
    public int? LiveRecordRowOffset(int slot, int liveIndex)
    {
        if (!_layouts.TryGetValue(slot, out LayoutState? layout) || layout.RowAlignmentMode == 0
            || (uint)liveIndex >= (uint)layout.LiveRecords.Count)
            return null;
        List<AdvTextLiveRecord> live = layout.LiveRecords;
        int RowOf(int index)
        {
            int row = 0;
            for (int before = 0; before < index; before++)
                if (live[before].Record.Flags.HasFlag(AdvTextHistoryRecordFlags.LineBreak)) row++;
            return row;
        }
        int target = RowOf(liveIndex);
        AdvTextRowAlignment alignment = GetRowAlignment(slot);
        int left = alignment.StartLeft, right = alignment.StartRight, current = 0;
        for (int index = 0; index < live.Count; index++)
        {
            AdvTextHistoryRecord record = live[index].Record;
            if (current == target && (record.Flags & RowAlignmentLeavesOut) == 0)
            {
                left = Math.Min(left, record.Rect.Left);
                right = Math.Max(right, record.Rect.Right);
            }
            if (record.Flags.HasFlag(AdvTextHistoryRecordFlags.LineBreak)) current++;
        }
        return alignment.Offset(left, right);
    }

    // The records the row alignment's History and live-record forms leave out: flags 0x6000000e.
    private const AdvTextHistoryRecordFlags RowAlignmentLeavesOut = AdvTextHistoryRecordFlags.NavigationFiltered
        | AdvTextHistoryRecordFlags.Ruby | AdvTextHistoryRecordFlags.LineBreak
        | AdvTextHistoryRecordFlags.TypedMetadata | AdvTextHistoryRecordFlags.VoicePair;

    /// <summary>Layout object <paramref name="slot"/>'s line images (no current-layout selection).</summary>
    public AdvTextLineImages GetLineImages(int slot) => GetOrCreateLayout(slot).LineImages;

    public AdvTextLayoutPresentationBinding GetPresentationBinding(int requestedSlot)
        => GetLayoutObjectBinding(ResolveLayout(requestedSlot));

    /// <summary>Layout object <paramref name="slot"/>'s presentation binding, with no current-layout selection (slot 0
    /// is layout object 0): for a slot already resolved, and for the ops that index the table themselves.</summary>
    public AdvTextLayoutPresentationBinding GetLayoutObjectBinding(int slot)
    {
        var layout = GetOrCreateLayout(slot);
        return new AdvTextLayoutPresentationBinding(
            slot, unchecked(slot + 0x14), layout.TextObjectRangeFirst,
            layout.TextObjectRangeCount, layout.WaitIndicatorObjectHandle,
            layout.ResetCursorX, layout.ResetCursorY);
    }

    /// <summary>
    /// Resolve layouts whose complete native retained-glyph handle interval is covered by one op-0x1f7
    /// erase. Hosts use this notification to discard fallback metadata or preserve exact transient records
    /// for a following native op-0x20a republication, according to the active presentation path.
    /// </summary>
    public IReadOnlyList<int> LayoutsCoveredByTextObjectErase(long firstHandle, long count)
    {
        long eraseCount = count > 1 ? count : 1;
        var slots = new List<int>();
        foreach (var pair in _layouts)
        {
            var layout = pair.Value;
            if (RangeCovers(firstHandle, eraseCount,
                            layout.TextObjectRangeFirst, layout.TextObjectRangeCount))
                slots.Add(pair.Key);
        }
        return slots;
    }

    private static bool RangeCovers(long first, long count, long targetFirst, long targetCount)
    {
        if (count <= 0 || targetCount <= 0 || targetFirst < first) return false;
        ulong offset = (ulong)(targetFirst - first);
        ulong extent = (ulong)count;
        return offset <= extent && (ulong)targetCount <= extent - offset;
    }

    /// <summary>
    /// Op 0x6f: a line break record, and the cursor to the start of the next line. Native resets x to the layout's
    /// configured reset cursor and adds the primary font's pixel height plus the current extra line spacing to y. A
    /// presented cursor apart from the source one moves the same way, unless <paramref name="moveDrawCursor"/> is clear:
    /// the break is inside a presented message, which draws its own breaks (localization spec §6.2, §8).
    /// </summary>
    public void EndLine(int requestedSlot, AdvTextStyle style, bool moveDrawCursor = true)
    {
        int slot = ResolveLayout(requestedSlot);
        var layout = GetOrCreateLayout(slot);
        int advance = (style.PrimaryFontSize > 0 ? style.PrimaryFontSize : 24) + style.LineSpacing;
        if (!moveDrawCursor && !layout.DrawCursorApart)
            (layout.DrawCursorApart, layout.DrawCursorX, layout.DrawCursorY) = (true, layout.CursorX, layout.CursorY);
        else if (moveDrawCursor && layout.DrawCursorApart)
            (layout.DrawCursorX, layout.DrawCursorY) = (layout.ResetCursorX, layout.DrawCursorY + advance);
        layout.CursorX = layout.ResetCursorX;
        layout.CursorY += advance;
        AppendLineBreak(slot, style);
    }

    /// <summary>Start the lookup span of a run or message whose records follow (localization spec §8); the open span,
    /// if any, ends first. Nothing is kept while recording is suppressed.</summary>
    public void BeginLookupSpan(Localization.TextLookup lookup, string language)
    {
        EndLookupSpan();
        if (!RecordingSuppressed) _openLookupSpan = (_records.Count, lookup, language);
    }

    /// <summary>End the open lookup span after its last record.</summary>
    public void EndLookupSpan()
    {
        if (_openLookupSpan is not { } open) return;
        _openLookupSpan = null;
        if (_records.Count > open.First)
            _lookupSpans[open.First] = new AdvTextLookupSpan(open.First, _records.Count, open.Lookup, open.Language);
    }

    /// <summary>The lookup span whose first record is <paramref name="firstRecord"/>.</summary>
    public bool TryGetLookupSpan(int firstRecord, out AdvTextLookupSpan span)
        => _lookupSpans.TryGetValue(firstRecord, out span!);

    /// <summary>Where op 0x1d1 and op 0x82 stop walking the group at <paramref name="firstRecordIndex"/> (exclusive): the
    /// next group start, or the first navigation-filtered record unless flag 1 is set.</summary>
    public int GroupEnd(int firstRecordIndex, int flags)
    {
        int end = firstRecordIndex;
        foreach (var record in EnumerateGroup(firstRecordIndex))
        {
            if (record.Flags.HasFlag(AdvTextHistoryRecordFlags.NavigationFiltered) && (flags & 1) == 0) break;
            end++;
        }
        return end;
    }

    private void AppendLineBreak(int slot, AdvTextStyle style)
        => AppendRecord(slot, AdvTextHistoryRecordKind.Text, AdvTextHistoryRecordFlags.LineBreak,
                        style, "", 0, 0, -1);

    public AdvTextLayoutSnapshot GetLayoutSnapshot(int requestedSlot)
        => SnapshotLayout(ResolveLayout(requestedSlot));

    /// <summary>Layout object <paramref name="slot"/>'s snapshot, with no current-layout selection (slot 0 is layout
    /// object 0).</summary>
    public AdvTextLayoutSnapshot GetLayoutObjectSnapshot(int slot) => SnapshotLayout(slot);

    /// <summary>
    /// Record one show-text run the way adv_text_build_glyph_records@0x4576c0 does: one record per drawn
    /// row with the row's rectangle, and a line-break record after every horizontal wrap. Without
    /// <paramref name="rows"/> (a host that did not lay the text out) the run is one row at the cursor.
    /// An op-0x196 run's <paramref name="ruby"/> characters follow their row's record, one record each
    /// (adv_text_draw_ruby_over_row@0x456b40: flags | 4, the character's rectangle, the ruby pixel height, render mode
    /// 0), before the row's line break.
    /// </summary>
    public void AppendText(int requestedSlot, int sourceOffset, string text, AdvTextStyle style,
                           AdvTextHistoryRecordFlags flags = AdvTextHistoryRecordFlags.None,
                           IReadOnlyList<AdvTextRow>? rows = null,
                           IReadOnlyList<AdvRubyGlyph>? ruby = null)
        => AppendTextAt(ResolveLayout(requestedSlot), sourceOffset, text, style, flags, rows, ruby);

    /// <summary>
    /// What History's renderer (op 0x1d1) drew into layout object <paramref name="slot"/>, as its live records only:
    /// text_history_render_records appends each row it draws to the target window's list as the text builders do
    /// (adv_text_append_segment_record, 4.45D @0x45c870, called from @0x464fa0), and History records nothing.
    /// </summary>
    public void AppendLiveRows(int slot, string text, AdvTextStyle style, IReadOnlyList<AdvTextRow> rows,
                               IReadOnlyList<AdvRubyGlyph>? ruby)
    {
        if (rows.Count == 0) return;
        _appendingLiveOnly = true;
        try
        {
            AppendTextAt(slot, -1, text, style, AdvTextHistoryRecordFlags.None, rows, ruby);
        }
        finally
        {
            _appendingLiveOnly = false;
        }
    }

    private void AppendTextAt(int slot, int sourceOffset, string text, AdvTextStyle style,
                              AdvTextHistoryRecordFlags flags, IReadOnlyList<AdvTextRow>? rows,
                              IReadOnlyList<AdvRubyGlyph>? ruby)
    {
        if (rows is not { Count: > 0 })
        {
            var layout = GetOrCreateLayout(slot);
            int height = style.PrimaryFontSize > 0 ? style.PrimaryFontSize : 24;
            AppendRecord(slot, AdvTextHistoryRecordKind.Text, flags, style, text, 0, 0, sourceOffset,
                new AdvTextHistoryRect(layout.CursorX, layout.CursorY, layout.CursorX, layout.CursorY + height));
            return;
        }

        // Rows count glyphs, one per Unicode scalar; map them back to UTF-16 positions.
        var starts = new List<int>(text.Length + 1);
        for (int i = 0; i < text.Length; i += char.IsSurrogatePair(text, i) ? 2 : 1) starts.Add(i);
        starts.Add(text.Length);
        int Position(int glyph) => starts[Math.Clamp(glyph, 0, starts.Count - 1)];
        AdvTextStyle rubyStyle = style with
        {
            PrimaryFontSize = style.RubyFontSize > 0 ? style.RubyFontSize : Text.RubyTextLayout.DefaultSize,
            RenderMode = 0,
        };
        for (int index = 0; index < rows.Count; index++)
        {
            AdvTextRow row = rows[index];
            int from = Position(row.FirstGlyph), to = Position(row.FirstGlyph + row.GlyphCount);
            AppendRecord(slot, AdvTextHistoryRecordKind.Text, flags, style, text[from..to], 0, 0, sourceOffset,
                new AdvTextHistoryRect(row.Left, row.Top, row.Right, row.Bottom));
            foreach (AdvRubyGlyph glyph in ruby ?? [])
                if (glyph.Row == index)
                    AppendRecord(slot, AdvTextHistoryRecordKind.Text, flags | AdvTextHistoryRecordFlags.Ruby,
                        rubyStyle, glyph.Text, 0, 0, sourceOffset,
                        new AdvTextHistoryRect(glyph.Record.Left, glyph.Record.Top, glyph.Record.Right,
                                               glyph.Record.Bottom));
            if (row.WrapsAfter) AppendLineBreak(slot, style);
        }
    }

    public void AppendMetadata(long value, long metadataType, AdvTextStyle style)
        => AppendRecord(CurrentLayoutSlot, AdvTextHistoryRecordKind.Metadata,
                        AdvTextHistoryRecordFlags.TypedMetadata, style, "", value, metadataType, -1);

    /// <summary>A voice record (text_history_append_voice_pair): the voice's id and argument, and in AGE 4.45D the
    /// voice it played on and its pan.</summary>
    public void AppendVoice(long voiceId, long voiceArgument, AdvTextStyle style, int voiceIndex = 0, int voicePan = 0)
        => AppendRecord(CurrentLayoutSlot, AdvTextHistoryRecordKind.Voice,
                        AdvTextHistoryRecordFlags.VoicePair, style, "", voiceId, voiceArgument, -1,
                        voiceIndex: voiceIndex, voicePan: voicePan);

    /// <summary>Clear the retained records and logical index while keeping reusable layout definitions.</summary>
    public void Clear()
    {
        _records.Clear();
        _entries.Clear();
        _pendingGroupStarts.Clear();
        _navigationAnchorIndex = -1;
        _lookupSpans.Clear();
        _openLookupSpan = null;
    }

    /// <summary>Replace retained history from AGE's numbered-save history tail.</summary>
    public void RestorePersistenceSnapshot(
        IReadOnlyList<AdvTextHistoryEntry> entries,
        IReadOnlyList<AdvTextHistoryRecord> records)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(records);
        _records.Clear();
        _records.AddRange(records);
        _entries.Clear();
        _entries.AddRange(entries);
        _pendingGroupStarts.Clear();
        // A loaded record has no lookup: history matches its text against the catalogs (localization spec §8).
        _lookupSpans.Clear();
        _openLookupSpan = null;
        // Native text_history_deserialize clears and reconstructs only the history entry/record vectors.
        // Live layout definitions, selected layout, surfaces, and retained-object bindings remain owned by
        // the initialized text manager and are rebuilt by the script restore path as needed.
        _navigationAnchorIndex = entries.Count - 1;
    }

    /// <summary>
    /// The end of a full load's history restore (text_history_deserialize: Himegari @0x456130, Kamidori 4.33G
    /// @0x457b30): remove records from the end back to and including the last group-start record, or every record when
    /// none starts a group. The load resumes the saved page at its read-message coordinate, the page's op 0x71, so the
    /// page records that group again. The entry index stays as loaded: its last entry and the one the resumed op 0x71
    /// adds share a first record, and navigation passes over the repeat.
    /// </summary>
    public void DropLastGroup()
    {
        while (_records.Count > 0)
        {
            bool groupStart = _records[^1].Flags.HasFlag(AdvTextHistoryRecordFlags.GroupStart);
            _records.RemoveAt(_records.Count - 1);
            if (groupStart) break;
        }
        foreach (AdvTextLookupSpan span in _lookupSpans.Values.Where(span => span.EndRecord > _records.Count).ToList())
            _lookupSpans.Remove(span.FirstRecord);
    }

    /// <summary>
    /// Resolve a logical entry relative to AGE's latest-boundary navigation anchor. Repeated calls do not
    /// mutate the anchor; HISTORY.BIN supplies cumulative deltas while counting and paging backward.
    /// </summary>
    public bool TryStepGroup(int delta, out AdvTextHistoryEntry entry)
    {
        entry = new AdvTextHistoryEntry(-1, -1);
        if ((uint)_navigationAnchorIndex >= (uint)_entries.Count) return false;

        int index = _navigationAnchorIndex;
        if (delta < 0)
        {
            for (int remaining = -delta; remaining > 0; remaining--)
            {
                int firstRecord = _entries[index].FirstRecordIndex;
                do
                {
                    if (firstRecord == 0 || index < 1) return false;
                    index--;
                }
                while (IsNavigationFiltered(_entries[index])
                       || _entries[index].FirstRecordIndex == firstRecord);
            }
        }
        else
        {
            for (int remaining = delta; remaining > 0; remaining--)
            {
                int firstRecord = _entries[index].FirstRecordIndex;
                do
                {
                    index++;
                    if (index >= _entries.Count) return false;
                    // Native treats the last entry's record offset as the forward sentinel.
                    if (_entries[index].FirstRecordIndex == _entries[^1].FirstRecordIndex) return false;
                }
                while (IsNavigationFiltered(_entries[index])
                       || _entries[index].FirstRecordIndex == firstRecord);
            }
        }

        entry = _entries[index];
        return true;
    }

    /// <summary>
    /// Return the retained entry selected by AGE's ordinary ADV redraw service. The portable runtime does
    /// not currently drive the native direct-history key walker, so its current redraw entry remains the
    /// newest navigation anchor. This is the exact state used by the shipped CONFIG1--CONFIG5 restore path.
    /// </summary>
    public bool TryGetCurrentRedrawEntry(out AdvTextHistoryEntry entry)
    {
        if ((uint)_navigationAnchorIndex < (uint)_entries.Count)
        {
            entry = _entries[_navigationAnchorIndex];
            return true;
        }

        entry = new AdvTextHistoryEntry(-1, -1);
        return false;
    }

    public bool TryFindMetadata(int firstRecordIndex, long metadataType, out long value)
    {
        value = 0;
        bool found = false;
        foreach (var record in EnumerateGroup(firstRecordIndex))
        {
            if (!record.Flags.HasFlag(AdvTextHistoryRecordFlags.TypedMetadata)
                || record.AuxValue != metadataType) continue;
            value = record.Value;
            found = true;
        }
        return found;
    }

    public bool TryFindVoicePair(int firstRecordIndex, out long voiceId, out long voiceArgument)
        => TryFindVoicePair(firstRecordIndex, 0, out voiceId, out voiceArgument, out _);

    /// <summary>The group's last voice record of <paramref name="voiceIndex"/> (text_history_find_pair; AGE 4.45D's
    /// tests the record's +0x20, and the records of the builds before it all hold 0 there): its id, argument and pan,
    /// or -1, -1 and 0.</summary>
    public bool TryFindVoicePair(int firstRecordIndex, int voiceIndex, out long voiceId, out long voiceArgument,
                                 out int voicePan)
    {
        voiceId = -1;
        voiceArgument = -1;
        voicePan = 0;
        bool found = false;
        foreach (var record in EnumerateGroup(firstRecordIndex))
        {
            if (!record.Flags.HasFlag(AdvTextHistoryRecordFlags.VoicePair) || record.VoiceIndex != voiceIndex) continue;
            voiceId = record.Value;
            voiceArgument = record.AuxValue;
            voicePan = record.VoicePan;
            found = true;
        }
        return found;
    }

    /// <summary>
    /// Build native op 0x1d1's History rendering of one retained group
    /// (text_history_render_records@0x4526c0). The record supplies only its text and flags: every row draws
    /// with the text manager's current font, colors, effect and leading (<paramref name="currentStyle"/>,
    /// which HISTORY.BIN sets to 22 px before rendering), and flag 2 swaps in the override colors for the
    /// call. Rows start at the target layout's cursor and break only at retained line-break records.
    /// Metadata and voice records are skipped; HISTORY passes flags and colors as zero. A run of ruby (flag 4)
    /// records becomes an annotation over the text record drawn before it, which the host draws with the ruby font.
    /// The op indexes the layout table itself: <paramref name="layoutSlot"/> 0 is layout object 0.
    /// </summary>
    public bool TryBuildHistoryRenderBatch(int layoutSlot, int firstRecordIndex, int flags,
                                           long overrideTextColor, long overrideEffectColor,
                                           AdvTextStyle currentStyle, out AdvTextHistoryRenderBatch batch)
    {
        batch = null!;
        if ((uint)firstRecordIndex >= (uint)_records.Count) return false;

        int slot = layoutSlot;
        var text = new System.Text.StringBuilder();
        var lineBreaks = new List<int>();
        var ruby = new List<AdvTextRubyAnnotation>();
        var records = new List<AdvTextHistoryRenderRecord>();
        var pendingRuby = new System.Text.StringBuilder();
        var pendingRubyIndexes = new List<int>();
        int glyphs = 0, baseFirst = -1, baseCount = 0;
        void FlushRuby()
        {
            if (pendingRuby.Length > 0 && baseFirst >= 0)
            {
                ruby.Add(new AdvTextRubyAnnotation(baseFirst, baseCount, pendingRuby.ToString()));
                records[^1] = records[^1] with { Ruby = ruby.Count - 1, RubyHistoryIndexes = pendingRubyIndexes.ToArray() };
            }
            pendingRuby.Clear();
            pendingRubyIndexes.Clear();
        }
        int index = firstRecordIndex;
        foreach (var record in EnumerateGroup(firstRecordIndex))
        {
            int at = index++;
            if (record.Flags.HasFlag(AdvTextHistoryRecordFlags.NavigationFiltered) && (flags & 1) == 0)
                break;
            if (record.Kind != AdvTextHistoryRecordKind.Text) continue;
            if (record.Flags.HasFlag(AdvTextHistoryRecordFlags.Ruby))
            {
                pendingRuby.Append(record.Text);
                foreach (System.Text.Rune _ in record.Text.EnumerateRunes()) pendingRubyIndexes.Add(at);
                continue;
            }
            FlushRuby();
            bool lineBreak = record.Flags.HasFlag(AdvTextHistoryRecordFlags.LineBreak);
            if (lineBreak) lineBreaks.Add(glyphs);
            int count = 0;
            foreach (System.Text.Rune _ in record.Text.EnumerateRunes()) count++;
            records.Add(new AdvTextHistoryRenderRecord(glyphs, count, lineBreak) { HistoryIndex = at });
            text.Append(record.Text);
            baseFirst = glyphs;
            baseCount = count;
            glyphs += count;
        }
        FlushRuby();

        AdvTextStyle style = (flags & 2) != 0
            ? currentStyle with { TextColor = overrideTextColor, EffectColor = overrideEffectColor }
            : currentStyle;
        batch = new AdvTextHistoryRenderBatch(slot, firstRecordIndex, flags, SnapshotLayout(slot),
                                              text.ToString(), style)
        {
            RecordedLineBreaks = lineBreaks,
            Ruby = ruby,
            Records = records,
        };
        return true;
    }

    /// <summary>
    /// Build op 0x82's redraw of one retained group (text_redraw_retained_group@0x451530; SYS4433 @0x4553c0). Native
    /// walks the group from <paramref name="firstRecordIndex"/>, stopping at a navigation-filtered record unless flag 1
    /// is set, and draws each text record at its rectangle. A record keeps its colors (flag 2 puts the operands in their
    /// place) and its pixel height. Face, weight, effect offsets and render mode are the text manager's current
    /// (<paramref name="currentStyle"/>), so the redraw a CONFIG setting change runs restyles the page in place. A ruby
    /// record draws with the current ruby font in render mode 0. A line-break record draws nothing but is in the batch,
    /// since native binds an object for every text record; metadata and voice records are left out, and flag 8's voice
    /// replay is not modelled. The op indexes the layout table itself: <paramref name="layoutSlot"/> 0
    /// is layout object 0.
    /// </summary>
    public bool TryBuildRedrawBatch(int layoutSlot, int firstRecordIndex, int flags,
                                    long overrideTextColor, long overrideEffectColor, AdvTextStyle currentStyle,
                                    out AdvTextRedrawBatch batch)
    {
        batch = null!;
        if ((uint)firstRecordIndex >= (uint)_records.Count) return false;

        int slot = layoutSlot;
        var records = new List<AdvTextRedrawRecord>();
        int index = firstRecordIndex;
        foreach (var record in EnumerateGroup(firstRecordIndex))
        {
            int at = index++;
            if (record.Flags.HasFlag(AdvTextHistoryRecordFlags.NavigationFiltered) && (flags & 1) == 0)
                break;
            if (record.Kind != AdvTextHistoryRecordKind.Text) continue;
            bool ruby = record.Flags.HasFlag(AdvTextHistoryRecordFlags.Ruby);
            AdvTextStyle style = currentStyle with
            {
                TextColor = (flags & 2) != 0 ? overrideTextColor : record.Style.TextColor,
                EffectColor = (flags & 2) != 0 ? overrideEffectColor : record.Style.EffectColor,
                PrimaryFontSize = record.Style.PrimaryFontSize,
                RenderMode = ruby ? 0 : currentStyle.RenderMode,
            };
            records.Add(new AdvTextRedrawRecord(record.Text, record.Rect, style, ruby) { HistoryIndex = at });
        }
        batch = new AdvTextRedrawBatch(slot, firstRecordIndex, flags, SnapshotLayout(slot), records);
        return true;
    }

    /// <summary>Op 0x82 writes each text record's drawn right and bottom back (text_redraw_retained_group, 4.45D
    /// @0x463b40), so a later redraw, History and a save see them.</summary>
    public void SetRedrawnRect(int index, AdvTextHistoryRect rect)
    {
        if ((uint)index >= (uint)_records.Count) return;
        _records[index] = _records[index] with { Rect = rect };
    }

    private int ResolveLayout(int requestedSlot) => requestedSlot == 0 ? CurrentLayoutSlot : requestedSlot;

    private LayoutState GetOrCreateLayout(int slot)
    {
        if (!_layouts.TryGetValue(slot, out var layout))
        {
            layout = new LayoutState();
            _layouts.Add(slot, layout);
        }
        return layout;
    }

    private AdvTextLayoutSnapshot SnapshotLayout(int slot)
    {
        var layout = GetOrCreateLayout(slot);
        return new AdvTextLayoutSnapshot(slot, layout.Width, layout.Height,
            layout.OriginX, layout.OriginY, layout.CursorX, layout.CursorY,
            layout.Right, layout.Bottom);
    }

    private void AppendBoundary(int slot)
    {
        if (RecordingSuppressed) return;
        _entries.Add(new AdvTextHistoryEntry(slot, _records.Count));
        _pendingGroupStarts.Add(slot);
        _navigationAnchorIndex = _entries.Count - 1;
    }

    private bool IsNavigationFiltered(AdvTextHistoryEntry entry)
        => (uint)entry.FirstRecordIndex < (uint)_records.Count
           && _records[entry.FirstRecordIndex].Flags.HasFlag(AdvTextHistoryRecordFlags.NavigationFiltered);

    private IEnumerable<AdvTextHistoryRecord> EnumerateGroup(int firstRecordIndex)
    {
        if ((uint)firstRecordIndex >= (uint)_records.Count) yield break;
        for (int i = firstRecordIndex; i < _records.Count; i++)
        {
            if (i > firstRecordIndex
                && _records[i].Flags.HasFlag(AdvTextHistoryRecordFlags.GroupStart)) yield break;
            yield return _records[i];
        }
    }

    private void AppendRecord(int slot, AdvTextHistoryRecordKind kind, AdvTextHistoryRecordFlags flags,
                              AdvTextStyle style, string text, long value, long auxValue, int sourceOffset,
                              AdvTextHistoryRect rect = default, int voiceIndex = 0, int voicePan = 0)
    {
        bool records = !RecordingSuppressed && !_appendingLiveOnly;
        if (records && _pendingGroupStarts.Remove(slot)) flags |= AdvTextHistoryRecordFlags.GroupStart;

        var layout = GetOrCreateLayout(slot);
        var snapshot = new AdvTextLayoutSnapshot(slot, layout.Width, layout.Height,
            layout.OriginX, layout.OriginY, layout.CursorX, layout.CursorY,
            layout.Right, layout.Bottom);
        var record = new AdvTextHistoryRecord(kind, flags, snapshot, style, text, value, auxValue, sourceOffset)
        {
            Rect = rect,
            VoiceIndex = voiceIndex,
            VoicePan = voicePan,
        };
        // The layout's own list fills whether History records or not.
        layout.LiveRecords.Add(new AdvTextLiveRecord(record, records ? _records.Count : -1));
        if (!records) return;
        _records.Add(record);
    }
}
