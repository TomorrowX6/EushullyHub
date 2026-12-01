using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        public (byte[] Bytes, bool Png) ReadImage(AssetEntry entry) => (ReadAll(entry), true);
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
    public void Sys3Op00aAppliesDefaultGreenColorKeyAndBlitFlagsUseZeroForTransparentOneForOpaque()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS3324");

        // 4x2 synthetic RGBA sprite:
        //   (0,0): #00FF00 alpha=255 (DirectDraw default colorkey)
        //   (1,0): #FF0000 alpha=255 (opaque red)
        //   (2,0): #000000 alpha=0   (32-bit AGF transparent pixel)
        //   (3,0): #FF0000 alpha=128 (32-bit AGF semi-transparent red)
        byte[] rgba = new byte[4 * 2 * 4];
        void Put(int x, int y, byte r, byte g, byte b, byte a)
        {
            int o = (y * 4 + x) * 4;
            rgba[o] = r; rgba[o + 1] = g; rgba[o + 2] = b; rgba[o + 3] = a;
        }
        for (int y = 0; y < 2; y++)
        {
            Put(0, y, 0, 255, 0, 255);
            Put(1, y, 255, 0, 0, 255);
            Put(2, y, 0, 0, 0, 0);
            Put(3, y, 255, 0, 0, 128);
        }
        byte[] png = PngWriter.Write(new RgbaImage(4, 2, rgba));
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["SYSTEM3.BIN", "SPRITE.AGF"]));
        var resources = new ResourceMap(catalog, new MemoryAssetStore(new Dictionary<string, byte[]>
        {
            ["SYSTEM3.BIN"] = [],
            ["SPRITE.AGF"] = png,
        }));

        Script script = ScriptAssembler.Assemble(
            table,
            "SAVE.BIN",
            [
                // Load SPRITE.AGF (resId 1) into slot 5 via 0x00a (must attach default #00FF00 colorkey).
                (0x00a, [I(1), I(5)]),
                // Destinations filled with pure blue (#0000FF):
                // slot 3: 0x011 arg8=0 (transparent), slot 4: 0x011 arg8=1 (opaque),
                // slot 6: 0x00b arg10=0 (scaled transparent), slot 7: 0x00b arg10=1 (scaled opaque).
                (0x00d, [I(3), I(4), I(2), I(0)]),
                (0x020, [I(3), I(0), I(0), I(4), I(2), I(0x0000ff)]),
                (0x00d, [I(4), I(4), I(2), I(0)]),
                (0x020, [I(4), I(0), I(0), I(4), I(2), I(0x0000ff)]),
                (0x00d, [I(6), I(8), I(4), I(0)]),
                (0x020, [I(6), I(0), I(0), I(8), I(4), I(0x0000ff)]),
                (0x00d, [I(7), I(8), I(4), I(0)]),
                (0x020, [I(7), I(0), I(0), I(8), I(4), I(0x0000ff)]),
                (0x011, [I(5), I(3), I(0), I(0), I(4), I(2), I(0), I(0), I(0)]),
                (0x011, [I(5), I(4), I(0), I(0), I(4), I(2), I(0), I(0), I(1)]),
                (0x00b, [I(5), I(6), I(0), I(0), I(4), I(2), I(0), I(0), I(8), I(4), I(0)]),
                (0x00b, [I(5), I(7), I(0), I(0), I(4), I(2), I(0), I(0), I(8), I(4), I(1)]),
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

        // 0x011 arg8 == 0 (transparent): #00FF00 and alpha==0 stay blue; opaque red draws; alpha==128 blends!
        RgbaImage dstTrans = graphics.SurfacePixels(3)!;
        Assert.Equal((0, 0, 255), (dstTrans.Pixels[0], dstTrans.Pixels[1], dstTrans.Pixels[2]));
        Assert.Equal((255, 0, 0), (dstTrans.Pixels[4], dstTrans.Pixels[5], dstTrans.Pixels[6]));
        Assert.Equal((0, 0, 255), (dstTrans.Pixels[8], dstTrans.Pixels[9], dstTrans.Pixels[10]));
        Assert.InRange(dstTrans.Pixels[12], 126, 130);
        Assert.Equal(0, dstTrans.Pixels[13]);
        Assert.InRange(dstTrans.Pixels[14], 125, 129);

        // 0x011 arg8 == 1 (opaque): copies raw RGB including #00FF00!
        RgbaImage dstOpaque = graphics.SurfacePixels(4)!;
        Assert.Equal((0, 255, 0), (dstOpaque.Pixels[0], dstOpaque.Pixels[1], dstOpaque.Pixels[2]));
        Assert.Equal((255, 0, 0), (dstOpaque.Pixels[4], dstOpaque.Pixels[5], dstOpaque.Pixels[6]));

        // 0x00b arg10 == 0 (scaled transparent): colorkey/alpha=0 stay blue, red scales across x=2..3.
        RgbaImage scaleTrans = graphics.SurfacePixels(6)!;
        Assert.Equal((0, 0, 255), (scaleTrans.Pixels[0], scaleTrans.Pixels[1], scaleTrans.Pixels[2]));
        Assert.Equal((255, 0, 0), (scaleTrans.Pixels[2 * 4], scaleTrans.Pixels[2 * 4 + 1], scaleTrans.Pixels[2 * 4 + 2]));
        Assert.Equal((0, 0, 255), (scaleTrans.Pixels[4 * 4], scaleTrans.Pixels[4 * 4 + 1], scaleTrans.Pixels[4 * 4 + 2]));

        // 0x00b arg10 == 1 (scaled opaque): copies #00FF00 opaquely at x=0..1.
        RgbaImage scaleOpaque = graphics.SurfacePixels(7)!;
        Assert.Equal((0, 255, 0), (scaleOpaque.Pixels[0], scaleOpaque.Pixels[1], scaleOpaque.Pixels[2]));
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
