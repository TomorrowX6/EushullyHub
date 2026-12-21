using System;
using System.Collections.Generic;
using Ome.Engine.Devices;
using Ome.Engine.Diagnostics;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Sys4;
using Ome.Engine.Vm;
using Xunit;

namespace Ome.Engine.Tests;

public sealed class MapPerformanceParityTests
{
    private static void FillPattern(Graphics gfx, int slot, int w, int h, byte seed, bool transparentBorder)
    {
        gfx.CreateSurface(slot, w, h);
        gfx.MutateSurface(slot, img =>
        {
            byte[] p = img.Pixels;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 4;
                    p[i] = (byte)((x * 7 + seed) & 255);
                    p[i + 1] = (byte)((y * 11 + seed) & 255);
                    p[i + 2] = (byte)(((x ^ y) * 5 + seed) & 255);
                    p[i + 3] = (transparentBorder && (x == 0 || y == 0)) ? (byte)0 : (byte)255;
                }
            }
            return true;
        }, requestPresentation: false);
    }

    private static (Graphics Gfx, FrameClock Clock, Sys4LogicalCanvas Canvas) BuildArterialMapScene(
        int canvasW = 256, int canvasH = 144, bool opaqueBg = true)
    {
        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(canvasW, canvasH);
        var gfx = new Graphics(resources: null, clock, canvas);
        FillPattern(gfx, 73, canvasW, canvasH, 10, transparentBorder: !opaqueBg);
        FillPattern(gfx, 72, 64, 64, 20, transparentBorder: true);
        FillPattern(gfx, 74, 32, 32, 30, transparentBorder: true);
        FillPattern(gfx, 82, 16, 16, 40, transparentBorder: true);
        FillPattern(gfx, 83, 16, 16, 50, transparentBorder: true);
        FillPattern(gfx, 300, 32, 32, 60, transparentBorder: true);
        FillPattern(gfx, 81, 64, 16, 70, transparentBorder: true);

        GfxState st = gfx.State;
        st.BindDraw(0, 73, 0, 0, canvasW, canvasH, 0, 0);

        // 20 static road polygons (half 1-tex, half 2-tex)
        for (int e = 1; e <= 20; e++)
        {
            float x0 = 10 + (e * 11) % (canvasW - 40);
            float y0 = 10 + (e * 7) % (canvasH - 30);
            var verts = new GfxState.PolygonVertex[]
            {
                new(x0, y0, 0f, 0xffffffffu, 0f, 0f),
                new(x0 + 24f, y0 + 2f, 0f, 0xffffffffu, 1f, 0f),
                new(x0, y0 + 8f, 0f, 0xffffffffu, 0f, 1f),
                new(x0 + 24f, y0 + 10f, 0f, 0xffffffffu, 1f, 1f),
            };
            st.CreatePolygon(500 + e, verts, 0);
            st.SetPolygonTexture(500 + e, 0, 82);
            if ((e & 1) == 0) st.SetPolygonTexture(500 + e, 1, 83);
            st.SetPolygonColor(500 + e, 0, 0xffffffffu);
        }

        // 80 static 4x13 subpixel-offset tinted road dots (handles 1000..1079)
        for (int d = 0; d < 80; d++)
        {
            long h = 1000 + d;
            st.BindDraw(h, 72, 4, 4, 4, 13, -2, -2);
            st.SetCurrentTranslation(h, (12.25 + (d * 9.35) % (canvasW - 24), 10.75 + (d * 5.6) % (canvasH - 24), 0));
            if ((d % 3) == 1) st.SetStaticObjectColorResolved(h, 0, 255, 0x808080);
            else if ((d % 3) == 2) st.SetStaticObjectColorResolved(h, 0, 255, 0x404040);
        }

        // 20 static node pins (handles 21001..21020)
        for (int n = 1; n <= 20; n++)
            st.BindDraw(21000 + n, 74, 0, 0, 12, 16, 10 + (n * 19) % (canvasW - 20), 10 + (n * 13) % (canvasH - 20));

        // Dynamic moving character (handle 22001) + cyclic idle unit (handle 22002)
        st.BindDraw(22001, 300, 0, 0, 16, 16, 20, 20);
        st.SetSrcRect(22001, 4, 2, 60);
        st.SetTranslationChannel(22001, 0, 400, (120, 60, 0));
        st.SetScaleChannel(22001, 0, 400, (125, 125, 100));

        st.BindDraw(22002, 300, 0, 0, 16, 16, 180, 40);
        st.SetSrcRect(22002, 4, 2, 200);

        // Trailing static HUD sprite (handle 25005)
        st.BindDraw(25005, 81, 0, 0, 64, 16, 16, canvasH - 20);

        return (gfx, clock, canvas);
    }

    private static FrameDescription CloneWithoutPrefixTag(FrameDescription src)
    {
        var copy = new FrameDescription
        {
            Width = src.Width,
            Height = src.Height,
            BackgroundRgb = src.BackgroundRgb,
            PreserveExistingPixels = src.PreserveExistingPixels,
            AppendLayers = src.AppendLayers,
            SurfaceVersion = src.SurfaceVersion,
            StaticPrefixVersion = 0,
            StaticPrefixCount = 0,
        };
        copy.Items.AddRange(src.Items);
        return copy;
    }

    private static void AssertPixelsEqual(byte[] expected, byte[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            if (expected[i] != actual[i])
                Assert.Fail($"Pixel byte mismatch at offset {i} (pixel {i / 4} ch {i % 4}): expected {expected[i]}, actual {actual[i]}");
        }
    }

    [Fact]
    public void RangeTransformOpsAndClearPolygonsBumpMutationGenerationAndUpdateSnapshots()
    {
        var st = new GfxState();
        for (int i = 0; i < 30; i++)
            st.BindDraw(100 + i, 1, 0, 0, 16, 16, i * 4, 0);
        st.CreatePolygon(50, [new(0, 0, 0, 0xffffffffu, 0, 0), new(10, 0, 0, 0xffffffffu, 1, 0), new(0, 10, 0, 0xffffffffu, 0, 1)], 0);

        // Populate snapshot cache
        var list = new List<RenderObject>();
        st.SnapshotVisibleObjects(0, list);
        Assert.Equal(31, list.Count);
        long gen0 = st.MutationGeneration;

        // Op 0x256 SetCurrentTranslationRange must bump MutationGeneration & invalidate cached snapshot
        st.SetCurrentTranslationRange(105, 10, (12.5, -4.25, 0));
        Assert.True(st.MutationGeneration > gen0);
        st.SnapshotVisibleObjects(16, list);
        RenderObject obj105 = list.Find(x => x.Handle == 105);
        Assert.Equal(12.5, obj105.Transform.TranslateX);
        Assert.Equal(-4.25, obj105.Transform.TranslateY);
        Assert.Equal(0.0, list.Find(x => x.Handle == 104).Transform.TranslateX);
        Assert.Equal(0.0, list.Find(x => x.Handle == 115).Transform.TranslateX);

        // Op 0x254 SetCurrentScaleRange
        long gen1 = st.MutationGeneration;
        st.SetCurrentScaleRange(105, 10, (150, 50, 100));
        Assert.True(st.MutationGeneration > gen1);
        st.SnapshotVisibleObjects(32, list);
        Assert.Equal(1.5, list.Find(x => x.Handle == 110).Transform.ScaleX);
        Assert.Equal(0.5, list.Find(x => x.Handle == 110).Transform.ScaleY);

        // Op 0x253 ResetCurrentTransformRange
        long gen2 = st.MutationGeneration;
        st.ResetCurrentTransformRange(105, 10);
        Assert.True(st.MutationGeneration > gen2);
        st.SnapshotVisibleObjects(48, list);
        RenderObject reset110 = list.Find(x => x.Handle == 110);
        Assert.Equal(1.0, reset110.Transform.ScaleX);
        Assert.Equal(0.0, reset110.Transform.TranslateX);

        // ClearPolygons must bump MutationGeneration & drop polygon from cached snapshot
        long gen3 = st.MutationGeneration;
        st.ClearPolygons();
        Assert.True(st.MutationGeneration > gen3);
        st.SnapshotVisibleObjects(64, list);
        Assert.Equal(30, list.Count);
        Assert.DoesNotContain(list, x => x.Handle == 50);
    }

    [Fact]
    public void SnapshotCacheMatchesUncachedStateAcrossAnimationsRangeOneShotAndSrcOneShot()
    {
        var (gfxA, _, _) = BuildArterialMapScene();
        var (gfxB, _, _) = BuildArterialMapScene();

        // Add range one-shot transform over handles 1000..1010 and pooled/unpooled alternation
        gfxA.State.SetRangeTransform(1000, 10, (50, 50, 0));
        gfxA.State.SetRangeTranslationChannel(0, 200, (15, -8, 0));
        gfxB.State.SetRangeTransform(1000, 10, (50, 50, 0));
        gfxB.State.SetRangeTranslationChannel(0, 200, (15, -8, 0));

        var listA = new List<RenderObject>();
        for (int step = 0; step <= 30; step++)
        {
            long t = step * 16;
            // gfxA uses pooled reusable snapshot cache; gfxB forces fresh uncached walk via no-op mutation on dummy hidden handle
            gfxA.State.SnapshotVisibleObjects(t, listA);
            IReadOnlyList<RenderObject> unpooledA = gfxA.State.SnapshotVisibleObjects(t);

            gfxB.State.GetOrCreate(999999).Visible = false;
            IReadOnlyList<RenderObject> freshB = gfxB.State.SnapshotVisibleObjects(t);

            Assert.Equal(freshB.Count, listA.Count);
            Assert.Equal(freshB.Count, unpooledA.Count);
            for (int i = 0; i < freshB.Count; i++)
            {
                Assert.Equal(freshB[i].Handle, listA[i].Handle);
                Assert.Equal(freshB[i].SrcX, listA[i].SrcX);
                Assert.Equal(freshB[i].SrcY, listA[i].SrcY);
                Assert.Equal(freshB[i].Transform, listA[i].Transform);
                Assert.Equal(freshB[i].Alpha, listA[i].Alpha);
                Assert.Equal(freshB[i].Tint, listA[i].Tint);
                Assert.Equal(freshB[i].TimeVarying, listA[i].TimeVarying);
                Assert.Equal(freshB[i].Extras?.RangeTransform, listA[i].Extras?.RangeTransform);
                Assert.Equal(freshB[i].Transform, unpooledA[i].Transform);
            }
        }

        // SrcOneShotEnabled (flags=0 collapses object to empty at completion) without index drift
        gfxA.State.SetSrcRectOneShot(22001, 0, 100, 4, 2, flags: 0);
        gfxB.State.SetSrcRectOneShot(22001, 0, 100, 4, 2, flags: 0);
        for (long t = 1000; t <= 1200; t += 25)
        {
            gfxA.State.SnapshotVisibleObjects(t, listA);
            gfxB.State.GetOrCreate(999999).Visible = false;
            IReadOnlyList<RenderObject> freshB = gfxB.State.SnapshotVisibleObjects(t);
            Assert.Equal(freshB.Count, listA.Count);
            for (int i = 0; i < freshB.Count; i++)
            {
                Assert.Equal(freshB[i].Handle, listA[i].Handle);
                Assert.Equal(freshB[i].SrcX, listA[i].SrcX);
                Assert.Equal(freshB[i].SrcY, listA[i].SrcY);
            }
        }
    }

    [Theory]
    [InlineData(false)] // standard clean frame (!PreserveExistingPixels)
    [InlineData(true)]  // Arterial 0x20c PresentFrame pattern (PreserveExistingPixels=true + opaque full-screen BG)
    public void ReferenceRendererPrefixCacheIsBitExactAcrossMovementAndStepMutations(bool usePresentFrame)
    {
        var (gfx, clock, canvas) = BuildArterialMapScene(opaqueBg: true);
        var cachedRenderer = new ReferenceRenderer(canvas);
        var uncachedRenderer = new ReferenceRenderer(canvas);

        if (usePresentFrame)
        {
            gfx.PresentFrame(); // arms PreserveExistingPixels = true on backbuffer publication
        }

        for (int step = 0; step < 25; step++)
        {
            long t = step * 16;
            if (step > 0) clock.Advance(0.016);

            // Simulate step-boundary character mutation (like ALLMAP.BIN between steps) at step 10:
            // bumps GfxState._mutationGeneration while prefix [0..21020] stays identical!
            if (step == 10)
            {
                gfx.State.SetCurrentTranslation(22001, (40, 25, 0));
                gfx.State.SetTranslationChannel(22001, 0, 300, (160, 90, 0));
            }

            // Simulate prefix mutation (road tint change inside static prefix) at step 16:
            // must invalidate cached prefix and re-rasterize with 0 pixel diff!
            if (step == 16)
            {
                gfx.State.SetStaticObjectColorResolved(1020, 0, 255, 0xff4040);
            }

            // Simulate unrelated dynamic HUD surface write (slot 81) at step 20:
            // prefix should still match and output 0 pixel diff!
            if (step == 20)
            {
                gfx.FillSurfaceRect(new SurfaceRectFill(81, 0, 0, 32, 16, 255, 0x00ff80));
            }

            if (usePresentFrame)
                gfx.PresentFrame();

            FrameDescription frame = gfx.LowerFrame(t);
            Assert.True(frame.StaticPrefixVersion > 0);
            Assert.True(frame.StaticPrefixCount >= 100);
            if (usePresentFrame)
                Assert.True(frame.PreserveExistingPixels);

            cachedRenderer.Draw(frame);
            uncachedRenderer.Draw(CloneWithoutPrefixTag(frame));
            AssertPixelsEqual(uncachedRenderer.Pixels, cachedRenderer.Pixels);
        }

        Assert.True(cachedRenderer.PrefixCacheHitCount >= 18,
            $"Expected sustained prefix cache hits across movement & step boundaries, got {cachedRenderer.PrefixCacheHitCount}");

        // Prefix dynamic surface write (slot 72 used by road dots inside prefix) must invalidate lowered + rendered prefix
        gfx.FillSurfaceRect(new SurfaceRectFill(72, 4, 4, 4, 13, 255, 0x22ff99));
        if (usePresentFrame) gfx.PresentFrame();
        FrameDescription afterDotEdit = gfx.LowerFrame(500);
        cachedRenderer.Draw(afterDotEdit);
        uncachedRenderer.Draw(CloneWithoutPrefixTag(afterDotEdit));
        AssertPixelsEqual(uncachedRenderer.Pixels, cachedRenderer.Pixels);

        // ForgetPreparedPixels must drop cached prefix cleanly without corrupting subsequent frames
        cachedRenderer.ForgetPreparedPixels();
        gfx.ForgetDecodedImages();
        gfx.RecoverMemoryPressure();
        if (usePresentFrame) gfx.PresentFrame();
        FrameDescription afterForget = gfx.LowerFrame(516);
        cachedRenderer.Draw(afterForget);
        uncachedRenderer.Draw(CloneWithoutPrefixTag(afterForget));
        AssertPixelsEqual(uncachedRenderer.Pixels, cachedRenderer.Pixels);
    }

    [Fact]
    public void ReferenceRendererPrefixCacheNeverFalselyActivatesOnTranslucentPreserveOrAppendLayers()
    {
        // Translucent BG (alpha=0 border) with PreserveExistingPixels=true depends on previous canvas pixels!
        var (gfx, clock, canvas) = BuildArterialMapScene(opaqueBg: false);
        var cachedRenderer = new ReferenceRenderer(canvas);
        var uncachedRenderer = new ReferenceRenderer(canvas);

        // Prime both renderers with distinct non-black background color
        gfx.State.SetDisplayBackgroundColor(0x336699);
        FrameDescription prime = gfx.LowerFrame(0);
        cachedRenderer.Draw(prime);
        uncachedRenderer.Draw(CloneWithoutPrefixTag(prime));
        AssertPixelsEqual(uncachedRenderer.Pixels, cachedRenderer.Pixels);

        // Now present with PreserveExistingPixels=true over translucent BG
        gfx.PresentFrame();
        int hitsBefore = cachedRenderer.PrefixCacheHitCount;
        for (int i = 1; i <= 5; i++)
        {
            clock.Advance(0.016);
            gfx.PresentFrame();
            FrameDescription f = gfx.LowerFrame(i * 16);
            Assert.True(f.PreserveExistingPixels);
            cachedRenderer.Draw(f);
            uncachedRenderer.Draw(CloneWithoutPrefixTag(f));
            AssertPixelsEqual(uncachedRenderer.Pixels, cachedRenderer.Pixels);
        }
        Assert.Equal(hitsBefore, cachedRenderer.PrefixCacheHitCount);

        // AppendLayers=true with opaque first item must also never clear/replace existing pixels via prefix cache
        FrameDescription appendFrame = gfx.LowerFrame(100);
        appendFrame.PreserveExistingPixels = true;
        appendFrame.AppendLayers = true;
        cachedRenderer.Draw(appendFrame);
        uncachedRenderer.Draw(CloneWithoutPrefixTag(appendFrame));
        AssertPixelsEqual(uncachedRenderer.Pixels, cachedRenderer.Pixels);
        Assert.Equal(hitsBefore, cachedRenderer.PrefixCacheHitCount);
    }

    [Fact]
    public void ReferenceRendererPrefixCacheSupportsUnversionedFramesViaCommonPrefixFallback()
    {
        var (gfx, _, canvas) = BuildArterialMapScene(opaqueBg: true);
        var cachedRenderer = new ReferenceRenderer(canvas);
        var uncachedRenderer = new ReferenceRenderer(canvas);

        for (int i = 0; i < 6; i++)
        {
            FrameDescription raw = gfx.LowerFrame(i * 16);
            FrameDescription unversioned = CloneWithoutPrefixTag(raw);
            cachedRenderer.Draw(unversioned);
            uncachedRenderer.Draw(CloneWithoutPrefixTag(raw));
            AssertPixelsEqual(uncachedRenderer.Pixels, cachedRenderer.Pixels);
        }
        // Frame 0 records prev, Frame 1 captures common prefix, Frames 2..5 hit!
        Assert.True(cachedRenderer.PrefixCacheHitCount >= 4,
            $"Expected >= 4 common-prefix fallback hits, got {cachedRenderer.PrefixCacheHitCount}");
    }

    [Fact]
    public void AudioReloadSameSoundEffectStopsAndRewindsWithoutRedecoding()
    {
        var rig = new AudioRig();
        rig.Audio.LoadSoundEffect(40, 3);
        rig.Audio.StartSoundEffect(3, 0);
        Assert.Single(rig.Device.CommandsStartingWith("load 3 "));
        Assert.True(rig.Audio.IsChannelPlaying(3));

        // Schedule a delayed start, then reload the exact same SFX on channel 3 (Arterial ALLMAP.BIN step pattern)
        rig.Audio.ScheduleSoundEffectStart(3, 0, 200);
        rig.Device.Commands.Clear();
        rig.Audio.LoadSoundEffect(40, 3);

        // Must NOT re-invoke _device.Load; must stop/rewind channel 3 and cancel the pending delayed start
        Assert.Empty(rig.Device.CommandsStartingWith("load 3 "));
        Assert.Contains("stop 3", rig.Device.Commands);
        Assert.False(rig.Audio.IsChannelPlaying(3));
        rig.Advance(500);
        Assert.Empty(rig.Device.CommandsStartingWith("play 3 "));

        // Subsequent StartSoundEffect replays the still-loaded clip cleanly
        rig.Audio.StartSoundEffect(3, 0);
        Assert.Equal(["play 3 sfx:40 once 0.0dB"], rig.Device.CommandsStartingWith("play 3 "));
        Assert.True(rig.Audio.IsChannelPlaying(3));

        // Loading a DIFFERENT resource or loading after ReleaseSoundEffect still calls _device.Load
        rig.Device.Commands.Clear();
        rig.Audio.LoadSoundEffect(41, 3);
        Assert.Single(rig.Device.CommandsStartingWith("load 3 "));
        rig.Audio.ReleaseSoundEffect(3);
        rig.Device.Commands.Clear();
        rig.Audio.LoadSoundEffect(41, 3);
        Assert.Single(rig.Device.CommandsStartingWith("load 3 "));
    }

    [Fact]
    public void InputAndWaitsTracksScriptBurstActivityAccurately()
    {
        var clock = new FrameClock();
        using var locator = new PageLocatorState("ALLMAP", null);
        InputAndWaits waits = HeadlessNativesTests.Waits(locator, clock);

        Assert.False(waits.IsScriptBurstActive);
        waits.EnterScriptContext("ALLMAP.BIN");
        Assert.True(waits.IsScriptBurstActive);
        waits.EnterScriptContext("DRAWMAP.BIN");
        Assert.True(waits.IsScriptBurstActive);
        waits.ExitScriptContext("DRAWMAP.BIN");
        Assert.True(waits.IsScriptBurstActive);
        waits.ExitScriptContext("ALLMAP.BIN");
        Assert.False(waits.IsScriptBurstActive);
    }

    [Fact]
    public void VmFastOpFloatAnd2DArrayOpsExecuteIdenticallyOnSys4438()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4438");
        int Op(string label)
        {
            foreach (OpcodeDefinition def in table.Entries)
                if (def.CanonicalLabel == label) return def.Opcode;
            throw new InvalidOperationException($"Missing SYS4438 opcode {label}");
        }

        static Operand I(long v) => new(0, v);
        static Operand G(long a) => new(3, a);

        // 2D array layout at global[100]: row stride = 4, element (2, 3) -> global[100 + 2*4 + 3] = global[111] = 777
        var ops = new List<(int, Operand[])>
        {
            (Op("mov"), [G(111), I(777)]),
            (Op("lookup-array-2d"), [G(1), G(100), I(4), I(2), I(3)]),
            (Op("div"), [G(2), I(100), I(7)]),          // 14
            (Op("mod"), [G(3), I(100), I(7)]),          // 2
            (Op("shl"), [G(4), I(3), I(4)]),            // 48
            (Op("sar"), [G(5), I(-32), I(2)]),          // -8
            (Op("absolute-value"), [G(6), I(-42)]),     // 42
            (Op("mov"), [G(7), I(0)]),
            (Op("bit-set"), [G(7), I(5)]),              // 32
            (Op("check-bit"), [G(8), G(7), I(5)]),      // 1
            (Op("bit-reset"), [G(7), I(5)]),            // 0
            (Op("check-bit"), [G(9), G(7), I(5)]),      // 0
            // Float ops (Arterial SYS4438 DRAWMAP / DRAWFIELD hot path)
            (Op("mov-float"), [G(20), I(10)]),
            (Op("add-float"), [G(21), G(20), I(5)]),    // 15.0f
            (Op("sub-float"), [G(22), G(21), I(3)]),    // 12.0f
            (Op("mul-float"), [G(23), G(22), I(2)]),    // 24.0f
            (Op("div-float"), [G(24), G(23), I(4)]),    // 6.0f
            (Op("float-to-int"), [G(25), G(24)]),       // 6
            (Op("lt-float"), [G(28), G(24), I(7)]),     // 1
            (Op("gr-float"), [G(30), G(24), I(5)]),     // 1
            (Op("ret"), []),
        };

        var instructions = new List<Instruction>(ops.Count);
        var indexByOffset = new Dictionary<int, int>(ops.Count);
        for (int i = 0; i < ops.Count; i++)
        {
            instructions.Add(new Instruction(i * 4, ops[i].Item1, ops[i].Item2));
            indexByOffset[i * 4] = i;
        }
        var script = new Ome.Engine.Model.Script
        {
            Name = "FAST_OP_TEST.BIN",
            Header = new ScriptHeader(0, 0, 0, 0, 0, 0),
            Instructions = instructions,
            IndexByOffset = indexByOffset,
            Strings = new Dictionary<int, string>(),
        };
        var vm = new VirtualMachine(script, table, new RecordingWaits(), new VmOptions { MaxSteps = 10_000 });
        vm.Run();

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(777, vm.Globals[1]);
        Assert.Equal(14, vm.Globals[2]);
        Assert.Equal(2, vm.Globals[3]);
        Assert.Equal(48, vm.Globals[4]);
        Assert.Equal(-8, vm.Globals[5]);
        Assert.Equal(42, vm.Globals[6]);
        Assert.Equal(0, vm.Globals[7]);
        Assert.Equal(1, vm.Globals[8]);
        Assert.Equal(0, vm.Globals[9]);
        Assert.Equal(6, vm.Globals[25]);
        Assert.Equal(1, vm.Globals[28]);
        Assert.Equal(1, vm.Globals[30]);

        // Also cover eq-float / ne-float / lte-float / gre-float on SYS4443
        OpcodeTable table443 = OpcodeTableJson.LoadEmbedded("SYS4443");
        int Op443(string label)
        {
            foreach (OpcodeDefinition def in table443.Entries)
                if (def.CanonicalLabel == label) return def.Opcode;
            throw new InvalidOperationException($"Missing SYS4443 opcode {label}");
        }
        var ops443 = new List<(int, Operand[])>
        {
            (Op443("mov-float"), [G(1), I(6)]),
            (Op443("eq-float"), [G(2), G(1), I(6)]),
            (Op443("ne-float"), [G(3), G(1), I(7)]),
            (Op443("lte-float"), [G(4), G(1), I(6)]),
            (Op443("gre-float"), [G(5), G(1), I(6)]),
            (Op443("ret"), []),
        };
        var ins443 = new List<Instruction>(ops443.Count);
        var idx443 = new Dictionary<int, int>(ops443.Count);
        for (int i = 0; i < ops443.Count; i++)
        {
            ins443.Add(new Instruction(i * 4, ops443[i].Item1, ops443[i].Item2));
            idx443[i * 4] = i;
        }
        var vm443 = new VirtualMachine(
            new Ome.Engine.Model.Script
            {
                Name = "FAST_OP_443.BIN",
                Header = new ScriptHeader(0, 0, 0, 0, 0, 0),
                Instructions = ins443,
                IndexByOffset = idx443,
                Strings = new Dictionary<int, string>(),
            },
            table443, new RecordingWaits(), new VmOptions { MaxSteps = 10_000 });
        vm443.Run();
        Assert.Equal("exit", vm443.HaltReason);
        Assert.Equal(1, vm443.Globals[2]);
        Assert.Equal(1, vm443.Globals[3]);
        Assert.Equal(1, vm443.Globals[4]);
        Assert.Equal(1, vm443.Globals[5]);
    }
}
