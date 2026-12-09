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
                // 6) Verify 0x012 (DirectDraw VRAM promotion hint) preserves active colorkey (onto blue slot 4),
                //    while 0x017(slot, 0) explicitly clears colorkey (onto blue slot 5):
                (0x00d, [I(4), I(4), I(2), I(0)]),
                (0x020, [I(4), I(0), I(0), I(4), I(2), I(0x0000ff)]),
                (0x012, [I(56)]),
                (0x011, [I(56), I(4), I(0), I(0), I(4), I(2), I(0), I(0), I(0)]),
                (0x00d, [I(5), I(4), I(2), I(0)]),
                (0x020, [I(5), I(0), I(0), I(4), I(2), I(0x0000ff)]),
                (0x017, [I(56), I(0)]),
                (0x011, [I(56), I(5), I(0), I(0), I(4), I(2), I(0), I(0), I(0)]),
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

        // After 0x012(56): colorkey (#FF0000) is preserved — green draws, red stays keyed out (blue).
        RgbaImage promoted = graphics.SurfacePixels(4)!;
        Assert.Equal((0, 255, 0), (promoted.Pixels[0], promoted.Pixels[1], promoted.Pixels[2]));
        Assert.Equal((0, 0, 255), (promoted.Pixels[4], promoted.Pixels[5], promoted.Pixels[6]));

        // After 0x017(56, 0): colorkey cleared, both green and red draw.
        RgbaImage cleared = graphics.SurfacePixels(5)!;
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

    private static byte[] BuildSyntheticAci(int width, int height, byte[] topDownAlpha)
    {
        var file = new byte[0x24 + topDownAlpha.Length];
        "ACIF"u8.CopyTo(file);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(0x10), width);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(0x14), height);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(0x1c), topDownAlpha.Length);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(0x20), topDownAlpha.Length);
        topDownAlpha.CopyTo(file, 0x24);
        return file;
    }

    private static (byte R, byte G, byte B, byte A) PixelAt(RgbaImage image, int x, int y)
    {
        int o = (y * image.Width + x) * 4;
        return (image.Pixels[o], image.Pixels[o + 1], image.Pixels[o + 2], image.Pixels[o + 3]);
    }

    [Fact]
    public void Sys3Bg2PortraitsAndMessageFramePreserveAcifAlphaAndMaskedBlend()
    {
        // Issue #21 regression guard on 戦女神2 (3.37C):
        // 1) type=2 ACIF portrait (CS003A.AGF) blitted with 0x011 arg8=1 and 0x00b arg10=1 blends embedded alpha
        //    smoothly over backdrop without black boxes while keeping opaque #00FF00 artwork intact.
        // 2) Standalone ACIF mask (SO023.ACI) + message frame (SO023.AGF) via 0x02d blends masked alpha cleanly.
        EngineBuild build = EngineBuilds.Find("3.37C")!;
        OpcodeTable table = OpcodeTableJson.LoadEmbedded(build.AbiId);

        // 4x1 ACIF portrait: x=0 transparent black, x=1 semi-transparent white (a=128), x=2 opaque red, x=3 opaque #00FF00.
        byte[] portraitBytes = BuildSyntheticAgf(
            type: 2, width: 4, height: 1,
            bottomUpBgr24: [0, 0, 0,  255, 255, 255,  0, 0, 255,  0, 255, 0],
            topDownAlpha: [0, 128, 255, 255]);
        // 4x1 message box texture (opaque orange #FF8000) + standalone ACIF mask [0, 128, 255, 0].
        byte[] frameBytes = BuildSyntheticAgf(
            type: 1, width: 4, height: 1,
            bottomUpBgr24: [0, 128, 255,  0, 128, 255,  0, 128, 255,  0, 128, 255]);
        byte[] maskBytes = BuildSyntheticAci(width: 4, height: 1, [0, 128, 255, 0]);

        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["SYSTEM3.BIN", "CS003A.AGF", "SO023.AGF", "SO023.ACI"]));
        var resources = new ResourceMap(catalog, new MemoryAssetStore(new Dictionary<string, byte[]>
        {
            ["SYSTEM3.BIN"] = [],
            ["CS003A.AGF"] = portraitBytes,
            ["SO023.AGF"] = frameBytes,
            ["SO023.ACI"] = maskBytes,
        }));

        Script script = ScriptAssembler.Assemble(
            table,
            "BG2_ISSUE21.BIN",
            [
                (0x00a, [I(1), I(10)]), // CS003A.AGF -> slot 10
                (0x00a, [I(2), I(11)]), // SO023.AGF  -> slot 11
                // Backdrop slots filled with blue (#0000FF):
                (0x00d, [I(20), I(4), I(1), I(0)]), (0x020, [I(20), I(0), I(0), I(4), I(1), I(0x0000ff)]),
                (0x00d, [I(21), I(8), I(2), I(0)]), (0x020, [I(21), I(0), I(0), I(8), I(2), I(0x0000ff)]),
                (0x00d, [I(22), I(4), I(1), I(0)]), (0x020, [I(22), I(0), I(0), I(4), I(1), I(0x0000ff)]),
                // 0x011 arg8=1 ACIF portrait blit 10 -> 20
                (0x011, [I(10), I(20), I(0), I(0), I(4), I(1), I(0), I(0), I(1)]),
                // 0x00b arg10=1 scaled ACIF portrait blit 10 -> 21 (2x scale)
                (0x00b, [I(10), I(21), I(0), I(0), I(4), I(1), I(0), I(0), I(8), I(2), I(1)]),
                // 0x02d ACIF masked blend: resId=3 (SO023.ACI), src=11, bg=22, dst=22
                (0x02d, [I(3), I(11), I(22), I(22), I(0), I(0), I(4), I(1), I(0), I(0), I(4), I(1)]),
                (0x002, []),
            ],
            []);

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(8, 2);
        var graphics = new Graphics(resources, clock, canvas) { DrawMode = 0 };
        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(),
                                    graphics: graphics, build: build);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);

        // Portrait via 0x011 arg8=1: x=0 blue (no black box), x=1 ~50% blended white over blue, x=2 red, x=3 opaque green.
        RgbaImage dst11 = graphics.SurfacePixels(20)!;
        Assert.Equal((0, 0, 255, 255), PixelAt(dst11, 0, 0));
        var p1 = PixelAt(dst11, 1, 0);
        Assert.InRange(p1.R, 126, 130);
        Assert.InRange(p1.G, 126, 130);
        Assert.Equal(255, p1.B);
        Assert.Equal((255, 0, 0, 255), PixelAt(dst11, 2, 0));
        Assert.Equal((0, 255, 0, 255), PixelAt(dst11, 3, 0));

        // Scaled portrait via 0x00b arg10=1: matches 0x011 ACIF semantics across scaled pixels.
        RgbaImage dst0b = graphics.SurfacePixels(21)!;
        Assert.Equal((0, 0, 255, 255), PixelAt(dst0b, 0, 0));
        Assert.Equal((255, 0, 0, 255), PixelAt(dst0b, 4, 0));
        Assert.Equal((0, 255, 0, 255), PixelAt(dst0b, 6, 0));

        // Message frame via 0x02d: x=0 & x=3 stay blue (no black box), x=1 semi-blended orange/blue, x=2 full orange.
        RgbaImage dst2d = graphics.SurfacePixels(22)!;
        Assert.Equal((0, 0, 255, 255), PixelAt(dst2d, 0, 0));
        var m1 = PixelAt(dst2d, 1, 0);
        Assert.InRange(m1.R, 126, 130);
        Assert.InRange(m1.G, 62, 66);
        Assert.InRange(m1.B, 125, 129);
        Assert.Equal((255, 128, 0, 255), PixelAt(dst2d, 2, 0));
        Assert.Equal((0, 0, 255, 255), PixelAt(dst2d, 3, 0));
    }

    [Fact]
    public void Sys3Bg2SettingsPinkSelectionBoxAndWireframeCubePreserveTextAndTransparency()
    {
        // Issue #28 screenshots 2 & 4 regression test on 戦女神2 (3.37C):
        // - CONFIG.BIN draws text onto slot 0x4c, overlays pink selection frame SO059 (#00FF00 interior) via arg8=0,
        //   then copies 0x4c -> slot 0 via arg8=1. Interior text MUST NOT be overwritten by #00FF00 or alpha=0!
        // - FORM.BIN blits blue wireframe cube SO047 (#00FF00 bg) via arg8=0 over floor: zero green/black box!
        EngineBuild build = EngineBuilds.Find("3.37C")!;
        OpcodeTable table = OpcodeTableJson.LoadEmbedded(build.AbiId);

        // 4x3 type=1 AGF pink border (#FF64C8) with #00FF00 interior (like SO059.AGF right side):
        byte[] so059Bgr = new byte[4 * 3 * 3];
        // 4x3 type=1 AGF blue wireframe cube (#4080FF border) with #00FF00 interior/corners (like SO047.AGF):
        byte[] so047Bgr = new byte[4 * 3 * 3];
        for (int y = 0; y < 3; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                bool border = x == 0 || x == 3 || y == 0 || y == 2;
                // Bottom-up row in AGF BMP payload:
                int o = ((2 - y) * 4 + x) * 3;
                if (border)
                {
                    so059Bgr[o] = 200; so059Bgr[o + 1] = 100; so059Bgr[o + 2] = 255; // #FF64C8 pink
                    so047Bgr[o] = 255; so047Bgr[o + 1] = 128; so047Bgr[o + 2] = 64;  // #4080FF wireframe blue
                }
                else
                {
                    so059Bgr[o] = 0; so059Bgr[o + 1] = 255; so059Bgr[o + 2] = 0;     // #00FF00 colorkey
                    so047Bgr[o] = 0; so047Bgr[o + 1] = 255; so047Bgr[o + 2] = 0;     // #00FF00 colorkey
                }
            }
        }
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["SYSTEM3.BIN", "SO059.AGF", "SO047.AGF"]));
        var resources = new ResourceMap(catalog, new MemoryAssetStore(new Dictionary<string, byte[]>
        {
            ["SYSTEM3.BIN"] = [],
            ["SO059.AGF"] = BuildSyntheticAgf(1, 4, 3, so059Bgr),
            ["SO047.AGF"] = BuildSyntheticAgf(1, 4, 3, so047Bgr),
        }));

        Script script = ScriptAssembler.Assemble(
            table,
            "BG2_UI.BIN",
            [
                (0x00a, [I(1), I(0x41)]), // SO059 -> slot 0x41
                (0x00a, [I(2), I(0x42)]), // SO047 -> slot 0x42
                // Primary slot 0 starts with bright yellow map backdrop (to detect alpha=0 punch-through bugs):
                (0x020, [I(0), I(0), I(0), I(10), I(4), I(0xffff00)]),
                // CONFIG.BIN button canvas 0x4c: dark slate (#202030) with white button text pixel at (1,1):
                (0x00d, [I(0x4c), I(4), I(3), I(0)]),
                (0x020, [I(0x4c), I(0), I(0), I(4), I(3), I(0x202030)]),
                (0x020, [I(0x4c), I(1), I(1), I(1), I(1), I(0xffffff)]),
                // Overlay pink selection box SO059 onto 0x4c with arg8=0 (colorkeyed):
                (0x011, [I(0x41), I(0x4c), I(0), I(0), I(4), I(3), I(0), I(0), I(0)]),
                // Copy finished button 0x4c -> primary slot 0 at (0,0) with arg8=1 (opaque):
                (0x011, [I(0x4c), I(0), I(0), I(0), I(4), I(3), I(0), I(0), I(1)]),
                // FORM.BIN cobblestone floor (#604020) at (5,0,4,3) on slot 0, overlay SO047 cube with arg8=0:
                (0x020, [I(0), I(5), I(0), I(4), I(3), I(0x604020)]),
                (0x011, [I(0x42), I(0), I(0), I(0), I(4), I(3), I(5), I(0), I(0)]),
                (0x002, []),
            ],
            []);

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(10, 4);
        var graphics = new Graphics(resources, clock, canvas) { DrawMode = 0 };
        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(),
                                    graphics: graphics, build: build);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);

        RgbaImage screen = graphics.SurfacePixels(0)!;
        // CONFIG pink box: pink border at (0,0), white text PRESERVED at (1,1), dark fill PRESERVED at (2,1).
        Assert.Equal((255, 100, 200, 255), PixelAt(screen, 0, 0));
        Assert.Equal((255, 255, 255, 255), PixelAt(screen, 1, 1));
        Assert.Equal((0x20, 0x20, 0x30, 255), PixelAt(screen, 2, 1));

        // FORM wireframe cube: blue wireframe at (5,0), cobblestone floor visible through interior at (6,1).
        Assert.Equal((64, 128, 255, 255), PixelAt(screen, 5, 0));
        Assert.Equal((0x60, 0x40, 0x20, 255), PixelAt(screen, 6, 1));
    }

    [Fact]
    public void Sys3Bg2Op012PreservesColorKeyForDungeonTilesMinimapAndRedMaskPipeline()
    {
        // Issue #28 screenshot 3 regression test on 戦女神2 (3.37C):
        // FIELD.BIN calls 0x012(slot) immediately after 0x00a on dungeon tiles (MP110A), minimap (MP110D),
        // minimap cursor (SO036), and diamond mask (SO037, followed by 0x016(0x33, 0xff0000)).
        // 0x012 MUST NOT clear the #00FF00 default colorkey!
        EngineBuild build = EngineBuilds.Find("3.37C")!;
        OpcodeTable table = OpcodeTableJson.LoadEmbedded(build.AbiId);

        // 2x2 MP110A dungeon tile: (0,0) #00FF00 corner, (1,0) brown stone #806040, (0,1)/(1,1) stone.
        // AGF 24-bit BMP payload is bottom-up with 4-byte row alignment (2*3 = 6 bytes + 2 pad bytes per row):
        byte[] tileAgf = BuildSyntheticAgf(1, 2, 2, [
            0x40, 0x60, 0x80,  0x40, 0x60, 0x80,  0, 0, // y=1 (bottom)
            0x00, 0xff, 0x00,  0x40, 0x60, 0x80,  0, 0, // y=0 (top): (0,0) green corner
        ]);
        // 2x2 SO037 diamond mask: (0,0) #00FF00 outer corner, (1,0)/(0,1)/(1,1) #FF0000 interior cutout.
        byte[] maskAgf = BuildSyntheticAgf(1, 2, 2, [
            0x00, 0x00, 0xff,  0x00, 0x00, 0xff,  0, 0, // y=1: #FF0000
            0x00, 0xff, 0x00,  0x00, 0x00, 0xff,  0, 0, // y=0: (0,0) #00FF00, (1,0) #FF0000
        ]);
        // 2x2 MP110D minimap tile: solid gold #FFD000.
        byte[] miniAgf = BuildSyntheticAgf(1, 2, 2, [
            0x00, 0xd0, 0xff,  0x00, 0xd0, 0xff,  0, 0,
            0x00, 0xd0, 0xff,  0x00, 0xd0, 0xff,  0, 0,
        ]);

        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["SYSTEM3.BIN", "MP110A.AGF", "SO037.AGF", "MP110D.AGF"]));
        var resources = new ResourceMap(catalog, new MemoryAssetStore(new Dictionary<string, byte[]>
        {
            ["SYSTEM3.BIN"] = [],
            ["MP110A.AGF"] = tileAgf,
            ["SO037.AGF"] = maskAgf,
            ["MP110D.AGF"] = miniAgf,
        }));

        Script script = ScriptAssembler.Assemble(
            table,
            "FIELD.BIN",
            [
                // Exact FIELD.BIN load + 0x012 promotion + 0x016 red-mask sequence:
                (0x00a, [I(1), I(0x2c)]), (0x012, [I(0x2c)]),
                (0x00a, [I(2), I(0x33)]), (0x012, [I(0x33)]), (0x016, [I(0x33), I(0xff0000)]),
                (0x00a, [I(3), I(0x34)]), (0x012, [I(0x34)]),
                // Dungeon backbuffer slot 3 filled with dark navy (#102040); blit MP110A with arg8=0:
                (0x00d, [I(3), I(4), I(2), I(0)]),
                (0x020, [I(3), I(0), I(0), I(4), I(2), I(0x102040)]),
                (0x011, [I(0x2c), I(3), I(0), I(0), I(2), I(2), I(0), I(0), I(0)]),
                // Exact DRAWMAP minimap diamond mask pipeline:
                // 1) Copy minimap tile 0x34 -> scratch 0x32 (opaque arg8=1)
                // 2) Overlay red-keyed mask 0x33 -> scratch 0x32 (arg8=0: #FF0000 skipped, #00FF00 stamps outer corner)
                // 3) Blit scratch 0x32 -> destination slot 3 at (2,0) (arg8=0: #00FF00 corner keyed out!)
                (0x00d, [I(0x32), I(2), I(2), I(0)]),
                (0x011, [I(0x34), I(0x32), I(0), I(0), I(2), I(2), I(0), I(0), I(1)]),
                (0x011, [I(0x33), I(0x32), I(0), I(0), I(2), I(2), I(0), I(0), I(0)]),
                (0x011, [I(0x32), I(3), I(0), I(0), I(2), I(2), I(2), I(0), I(0)]),
                (0x002, []),
            ],
            []);

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(4, 2);
        var graphics = new Graphics(resources, clock, canvas) { DrawMode = 0 };
        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(),
                                    graphics: graphics, build: build);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);

        RgbaImage dst = graphics.SurfacePixels(3)!;
        // Left 2x2 (dungeon tile): (0,0) stayed navy (#00FF00 keyed out despite 0x012!); (1,0) drew stone!
        Assert.Equal((0x10, 0x20, 0x40, 255), PixelAt(dst, 0, 0));
        Assert.Equal((0x80, 0x60, 0x40, 255), PixelAt(dst, 1, 0));

        // Right 2x2 (minimap diamond cutout): (2,0) stayed navy (outer corner masked cleanly); (3,0) drew gold tile!
        Assert.Equal((0x10, 0x20, 0x40, 255), PixelAt(dst, 2, 0));
        Assert.Equal((0xff, 0xd0, 0x00, 255), PixelAt(dst, 3, 0));
    }

    [Fact]
    public void Sys3Op015ClipsDestinationWritesWithoutPresentingToSlot0AndResetsOnSceneReload()
    {
        // Issue #28 screenshot 3 viewport clip + OP.BIN / genrin2 / meishoku paired 0x015(slot, x, y, w, h) semantics:
        // 0x015 sets a destination clip rectangle on the slot without copying to primary slot 0, clips all DirectDraw
        // operations (0x011, 0x00b, 0x020, 0x01e, 0x01f, 0x034, 0x02d), restores on full-surface 0x015, and clears on ResetScene.
        EngineBuild build = EngineBuilds.Find("3.37C")!;
        OpcodeTable table = OpcodeTableJson.LoadEmbedded(build.AbiId);

        // 4x2 source image with distinct colors per column: col0=Red, col1=Yellow, col2=Cyan, col3=Magenta.
        byte[] srcBgr = new byte[4 * 2 * 3];
        (byte R, byte G, byte B)[] cols = [(255, 0, 0), (255, 255, 0), (0, 255, 255), (255, 0, 255)];
        for (int y = 0; y < 2; y++)
            for (int x = 0; x < 4; x++)
            {
                int o = ((1 - y) * 4 + x) * 3;
                srcBgr[o] = cols[x].B; srcBgr[o + 1] = cols[x].G; srcBgr[o + 2] = cols[x].R;
            }
        byte[] aciMask = BuildSyntheticAci(4, 2, [255, 255, 255, 255,  255, 255, 255, 255]);

        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["SYSTEM3.BIN", "COLS.AGF", "FULL.ACI"]));
        var resources = new ResourceMap(catalog, new MemoryAssetStore(new Dictionary<string, byte[]>
        {
            ["SYSTEM3.BIN"] = [],
            ["COLS.AGF"] = BuildSyntheticAgf(1, 4, 2, srcBgr),
            ["FULL.ACI"] = aciMask,
        }));

        Script script = ScriptAssembler.Assemble(
            table,
            "CLIP_TEST.BIN",
            [
                (0x00a, [I(1), I(10)]), // 4x2 COLS.AGF -> slot 10
                // Primary slot 0 filled with dark green (#004000) to prove 0x015 NEVER overwrites slot 0:
                (0x020, [I(0), I(0), I(0), I(8), I(4), I(0x004000)]),
                // Target slot 3 (8x4) filled with blue (#0000FF), then clipped to [x=2..6, y=1..3]:
                (0x00d, [I(3), I(8), I(4), I(0)]),
                (0x020, [I(3), I(0), I(0), I(8), I(4), I(0x0000ff)]),
                (0x015, [I(3), I(2), I(1), I(4), I(2)]),
                // 0x011 blit at dx=1, dy=1 (left column x=1 is clipped off; x=2 MUST get col1=Yellow, NOT col0=Red!):
                (0x011, [I(10), I(3), I(0), I(0), I(4), I(2), I(1), I(1), I(1)]),
                // 0x020 fill across entire 8x4 at y=0..3 with #FFFFFF: must only touch clipped [2..6, 1..3] (here y=2):
                (0x020, [I(3), I(0), I(2), I(8), I(2), I(0xffffff)]),
                // 0x01e tint across entire 8x4 toward black by 8/16: only clipped [2..6, 1..3] dims; (0,1) stays pure blue!
                (0x01e, [I(3), I(3), I(0), I(0), I(8), I(4), I(8), I(0x000000)]),
                // Target slot 4 (8x4) filled with blue, clipped to [x=2..6, y=1..3], scaled blit 0x00b 4x2 -> 8x4 at (0,0):
                // Each source column maps to 2 dest pixels: x=2..3 MUST sample col1=Yellow (zero scale drift!), x=1 stays blue!
                (0x00d, [I(4), I(8), I(4), I(0)]),
                (0x020, [I(4), I(0), I(0), I(8), I(4), I(0x0000ff)]),
                (0x015, [I(4), I(2), I(1), I(4), I(2)]),
                (0x00b, [I(10), I(4), I(0), I(0), I(4), I(2), I(0), I(0), I(8), I(4), I(1)]),
                // Target slot 5 (8x4) filled with blue, clipped to [x=2..4, y=1..2], test 0x02d masked blend:
                (0x00d, [I(5), I(8), I(4), I(0)]),
                (0x020, [I(5), I(0), I(0), I(8), I(4), I(0x0000ff)]),
                (0x015, [I(5), I(2), I(1), I(2), I(1)]),
                (0x02d, [I(2), I(10), I(5), I(5), I(0), I(0), I(4), I(2), I(1), I(1), I(4), I(2)]),
                // Restore full-surface clip on slot 3 and draw a white pixel at (0,0) to verify restoration:
                (0x015, [I(3), I(0), I(0), I(8), I(4)]),
                (0x020, [I(3), I(0), I(0), I(1), I(1), I(0xffffff)]),
                (0x002, []),
            ],
            []);

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(8, 4);
        var graphics = new Graphics(resources, clock, canvas) { DrawMode = 0 };
        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(),
                                    graphics: graphics, build: build);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);

        // Primary slot 0 stayed untouched dark green (#004000) — 0x015 NEVER copied slot 3/4/5 onto slot 0!
        RgbaImage primary = graphics.SurfacePixels(0)!;
        Assert.Equal((0, 0x40, 0, 255), PixelAt(primary, 2, 1));

        // Slot 3: outside clip stayed pure blue (untinted, unblitted, unfilled); inside clip got col1 Yellow dimmed 50%.
        RgbaImage s3 = graphics.SurfacePixels(3)!;
        Assert.Equal((255, 255, 255, 255), PixelAt(s3, 0, 0)); // written after restoring clip rect
        Assert.Equal((0, 0, 255, 255), PixelAt(s3, 1, 1));     // clipped left of rect (neither 0x011 nor 0x01e touched it)
        Assert.Equal((0, 0, 255, 255), PixelAt(s3, 0, 2));     // clipped left of 0x020 fill
        Assert.Equal((0, 0, 255, 255), PixelAt(s3, 2, 3));     // clipped below rect
        var s3In = PixelAt(s3, 2, 1);                          // col1=Yellow (255,255,0) dimmed 8/16 toward black
        Assert.InRange(s3In.R, 126, 129);
        Assert.InRange(s3In.G, 126, 129);
        Assert.Equal(0, s3In.B);
        var s3Fill = PixelAt(s3, 2, 2);                        // white fill (255,255,255) dimmed 8/16 toward black
        Assert.InRange(s3Fill.R, 126, 129);
        Assert.InRange(s3Fill.G, 126, 129);
        Assert.InRange(s3Fill.B, 126, 129);

        // Slot 4 (0x00b scaled blit under clip): (1,1) stays blue; (2,1) samples col1=Yellow; (4,1) samples col2=Cyan.
        RgbaImage s4 = graphics.SurfacePixels(4)!;
        Assert.Equal((0, 0, 255, 255), PixelAt(s4, 1, 1));
        Assert.Equal((255, 255, 0, 255), PixelAt(s4, 2, 1));
        Assert.Equal((0, 255, 255, 255), PixelAt(s4, 4, 1));
        Assert.Equal((0, 0, 255, 255), PixelAt(s4, 6, 1));

        // Slot 5 (0x02d masked blend under clip [2..4, 1..2]): (1,1) blue, (2,1) col1=Yellow, (4,1) blue, (2,2) blue.
        RgbaImage s5 = graphics.SurfacePixels(5)!;
        Assert.Equal((0, 0, 255, 255), PixelAt(s5, 1, 1));
        Assert.Equal((255, 255, 0, 255), PixelAt(s5, 2, 1));
        Assert.Equal((0, 0, 255, 255), PixelAt(s5, 4, 1));
        Assert.Equal((0, 0, 255, 255), PixelAt(s5, 2, 2));

        // ResetScene (op 0x009) clears active clip rects so a reloaded scene can draw outside slot 4's old clip.
        graphics.ResetScene();
        graphics.FillSurfaceRect(new SurfaceRectFill(4, 0, 0, 1, 1, 255, 0xff0000));
        Assert.Equal((255, 0, 0, 255), PixelAt(graphics.SurfacePixels(4)!, 0, 0));
    }

    [Fact]
    public void Sys3Op034AdditiveBlendAndOp01fTransparencyPolarityMatchBg2AndGenrin2()
    {
        // Issue #28 screenshots 1, 2, 4 + SELMOVE/BTL/AFSC blend polarity verification:
        // - 0x034 is additive blend: dst = clamp(bg + src * intensity/16, 0, 255).
        //   Black #000000 pixels in SO034 (glowing tiles) and SO048 (battle flare) leave bg 100% unchanged!
        //   Bright white text under cyan hover bar (SO059) stays crisp white (255,255,255) instead of darkening!
        // - 0x01f takes SYS3 transparency (0 = 100% src, 8 = 50/50 blend, 16 = 100% bg).
        EngineBuild build = EngineBuilds.Find("3.37C")!;
        OpcodeTable table = OpcodeTableJson.LoadEmbedded(build.AbiId);

        Script script = ScriptAssembler.Assemble(
            table,
            "BG2_BLEND.BIN",
            [
                // Background slot 10 (4x1):
                // x=0: cobblestone (100, 80, 60), x=1: cobblestone (100, 80, 60), x=2: white text (255,255,255), x=3: navy (20,40,80)
                (0x00d, [I(10), I(4), I(1), I(0)]),
                (0x020, [I(10), I(0), I(0), I(2), I(1), I(0x64503c)]),
                (0x020, [I(10), I(2), I(0), I(1), I(1), I(0xffffff)]),
                (0x020, [I(10), I(3), I(0), I(1), I(1), I(0x142850)]),
                // Glow/hover source slot 11 (4x1):
                // x=0: #000000 black outer corner (like SO034), x=1: orange glow (200,120,20), x=2: cyan hover (20,90,115), x=3: bright white (255,255,255)
                (0x00d, [I(11), I(4), I(1), I(0)]),
                (0x020, [I(11), I(0), I(0), I(1), I(1), I(0x000000)]),
                (0x020, [I(11), I(1), I(0), I(1), I(1), I(0xc87814)]),
                (0x020, [I(11), I(2), I(0), I(1), I(1), I(0x145a73)]),
                (0x020, [I(11), I(3), I(0), I(1), I(1), I(0xffffff)]),
                // 0x034 additive at intensity=8 (half) into slot 20, intensity=16 (full) into slot 21, intensity=0 into slot 22:
                (0x00d, [I(20), I(4), I(1), I(0)]),
                (0x00d, [I(21), I(4), I(1), I(0)]),
                (0x00d, [I(22), I(4), I(1), I(0)]),
                (0x034, [I(11), I(10), I(20), I(0), I(0), I(4), I(1), I(0), I(0), I(4), I(1), I(8)]),
                (0x034, [I(11), I(10), I(21), I(0), I(0), I(4), I(1), I(0), I(0), I(4), I(1), I(16)]),
                (0x034, [I(11), I(10), I(22), I(0), I(0), I(4), I(1), I(0), I(0), I(4), I(1), I(0)]),
                // 0x01f alpha blend (src=Red #FF0000 on slot 12, bg=Blue #0000FF on slot 13):
                (0x00d, [I(12), I(2), I(1), I(0)]), (0x020, [I(12), I(0), I(0), I(2), I(1), I(0xff0000)]),
                (0x00d, [I(13), I(2), I(1), I(0)]), (0x020, [I(13), I(0), I(0), I(2), I(1), I(0x0000ff)]),
                (0x00d, [I(23), I(2), I(1), I(0)]), // transparency=0  -> 100% src (Red)
                (0x00d, [I(24), I(2), I(1), I(0)]), // transparency=8  -> 50% src / 50% bg
                (0x00d, [I(25), I(2), I(1), I(0)]), // transparency=16 -> 100% bg (Blue)
                (0x01f, [I(12), I(13), I(23), I(0), I(0), I(2), I(1), I(0), I(0), I(2), I(1), I(0)]),
                (0x01f, [I(12), I(13), I(24), I(0), I(0), I(2), I(1), I(0), I(0), I(2), I(1), I(8)]),
                (0x01f, [I(12), I(13), I(25), I(0), I(0), I(2), I(1), I(0), I(0), I(2), I(1), I(16)]),
                (0x002, []),
            ],
            []);

        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(4, 1);
        var graphics = new Graphics(null, clock, canvas) { DrawMode = 0 };
        var vm = new VirtualMachine(script, table, new HeadlessWaits(), new VmOptions(),
                                    graphics: graphics, build: build);
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);

        // 0x034 half intensity (8/16):
        RgbaImage addHalf = graphics.SurfacePixels(20)!;
        Assert.Equal((100, 80, 60, 255), PixelAt(addHalf, 0, 0));    // #000000 black left cobblestone 100% untouched!
        var glowHalf = PixelAt(addHalf, 1, 0);                        // (100+100, 80+60, 60+10) = ~(200, 140, 70)
        Assert.InRange(glowHalf.R, 198, 201);
        Assert.InRange(glowHalf.G, 138, 141);
        Assert.InRange(glowHalf.B, 69, 71);
        Assert.Equal((255, 255, 255, 255), PixelAt(addHalf, 2, 0));   // white text under cyan hover stayed pure white!

        // 0x034 full intensity (16/16):
        RgbaImage addFull = graphics.SurfacePixels(21)!;
        Assert.Equal((100, 80, 60, 255), PixelAt(addFull, 0, 0));     // #000000 black still untouched!
        Assert.Equal((255, 200, 80, 255), PixelAt(addFull, 1, 0));    // R clamped 300->255, G=200, B=80
        Assert.Equal((255, 255, 255, 255), PixelAt(addFull, 3, 0));   // SO048 white flare saturates cleanly to white!

        // 0x034 zero intensity (0/16): copies bg unchanged.
        RgbaImage addZero = graphics.SurfacePixels(22)!;
        Assert.Equal((100, 80, 60, 255), PixelAt(addZero, 1, 0));

        // 0x01f transparency polarity: 0=Red(src), 8=50/50 purple, 16=Blue(bg).
        Assert.Equal((255, 0, 0, 255), PixelAt(graphics.SurfacePixels(23)!, 0, 0));
        var mid = PixelAt(graphics.SurfacePixels(24)!, 0, 0);
        Assert.InRange(mid.R, 126, 129);
        Assert.Equal(0, mid.G);
        Assert.InRange(mid.B, 126, 129);
        Assert.Equal((0, 0, 255, 255), PixelAt(graphics.SurfacePixels(25)!, 0, 0));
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
