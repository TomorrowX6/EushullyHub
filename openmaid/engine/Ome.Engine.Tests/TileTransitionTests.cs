using System;
using System.Collections.Generic;
using System.Linq;
using Ome.Engine.Devices;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Sys4;
using Ome.Engine.Vm;
using Xunit;

/// <summary>
/// Op 0x2b's tile transition (docs/engine-re.md, "The tile transition"): the order native's tick copies the tiles in
/// from the game's generator, the tests its begin makes, the periods it takes and what an effect skip does, the frames
/// the graphics native lowers, and the handler.
/// </summary>
public class TileTransitionTests
{
    private const int Op = 0x2b;

    private static Operand I(long value) => new(0, value);

    // MSVC rand() from seed 1: 41, 18467, 6334, 26500, 19169, 15724, 11478, 29358, 26962, 24464, ...
    private static CrtRandom SeedOne() => new(1);

    // ---- the order ----

    [Fact]
    public void StyleFourDrawsALaneAndACellATileAndOneMoreDrawFinishes()
    {
        // Three columns of one tile. 41 % 3 = 2; 6334 % 3 = 1; 19169 % 3 = 2, empty, so on to column 0; then 11478
        // finds no column with a tile left.
        CrtRandom random = SeedOne();
        LegacyTileReveal plan = LegacyTileReveal.Plan(48, 16, 16, 1, 4, random);

        Assert.Equal([new FrameRect(32, 0, 48, 16), new FrameRect(16, 0, 32, 16), new FrameRect(0, 0, 16, 16)],
                     plan.Tiles);
        Assert.Equal(7, random.Draws);
    }

    [Fact]
    public void StylesZeroAndOneSweepAWindowOfColumnsFromTheirEdge()
    {
        // Sixteen columns of one tile: columns 0 to 2 (16 / 8 + 1) start full and a lane is drawn from 8 (16 / 8 + 6)
        // past the first with tiles. 41 % 8 = 1; 6334 % 8 = 6, empty up to 15, so on to 0, which empties: the window
        // moves to 1 and column 3 fills; 19169 % 8 + 1 = 2; 11478 % 8 + 2 = 8, empty, so on round to 3; 26962 % 8 + 3
        // = 5.
        int[] Columns(int style, Func<FrameRect, int> column)
            => LegacyTileReveal.Plan(256, 16, 16, 1, style, SeedOne()).Tiles.Take(5).Select(column).ToArray();

        Assert.Equal([1, 0, 2, 3, 5], Columns(0, rect => rect.Left / 16));
        // Style 1 counts its columns from the right edge.
        Assert.Equal([1, 0, 2, 3, 5], Columns(1, rect => (256 - rect.Right) / 16));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void EveryStyleCopiesEachTileOfTheScreenOnce(int style)
    {
        // SC2740's screen and tile: 80 x 45 tiles.
        var random = new CrtRandom(7);
        LegacyTileReveal plan = LegacyTileReveal.Plan(1280, 720, 16, 16, style, random);

        Assert.Equal(3600, plan.Tiles.Count);
        Assert.Equal(3600, plan.Tiles.Distinct().Count());
        Assert.All(plan.Tiles, rect =>
        {
            Assert.Equal(0, rect.Left % 16);
            Assert.Equal(0, rect.Top % 16);
            Assert.Equal((16, 16), (rect.Right - rect.Left, rect.Bottom - rect.Top));
            Assert.InRange(rect.Left, 0, 1264);
            Assert.InRange(rect.Top, 0, 704);
        });
        Assert.Equal(2 * 3600 + 1, random.Draws);
    }

    [Fact]
    public void StylesOneAndThreeMirrorZeroAndTwo()
    {
        static FrameRect[] Plan(int style) => LegacyTileReveal.Plan(1280, 720, 16, 16, style, new CrtRandom(3))
                                                              .Tiles.ToArray();

        Assert.Equal(Plan(0).Select(rect => (1280 - rect.Right, rect.Top)),
                     Plan(1).Select(rect => (rect.Left, rect.Top)));
        Assert.Equal(Plan(2).Select(rect => (rect.Left, 720 - rect.Bottom)),
                     Plan(3).Select(rect => (rect.Left, rect.Top)));
        // Style 2 sweeps rows: its first tile is in the first 45 / 8 + 1 rows.
        Assert.InRange(Plan(2)[0].Top / 16, 0, 5);
        Assert.InRange(Plan(0)[0].Left / 16, 0, 10);
    }

    [Fact]
    public void AScreenWithNoRowsFinishesOnTheFirstAttempt()
    {
        // A tile of 1280 divides the width: one column with no tile in it.
        CrtRandom random = SeedOne();
        Assert.Empty(LegacyTileReveal.Plan(1280, 720, 1280, 1, 4, random).Tiles);
        Assert.Equal(1, random.Draws);
        Assert.Equal(0, LegacyTileReveal.Lanes(1280, 720, 1280, 2));
    }

    // ---- begin's tests, the periods and the skip ----

    [Fact]
    public void BeginRefusesInItsOrderWithItsTraces()
    {
        Assert.Contains("ブロックサイズが不正です", LegacyTileReveal.BeginRefusal(1280, 720, 0, 0, 13)!.Value.Trace);
        Assert.Contains("分割サイズが不正です", LegacyTileReveal.BeginRefusal(1280, 720, 48 * 7, 0, 13)!.Value.Trace);
        Assert.Contains("１ループあたりのブロック表示数が不正です", LegacyTileReveal.BeginRefusal(1280, 720, 16, 0, 13)!.Value.Trace);
        Assert.Contains("タイプが不正です", LegacyTileReveal.BeginRefusal(1280, 720, 16, 1, 13)!.Value.Trace);
        // A tile one side divides is enough: 48 divides 720 and not 1280.
        Assert.Null(LegacyTileReveal.BeginRefusal(1280, 720, 48, 1, 4));
        Assert.Null(LegacyTileReveal.BeginRefusal(1280, 720, 16, -3, 12));
    }

    [Fact]
    public void ATransitionFinishesThePeriodAfterItsLastTile()
    {
        LegacyTileReveal plan = LegacyTileReveal.Plan(1280, 720, 16, 16, 4, new CrtRandom(1));

        Assert.Equal(226, plan.FinishPeriods(0));     // SC2740: 3600 / 16 + 1 periods of 8 ms
        Assert.Equal(160, plan.Shown(10, 0));
        Assert.Equal(3600, plan.Shown(225, 0));
        Assert.Equal(176, plan.Shown(10, 16));
        Assert.Equal(225, plan.FinishPeriods(16));
        // The skip's 32-bit count: 16 x 0x10000001 wraps to 16.
        Assert.Equal(16, plan.SkipTiles);
        Assert.Equal(0x10000001, LegacyTileReveal.Plan(32, 16, 16, 1, 4, new CrtRandom(1)).SkipTiles);
        Assert.True(LegacyTileReveal.Plan(32, 16, 16, 8, 4, new CrtRandom(1)).SkipTiles < 0);
    }

    // ---- the graphics native ----

    private static RgbaImage Image(int width, int height, byte value)
    {
        var pixels = new byte[width * height * 4];
        Array.Fill(pixels, value);
        for (int index = 3; index < pixels.Length; index += 4) pixels[index] = 255;
        return new RgbaImage(width, height, pixels);
    }

    // A screen whose surface 5 holds a captured frame that is all 200, under a live frame that is all 10.
    private static (Graphics Graphics, FrameClock Clock) SurfaceFiveOverTen(int width, int height, CrtRandom random)
    {
        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(width, height), gameRandom: random);
        GfxState gfx = graphics.State;
        graphics.CreateSurface(2, width, height);
        graphics.PublishSurfacePixels(2, Image(width, height, 200));
        graphics.CreateSurface(3, width, height);
        graphics.PublishSurfacePixels(3, Image(width, height, 10));
        graphics.CreateSurface(5, width, height);
        gfx.BindDraw(20, 2, 0, 0, width, height, 0, 0);
        gfx.SelectRenderTarget(5);
        graphics.PresentFrame();
        gfx.SelectRenderTarget(-1);
        gfx.BindDraw(30, 3, 0, 0, width, height, 0, 0);
        return (graphics, clock);
    }

    [Fact]
    public void TheFramesShowTheSurfaceInTheTilesCopiedSoFar()
    {
        // 4 x 2 in tiles of 2, one a period of 100 ms: 41 % 2 = 1, then 6334 % 2 = 0, and a fifth draw finishes.
        CrtRandom random = SeedOne();
        (Graphics graphics, FrameClock clock) = SurfaceFiveOverTen(4, 2, random);
        var renderer = new ReferenceRenderer(new Sys4LogicalCanvas(4, 2));
        byte[] Reds() => Enumerable.Range(0, 4).Select(x => renderer.Pixels[x * 4]).ToArray();

        ScreenTransitionStart start = graphics.StartSurfaceTileReveal(new SurfaceTileTransitionRequest(5, 100, 2, 1, 4),
                                                                      forceEndpoint: false);
        Assert.Equal(300, start.DurationMs);
        Assert.Equal(5, random.Draws);
        // Begin and the finish leave scratch surface 32 holding the surface.
        Assert.Equal((byte)200, graphics.SurfacePixels(0x20)!.Pixels[0]);

        renderer.Draw(graphics.LowerFrame(clock.NowMs + 50));
        Assert.Equal(new byte[] { 10, 10, 10, 10 }, Reds());
        FrameDescription frame = graphics.LowerFrame(clock.NowMs + 150);
        Assert.True(frame.ScreenTransition!.Patterned);
        Assert.Equal([new FrameRect(2, 0, 4, 2)], frame.ScreenTransition.Reveal);
        renderer.Draw(frame);
        Assert.Equal(new byte[] { 10, 10, 200, 200 }, Reds());
        renderer.Draw(graphics.LowerFrame(clock.NowMs + 250));
        Assert.Equal(new byte[] { 200, 200, 200, 200 }, Reds());
        Assert.False(graphics.ScreenTransitionDue(clock.NowMs + 299));
        Assert.True(graphics.ScreenTransitionDue(clock.NowMs + 300));
    }

    [Fact]
    public void AnEffectSkipCopiesItsWrappedCountOrFinishes()
    {
        // SC2740's transition: a skip copies 16 more tiles, a period's worth, and brings the end one period nearer.
        (Graphics graphics, FrameClock clock) = SurfaceFiveOverTen(1280, 720, SeedOne());
        graphics.StartSurfaceTileReveal(new SurfaceTileTransitionRequest(5, 8, 16, 16, 4), forceEndpoint: false);
        Assert.Equal(clock.NowMs + 1808, graphics.ScreenTransitionDueAtMs);

        Assert.True(graphics.SkipScreenTransition());
        Assert.Equal(clock.NowMs + 1800, graphics.ScreenTransitionDueAtMs);
        Assert.Equal(16 + 16, graphics.LowerFrame(clock.NowMs + 8).ScreenTransition!.Reveal.Count);
        Assert.False(graphics.ScreenTransitionDue(clock.NowMs));

        // A step whose count is past the tiles left finishes; one whose count wraps negative copies nothing.
        (graphics, clock) = SurfaceFiveOverTen(64, 32, SeedOne());
        graphics.StartSurfaceTileReveal(new SurfaceTileTransitionRequest(5, 8, 16, 1, 4), forceEndpoint: false);
        Assert.True(graphics.SkipScreenTransition());
        Assert.True(graphics.ScreenTransitionDue(clock.NowMs));

        (graphics, clock) = SurfaceFiveOverTen(64, 32, SeedOne());
        graphics.StartSurfaceTileReveal(new SurfaceTileTransitionRequest(5, 8, 16, 8, 4), forceEndpoint: false);
        Assert.False(graphics.SkipScreenTransition());
        Assert.Equal(clock.NowMs + 16, graphics.ScreenTransitionDueAtMs);   // 8 / 8 + 1 periods
    }

    // ---- the handler ----

    private static (VirtualMachine Vm, RecordingWaits Host) Run(bool fastForward, Sys4LogicalCanvas screen,
                                                                params Operand[][] ops)
    {
        OpcodeTable table = OpcodeTableJson.Load(Paths.OpcodesJson, "SYS4450");
        var instructions = ops.Select(operands => (Op, operands)).ToList();
        instructions.Add((0x2, Array.Empty<Operand>()));
        var host = new RecordingWaits();
        var vm = new VirtualMachine(ScriptAssembler.Assemble(table, "TILES.BIN", instructions, []), table, host,
                                    build: EngineBuilds.Age460B,
                                    skipAndAuto: fastForward ? TestSkipAndAuto.HoldingFastForward() : null,
                                    graphics: new Graphics(null, new FrameClock(), screen));
        vm.Run();
        return (vm, host);
    }

    private static readonly Sys4LogicalCanvas Screen = new(1280, 720);

    [Fact]
    public void TheOpcodeBeginsWhatBeginTakesAndTracesWhatItRefuses()
    {
        (VirtualMachine vm, RecordingWaits host) = Run(false, Screen,
            [I(2), I(8), I(16), I(16), I(4)],              // SC2740's
            [I(2), I(8), I(16), I(16), I(5)],              // the handler traces the style
            [I(2), I(8), I(0), I(16), I(0)],               // begin: a tile of 0
            [I(2), I(8), I(48 * 7), I(16), I(0)],          // begin: it divides neither side
            [I(2), I(8), I(16), I(0), I(0)]);              // begin: a step of 0

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(new SurfaceTileTransitionRequest(2, 8, 16, 16, 4), Assert.Single(host.SurfaceTileTransitions));
        Assert.False(Assert.Single(host.SurfaceTileForceEndpoints));
        Assert.Collection(host.Warnings,
            warning => Assert.Contains("「関数：ComEfRB エラー：Typeは0から4の間にしてください」", warning),
            warning => Assert.Contains("ブロックサイズが不正です", warning),
            warning => Assert.Contains("分割サイズが不正です", warning),
            warning => Assert.Contains("１ループあたりのブロック表示数が不正です", warning));
    }

    [Fact]
    public void UnderFastForwardItFinishesOnTheSurfaceWhateverItsTiles()
    {
        (VirtualMachine vm, RecordingWaits host) = Run(true, Screen, [I(2), I(8), I(0), I(0), I(4)]);

        Assert.Equal("exit", vm.HaltReason);
        Assert.Empty(host.Warnings);
        Assert.True(Assert.Single(host.SurfaceTileForceEndpoints));

        // With no screen there is no tile to show: it finishes on the surface too.
        (vm, host) = Run(false, new Sys4LogicalCanvas(0, 0), [I(2), I(8), I(16), I(16), I(4)]);
        Assert.Equal("exit", vm.HaltReason);
        Assert.True(Assert.Single(host.SurfaceTileForceEndpoints));
    }

    [Theory]
    [InlineData(-16, 16, 4, "a tile of -16")]
    [InlineData(16, -1, 4, "a step of -1 tiles")]
    [InlineData(1280, 16, 2, "a tile of 1280 leaves no row")]
    public void WhatNativeCannotRunHalts(long tile, long step, long style, string reason)
    {
        (VirtualMachine vm, RecordingWaits host) = Run(false, Screen, [I(2), I(8), I(tile), I(step), I(style)]);

        Assert.StartsWith("tile-transition-unrunnable: TILES.BIN@0x0 ", vm.HaltReason);
        Assert.Contains(reason, vm.HaltReason);
        Assert.Empty(host.SurfaceTileTransitions);
    }
}
