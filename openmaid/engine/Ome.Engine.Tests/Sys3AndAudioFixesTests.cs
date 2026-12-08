using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using Ome.Engine.Devices;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Persistence;
using Ome.Engine.Sys4;
using Ome.Engine.Text;
using Ome.Engine.Vm;
using Xunit;

public class Sys3AndAudioFixesTests
{
    private const int T_IMM = 0, T_STR = 2, T_GINT = 3;
    private static Operand I(long v) => new(T_IMM, v);
    private static Operand S(long off) => new(T_STR, off);
    private static Operand G(int addr) => new(T_GINT, addr);

    private sealed class MemoryAssetStore(Dictionary<string, byte[]> files) : IAssetStore
    {
        public Stream Open(AssetEntry entry) => new MemoryStream(ReadAll(entry));
        public byte[] ReadAll(AssetEntry entry) => files[entry.Name];
        public (byte[] Bytes, bool Png) ReadImage(AssetEntry entry)
        {
            byte[] bytes = ReadAll(entry);
            bool isPng = bytes.Length >= 4 && bytes[0] == 0x89 && bytes[1] == (byte)'P'
                         && bytes[2] == (byte)'N' && bytes[3] == (byte)'G';
            return (bytes, isPng);
        }
    }

    private static bool HasNonBlackRgb(RgbaImage image)
    {
        byte[] px = image.Pixels;
        for (int i = 0; i < px.Length; i += 4)
            if (px[i] != 0 || px[i + 1] != 0 || px[i + 2] != 0)
                return true;
        return false;
    }

    [Fact]
    public void Sys3Op1c2BindsBackupSurfaceAndOp1c3BindsActiveDrawSurface()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS3324");

        // Slot 2 = backup/clean backdrop (bound via 0x1c2), Slot 3 = active draw target (bound via 0x1c3).
        // Rendering text via 0x06e MUST draw onto slot 3 and leave slot 2 untouched!
        Script script = ScriptAssembler.Assemble(
            table,
            "SC0001.BIN",
            [
                (0x00d, [I(2), I(200), I(100), I(0)]),
                (0x00d, [I(3), I(200), I(100), I(0)]),
                (0x070, [I(1), I(180), I(80), I(8), I(8)]),
                (0x1c2, [I(1), I(2)]),
                (0x1c3, [I(1), I(3)]),
                (0x084, [I(1)]),
                (0x06e, [I(1), S(0)]),
                (0x002, []),
            ],
            ["ＡＢ"]);

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(200, 100);
        var graphics = new Graphics(null, clock, canvas) { DrawMode = 0 };
        var skip = SkipAndAuto.WithSystemClock();
        var text = new TextManager(graphics, skip, clock, TestText.Glyphs(TestText.Square()), RubyLayoutRules.FixedOffsets);
        text.Style = text.Style with { PrimaryFontSize = 16, TextColor = 0x00ff_ffff };
        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(),
                                    graphics: graphics, text: text, skipAndAuto: skip, build: EngineBuilds.Age332I);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Contains(text.Emitted, e => e.Text == "ＡＢ");
        RgbaImage backup = graphics.SurfacePixels(2)!;
        RgbaImage active = graphics.SurfacePixels(3)!;
        Assert.False(HasNonBlackRgb(backup), "0x1c2 backup surface must NOT receive active ADV text");
        Assert.True(HasNonBlackRgb(active), "0x1c3 active draw surface MUST receive ADV text glyphs");
    }

    [Fact]
    public void Sys3Op013ReturnsSurfaceDimensionsAndBppWithoutMutatingColorKey()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS3324");

        // Create 120x80 surface in slot 5, assign green colorkey 0x00ff00, fill (0,0) green and (1,0) red,
        // query 0x013 on slot 5 and absent slot 99, then blit 5 -> 3 (blue) with arg8=0 (transparent).
        Script script = ScriptAssembler.Assemble(
            table,
            "PORTRAIT.BIN",
            [
                (0x00d, [I(3), I(16), I(16), I(0)]),
                (0x020, [I(3), I(0), I(0), I(16), I(16), I(0x0000ff)]),
                (0x00d, [I(5), I(120), I(80), I(0)]),
                (0x016, [I(5), I(0x00ff00)]),
                (0x020, [I(5), I(0), I(0), I(1), I(1), I(0x00ff00)]),
                (0x020, [I(5), I(1), I(0), I(1), I(1), I(0xff0000)]),
                // Seed globals non-zero so absent-slot write of 0,0,0 is verified too.
                (0x55, [G(13), I(999)]),
                (0x55, [G(14), I(999)]),
                (0x55, [G(15), I(999)]),
                (0x013, [I(5), G(10), G(11), G(12)]),
                (0x013, [I(99), G(13), G(14), G(15)]),
                // Blit 5 -> 3 with arg8 == 0 (transparent): green pixel must stay skipped if colorkey wasn't mutated!
                (0x011, [I(5), I(3), I(0), I(0), I(2), I(1), I(0), I(0), I(0)]),
                (0x002, []),
            ],
            []);

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(16, 16);
        var graphics = new Graphics(null, clock, canvas) { DrawMode = 0 };
        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(),
                                    graphics: graphics, build: EngineBuilds.Age332I);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(120, vm.Globals[10]);
        Assert.Equal(80, vm.Globals[11]);
        Assert.Equal(32, vm.Globals[12]);
        Assert.Equal(0, vm.Globals[13]);
        Assert.Equal(0, vm.Globals[14]);
        Assert.Equal(0, vm.Globals[15]);

        RgbaImage dst = graphics.SurfacePixels(3)!;
        // (0,0) stayed blue (0,0,255) -> colorkey #00FF00 was preserved!
        Assert.Equal((0, 0, 255), (dst.Pixels[0], dst.Pixels[1], dst.Pixels[2]));
        // (1,0) received red (255,0,0).
        Assert.Equal((255, 0, 0), (dst.Pixels[4], dst.Pixels[5], dst.Pixels[6]));
    }

    [Fact]
    public void Sys3Op00aAppliesDefaultGreenColorKeyAndBlitFlagsSelectTransparency()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS3324");

        // 1) type=1 AGF (opaque 24-bit RGBA, all alpha == 255):
        //   (0,y): #00FF00 alpha=255 (DirectDraw default colorkey)
        //   (1,y): #FF0000 alpha=255 (opaque red)
        byte[] type1Rgba = new byte[4 * 2 * 4];
        // 2) type=2 ACIF alpha-channel AGF (e.g. bg2 portraits/frame, genrin2 SO007/SO029/SO075/CS*):
        //   (0,y): #00FF00 alpha=255 (opaque green inside ACIF artwork)
        //   (1,y): #FF0000 alpha=255 (opaque red)
        //   (2,y): #000000 alpha=0   (ACIF transparent pixel)
        //   (3,y): #FF0000 alpha=128 (ACIF semi-transparent red)
        byte[] type2Rgba = new byte[4 * 2 * 4];
        static void Put(byte[] buf, int x, int y, byte r, byte g, byte b, byte a)
        {
            int o = (y * 4 + x) * 4;
            buf[o] = r; buf[o + 1] = g; buf[o + 2] = b; buf[o + 3] = a;
        }
        for (int y = 0; y < 2; y++)
        {
            Put(type1Rgba, 0, y, 0, 255, 0, 255);
            Put(type1Rgba, 1, y, 255, 0, 0, 255);
            Put(type1Rgba, 2, y, 0, 255, 0, 255);
            Put(type1Rgba, 3, y, 255, 255, 0, 255);

            Put(type2Rgba, 0, y, 0, 255, 0, 255);
            Put(type2Rgba, 1, y, 255, 0, 0, 255);
            Put(type2Rgba, 2, y, 0, 0, 0, 0);
            Put(type2Rgba, 3, y, 255, 0, 0, 128);
        }
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["SYSTEM3.BIN", "TYPE1.AGF", "TYPE2.AGF"]));
        var resources = new ResourceMap(catalog, new MemoryAssetStore(new Dictionary<string, byte[]>
        {
            ["SYSTEM3.BIN"] = [],
            ["TYPE1.AGF"] = PngWriter.Write(new RgbaImage(4, 2, type1Rgba)),
            ["TYPE2.AGF"] = PngWriter.Write(new RgbaImage(4, 2, type2Rgba)),
        }));

        Script script = ScriptAssembler.Assemble(
            table,
            "SAVE.BIN",
            [
                // Load TYPE1.AGF (resId 1) -> slot 5, TYPE2.AGF (resId 2) -> slot 8 (both get default #00FF00 key).
                (0x00a, [I(1), I(5)]),
                (0x00a, [I(2), I(8)]),
                // Destinations filled with pure blue (#0000FF):
                // type=1: slot 3 (0x011 arg8=0 keyed), slot 4 (0x011 arg8=1 opaque),
                //         slot 6 (0x00b arg10=0 scaled keyed), slot 7 (0x00b arg10=1 scaled opaque).
                // type=2: slot 9 (0x011 arg8=0 keyed+alpha), slot 10 (0x011 arg8=1 ACIF alpha without colorkey),
                //         slot 11 (0x00b arg10=0 scaled keyed+alpha), slot 12 (0x00b arg10=1 scaled ACIF alpha).
                (0x00d, [I(3), I(4), I(2), I(0)]), (0x020, [I(3), I(0), I(0), I(4), I(2), I(0x0000ff)]),
                (0x00d, [I(4), I(4), I(2), I(0)]), (0x020, [I(4), I(0), I(0), I(4), I(2), I(0x0000ff)]),
                (0x00d, [I(6), I(8), I(4), I(0)]), (0x020, [I(6), I(0), I(0), I(8), I(4), I(0x0000ff)]),
                (0x00d, [I(7), I(8), I(4), I(0)]), (0x020, [I(7), I(0), I(0), I(8), I(4), I(0x0000ff)]),
                (0x00d, [I(9), I(4), I(2), I(0)]), (0x020, [I(9), I(0), I(0), I(4), I(2), I(0x0000ff)]),
                (0x00d, [I(10), I(4), I(2), I(0)]), (0x020, [I(10), I(0), I(0), I(4), I(2), I(0x0000ff)]),
                (0x00d, [I(11), I(8), I(4), I(0)]), (0x020, [I(11), I(0), I(0), I(8), I(4), I(0x0000ff)]),
                (0x00d, [I(12), I(8), I(4), I(0)]), (0x020, [I(12), I(0), I(0), I(8), I(4), I(0x0000ff)]),
                (0x011, [I(5), I(3), I(0), I(0), I(4), I(2), I(0), I(0), I(0)]),
                (0x011, [I(5), I(4), I(0), I(0), I(4), I(2), I(0), I(0), I(1)]),
                (0x00b, [I(5), I(6), I(0), I(0), I(4), I(2), I(0), I(0), I(8), I(4), I(0)]),
                (0x00b, [I(5), I(7), I(0), I(0), I(4), I(2), I(0), I(0), I(8), I(4), I(1)]),
                (0x011, [I(8), I(9), I(0), I(0), I(4), I(2), I(0), I(0), I(0)]),
                (0x011, [I(8), I(10), I(0), I(0), I(4), I(2), I(0), I(0), I(1)]),
                (0x00b, [I(8), I(11), I(0), I(0), I(4), I(2), I(0), I(0), I(8), I(4), I(0)]),
                (0x00b, [I(8), I(12), I(0), I(0), I(4), I(2), I(0), I(0), I(8), I(4), I(1)]),
                (0x002, []),
            ],
            []);

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(8, 4);
        var graphics = new Graphics(resources, clock, canvas) { DrawMode = 0 };
        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(),
                                    graphics: graphics, build: EngineBuilds.Age332I);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);

        // type=1, 0x011 arg8 == 0 (colorkey): #00FF00 stays blue; opaque red draws.
        RgbaImage t1Keyed = graphics.SurfacePixels(3)!;
        Assert.Equal((0, 0, 255), (t1Keyed.Pixels[0], t1Keyed.Pixels[1], t1Keyed.Pixels[2]));
        Assert.Equal((255, 0, 0), (t1Keyed.Pixels[4], t1Keyed.Pixels[5], t1Keyed.Pixels[6]));

        // type=1, 0x011 arg8 == 1 (opaque): copies raw RGB+A including #00FF00 (alpha == 255)!
        RgbaImage t1Opaque = graphics.SurfacePixels(4)!;
        Assert.Equal((0, 255, 0, 255), (t1Opaque.Pixels[0], t1Opaque.Pixels[1], t1Opaque.Pixels[2], t1Opaque.Pixels[3]));
        Assert.Equal((255, 0, 0, 255), (t1Opaque.Pixels[4], t1Opaque.Pixels[5], t1Opaque.Pixels[6], t1Opaque.Pixels[7]));

        // type=1, 0x00b arg10 == 0 (scaled colorkey): #00FF00 stays blue, red scales across x=2..3.
        RgbaImage t1ScaleKeyed = graphics.SurfacePixels(6)!;
        Assert.Equal((0, 0, 255), (t1ScaleKeyed.Pixels[0], t1ScaleKeyed.Pixels[1], t1ScaleKeyed.Pixels[2]));
        Assert.Equal((255, 0, 0), (t1ScaleKeyed.Pixels[2 * 4], t1ScaleKeyed.Pixels[2 * 4 + 1], t1ScaleKeyed.Pixels[2 * 4 + 2]));

        // type=1, 0x00b arg10 == 1 (scaled opaque): copies #00FF00 opaquely at x=0..1.
        RgbaImage t1ScaleOpaque = graphics.SurfacePixels(7)!;
        Assert.Equal((0, 255, 0), (t1ScaleOpaque.Pixels[0], t1ScaleOpaque.Pixels[1], t1ScaleOpaque.Pixels[2]));

        // type=2, 0x011 arg8 == 0 (colorkey + ACIF alpha): both #00FF00 and alpha==0 stay blue; alpha==128 blends!
        RgbaImage t2Keyed = graphics.SurfacePixels(9)!;
        Assert.Equal((0, 0, 255), (t2Keyed.Pixels[0], t2Keyed.Pixels[1], t2Keyed.Pixels[2]));
        Assert.Equal((255, 0, 0), (t2Keyed.Pixels[4], t2Keyed.Pixels[5], t2Keyed.Pixels[6]));
        Assert.Equal((0, 0, 255), (t2Keyed.Pixels[8], t2Keyed.Pixels[9], t2Keyed.Pixels[10]));
        Assert.InRange(t2Keyed.Pixels[12], 126, 130);
        Assert.Equal(0, t2Keyed.Pixels[13]);
        Assert.InRange(t2Keyed.Pixels[14], 125, 129);

        // type=2, 0x011 arg8 == 1 (ACIF alpha blend without colorkey, e.g. bg2 portraits & genrin2 SO029):
        // alpha==0 stays blue, alpha==128 blends cleanly, and opaque #00FF00 is preserved without colorkeying!
        RgbaImage t2Acif = graphics.SurfacePixels(10)!;
        Assert.Equal((0, 255, 0), (t2Acif.Pixels[0], t2Acif.Pixels[1], t2Acif.Pixels[2]));
        Assert.Equal((255, 0, 0), (t2Acif.Pixels[4], t2Acif.Pixels[5], t2Acif.Pixels[6]));
        Assert.Equal((0, 0, 255), (t2Acif.Pixels[8], t2Acif.Pixels[9], t2Acif.Pixels[10]));
        Assert.InRange(t2Acif.Pixels[12], 126, 130);
        Assert.Equal(0, t2Acif.Pixels[13]);
        Assert.InRange(t2Acif.Pixels[14], 125, 129);

        // type=2, 0x00b arg10 == 0 vs arg10 == 1:
        RgbaImage t2ScaleKeyed = graphics.SurfacePixels(11)!;
        Assert.Equal((0, 0, 255), (t2ScaleKeyed.Pixels[0], t2ScaleKeyed.Pixels[1], t2ScaleKeyed.Pixels[2]));
        Assert.Equal((0, 0, 255), (t2ScaleKeyed.Pixels[4 * 4], t2ScaleKeyed.Pixels[4 * 4 + 1], t2ScaleKeyed.Pixels[4 * 4 + 2]));
        RgbaImage t2ScaleAcif = graphics.SurfacePixels(12)!;
        Assert.Equal((0, 255, 0), (t2ScaleAcif.Pixels[0], t2ScaleAcif.Pixels[1], t2ScaleAcif.Pixels[2]));
        Assert.Equal((0, 0, 255), (t2ScaleAcif.Pixels[4 * 4], t2ScaleAcif.Pixels[4 * 4 + 1], t2ScaleAcif.Pixels[4 * 4 + 2]));
    }

    [Fact]
    public void Sys3Genrin2AtlasPipelinePreservesGreenIntoAtlasAndKeysOutOntoMap()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS3309");

        // 4x2 type=1 sprite sheet (like genrin2 CP014B.AGF): #00FF00 background with a 2x1 red sprite at (1..2, 0).
        byte[] sheetRgba = new byte[4 * 2 * 4];
        for (int i = 0; i < sheetRgba.Length; i += 4)
        {
            sheetRgba[i] = 0; sheetRgba[i + 1] = 255; sheetRgba[i + 2] = 0; sheetRgba[i + 3] = 255;
        }
        for (int x = 1; x <= 2; x++)
        {
            int o = x * 4;
            sheetRgba[o] = 255; sheetRgba[o + 1] = 0; sheetRgba[o + 2] = 0; sheetRgba[o + 3] = 255;
        }

        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["SYSTEM3.BIN", "CP014B.AGF"]));
        var resources = new ResourceMap(catalog, new MemoryAssetStore(new Dictionary<string, byte[]>
        {
            ["SYSTEM3.BIN"] = [],
            ["CP014B.AGF"] = PngWriter.Write(new RgbaImage(4, 2, sheetRgba)),
        }));

        Script script = ScriptAssembler.Assemble(
            table,
            "MAPDRAW.BIN",
            [
                // 1) Load CP014B.AGF (resId 1) into slot 10 via 0x00a.
                (0x00a, [I(1), I(10)]),
                // 2) Allocate blank atlas slot 56 via 0x00d (opaque black + default #00FF00 colorkey).
                (0x00d, [I(56), I(4), I(2), I(0)]),
                // 3) Opaque copy 10 -> 56 (arg8=1): MUST copy #00FF00 verbatim into atlas instead of leaving black!
                (0x011, [I(10), I(56), I(0), I(0), I(4), I(2), I(0), I(0), I(1)]),
                // 4) Fill blue battle map on slot 1, then blit atlas 56 -> 1 with arg8=0 (colorkey):
                (0x020, [I(1), I(0), I(0), I(4), I(2), I(0x0000ff)]),
                (0x011, [I(56), I(1), I(0), I(0), I(4), I(2), I(0), I(0), I(0)]),
                // 5) Verify 0x016 overrides 0x00d's default #00FF00 colorkey to #FF0000 (onto blue slot 3):
                (0x00d, [I(3), I(4), I(2), I(0)]),
                (0x020, [I(3), I(0), I(0), I(4), I(2), I(0x0000ff)]),
                (0x016, [I(56), I(0xff0000)]),
                (0x011, [I(56), I(3), I(0), I(0), I(4), I(2), I(0), I(0), I(0)]),
                // 6) Verify 0x012 clears colorkey completely (onto blue slot 4):
                (0x00d, [I(4), I(4), I(2), I(0)]),
                (0x020, [I(4), I(0), I(0), I(4), I(2), I(0x0000ff)]),
                (0x012, [I(56)]),
                (0x011, [I(56), I(4), I(0), I(0), I(4), I(2), I(0), I(0), I(0)]),
                (0x002, []),
            ],
            []);

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(4, 2);
        var graphics = new Graphics(resources, clock, canvas) { DrawMode = 0 };
        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(),
                                    graphics: graphics, build: EngineBuilds.Find("3.09H")!);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);

        // Atlas slot 56 kept #00FF00 (opaque) around the red sprite.
        RgbaImage atlas = graphics.SurfacePixels(56)!;
        Assert.Equal((0, 255, 0, 255), (atlas.Pixels[0], atlas.Pixels[1], atlas.Pixels[2], atlas.Pixels[3]));
        Assert.Equal((255, 0, 0, 255), (atlas.Pixels[4], atlas.Pixels[5], atlas.Pixels[6], atlas.Pixels[7]));

        // Map slot 1: ZERO black box and ZERO green box — background stayed pure blue, sprite drew pure red!
        RgbaImage map = graphics.SurfacePixels(1)!;
        Assert.Equal((0, 0, 255), (map.Pixels[0], map.Pixels[1], map.Pixels[2]));
        Assert.Equal((255, 0, 0), (map.Pixels[4], map.Pixels[5], map.Pixels[6]));
        Assert.Equal((255, 0, 0), (map.Pixels[8], map.Pixels[9], map.Pixels[10]));
        Assert.Equal((0, 0, 255), (map.Pixels[12], map.Pixels[13], map.Pixels[14]));
        Assert.Equal((0, 0, 255), (map.Pixels[16], map.Pixels[17], map.Pixels[18]));

        // After 0x016(56, 0xff0000): green draws, red is keyed out (stays blue).
        RgbaImage overridden = graphics.SurfacePixels(3)!;
        Assert.Equal((0, 255, 0), (overridden.Pixels[0], overridden.Pixels[1], overridden.Pixels[2]));
        Assert.Equal((0, 0, 255), (overridden.Pixels[4], overridden.Pixels[5], overridden.Pixels[6]));

        // After 0x012(56): colorkey cleared, both green and red draw.
        RgbaImage cleared = graphics.SurfacePixels(4)!;
        Assert.Equal((0, 255, 0), (cleared.Pixels[0], cleared.Pixels[1], cleared.Pixels[2]));
        Assert.Equal((255, 0, 0), (cleared.Pixels[4], cleared.Pixels[5], cleared.Pixels[6]));
    }

    [Fact]
    public void Sys3Op13cAnd13dPeekQueueNonDestructivelyWithDequeueAndCount()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS3309");

        Script script = ScriptAssembler.Assemble(
            table,
            "BMAP_QUEUE.BIN",
            [
                // Empty queue: 0x13c + 0x13d writes success=0 and preserves out_value (777).
                (0x132, [I(2)]),
                (0x55, [G(11), I(777)]),
                (0x13c, [I(2)]),
                (0x13d, [I(2), G(10), G(11)]),
                (0x13e, [I(2), G(12)]),

                // Enqueue [101, 202, 303] and non-destructively iterate via 0x13c + 0x13d.
                (0x133, [I(2), I(101)]),
                (0x133, [I(2), I(202)]),
                (0x133, [I(2), I(303)]),
                (0x13c, [I(2)]),
                (0x13d, [I(2), G(20), G(21)]),
                (0x13d, [I(2), G(22), G(23)]),
                (0x13d, [I(2), G(24), G(25)]),
                (0x55, [G(27), I(888)]),
                (0x13d, [I(2), G(26), G(27)]), // past end -> success=0, G[27] stays 888
                (0x13e, [I(2), G(28)]),         // count MUST still be 3!

                // Repeated 0x13c rewind reads from head again.
                (0x13c, [I(2)]),
                (0x13d, [I(2), G(30), G(31)]), // (1, 101), peekIndex now 1

                // Dequeue twice (101, 202): read head advances to 2 and pulls peekIndex forward to 2!
                (0x134, [I(2), G(40), G(41)]), // (1, 101)
                (0x134, [I(2), G(42), G(43)]), // (1, 202)
                (0x13e, [I(2), G(44)]),        // count == 1
                (0x13d, [I(2), G(45), G(46)]), // (1, 303)
                (0x13d, [I(2), G(47), G(48)]), // (0, 0)
                (0x13c, [I(2)]),               // rewind to current read head (index 2)
                (0x13d, [I(2), G(49), G(50)]), // (1, 303)
                (0x002, []),
            ],
            []);

        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(),
                                    build: EngineBuilds.Find("3.09H")!);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        // Empty queue assertions
        Assert.Equal(0, vm.Globals[10]);
        Assert.Equal(777, vm.Globals[11]);
        Assert.Equal(0, vm.Globals[12]);

        // Full peek loop assertions
        Assert.Equal((1, 101), (vm.Globals[20], vm.Globals[21]));
        Assert.Equal((1, 202), (vm.Globals[22], vm.Globals[23]));
        Assert.Equal((1, 303), (vm.Globals[24], vm.Globals[25]));
        Assert.Equal(0, vm.Globals[26]);
        Assert.Equal(888, vm.Globals[27]);
        Assert.Equal(3, vm.Globals[28]);

        // Rewind + dequeue interaction assertions
        Assert.Equal((1, 101), (vm.Globals[30], vm.Globals[31]));
        Assert.Equal((1, 101), (vm.Globals[40], vm.Globals[41]));
        Assert.Equal((1, 202), (vm.Globals[42], vm.Globals[43]));
        Assert.Equal(1, vm.Globals[44]);
        Assert.Equal((1, 303), (vm.Globals[45], vm.Globals[46]));
        Assert.Equal(0, vm.Globals[47]);
        Assert.Equal((1, 303), (vm.Globals[49], vm.Globals[50]));

        // Verify IntQueue prefix compaction (>256 consumed entries) preserves peek cursor & FIFO order.
        var mem = new ScriptMemory();
        for (int i = 0; i < 300; i++)
            Assert.Equal(ScriptCollectionStatus.Done, mem.Enqueue(0, i));
        for (int i = 0; i < 260; i++)
        {
            Assert.Equal(ScriptCollectionStatus.Done, mem.TryDequeue(0, out bool taken, out int val));
            Assert.True(taken);
            Assert.Equal(i, val);
        }
        Assert.Equal(ScriptCollectionStatus.Done, mem.ResetQueuePeek(0));
        for (int i = 260; i < 265; i++)
        {
            Assert.Equal(ScriptCollectionStatus.Done, mem.TryPeekNextQueue(0, out bool taken, out int val));
            Assert.True(taken);
            Assert.Equal(i, val);
        }
        // Enqueue triggers compaction (_readIndex=260 >= 256 && 260 >= 40) while preserving _peekIndex offset (5).
        for (int i = 300; i < 310; i++)
            Assert.Equal(ScriptCollectionStatus.Done, mem.Enqueue(0, i));
        Assert.Equal(ScriptCollectionStatus.Done, mem.QueueCount(0, out int countAfterCompact));
        Assert.Equal(50, countAfterCompact);
        Assert.Equal(ScriptCollectionStatus.Done, mem.TryPeekNextQueue(0, out bool peekTaken, out int peekVal));
        Assert.True(peekTaken);
        Assert.Equal(265, peekVal);
        Assert.Equal(ScriptCollectionStatus.Done, mem.ResetQueuePeek(0));
        Assert.Equal(ScriptCollectionStatus.Done, mem.TryPeekNextQueue(0, out peekTaken, out peekVal));
        Assert.True(peekTaken);
        Assert.Equal(260, peekVal);
        for (int i = 260; i < 310; i++)
        {
            Assert.Equal(ScriptCollectionStatus.Done, mem.TryDequeue(0, out bool taken, out int val));
            Assert.True(taken);
            Assert.Equal(i, val);
        }
        Assert.Equal(ScriptCollectionStatus.Done, mem.QueueCount(0, out int finalCount));
        Assert.Equal(0, finalCount);
    }

    private static byte[] BuildSyntheticAgf(int type, int width, int height, byte[] bottomUpBgr24, byte[]? topDownAlpha = null)
    {
        static void Put32(byte[] b, int p, int v) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(p), v);
        static void Put16(byte[] b, int p, int v) => BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(p), (short)v);

        var info = new byte[0x38];
        Put32(info, 0x14, width);
        Put32(info, 0x18, height);
        Put16(info, 0x1c, 1);
        Put16(info, 0x1e, 24);

        int length = 0x18 + info.Length + 12 + bottomUpBgr24.Length +
                     (topDownAlpha == null ? 0 : 0x24 + topDownAlpha.Length);
        var file = new byte[length];
        "ACGF"u8.CopyTo(file);
        Put32(file, 4, type);
        Put32(file, 0x0c, info.Length);
        Put32(file, 0x14, info.Length);
        info.CopyTo(file, 0x18);
        int p = 0x18 + info.Length;
        Put32(file, p + 4, bottomUpBgr24.Length);
        Put32(file, p + 8, bottomUpBgr24.Length);
        bottomUpBgr24.CopyTo(file, p + 12);
        p += 12 + bottomUpBgr24.Length;
        if (topDownAlpha != null)
        {
            "ACIF"u8.CopyTo(file.AsSpan(p));
            Put32(file, p + 0x1c, topDownAlpha.Length);
            Put32(file, p + 0x20, topDownAlpha.Length);
            topDownAlpha.CopyTo(file, p + 0x24);
        }
        return file;
    }

    [Fact]
    public void Sys3DecodedAgfType1AndAcifType2PreserveGreenOnOpaqueCopyAndAlphaBlendOnArg8One()
    {
        // 4x1 type=1 AGF (like genrin2 CP014B.AGF): BGR pixels [#00FF00, #FF0000, #00FF00, #FFFF00]
        byte[] type1Bgr = [0, 255, 0,  0, 0, 255,  0, 255, 0,  0, 255, 255];
        byte[] cp014bBytes = BuildSyntheticAgf(type: 1, width: 4, height: 1, type1Bgr);

        // 4x1 type=2 ACIF AGF (like genrin2 SO029.AGF / bg2 portraits):
        // x=0: #00FF00 alpha=255, x=1: #FF0000 alpha=255, x=2: #000000 alpha=0, x=3: #FF0000 alpha=128
        byte[] type2Bgr = [0, 255, 0,  0, 0, 255,  0, 0, 0,  0, 0, 255];
        byte[] type2Alpha = [255, 255, 0, 128];
        byte[] so029Bytes = BuildSyntheticAgf(type: 2, width: 4, height: 1, type2Bgr, type2Alpha);

        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["SYSTEM3.BIN", "CP014B.AGF", "SO029.AGF"]));
        var resources = new ResourceMap(catalog, new MemoryAssetStore(new Dictionary<string, byte[]>
        {
            ["SYSTEM3.BIN"] = [],
            ["CP014B.AGF"] = cp014bBytes,
            ["SO029.AGF"] = so029Bytes,
        }));

        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS3309");
        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(800, 600);
        var graphics = new Graphics(resources, clock, canvas) { DrawMode = 0 };

        Script script = ScriptAssembler.Assemble(
            table,
            "GENRIN2_AGF.BIN",
            [
                (0x00a, [I(1), I(10)]), // CP014B.AGF (type=1, #00FF00 background)
                (0x00a, [I(2), I(11)]), // SO029.AGF  (type=2, ACIF alpha)
                (0x013, [I(10), G(1), G(2), G(3)]),
                (0x013, [I(11), G(4), G(5), G(6)]),
                // Atlas slot 56 = size of CP014B, opaque copy 10 -> 56 (arg8=1)
                (0x00d, [I(56), G(1), G(2), I(0)]),
                (0x011, [I(10), I(56), I(0), I(0), G(1), G(2), I(0), I(0), I(1)]),
                // Blue map slot 20 = size of CP014B, keyed blit atlas 56 -> 20 (arg8=0)
                (0x00d, [I(20), G(1), G(2), I(0)]),
                (0x020, [I(20), I(0), I(0), G(1), G(2), I(0x0000ff)]),
                (0x011, [I(56), I(20), I(0), I(0), G(1), G(2), I(0), I(0), I(0)]),
                // Blue UI backdrop slot 21 = size of SO029, ACIF blit 11 -> 21 with arg8=1
                (0x00d, [I(21), G(4), G(5), I(0)]),
                (0x020, [I(21), I(0), I(0), G(4), G(5), I(0x0000ff)]),
                (0x011, [I(11), I(21), I(0), I(0), G(4), G(5), I(0), I(0), I(1)]),
                (0x002, []),
            ],
            []);

        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(),
                                    graphics: graphics, build: EngineBuilds.Find("3.09H")!);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal((4, 1), (vm.Globals[1], vm.Globals[2]));
        Assert.Equal((4, 1), (vm.Globals[4], vm.Globals[5]));

        RgbaImage rawCp014b = AgfDecoder.Decode(cp014bBytes, "CP014B.AGF");
        RgbaImage atlas56 = graphics.SurfacePixels(56)!;
        RgbaImage map20 = graphics.SurfacePixels(20)!;
        int greenCount = 0;
        int spritePixelCount = 0;
        for (int i = 0; i < rawCp014b.Pixels.Length; i += 4)
        {
            bool isGreen = rawCp014b.Pixels[i] == 0 && rawCp014b.Pixels[i + 1] == 255 && rawCp014b.Pixels[i + 2] == 0;
            if (isGreen)
            {
                greenCount++;
                // Atlas 56 MUST preserve #00FF00 opaque on arg8=1!
                Assert.Equal((0, 255, 0, 255), (atlas56.Pixels[i], atlas56.Pixels[i + 1], atlas56.Pixels[i + 2], atlas56.Pixels[i + 3]));
                // Map 20 MUST stay pure blue (0 black box pixels, 0 leaked green pixels) on arg8=0!
                Assert.Equal((0, 0, 255), (map20.Pixels[i], map20.Pixels[i + 1], map20.Pixels[i + 2]));
            }
            else
            {
                spritePixelCount++;
                Assert.Equal((rawCp014b.Pixels[i], rawCp014b.Pixels[i + 1], rawCp014b.Pixels[i + 2]),
                             (map20.Pixels[i], map20.Pixels[i + 1], map20.Pixels[i + 2]));
            }
        }
        Assert.Equal(2, greenCount);
        Assert.Equal(2, spritePixelCount);

        RgbaImage rawSo029 = AgfDecoder.Decode(so029Bytes, "SO029.AGF");
        RgbaImage ui21 = graphics.SurfacePixels(21)!;
        int transparentCount = 0;
        int partialAlphaCount = 0;
        int opaqueCount = 0;
        for (int i = 0; i < rawSo029.Pixels.Length; i += 4)
        {
            byte sa = rawSo029.Pixels[i + 3];
            if (sa == 0)
            {
                transparentCount++;
                // Transparent ACIF pixels MUST preserve blue backdrop on arg8=1!
                Assert.Equal((0, 0, 255), (ui21.Pixels[i], ui21.Pixels[i + 1], ui21.Pixels[i + 2]));
            }
            else if (sa == 255)
            {
                opaqueCount++;
                Assert.Equal((rawSo029.Pixels[i], rawSo029.Pixels[i + 1], rawSo029.Pixels[i + 2]),
                             (ui21.Pixels[i], ui21.Pixels[i + 1], ui21.Pixels[i + 2]));
            }
            else
            {
                partialAlphaCount++;
                int inv = 255 - sa;
                byte expR = (byte)((rawSo029.Pixels[i] * sa + 127) / 255);
                byte expG = (byte)((rawSo029.Pixels[i + 1] * sa + 127) / 255);
                byte expB = (byte)((rawSo029.Pixels[i + 2] * sa + 255 * inv + 127) / 255);
                Assert.Equal((expR, expG, expB), (ui21.Pixels[i], ui21.Pixels[i + 1], ui21.Pixels[i + 2]));
            }
        }
        Assert.Equal(1, transparentCount);
        Assert.Equal(1, partialAlphaCount);
        Assert.Equal(2, opaqueCount);
    }

    [Fact]
    public void GracestaPlaysWaveSceneBgmAndXwmaTitleBgm()
    {
        EngineBuild build = EngineBuilds.Age472;
        OpcodeTable table = OpcodeTableJson.LoadEmbedded(build.AbiId);
        var files = new Dictionary<string, byte[]>
        {
            ["BGM036.XWM"] = "RIFF\0\0\0\0XWMA"u8.ToArray(),
            ["BGM010.WAV"] = "RIFF\0\0\0\0WAVE"u8.ToArray(),
        };
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build([.. files.Keys], "S4IC472 "));
        var assets = new ResourceAudioAssets(new ResourceMap(catalog, new MemoryAssetStore(files)));
        var rig = new AudioRig(assets: assets, rules: build.Rules.Audio);

        Script script = ScriptAssembler.Assemble(table, "BGM.BIN",
            [(0xbf, [I(36)]), (0xbf, [I(10)]), (0x02, [])], []);
        var vm = new VirtualMachine(script, table, new RecordingWaits { Clock = rig.Clock }, build: build,
                                    skipAndAuto: rig.Skip, audio: rig.Audio, tick: rig.Tick);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Null(vm.ScriptError);
        Assert.Equal(["BGM036.XWM", "BGM010.WAV"], rig.Device.PlayedOn(rig.Audio.BgmChannelIndex));
        Assert.Contains("load 65 Music BGM010.WAV", rig.Device.Commands);
        var wave = Assert.IsType<AudioClip>(assets.Bgm(10));
        Assert.Equal(AudioEncoding.Wave, wave.Encoding);
        Assert.Equal(files["BGM010.WAV"], wave.Bytes);
    }

    [Theory]
    [InlineData("BGM010.OGG", true, true)]
    [InlineData("BGM010.XWM", false, true)]
    [InlineData("BGM010.WAV", false, false)]
    public void BgmLookupPreservesExistingFormatPrecedence(string expected, bool hasOgg, bool hasXwm)
    {
        var names = new List<string> { "BGM010.WAV" };
        if (hasOgg) names.Add("BGM010.OGG");
        if (hasXwm) names.Add("BGM010.XWM");
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(names));
        var resources = new ResourceMap(catalog, new MemoryAssetStore([]));

        Assert.Equal(expected, resources.ResolveBgm(10)?.Name);
        Assert.Null(resources.ResolveBgm(11));
    }

    [Theory]
    [InlineData("4.72", "SYS4472")]
    [InlineData("4.82J", "SYS4482")]
    [InlineData("4.85S", "SYS4485")]
    public void Age472PlusXAudio2SupportsSfxChannels10And30WithoutHaltOrScriptError(string buildId, string abi)
    {
        EngineBuild build = EngineBuilds.Find(buildId)!;
        OpcodeTable table = OpcodeTableJson.LoadEmbedded(abi);
        Assert.Equal(64, build.Rules.Audio.SfxChannels);

        var rig = new AudioRig(rules: build.Rules.Audio);
        Assert.Equal(64, rig.Audio.SfxChannelCount);
        Assert.Equal(65, rig.Audio.BgmChannelIndex);
        Assert.Equal(66, rig.Audio.VoiceChannelBase);
        Assert.Equal(69, rig.Audio.ChannelCount);

        Script script = ScriptAssembler.Assemble(
            table,
            "XA2_SFX.BIN",
            [
                // Load & play SFX on channel 10 (fukan) and channel 30 (tenmei/labyrinth), plus channel 63.
                (0xb4, [I(100), I(10)]),
                (0xb5, [I(10)]),
                (0xb4, [I(200), I(30)]),
                (0xba, [I(30)]),
                (0xb4, [I(300), I(63)]),
                (0x2bf, [I(63), I(0), I(50)]),
                // Also start BGM and Voice to verify zero channel collision with SFX 10..14!
                (0xbf, [I(5)]),
                (0xc4, [I(7)]),
                (0x1c4, [G(13)]),
                // Release SFX 10 cleanly while keeping ch 30 active for state assertions below.
                (0xb6, [I(10)]),
                (0x02, []),
            ],
            []);

        var host = new RecordingWaits { Clock = rig.Clock };
        var vm = new VirtualMachine(script, table, host, build: build,
                                    skipAndAuto: rig.Skip, audio: rig.Audio, tick: rig.Tick);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Null(vm.ScriptError);
        Assert.Equal(1, vm.Globals[13]); // Voice playing on ch 66
        Assert.False(rig.Audio.IsChannelPlaying(10)); // ch 10 released cleanly
        Assert.True(rig.Audio.IsChannelPlaying(30));  // ch 30 still playing
        Assert.True(rig.Audio.IsChannelPlaying(rig.Audio.BgmChannelIndex)); // BGM playing on ch 65
        Assert.True(rig.Audio.IsVoicePlaying);

        Assert.Contains("load 10 SoundEffect sfx:100", rig.Device.Commands);
        Assert.Contains("play 10 sfx:100 once 0.0dB", rig.Device.Commands);
        Assert.Contains("load 30 SoundEffect sfx:200", rig.Device.Commands);
        Assert.Contains("play 30 sfx:200 loop 0.0dB", rig.Device.Commands);
        Assert.Contains("unload 10", rig.Device.Commands);
        Assert.Contains("load 65 Music bgm:5", rig.Device.Commands);
        Assert.Contains("load 66 Voice voice:7", rig.Device.Commands);

        // Release ch 30 via Audio API and verify delayed SFX on channel 63 fires at 50 ms.
        rig.Audio.ReleaseSoundEffect(30);
        Assert.False(rig.Audio.IsChannelPlaying(30));
        Assert.Contains("unload 30", rig.Device.Commands);
        rig.Advance(50);
        Assert.Contains("play 63 sfx:300 once 0.0dB", rig.Device.Commands);

        // Numbered save serialization on 64-channel Audio must still emit the 10-slot binary format cleanly!
        rig.Audio.LoadSoundEffect(777, 2);
        var frame = new NativeSavedScriptFrame(-1, 0, [], -1, -1);
        NativeNumberedSaveState saved = rig.Audio.WriteSaveRecords(
            NativeNumberedSaveCodec.Empty([frame], build.Rules.Saves.NumberedGfxRecordSize));
        Assert.Equal(NativeNumberedSaveState.SoundEffectChannelCount, saved.SoundEffectResourceIds.Count);
        Assert.Equal(777, saved.SoundEffectResourceIds[2]);
        byte[] encoded = NativeNumberedSaveCodec.Encode(saved);
        NativeNumberedSaveState decoded = NativeNumberedSaveCodec.Decode(encoded, build.Rules.Saves.NumberedGfxRecordSize);
        rig.Audio.ReadSaveRecords(decoded);
        Assert.Equal(777, rig.Audio.SoundEffectResourceIds[2]);
        Assert.Equal(0, rig.Audio.SoundEffectResourceIds[63]);
    }

    [Fact]
    public void Age460BLegacyDirectSoundRetains10SfxChannelsAndClassicChannelIndices()
    {
        AudioRules rules = EngineBuilds.Age460B.Rules.Audio;
        Assert.Equal(10, rules.SfxChannels);

        var rig = new AudioRig(rules: rules);
        Assert.Equal(10, rig.Audio.SfxChannelCount);
        Assert.Equal(Audio.BgmChannel, rig.Audio.BgmChannelIndex);
        Assert.Equal(Audio.VoiceChannel, rig.Audio.VoiceChannelBase);
        Assert.Equal(15, rig.Audio.ChannelCount);
    }

    [Fact]
    public void Xa2FadeOutSilencesBgmWithoutUnloadingTrackSoXa2FadeInRestoresIt()
    {
        EngineBuild build = EngineBuilds.Age472;
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4472");
        var rig = new AudioRig(rules: build.Rules.Audio);

        Script script = ScriptAssembler.Assemble(
            table,
            "XA2_FADE.BIN",
            [
                (0xbf, [I(5)]),                          // play BGM 5
                (0x360, [I(1), I(0), I(500)]),           // Xa2Info::AddFadeOut(cat=1 BGM, ch=0, 500ms)
                (0xc8, [I(600)]),                        // wait past fade-out end
                (0xc0, [G(20)]),                         // retained track MUST still be 5!
                (0x35f, [I(1), I(0), I(500)]),           // Xa2Info::AddFadeIn(cat=1 BGM, ch=0, 500ms)
                (0xc8, [I(500)]),                        // wait for fade-in to finish
                (0xc0, [G(21)]),                         // retained track STILL 5!
                (0x02, []),
            ],
            []);

        var host = new RecordingWaits { Clock = rig.Clock };
        var vm = new VirtualMachine(script, table, host, build: build,
                                    skipAndAuto: rig.Skip, audio: rig.Audio, tick: rig.Tick);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(5, vm.Globals[20]);
        Assert.Equal(5, vm.Globals[21]);
        Assert.True(rig.Device.IsLoaded(rig.Audio.BgmChannelIndex));
        Assert.DoesNotContain($"unload {rig.Audio.BgmChannelIndex}", rig.Device.Commands);
        string fullVolume = $"volume {rig.Audio.BgmChannelIndex} {RecordingAudioDevice.Db(NativeAudioVolume.ToDecibels(10_000))}";
        Assert.Equal(fullVolume, rig.Device.CommandsStartingWith($"volume {rig.Audio.BgmChannelIndex}")[^1]);

        // Contrast: legacy 0xc2 FadeBgm(0, 500) still releases source and clears retained track.
        rig.Audio.FadeBgm(0, 500, zeroTargetClearsTrack: false);
        rig.Advance(500);
        Assert.Equal(0, rig.Audio.CurrentBgmTrack);
        Assert.False(rig.Device.IsLoaded(rig.Audio.BgmChannelIndex));
    }

    [Fact]
    public void Op0c5Returns10000WhenAudioVolumeIsUnconfiguredWhileSettingsKeepsSentinel()
    {
        OpcodeTable table = OpcodeTableJson.Load(Paths.OpcodesJson);
        var settings = new AudioMixerSettings();
        var rig = new AudioRig(settings);

        Script script = ScriptAssembler.Assemble(
            table,
            "VOL_DEFAULT.BIN",
            [
                (0xc5, [I(0), G(30)]),          // Master unconfigured -> 10000
                (0xc5, [I(1), G(31)]),          // BGM unconfigured -> 10000
                (0xc6, [I(1), I(0)]),           // Explicitly muted BGM -> 0
                (0xc5, [I(1), G(32)]),
                (0xc6, [I(2), I(6500)]),        // Explicitly configured SE -> 6500
                (0xc5, [I(2), G(33)]),
                (0x02, []),
            ],
            []);
        var vm = rig.Vm(script, table, new RecordingWaits());
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(AudioMixerSettings.MaximumVolume, vm.Globals[30]);
        Assert.Equal(AudioMixerSettings.MaximumVolume, vm.Globals[31]);
        Assert.Equal(0, vm.Globals[32]);
        Assert.Equal(6500, vm.Globals[33]);

        // Underlying AudioMixerSettings still preserves -1 sentinel for unconfigured Master (SYS4REG.INI fidelity).
        Assert.True(settings.TryGetVolume((int)AudioMixerCategory.Master, out int storedMaster));
        Assert.Equal(AudioMixerSettings.UnconfiguredVolume, storedMaster);
    }
}
