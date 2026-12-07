using System.Buffers.Binary;
using Ome.Engine.Devices;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Persistence;
using Ome.Engine.Profiles;
using Ome.Engine.Sys4;
using Ome.Engine.Vm;
using Xunit;

[Collection("Sys4TextEncoding")]
public class EushullyFullCatalogTests
{
    [Fact]
    public void All24EushullyAndAnastasiaProfilesLoadWithFullOpcodeCoverage()
    {
        var profiles = GameProfileRegistry.BuiltIn.Profiles;
        Assert.Equal(24, profiles.Length);

        var expectedIds = new[]
        {
            "bg2", "genrin2", "kuutei", "meishoku", "tayuuta", "mahou",
            "soukai1", "bg0", "himegari", "soukai2", "verita", "verita-gaiden",
            "eien", "kamidori", "arterial", "koukaku", "ladea", "rhapsody",
            "sankai", "amayui", "fukan", "tenmei", "labyrinth", "hyakusen",
        };
        foreach (string id in expectedIds)
            Assert.NotNull(GameProfileRegistry.BuiltIn.Find(id));

        foreach (GameProfileManifest profile in profiles)
        {
            EngineBuild build = EngineBuilds.ForProfile(profile);
            OpcodeTable table = OpcodeTableJson.LoadEmbedded(build.AbiId);
            Assert.True(table.Count > 100, $"{profile.Id} ABI {build.AbiId} has too few opcodes");

            var missing = table.Entries
                .Where(def => !VirtualMachine.Implements(table, def.Opcode))
                .Select(def => $"0x{def.Opcode:x}:{def.CanonicalLabel}")
                .ToArray();
            Assert.True(missing.Length == 0,
                $"Profile '{profile.Id}' (ABI {build.AbiId}) has unimplemented opcodes: {string.Join(", ", missing)}");
        }
    }

    [Fact]
    public void SharedCatalogRevisionsDisambiguateByTitleAndBankDimensions()
    {
        string[] s4ic424Ids = ["verita", "verita-gaiden", "eien", "soukai2"];
        var s4ic424Banks = new HashSet<string>();
        foreach (string id in s4ic424Ids)
        {
            GameProfileManifest profile = GameProfileRegistry.BuiltIn.Find(id)!;
            var selected = GameProfileSelection.Resolve([], profile.CatalogIdentities[0]);
            Assert.Equal(id, selected.Profile.Id);
            Assert.True(s4ic424Banks.Add(string.Join(",", profile.Persistence.BankDimensions.ToArray())),
                $"Duplicate bankDimensions for S4IC424 profile {id}");
        }

        string[] s3ic324Ids = ["meishoku", "tayuuta", "mahou"];
        var s3ic324Banks = new HashSet<string>();
        foreach (string id in s3ic324Ids)
        {
            GameProfileManifest profile = GameProfileRegistry.BuiltIn.Find(id)!;
            var selected = GameProfileSelection.Resolve([], profile.CatalogIdentities[0]);
            Assert.Equal(id, selected.Profile.Id);
            Assert.True(s3ic324Banks.Add(string.Join(",", profile.Persistence.BankDimensions.ToArray())),
                $"Duplicate bankDimensions for S3IC324 profile {id}");
        }
    }

    [Fact]
    public void Sys3DrawMode0BlitsDimsAndLowersPrimarySurfacePixels()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS3324");
        static Operand I(long v) => new(0, v);

        // Create 64x64 surface 3 (blue) and 32x32 surface 5 (red), blit 5 -> 3 at (8,8),
        // tint (8,8,16,16) by 8/16 toward black, dirty-present (0,0,64,64) from 3 -> 0, flip & exit.
        Script script = ScriptAssembler.Assemble(
            table,
            "SYSTEM3.BIN",
            [
                (0x00d, [I(3), I(64), I(64), I(0)]),
                (0x00d, [I(5), I(32), I(32), I(0)]),
                (0x020, [I(3), I(0), I(0), I(64), I(64), I(0x0000ff)]),
                (0x020, [I(5), I(0), I(0), I(32), I(32), I(0xff0000)]),
                (0x011, [I(5), I(3), I(0), I(0), I(32), I(32), I(8), I(8), I(1)]),
                (0x01e, [I(3), I(3), I(8), I(8), I(16), I(16), I(8), I(0x000000)]),
                (0x015, [I(3), I(0), I(0), I(64), I(64)]),
                (0x014, []),
                (0x002, []),
            ],
            []);

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(64, 64);
        var graphics = new Graphics(null, clock, canvas) { DrawMode = 0 };
        var waits = new HeadlessWaits();
        var vm = new VirtualMachine(script, table, waits, new VmOptions(), graphics: graphics,
            build: EngineBuilds.Age332I);
        vm.Run();
        Assert.Equal("exit", vm.HaltReason);

        var renderer = new ReferenceRenderer(canvas);
        FrameDescription frame = graphics.LowerFrame(clock.NowMs);
        Assert.Single(frame.Items);
        renderer.Draw(frame);

        // (2, 2): untouched blue background (0, 0, 255)
        int bgOff = (2 * 64 + 2) * 4;
        Assert.Equal((0, 0, 255), (renderer.Pixels[bgOff], renderer.Pixels[bgOff + 1], renderer.Pixels[bgOff + 2]));

        // (30, 30): blitted red rect (255, 0, 0)
        int redOff = (30 * 64 + 30) * 4;
        Assert.Equal((255, 0, 0), (renderer.Pixels[redOff], renderer.Pixels[redOff + 1], renderer.Pixels[redOff + 2]));

        // (10, 10): 50%-dimmed red rect (~127, 0, 0)
        int dimOff = (10 * 64 + 10) * 4;
        Assert.InRange(renderer.Pixels[dimOff], 126, 128);
        Assert.Equal(0, renderer.Pixels[dimOff + 1]);
        Assert.Equal(0, renderer.Pixels[dimOff + 2]);
    }

    [Fact]
    public void Sys3DrawMode0PreCreatesSystemSurfaces012AndFlipsSlot1To0PreservingSlot2()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS3324");
        static Operand I(long v) => new(0, v);

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(64, 64);
        var graphics = new Graphics(null, clock, canvas) { DrawMode = 0 };

        // DrawMode = 0 must pre-create implicit DirectDraw system surfaces 0, 1, 2 at canvas size (opaque black).
        for (int slot = 0; slot <= 2; slot++)
        {
            Assert.Equal((64, 64), graphics.SurfaceSize(slot));
            RgbaImage? px = graphics.SurfacePixels(slot);
            Assert.NotNull(px);
            Assert.Equal((0, 0, 0, 255), (px!.Pixels[0], px.Pixels[1], px.Pixels[2], px.Pixels[3]));
        }

        // Emulate bg2 TITLE.BIN draw flow: load/fill into slot 43 (green) and slot 44 (red),
        // blit 43 -> 2 (backup) and 43 -> 1 (backbuffer), blit 44 -> 1 at (8,8), then flip 0x00c (1 -> 0).
        Script script = ScriptAssembler.Assemble(
            table,
            "TITLE.BIN",
            [
                (0x00d, [I(43), I(64), I(64), I(0)]),
                (0x00d, [I(44), I(32), I(32), I(0)]),
                (0x020, [I(43), I(0), I(0), I(64), I(64), I(0x00ff00)]),
                (0x020, [I(44), I(0), I(0), I(32), I(32), I(0xff0000)]),
                (0x011, [I(43), I(2), I(0), I(0), I(64), I(64), I(0), I(0), I(0)]),
                (0x011, [I(43), I(1), I(0), I(0), I(64), I(64), I(0), I(0), I(0)]),
                (0x011, [I(44), I(1), I(0), I(0), I(32), I(32), I(8), I(8), I(0)]),
                (0x00c, []),
                (0x002, []),
            ],
            []);

        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(), graphics: graphics,
            build: EngineBuilds.Age332I);
        vm.Run();
        Assert.Equal("exit", vm.HaltReason);

        var renderer = new ReferenceRenderer(canvas);
        renderer.Draw(graphics.LowerFrame(clock.NowMs));

        // Slot 0 (primary) received slot 1: green at (2, 2), red at (16, 16).
        int bgOff = (2 * 64 + 2) * 4;
        int fgOff = (16 * 64 + 16) * 4;
        Assert.Equal((0, 255, 0), (renderer.Pixels[bgOff], renderer.Pixels[bgOff + 1], renderer.Pixels[bgOff + 2]));
        Assert.Equal((255, 0, 0), (renderer.Pixels[fgOff], renderer.Pixels[fgOff + 1], renderer.Pixels[fgOff + 2]));

        // Slot 2 (backup) stayed untouched pure green even at (16, 16).
        RgbaImage slot2 = graphics.SurfacePixels(2)!;
        Assert.Equal((0, 255, 0), (slot2.Pixels[fgOff], slot2.Pixels[fgOff + 1], slot2.Pixels[fgOff + 2]));

        // Guarded release under DrawMode=0 must not destroy system slots 0, 1, 2.
        graphics.ReleaseSurface(1);
        graphics.ReleaseSurfaceRange(0, 10);
        for (int slot = 0; slot <= 2; slot++)
            Assert.Equal((64, 64), graphics.SurfaceSize(slot));
    }

    [Fact]
    public void Sys3Op014AfterFadeOutToBlackDoesNotOverwriteBlackSlot0WithStaleSlot1()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS3324");

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(32, 32);
        var graphics = new Graphics(null, clock, canvas) { DrawMode = 0 };

        // Draw green into backbuffer slot 1 and flip 0x00c -> slot 0 is green (and slot 1 still holds stale green).
        graphics.FillSurfaceRect(new SurfaceRectFill(1, 0, 0, 32, 32, 255, 0x00ff00));
        graphics.DirectFlipPrimarySurface();
        RgbaImage beforeFade = graphics.SurfacePixels(0)!;
        Assert.Equal((0, 255, 0), (beforeFade.Pixels[0], beforeFade.Pixels[1], beforeFade.Pixels[2]));

        // Start 0x022 FadeOutToBlack on slot 0 (non-forced): source snapshot must stay green during fade while slot 0
        // syncs to black via CoW without corrupting the source snapshot.
        graphics.StartSurfaceBlackFade(0, 16, SurfaceBlackFadeDirection.ToBlack, forceEndpoint: false);
        var renderer = new ReferenceRenderer(canvas);
        renderer.Draw(graphics.LowerFrame(clock.NowMs)); // progress = 0.0 -> still green!
        Assert.Equal((0, 255, 0), (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2]));

        // Finish transition -> slot 0 is black, while stale slot 1 is still green.
        graphics.ForceScreenTransition();
        renderer.Draw(graphics.LowerFrame(clock.NowMs));
        Assert.Equal((0, 0, 0), (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2]));

        // Execute 0x014 (OpSys3FlipPrimary): must present primary slot 0 WITHOUT copying stale green slot 1 -> 0!
        Script script = ScriptAssembler.Assemble(table, "LOGO.BIN", [(0x014, []), (0x002, [])], []);
        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(), graphics: graphics,
            build: EngineBuilds.Age332I);
        vm.Run();
        Assert.Equal("exit", vm.HaltReason);

        renderer.Draw(graphics.LowerFrame(clock.NowMs));
        Assert.Equal((0, 0, 0), (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2]));
    }

    [Fact]
    public void Sys3DrawMode0PatternTileAndMosaicTransitionsSnapshotSlot0AndSyncPrimary()
    {
        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(32, 32);
        var graphics = new Graphics(null, clock, canvas) { DrawMode = 0 };
        var renderer = new ReferenceRenderer(canvas);

        // Pattern reveal: slot 0 = red, slot 1 = blue -> start reveal at period 0 must show red (source), end shows blue.
        graphics.FillSurfaceRect(new SurfaceRectFill(0, 0, 0, 32, 32, 255, 0xff0000));
        graphics.FillSurfaceRect(new SurfaceRectFill(1, 0, 0, 32, 32, 255, 0x0000ff));
        graphics.StartSurfacePatternReveal(new SurfacePatternTransitionRequest(1, 16, 4, SurfacePatternTransitionMode.WipeLeftToRight),
            forceEndpoint: false);
        renderer.Draw(graphics.LowerFrame(clock.NowMs));
        Assert.Equal((255, 0, 0), (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2]));
        graphics.ForceScreenTransition();
        renderer.Draw(graphics.LowerFrame(clock.NowMs));
        Assert.Equal((0, 0, 255), (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2]));
        // Normal frame after transition draws synced slot 0 (blue).
        renderer.Draw(graphics.LowerFrame(clock.NowMs));
        Assert.Equal((0, 0, 255), (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2]));

        // Tile reveal: slot 0 = blue, slot 1 = green -> period 0 shows blue, end shows green in slot 0.
        graphics.FillSurfaceRect(new SurfaceRectFill(1, 0, 0, 32, 32, 255, 0x00ff00));
        graphics.StartSurfaceTileReveal(new SurfaceTileTransitionRequest(1, 16, 8, 1, 0), forceEndpoint: false);
        renderer.Draw(graphics.LowerFrame(clock.NowMs));
        Assert.Equal((0, 0, 255), (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2]));
        graphics.ForceScreenTransition();
        renderer.Draw(graphics.LowerFrame(clock.NowMs));
        Assert.Equal((0, 255, 0), (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2]));
        renderer.Draw(graphics.LowerFrame(clock.NowMs));
        Assert.Equal((0, 255, 0), (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2]));

        // Mosaic: slot 0 = green -> slot 1 = white.
        graphics.FillSurfaceRect(new SurfaceRectFill(1, 0, 0, 32, 32, 255, 0xffffff));
        graphics.StartSurfaceMosaic(0, 1, 16, forceEndpoint: false);
        renderer.Draw(graphics.LowerFrame(clock.NowMs));
        Assert.Equal((0, 255, 0), (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2]));
        graphics.ForceScreenTransition();
        renderer.Draw(graphics.LowerFrame(clock.NowMs));
        Assert.Equal((255, 255, 255), (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2]));
        renderer.Draw(graphics.LowerFrame(clock.NowMs));
        Assert.Equal((255, 255, 255), (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2]));
    }

    [Fact]
    public void Sys3DirectAdvTextRunsWithoutRetainedObjectBinding()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS3324");
        static Operand I(long v) => new(0, v);
        static Operand S(long off) => new(2, off);

        Script script = ScriptAssembler.Assemble(
            table,
            "SYSTEM3.BIN",
            [
                (0x00d, [I(2), I(320), I(240), I(0)]),
                (0x00d, [I(3), I(320), I(240), I(0)]),
                (0x070, [I(1), I(300), I(100), I(10), I(120)]),
                (0x1c2, [I(1), I(2)]),
                (0x1c3, [I(1), I(3)]),
                (0x084, [I(1)]),
                (0x06e, [I(1), S(0)]),
                (0x002, []),
            ],
            ["こんにちは"]);

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(320, 240);
        var graphics = new Graphics(null, clock, canvas) { DrawMode = 0 };
        var skip = SkipAndAuto.WithSystemClock(new SkipAndAutoSettings(
            CancelMessageSkipOnClick: 0, CoexistMessageSkip: false,
            FastForwardOpMicroseconds: SkipAndAutoSettings.NativeFastForwardOpMicroseconds,
            FastForwardPageMicroseconds: SkipAndAutoSettings.NativeFastForwardPageMicroseconds));
        var text = TextManager.Headless(graphics, skip, clock);
        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(),
            graphics: graphics, text: text, skipAndAuto: skip, build: EngineBuilds.Age332I);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Contains(text.Emitted, e => e.Text == "こんにちは");
    }

    [Fact]
    public void Sys3AciDecoderAndMaskedBlendComputeExpectedPixels()
    {
        // Build a minimal 2x2 ACIF mask: alpha = [0, 128, 255, 64] (uncompressed: expanded == packed == 4)
        byte[] aci = new byte[0x24 + 4];
        "ACIF"u8.CopyTo(aci);
        BinaryPrimitives.WriteInt32LittleEndian(aci.AsSpan(0x04, 4), 2);
        BinaryPrimitives.WriteInt32LittleEndian(aci.AsSpan(0x0c, 4), 4);
        BinaryPrimitives.WriteInt32LittleEndian(aci.AsSpan(0x10, 4), 2);
        BinaryPrimitives.WriteInt32LittleEndian(aci.AsSpan(0x14, 4), 2);
        BinaryPrimitives.WriteInt32LittleEndian(aci.AsSpan(0x18, 4), 4);
        BinaryPrimitives.WriteInt32LittleEndian(aci.AsSpan(0x1c, 4), 4);
        BinaryPrimitives.WriteInt32LittleEndian(aci.AsSpan(0x20, 4), 4);
        aci[0x24] = 0;
        aci[0x25] = 128;
        aci[0x26] = 255;
        aci[0x27] = 64;

        AciMask mask = AciDecoder.Decode(aci, "SO023.ACI");
        Assert.Equal(2, mask.Width);
        Assert.Equal(2, mask.Height);

        var src = new RgbaImage(2, 2, new byte[16]);
        var bg = new RgbaImage(2, 2, new byte[16]);
        var dst = new RgbaImage(2, 2, new byte[16]);
        RgbaSurfaceOps.FillRect(src, 0, 0, 2, 2, 255, 0xff0000);
        RgbaSurfaceOps.FillRect(bg, 0, 0, 2, 2, 255, 0x0000ff);

        Assert.True(RgbaSurfaceOps.MaskedBlendOver(mask, src, bg, dst, 0, 0, 2, 2, 0, 0, 0, 0));
        // Pixel 0 (alpha 0): pure bg blue
        Assert.Equal((0, 0, 255), (dst.Pixels[0], dst.Pixels[1], dst.Pixels[2]));
        // Pixel 2 (alpha 255): pure src red
        Assert.Equal((255, 0, 0), (dst.Pixels[8], dst.Pixels[9], dst.Pixels[10]));
        // Pixel 1 (alpha 128): ~half red, ~half blue
        Assert.InRange(dst.Pixels[4], 126, 130);
        Assert.InRange(dst.Pixels[6], 125, 129);
    }

    [Fact]
    public void Sys3MaskedBlendReadsBackgroundAtItsOwnOrigin()
    {
        // 2x3 mask: transparent top-left/bottom-right, opaque elsewhere.
        var mask = new AciMask(2, 3, [0, 255, 255, 255, 255, 0]);
        var src = new RgbaImage(2, 3, new byte[2 * 3 * 4]);
        RgbaSurfaceOps.FillRect(src, 0, 0, 2, 3, 255, 0xff0000);
        // The saved background is only as large as the blitted rect: (dx, dy) lies outside it.
        var bg = new RgbaImage(2, 3, new byte[2 * 3 * 4]);
        RgbaSurfaceOps.FillRect(bg, 0, 0, 2, 3, 255, 0x00ff00);
        var dst = new RgbaImage(8, 8, new byte[8 * 8 * 4]);

        Assert.True(RgbaSurfaceOps.MaskedBlendOver(mask, src, bg, dst, 0, 0, 2, 3, 5, 4, 0, 0));

        (byte, byte, byte) Px(int x, int y)
        {
            int o = (y * dst.Width + x) * 4;
            return (dst.Pixels[o], dst.Pixels[o + 1], dst.Pixels[o + 2]);
        }
        Assert.Equal(((byte)0, (byte)255, (byte)0), Px(5, 4));
        Assert.Equal(((byte)255, (byte)0, (byte)0), Px(6, 4));
        Assert.Equal(((byte)255, (byte)0, (byte)0), Px(5, 6));
        // The last row is blended too instead of being clipped by the background's height at dy.
        Assert.Equal(((byte)0, (byte)255, (byte)0), Px(6, 6));
        Assert.Equal(((byte)0, (byte)0, (byte)0), Px(4, 4));
    }

    [Fact]
    public void Sys3MaskedBlendInPlaceReadsShiftedBackgroundBeforeWriting()
    {
        var mask = new AciMask(2, 1, [0, 0]);
        var src = new RgbaImage(2, 1, new byte[8]);
        var surface = new RgbaImage(4, 1, new byte[16]);
        RgbaSurfaceOps.FillRect(surface, 0, 0, 1, 1, 255, 0x0000ff);
        RgbaSurfaceOps.FillRect(surface, 1, 0, 1, 1, 255, 0x00ff00);

        // bg == dst, background one pixel left of the destination: each output pixel copies the original neighbour.
        Assert.True(RgbaSurfaceOps.MaskedBlendOver(mask, src, surface, surface, 0, 0, 2, 1, 1, 0, 0, 0));
        Assert.Equal((0, 0, 255), (surface.Pixels[4], surface.Pixels[5], surface.Pixels[6]));
        Assert.Equal((0, 255, 0), (surface.Pixels[8], surface.Pixels[9], surface.Pixels[10]));
    }

    [Fact]
    public void Sys3NumberedSaveV2RoundTripsFramesAndGlobals()
    {
        var frame = new NativeSavedScriptFrame(-1, 0, [10, 20], 30, -1);
        var state = NativeNumberedSaveCodec.Empty([frame]) with
        {
            BgmTrackId = 7,
            IntegerGlobals = [11, 22, 33],
            FloatGlobals = [0],
            StringGlobals = ["戦女神2", "空帝戦騎"],
            PointerGlobals = [0],
            FloatPointers = [0],
            StringPointers = [0],
        };

        byte[] encoded = NativeNumberedSaveCodec.Encode(state, saveVersion1: 2);
        Assert.True(encoded.Length < 0x5304, "V2 save should omit SYS4's 20KB D3D9 surface table");

        NativeNumberedSaveState decoded = NativeNumberedSaveCodec.Decode(encoded, saveVersion1: 2);
        Assert.Equal(7, decoded.BgmTrackId);
        Assert.Equal([11, 22, 33], decoded.IntegerGlobals);
        Assert.Equal(["戦女神2", "空帝戦騎"], decoded.StringGlobals);
        Assert.Single(decoded.Frames);
        Assert.Equal([10, 20], decoded.Frames[0].ReturnIndices);
    }

    [Fact]
    public void LateSys4D2DShapesRenderNonZeroPixels()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4485");
        static Operand I(long v) => new(0, v);
        static Operand F(float v) => new(1, unchecked((uint)BitConverter.SingleToInt32Bits(v)));

        Script script = ScriptAssembler.Assemble(
            table,
            "SYSTEM4.BIN",
            [
                (0x384, [I(1), I(255), I(0x00ff00)]),
                (0x390, [I(100), I(1), F(32f), F(32f), F(16f), F(16f), F(0f)]),
                (0x002, []),
            ],
            []);

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(64, 64);
        var graphics = new Graphics(null, clock, canvas);
        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(),
            graphics: graphics, build: EngineBuilds.Age485S);
        vm.Run();
        Assert.Equal("exit", vm.HaltReason);

        var renderer = new ReferenceRenderer(canvas);
        renderer.Draw(graphics.LowerFrame(clock.NowMs));
        int center = (32 * 64 + 32) * 4;
        Assert.Equal((0, 255, 0), (renderer.Pixels[center], renderer.Pixels[center + 1], renderer.Pixels[center + 2]));
    }

    [Fact]
    public void FukanExtendedAgercMapSupports1000WallsAndCalcSymParams()
    {
        Assert.True(AgercMap.HasExport("_CalcSymParams@20", nameLengthExport: true, extendedMap: true));
        Assert.True(AgercMap.HasExport("_SetSymScout@20", nameLengthExport: true, extendedMap: true));
        Assert.False(AgercMap.HasExport("_CalcSymParams@20", nameLengthExport: false, extendedMap: false));

        var map = new AgercMap();
        map.EnableExtendedLayout();
        var init = map.Call("_InitRect@20", new int[16]);
        Assert.Equal(AgercCallStatus.Done, init.Status);

        int[] cells = new int[16];
        cells[0] = 60; // fps
        cells[3] = 100; // playerX
        cells[4] = 100; // playerY
        cells[5] = 16;  // radius
        var calc = map.Call("_CalcSymParams@20", cells);
        Assert.Equal(AgercCallStatus.Done, calc.Status);
    }

    [Fact]
    public void Sys5SaveContainersSharedProfileReadTextAndOp264RoundTrip()
    {
        // 1. S5SD container + SharedProfile UTF-16LE keys/strings round-trip
        var ts = new NativeSystemTime(2026, 12, 6, 6, 12, 34, 56, 0);
        var identity = new NativeSaveIdentity(
            NativeSaveMagic.S5SD,
            EngineBuilds.Age502.Rules.Saves.CompatibilityId,
            "万千定数孤注破晓之刻",
            SaveVersion1: 3,
            SaveVersion2: 30,
            LegacyGameIds: ["百千の定にかわたれし剋"]);
        var metadata = identity.CreateMetadata(ts, 1234);
        var sharedPayload = new SharedProfilePayload(
            catalogCompatibilityValues: [1u, 2u, 3u],
            integerCells: [new KeyValuePair<int, uint>(0x10, 999u), new KeyValuePair<int, uint>(0x1234, 42u)],
            stringCells: [new KeyValuePair<int, string>(0x20, "百千の定にかわたれし剋"), new KeyValuePair<int, string>(0x21, "万千定数")],
            extendedSelectorCounts: new uint[SharedProfilePayloadCodec.ExtendedSelectorCount],
            extendedValues: [1u, 2u]);

        byte[] logical = SharedProfilePayloadCodec.Encode(sharedPayload, metadata);
        byte[] container = NativeSaveContainerCodec.Encode(logical, metadata);
        NativeSaveMetadata headerOnly = NativeSaveContainerCodec.ReadMetadata(container);
        Assert.Equal(NativeSaveMagic.S5SD, headerOnly.Magic);
        Assert.Equal("万千定数孤注破晓之刻", headerOnly.GameId);
        Assert.Equal(3, headerOnly.SaveVersion1);
        Assert.Equal(30, headerOnly.SaveVersion2);

        NativeSaveDocument decodedDoc = NativeSaveContainerCodec.Decode(container);
        identity.Validate(decodedDoc.Metadata);
        SharedProfilePayload decodedShared = SharedProfilePayloadCodec.Decode(decodedDoc.Payload, decodedDoc.Metadata);
        Assert.Equal(999u, decodedShared.IntegerCells[0x10]);
        Assert.Equal(42u, decodedShared.IntegerCells[0x1234]);
        Assert.Equal("百千の定にかわたれし剋", decodedShared.StringCells[0x20]);
        Assert.Equal("万千定数", decodedShared.StringCells[0x21]);

        // 2. UTF-16LE S3RT ReadTextDatabase round-trip
        var rtSnap = new ReadTextDatabaseSnapshot([new ReadTextScriptRecord(0x00000005u, [1u, 0u, 1u])]);
        byte[] rtBytes = ReadTextDatabaseCodec.Encode(rtSnap, identity);
        Assert.Equal((byte)'S', rtBytes[0]);
        Assert.Equal(0, rtBytes[1]);
        ReadTextDatabaseSnapshot rtDecoded = ReadTextDatabaseCodec.Decode(rtBytes, identity);
        Assert.Equal([1u, 0u, 1u], rtDecoded.Records[0x00000005u]);

        // 3. Opcode 0x264 (set-translation-loop) one-way sawtooth sampling
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS5502");
        static Operand I(long v) => new(0, v);
        static Operand F(float v) => new(1, unchecked((uint)BitConverter.SingleToInt32Bits(v)));
        Script script = ScriptAssembler.Assemble(
            table,
            "SYSTEM5.BIN",
            [
                (0x264, [I(10), I(1000), F(100f), F(0f), F(0f)]),
                (0x002, []),
            ],
            []);
        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(64, 64);
        var graphics = new Graphics(null, clock, canvas);
        graphics.CreateSurface(1, 16, 16);
        graphics.State.BindDraw(10, 1, 0, 0, 16, 16, 0, 0);
        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(),
            graphics: graphics, build: EngineBuilds.Age502);
        vm.Run();
        Assert.Equal("exit", vm.HaltReason);

        // First render seeds TranslationCycleStartMs at t=0 -> weight = 0.0
        var f0 = graphics.State.SnapshotVisibleObjects(0);
        Assert.Single(f0);
        Assert.Equal(0.0, f0[0].TranslationCycle.TranslateX, precision: 3);
        // At t=750ms of 1000ms sawtooth (unlike ping-pong which would be 0.5), weight = 0.75 -> X = 75.0
        var f750 = graphics.State.SnapshotVisibleObjects(750);
        Assert.Equal(75.0, f750[0].TranslationCycle.TranslateX, precision: 3);
        // At t=1250ms -> wraps cleanly to weight = 0.25 -> X = 25.0
        var f1250 = graphics.State.SnapshotVisibleObjects(1250);
        Assert.Equal(25.0, f1250[0].TranslationCycle.TranslateX, precision: 3);
    }

    [Fact]
    public void MaiHhWordMaiSlotFloor0x889FDecodesRealFukanWordMaiIfPresent()
    {
        // Test synthetic bitmap with a Simplified Chinese char absent from CP932 ('汉' U+6C49):
        // under MaiHH.dll's 0x889F floor, Pass-2 must assign a free SJIS code >= 0x889F and round-trip cleanly.
        byte[] bitmap = new byte[0x10000];
        bitmap[0x6C49] = 1; // '汉' (U+6C49, not in CP932)
        try
        {
            int mapped = Sys4TextEncoding.SetWordMaiTable(bitmap, slotFloor: 0x889F);
            Assert.Equal(1, mapped);
            byte[] encoded = Sys4TextEncoding.Replacing.GetBytes("汉");
            Assert.Equal(2, encoded.Length);
            int code = (encoded[0] << 8) | encoded[1];
            Assert.True(code >= 0x889F, $"Expected MaiHH Pass-2 slot >= 0x889F, got 0x{code:X4}");
            string decoded = Sys4TextEncoding.Replacing.GetString(encoded);
            Assert.Equal("汉", decoded);
        }
        finally
        {
            Sys4TextEncoding.ClearWordMaiTable();
        }
    }
}
