using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Persistence;
using Ome.Engine.Sys4;
using Ome.Engine.Vm;
using Xunit;

/// <summary>
/// The ops of 珊海王の円環's scripts the port had no handler for, each as /sankai/4.48I's handler leaves it
/// (docs/engine-re.md, "神のラプソディ against 珊海王の円環, triaged").
/// </summary>
public class Age448IOpsTests
{
    private const int Imm = 0, Float = 1, Str = 2, GlobalInt = 3, GlobalFloat = 4;
    private const int Exit = 0x2, Mov = 0x55, ShowText = 0x6e, DefineLayout = 0x70, FontSize = 0x75;
    private const int MessageSpeed = 0x1b5, PublishLayout = 0x20a, LayoutHandles = 0x213, SetPosition = 0x219;
    private const int DrawVerticalString = 0x221, SetAnchorRange = 0x257, GetWheelAdvance = 0x2cc;
    private const int SetWheelAdvance = 0x2cd, MovFloat = 0x2d5, SetRubyFont = 0x2fe, StoreLayoutPair = 0x300;
    private const int RewindLayout = 0x301, BeginTextBatch = 0x304, EndTextBatch = 0x305, GetEffectSkip = 0x306;
    private const int SetEffectSkip = 0x307, CreatePolygon = 0x320, SetCullMode = 0x340;

    private static readonly OpcodeTable Table = OpcodeTableJson.Load(Paths.OpcodesJson, "SYS4448");

    private static Operand I(long value) => new(Imm, value);
    private static Operand F(float value) => new(Float, unchecked((uint)BitConverter.SingleToInt32Bits(value)));
    private static Operand S(int index) => new(Str, index);
    private static Operand G(int address) => new(GlobalInt, address);
    private static Operand GF(int address) => new(GlobalFloat, address);

    private static (VirtualMachine Vm, RecordingWaits Host) Run(string[] strings,
                                                                 params (int, Operand[])[] instructions)
    {
        var ops = new List<(int, Operand[])>(instructions) { (Exit, []) };
        var host = new RecordingWaits();
        var vm = new VirtualMachine(ScriptAssembler.Assemble(Table, "AGE448I", ops, strings), Table, host,
                                    build: EngineBuilds.Age448I);
        vm.Run();
        return (vm, host);
    }

    [Fact]
    public void AVerticalStringIsDrawnDownItsColumnAndAnEmptyOneIsNot()
    {
        string[] strings = ["第一層", ""];
        var (vm, host) = Run(strings,
            (DrawVerticalString, [I(0xc0), I(8), I(0x31), new Operand(Str, 0)]),
            (DrawVerticalString, [I(0xc0), I(8), I(0x31), new Operand(Str, 1)]));

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal((0xc0, 8, 0x31, "第一層"), Assert.Single(host.VerticalSurfaceStrings));
        Assert.Empty(host.SurfaceStrings);
    }

    [Fact]
    public void HistorysRowAlignmentTakesTheGroupBackAndTheRowOnFromTheRecord()
    {
        // text_history_row_alignment_offset@0x456350, which op 0x82's redraw and History's renderer call: the least
        // left runs back to the group's start over line breaks, from the layout's width; the greatest right runs on to
        // the next line break, from 0; ruby and line-break records count in neither.
        var history = new AdvTextHistory();
        history.DefineLayout(1, 640, 160, 80, 430);
        history.AppendText(1, 0, "一行目二行目", AdvTextStyle.Default,
            rows: [new AdvTextRow(0, 3, 40, 0, 140, 24, WrapsAfter: true), new AdvTextRow(3, 3, 60, 30, 260, 54, false)],
            ruby: [new AdvRubyGlyph(0, "る", new AdvRetainedGlyphRecord(1, 0, -8, 700, 0))]);
        // Records: 0 the first row, 1 its ruby, 2 the line break, 3 the second row.
        Assert.Null(history.RecordRowOffset(1, 0));   // the layout does not align

        history.SetRowAlignment(1, 1, 300);
        Assert.Equal(300 - (140 - 40) / 2, history.RecordRowOffset(1, 0));
        Assert.Equal(300 - (0 - 40) / 2, history.RecordRowOffset(1, 1));   // on from the ruby itself: nothing counts
        Assert.Equal(300 - (260 - 40) / 2, history.RecordRowOffset(1, 3));
        history.SetRowAlignment(1, 2, 600);
        Assert.Equal(600 - 260 + 40, history.RecordRowOffset(1, 3));
        history.SetRowAlignment(1, 3, 600);
        Assert.Equal(0, history.RecordRowOffset(1, 3));   // another mode moves by nothing, but moves
    }

    [Fact]
    public void TheSettingsRedrawAlignsALiveRecordByTheLiveRecordsOnItsRow()
    {
        // FUN_00456130, which adv_text_redraw_live_records@0x467b60 calls: the layout's live records whose row (segment
        // +0x74) is the record's, from the bounds right and the reset x; a run that goes on along a row shares it.
        var history = new AdvTextHistory();
        history.DefineLayout(1, 640, 160, 80, 430);
        history.AppendText(1, 0, "一行目二行目", AdvTextStyle.Default,
            rows: [new AdvTextRow(0, 3, 40, 0, 140, 24, WrapsAfter: true), new AdvTextRow(3, 3, 60, 30, 260, 54, false)],
            ruby: [new AdvRubyGlyph(0, "る", new AdvRetainedGlyphRecord(1, 0, -8, 700, 0))]);
        history.AppendText(1, 1, "続き", AdvTextStyle.Default, rows: [new AdvTextRow(0, 2, 260, 30, 300, 54, false)]);
        // Live records: 0 the first row, 1 its ruby, 2 the line break, 3 and 4 the second row.
        Assert.Null(history.LiveRecordRowOffset(1, 0));

        history.SetRowAlignment(1, 1, 300);
        Assert.Equal(300 - (140 - 40) / 2, history.LiveRecordRowOffset(1, 0));
        Assert.Equal(300 - (140 - 40) / 2, history.LiveRecordRowOffset(1, 1));   // the ruby is on its base's row
        Assert.Equal(300 - (300 - 60) / 2, history.LiveRecordRowOffset(1, 3));
        Assert.Equal(300 - (300 - 60) / 2, history.LiveRecordRowOffset(1, 4));
        Assert.Null(history.LiveRecordRowOffset(1, 5));
    }

    // ---- the text batch, ops 0x304 and 0x305 ----

    // Keeps each reveal the VM waits for: whether the text native was revealing, and how many of layout 1's glyph
    // objects were bound as the wait began. Then it publishes the rest, as a host with no clock does.
    private sealed class RevealHost : RecordingWaits, IInputAndWaits
    {
        public readonly List<(bool Revealing, int Bound)> Reveals = [];

        void IInputAndWaits.WaitForTextReveal(GfxState gfx, TextManager text)
        {
            Reveals.Add((text.IsRevealing, BoundGlyphs(gfx)));
            text.CompleteReveal();
            while (text.ServiceReveal(gfx) != null) { }
        }
    }

    // Layout 1's glyph objects bound: its glyphs take handles 100 on (Layout).
    private static int BoundGlyphs(GfxState gfx) => Enumerable.Range(100, 64).Count(handle => gfx.TryGet(handle) != null);

    // Layout 1 at (30, 40), the current one, its glyphs at handles 100 on, 16-pixel glyphs drawn the given milliseconds
    // apart (op 0x1b5; 0 reveals at once).
    private static (int, Operand[])[] Layout(int glyphDelay) =>
    [
        (DefineLayout, [I(1), I(400), I(160), I(30), I(40)]),
        (LayoutHandles, [I(1), I(100), I(64)]),
        (FontSize, [I(16)]),
        (MessageSpeed, [I(glyphDelay)]),
    ];

    private static (VirtualMachine Vm, RevealHost Host) RunText(string[] strings,
                                                                IEnumerable<(int, Operand[])> instructions,
                                                                SkipAndAuto? skipAndAuto = null)
    {
        var ops = new List<(int, Operand[])>(instructions) { (Exit, []) };
        var host = new RevealHost();
        VirtualMachine vm = TestText.Vm(ScriptAssembler.Assemble(Table, "AGE448I", ops, strings), Table, host,
                                        TestText.Glyphs(TestText.Fixed(20, 10)), EngineBuilds.Age448I,
                                        skipAndAuto: skipAndAuto);
        vm.Run();
        Assert.Equal("exit", vm.HaltReason);
        return (vm, host);
    }

    [Fact]
    public void InABatchShowTextPublishesNothingUntilOp305()
    {
        // op_0x304_begin_text_batch@0x419d60: until op 0x305 each run is appended with the blocking builder and nothing
        // is published, so no glyph is bound and no reveal waits, the glyph delay notwithstanding.
        string[] strings = ["あい", "うえ"];
        (int, Operand[])[] batch = [(BeginTextBatch, []), (ShowText, [I(0), S(0)]), (ShowText, [I(0), S(1)])];

        var (open, openHost) = RunText(strings, [.. Layout(30), .. batch]);

        Assert.Equal(0, BoundGlyphs(open.Gfx));
        Assert.Empty(openHost.Reveals);
        Assert.True(open.Text.TextBatchOpen);
        Assert.True(open.Text.TextBatchAppended);

        // With no glyph delay op 0x305 publishes the batch at once.
        var (ended, endedHost) = RunText(strings, [.. Layout(0), .. batch, (EndTextBatch, [])]);

        Assert.Equal(4, BoundGlyphs(ended.Gfx));
        Assert.Empty(endedHost.Reveals);
        Assert.False(ended.Text.TextBatchOpen);
    }

    [Fact]
    public void Op305RevealsTheBatchAsOneRun()
    {
        // op_0x305_end_text_batch: one reveal from the batch's first glyph through its last, where each run outside a
        // batch is a reveal of its own.
        string[] strings = ["あい", "うえ"];

        var (vm, host) = RunText(strings,
            [.. Layout(30), (BeginTextBatch, []), (ShowText, [I(0), S(0)]), (ShowText, [I(0), S(1)]), (EndTextBatch, [])]);

        Assert.Equal([(true, 0)], host.Reveals);
        Assert.Equal(4, BoundGlyphs(vm.Gfx));

        var (_, unbatched) = RunText(strings, [.. Layout(30), (ShowText, [I(0), S(0)]), (ShowText, [I(0), S(1)])]);

        Assert.Equal([(true, 0), (true, 2)], unbatched.Reveals);
    }

    [Fact]
    public void UnderFastForwardOp305PublishesTheBatchAtOnce()
    {
        var (vm, host) = RunText(["あい", "うえ"],
            [.. Layout(30), (BeginTextBatch, []), (ShowText, [I(0), S(0)]), (ShowText, [I(0), S(1)]), (EndTextBatch, [])],
            TestSkipAndAuto.HoldingFastForward());

        Assert.Empty(host.Reveals);
        Assert.Equal(4, BoundGlyphs(vm.Gfx));
    }

    [Fact]
    public void Op305WithNothingAppendedOnlyClosesTheBatch()
    {
        // A batch with no glyph appended reveals nothing; the run after it is revealed on its own again.
        string[] strings = ["", "あ"];

        var (empty, emptyHost) = RunText(strings,
            [.. Layout(30), (BeginTextBatch, []), (ShowText, [I(0), S(0)]), (EndTextBatch, [])]);

        Assert.Empty(emptyHost.Reveals);
        Assert.Equal(0, BoundGlyphs(empty.Gfx));
        Assert.False(empty.Text.TextBatchOpen);

        var (after, afterHost) = RunText(strings,
            [.. Layout(30), (BeginTextBatch, []), (EndTextBatch, []), (ShowText, [I(0), S(1)])]);

        Assert.Equal([(true, 0)], afterHost.Reveals);
        Assert.Equal(1, BoundGlyphs(after.Gfx));
    }

    // ---- the layout ops 0x300 and 0x301, and the ruby font op 0x2fe ----

    [Fact]
    public void Op301ErasesTheLayoutsGlyphsAndTheNextPublicationBindsThemFromTheFirst()
    {
        // adv_text_layout_clear_published@0x404fb0 (layout 0 is the current one): the glyph objects go and the publish
        // index goes back to 0, the records staying. So the layout publisher (op 0x20a) has nothing published to bind
        // again, and the next run's publication binds the layout's glyphs from its first.
        string[] strings = ["あい", "う"];
        (int, Operand[])[] rewound = [.. Layout(0), (ShowText, [I(0), S(0)]), (RewindLayout, [I(0)])];

        var (vm, _) = RunText(strings, rewound);

        Assert.Equal(0, BoundGlyphs(vm.Gfx));

        var (published, _) = RunText(strings, [.. rewound, (PublishLayout, [I(1)])]);

        Assert.Equal(0, BoundGlyphs(published.Gfx));

        var (next, _) = RunText(strings, [.. rewound, (ShowText, [I(0), S(1)])]);

        Assert.Equal(3, BoundGlyphs(next.Gfx));
    }

    [Fact]
    public void Op300ReadsItsOperandsAndKeepsNothing()
    {
        // op_0x300_set_layout_pair@0x4261b0 writes two arrays nothing in the build reads; 珊海王の円環's CONFIG passes
        // (9, 1, 1000) before its sample text and (9, 0, 0) as it leaves.
        var (vm, host) = Run([],
            (Mov, [G(0x100), I(1000)]),
            (StoreLayoutPair, [I(9), I(1), G(0x100)]),
            (StoreLayoutPair, [I(9), I(0), I(0)]));

        Assert.Equal("exit", vm.HaltReason);
        Assert.Empty(host.Warnings);
        Assert.Equal(AdvTextStyle.Default, vm.Text.Style);
        Assert.Equal([0x100], vm.Globals.Where(global => global.Value != 0).Select(global => global.Key));
    }

    [Theory]
    [InlineData(StoreLayoutPair, 10)]
    [InlineData(StoreLayoutPair, -1)]
    [InlineData(RewindLayout, 10)]
    [InlineData(RewindLayout, -1)]
    public void Ops300And301HaltPastTheTenLayouts(int op, int layout)
    {
        // Native indexes its ten-entry arrays (and op 0x301 the layout table) with the operand unchecked
        // (LayoutSlotRefused, as the other layout ops do).
        var (vm, _) = op == StoreLayoutPair
            ? Run([], (StoreLayoutPair, [I(layout), I(1), I(1000)]))
            : Run([], (RewindLayout, [I(layout)]));

        Assert.StartsWith("index-out-of-range", vm.HaltReason);
    }

    [Fact]
    public void Op2feSetsTheRubyFontsFaceAndLeavesThePrimaryOnes()
    {
        // op_0x2fe_set_ruby_font_face@0x432050, as op 0x1a5 sets the primary face.
        Assert.Null(AdvTextStyle.Default.RubyFontFace);

        var (vm, _) = Run(["ＭＳ 明朝"], (SetRubyFont, [S(0)]));

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(AdvTextStyle.Default with { RubyFontFace = "ＭＳ 明朝" }, vm.Text.Style);
    }

    // ---- the settings ops 0x2cc, 0x2cd, 0x306 and 0x307 ----

    [Fact]
    public void TheWheelAndEffectSkipKeysAreReadAndWrittenThroughTheSettings()
    {
        // op_0x2cc_read_advance_mes_on_wheel@0x42f8b0 and op_0x306_read_effect_skip_on_click@0x430e90 read the keys
        // through AGE:reg, the whole value bits and all; ops 0x2cd (@0x425bb0) and 0x307 (@0x426300) write them.
        string directory = Path.Combine(Path.GetTempPath(), "ome-448i-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string path = Path.Combine(directory, Sys4RegIniStore.FileName);
            File.WriteAllText(path, "[message]\r\nAdvanceMesOnWheel=3\r\n[system]\r\nEffectSkipOnClick=2\r\n");
            SettingsRules rules = EngineBuilds.Age448I.Rules.Settings;
            var ops = new List<(int, Operand[])>
            {
                (GetWheelAdvance, [G(0x100)]),
                (GetEffectSkip, [G(0x101)]),
                (SetWheelAdvance, [I(2)]),
                (SetEffectSkip, [I(1)]),
                (GetWheelAdvance, [G(0x102)]),
                (GetEffectSkip, [G(0x103)]),
                (Exit, []),
            };
            var vm = new VirtualMachine(ScriptAssembler.Assemble(Table, "AGE448I", ops, []), Table, new RecordingWaits(),
                                        saves: new SavesAndSettings(settings: new Sys4RegIniStore(path, 0, settingsRules: rules)),
                                        build: EngineBuilds.Age448I);
            vm.Run();

            Assert.Equal("exit", vm.HaltReason);
            Assert.Equal((3L, 2L, 2L, 1L), (vm.Globals[0x100], vm.Globals[0x101], vm.Globals[0x102], vm.Globals[0x103]));
            var reread = new Sys4RegIniStore(path, 0, settingsRules: rules);
            Assert.Equal(2, reread.LoadInt("message", "AdvanceMesOnWheel", 0));
            Assert.Equal(1, reread.LoadInt("system", "EffectSkipOnClick", 0));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // ---- the graphics ops 0x257, 0x320's triangle list and 0x340 ----

    [Fact]
    public void Op257SetsTheAnchorOfEachObjectInTheRangeAndMakesNone()
    {
        // op_0x257_set_object_range_anchor@0x425510 reads the three as floats; gfx_object_range_set_anchor@0x49de80
        // anchors the objects that exist in [first, first + count), as op 0x217 anchors one.
        var (vm, _) = Run([],
            (SetPosition, [I(10), I(1), I(2), I(3)]),
            (SetPosition, [I(12), I(1), I(2), I(3)]),
            (SetPosition, [I(13), I(1), I(2), I(3)]),
            (SetAnchorRange, [I(10), I(3), F(-12.5f), I(7), I(0)]));

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal((-12.5, 7.0, 0.0), vm.Gfx.TryGet(10)!.V18);
        Assert.Equal((-12.5, 7.0, 0.0), vm.Gfx.TryGet(12)!.V18);
        Assert.Null(vm.Gfx.TryGet(11));
        Assert.Equal((0.0, 0.0, 0.0), vm.Gfx.TryGet(13)!.V18);
    }

    // Op 0x320 over the corners given, white and opaque at depth 0: the positions from float cells 0x10 and 0x20 on, z,
    // u and v from 0x30, 0x40 and 0x50 on, each vertex's alpha and RGB from integer cells 0x400 and 0x410 on.
    private static IEnumerable<(int, Operand[])> Polygon(long handle, (float X, float Y)[] corners, long flags)
    {
        for (int index = 0; index < corners.Length; index++)
        {
            yield return (MovFloat, [GF(0x10 + index), F(corners[index].X)]);
            yield return (MovFloat, [GF(0x20 + index), F(corners[index].Y)]);
            yield return (MovFloat, [GF(0x30 + index), F(0)]);
            yield return (MovFloat, [GF(0x40 + index), F(0)]);
            yield return (MovFloat, [GF(0x50 + index), F(0)]);
            yield return (Mov, [G(0x400 + index), I(0xff)]);
            yield return (Mov, [G(0x410 + index), I(0xffffff)]);
        }
        yield return (CreatePolygon,
            [I(handle), GF(0x10), GF(0x20), GF(0x30), G(0x400), G(0x410), GF(0x40), GF(0x50), I(corners.Length), I(flags)]);
    }

    private static VirtualMachine RunOn(EngineBuild build, IEnumerable<(int, Operand[])> instructions)
    {
        OpcodeTable table = build == EngineBuilds.Age448I ? Table : OpcodeTableJson.Load(Paths.OpcodesJson, build.AbiId);
        var ops = instructions.Append((Exit, Array.Empty<Operand>())).ToList();
        var vm = new VirtualMachine(ScriptAssembler.Assemble(table, "AGE448I", ops, []), table, new RecordingWaits(),
                                    build: build);
        vm.Run();
        Assert.Equal("exit", vm.HaltReason);
        return vm;
    }

    // The corners of the triangles a polygon is drawn as, in order.
    private static (float X, float Y)[] Lowered(VirtualMachine vm, long handle)
        => vm.Gfx.SnapshotVisibleObjects(0).Where(entry => entry.Handle == handle && entry.Polygon != null)
            .SelectMany(entry => entry.Polygon!.Value.Geometry.Vertices).Select(vertex => (vertex.X, vertex.Y))
            .ToArray();

    private static (float X, float Y)[] Corners(params float[] xy)
        => Enumerable.Range(0, xy.Length / 2).Select(index => (xy[2 * index], xy[2 * index + 1])).ToArray();

    [Fact]
    public void Op320sFlagsBit1DrawsATriangleListOnAge448IAndAStripBefore()
    {
        // gfx_render_polygon@0x49ffe0: flags bit 0 a fan, else bit 1 a list, else a strip; 4.46E's has no list. Two
        // triangles apart, each wound clockwise on screen, which the default cull mode keeps.
        (float X, float Y)[] corners = Corners(0, 0, 10, 0, 0, 10, 20, 0, 30, 0, 20, 10);

        VirtualMachine list = RunOn(EngineBuilds.Age448I, Polygon(5, corners, 2));

        GfxState.GfxPolygon listed = list.Gfx.TryGetPolygon(5)!;
        Assert.Equal((true, false), (listed.List, listed.Fan));
        Assert.Equal(corners, Lowered(list, 5));

        // A strip's triangles 0 to 2; its triangle 3 is wound counter-clockwise and culled.
        VirtualMachine strip = RunOn(EngineBuilds.Age446E, Polygon(5, corners, 2));

        GfxState.GfxPolygon stripped = strip.Gfx.TryGetPolygon(5)!;
        Assert.Equal((false, false), (stripped.List, stripped.Fan));
        Assert.Equal(Corners(0, 0, 10, 0, 0, 10, 10, 0, 0, 10, 20, 0, 0, 10, 20, 0, 30, 0), Lowered(strip, 5));

        // Bit 0 is a fan whatever bit 1 says: triangles 0 and 3, as 1 is counter-clockwise and 2 has no area.
        VirtualMachine fan = RunOn(EngineBuilds.Age448I, Polygon(5, corners, 3));

        GfxState.GfxPolygon fanned = fan.Gfx.TryGetPolygon(5)!;
        Assert.Equal((false, true), (fanned.List, fanned.Fan));
        Assert.Equal(Corners(0, 0, 10, 0, 0, 10, 0, 0, 30, 0, 20, 10), Lowered(fan, 5));
    }

    [Fact]
    public void Op340SetsTheCullModeThePolygonsAreDrawnUnder()
    {
        // op_0x340_set_cull_mode@0x4272d0 over gfx_set_cull_mode@0x48c820: D3DRS_CULLMODE, D3DCULL_CCW (3) until a script
        // sets it. A quad as LOGO.BIN builds it is wound clockwise on screen, its mirror counter-clockwise; a mode set
        // after the polygons are built applies at their next draw.
        IEnumerable<(int, Operand[])> Quads()
            => Polygon(5, Corners(0, 0, 8, 0, 0, 8, 8, 8), 0).Concat(Polygon(6, Corners(8, 0, 0, 0, 8, 8, 0, 8), 0));

        VirtualMachine byDefault = RunOn(EngineBuilds.Age448I, Quads());

        Assert.Equal(3, byDefault.Gfx.CullMode);
        Assert.Equal((6, 0), (Lowered(byDefault, 5).Length, Lowered(byDefault, 6).Length));

        VirtualMachine none = RunOn(EngineBuilds.Age448I, Quads().Prepend((SetCullMode, [I(1)])));

        Assert.Equal(1, none.Gfx.CullMode);
        Assert.Equal((6, 6), (Lowered(none, 5).Length, Lowered(none, 6).Length));

        VirtualMachine clockwise = RunOn(EngineBuilds.Age448I, Quads().Append((SetCullMode, [I(2)])));

        Assert.Equal(2, clockwise.Gfx.CullMode);
        Assert.Equal((0, 6), (Lowered(clockwise, 5).Length, Lowered(clockwise, 6).Length));
    }
}
