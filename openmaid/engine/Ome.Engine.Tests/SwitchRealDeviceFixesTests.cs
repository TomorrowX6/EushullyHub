using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using Ome.Engine.Devices;
using Ome.Engine.Diagnostics;
using Ome.Engine.Hosting;
using Ome.Engine.Moc;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Persistence;
using Ome.Engine.Sys4;
using Ome.Engine.Text;
using Ome.Engine.Vm;
using Xunit;

namespace Ome.Engine.Tests;

public sealed class SwitchRealDeviceFixesTests
{
    private static readonly OpcodeTable Table = OpcodeTableJson.Load(Paths.OpcodesJson);
    private static readonly NativeSaveIdentity Identity =
        new(NativeSaveMagic.S4SD, 0x4a343234, "switch-fix-test", 3, 10,
            new NativeSaveBankDimensions(402459, 1, 789, 1, 1, 1));
    private static Operand I(long value) => new(0, value);
    private static Operand G(long address) => new(3, address);

    // =========================================================================
    // Part A: ReplaceSurfacePixels / 0x1af thumbnail blank bug & BlendKind ABI
    // =========================================================================

    [Fact]
    public void BlendKindEnumValuesMatchSwitchRasterAbi()
    {
        Assert.Equal(0, (int)BlendKind.Opaque);
        Assert.Equal(1, (int)BlendKind.Alpha);
        Assert.Equal(2, (int)BlendKind.Additive);
        Assert.Equal(3, (int)BlendKind.Subtractive);
        Assert.Equal(4, (int)BlendKind.Copy);
        Assert.Equal(5, (int)BlendKind.CopyAll);
    }

    [Theory]
    [InlineData(false)] // never-allocated empty slot
    [InlineData(true)]  // previously created and released (0x1fa) slot
    public void ReplaceSurfacePixels_OnEmptyOrReleasedSlotWithColoredObject_RendersThumbnailRgbNotSolidFill(
        bool releaseFirst)
    {
        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(4, 4);
        var graphics = new Graphics(null, clock, canvas);
        GfxState gfx = graphics.State;

        if (releaseFirst)
        {
            graphics.CreateSurface(20, 4, 4);
            graphics.ReleaseSurface(20);
        }

        // Script sets object color (0x203) to opaque white BEFORE binding the thumbnail slot (0x1fb),
        // then loads the thumbnail into the slot (0x1af -> ReplaceSurfacePixels).
        gfx.SetStaticObjectColorResolved(100, 0, 255, 0xffffff);
        gfx.BindDraw(100, 20, 0, 0, 4, 4, 0, 0);

        byte[] thumb = new byte[4 * 4 * 4];
        for (int i = 0; i < 16; i++)
        {
            thumb[i * 4] = 0x24;
            thumb[i * 4 + 1] = 0x7A;
            thumb[i * 4 + 2] = 0xD8;
            thumb[i * 4 + 3] = 0xFF;
        }

        Assert.True(graphics.ReplaceSurfacePixels(20, 4, 4, thumb));

        var renderer = new ReferenceRenderer(canvas);
        renderer.Draw(graphics.LowerFrame(clock.NowMs));

        // Must render actual thumbnail RGB (0x24, 0x7A, 0xD8), NOT a solid white fill (0xFF, 0xFF, 0xFF)!
        for (int i = 0; i < 16; i++)
        {
            int off = i * 4;
            Assert.Equal((0x24, 0x7A, 0xD8, 0xFF),
                (renderer.Pixels[off], renderer.Pixels[off + 1], renderer.Pixels[off + 2], renderer.Pixels[off + 3]));
        }
    }

    [Fact]
    public void VmOp1af_IntoReleasedSlotBoundToColoredObject_RendersThumbnailPixelsAndNoColorKeyHoles()
    {
        string root = Path.Combine(Path.GetTempPath(), "ome-thumb-fix-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var store = new DirectoryNativeDatStore(root, Identity);
            var clock = new FrameClock();
            var canvas = new Sys4LogicalCanvas(4, 4);
            var graphics = new Graphics(null, clock, canvas);

            // Seed source slot 7 with a distinct non-white thumbnail containing pure green (0x00ff00) pixels.
            byte[] thumb = new byte[4 * 4 * 4];
            for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
            {
                int off = (y * 4 + x) * 4;
                if ((x + y) % 2 == 0)
                {
                    // Exact match for the stale 0x1f9 color key (0x00ff00) used below!
                    thumb[off] = 0x00; thumb[off + 1] = 0xFF; thumb[off + 2] = 0x00; thumb[off + 3] = 0xFF;
                }
                else
                {
                    thumb[off] = 0xC0; thumb[off + 1] = 0x40; thumb[off + 2] = 0x20; thumb[off + 3] = 0xFF;
                }
            }
            graphics.PublishSurfacePixels(7, new RgbaImage(4, 4, thumb));

            // Test both cases in one VM run:
            // - Slot 11: released via 0x1fa, object 200 has white static color (0x203) + 0x1fb, then 0x1af loads into slot 11.
            // - Slot 12: previously loaded with color-keyed 0x1f9 (key 0x00ff00), object 201 bound to slot 12, then 0x1af replaces slot 12.
            var script = ScriptAssembler.Assemble(Table, "THUMB_RENDER",
            [
                (0x1ae, [G(100), I(1), I(7)]),                         // save thumbnail slot 1 from surface 7
                (0x1f8, [I(11), I(4), I(4), I(0)]),                    // create slot 11
                (0x1fa, [I(11)]),                                      // release slot 11
                (0x203, [I(200), I(0), I(255), I(0xffffff)]),          // set white color on handle 200
                (0x1fb, [I(200), I(11), I(0), I(0), I(4), I(4), I(0), I(0)]),
                (0x1af, [G(101), I(1), I(11)]),                        // load thumbnail into released slot 11

                (0x1f9, [I(0x1234), I(12), I(0x00ff00)]),              // load color-keyed asset (key 0x00ff00) into slot 12
                (0x1fb, [I(201), I(12), I(0), I(0), I(4), I(4), I(0), I(0)]),
                (0x1af, [G(102), I(1), I(12)]),                        // replace slot 12 with thumbnail
                (0x2, []),
            ], []);

            var vm = new VirtualMachine(script, Table, new RecordingWaits(),
                saves: new SavesAndSettings(store: store), graphics: graphics);
            vm.Run();

            Assert.Equal("exit", vm.HaltReason);
            Assert.Equal(0, vm.Globals[100]);
            Assert.Equal(0, vm.Globals[101]);
            Assert.Equal(0, vm.Globals[102]);

            // Verify slot 11 alone (hide 201) renders exact thumbnail RGB (not white solid fill).
            graphics.State.EraseRange(201, 1);
            var renderer = new ReferenceRenderer(canvas);
            FrameDescription frame11 = graphics.LowerFrame(clock.NowMs);
            frame11.BackgroundRgb = 0x112233;
            renderer.Draw(frame11);
            Assert.Equal((0x00, 0xFF, 0x00, 0xFF),
                (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2], renderer.Pixels[3]));
            Assert.Equal((0xC0, 0x40, 0x20, 0xFF),
                (renderer.Pixels[4], renderer.Pixels[5], renderer.Pixels[6], renderer.Pixels[7]));

            // Verify slot 12 alone (re-bind 201, hide 200) has NO color-key holes on its 0x00ff00 pixels!
            graphics.State.EraseRange(200, 1);
            graphics.State.BindDraw(201, 12, 0, 0, 4, 4, 0, 0);
            FrameDescription frame12 = graphics.LowerFrame(clock.NowMs);
            frame12.BackgroundRgb = 0x112233;
            renderer.Draw(frame12);
            // If stale color key 0x00ff00 survived, pixel (0,0) would show background 0x112233 instead of 0x00ff00!
            Assert.Equal((0x00, 0xFF, 0x00, 0xFF),
                (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2], renderer.Pixels[3]));
            Assert.Equal((0xC0, 0x40, 0x20, 0xFF),
                (renderer.Pixels[4], renderer.Pixels[5], renderer.Pixels[6], renderer.Pixels[7]));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // =========================================================================
    // Part C: Transform2DMath fast paths differential verification
    // =========================================================================

    [Fact]
    public void Transform2DMath_NoRotationAndPureZAxisFastPaths_MatchFull4x4Oracle()
    {
        var random = new Random(0x517C4);
        double[] specialAngles = [0.0, 90.0, -90.0, 180.0, -180.0, 360.0, 45.0, -135.25];

        for (int i = 0; i < 600; i++)
        {
            bool pureNoRot = i < 200;
            bool pureZRot = i >= 200;

            double angle1 = pureNoRot ? 0.0
                : (i % 7 == 0 ? specialAngles[i % specialAngles.Length] : Next(random, -360, 360));
            double angle2 = pureNoRot ? 0.0
                : (i % 5 == 0 ? specialAngles[(i + 3) % specialAngles.Length] : Next(random, -360, 360));

            double z1 = (i % 3 == 0) ? -Next(random, 0.1, 3.0) : (i % 11 == 0 ? 0.0 : Next(random, 0.1, 3.0));
            double z2 = (i % 4 == 0) ? -Next(random, 0.1, 3.0) : (i % 13 == 0 ? 0.0 : Next(random, 0.1, 3.0));

            var t = new TransformState(
                i % 17 == 0 ? 0.0 : Next(random, -3, 3),
                i % 19 == 0 ? 0.0 : Next(random, -3, 3),
                Next(random, -3, 3),
                Next(random, -500, 500), Next(random, -500, 500), Next(random, -500, 500),
                Next(random, -1000, 1000), Next(random, -1000, 1000), Next(random, -1000, 1000),
                pureZRot ? 0.0 : Next(random, -1, 1),
                pureZRot ? 0.0 : Next(random, -1, 1),
                z1,
                angle1);

            var rotCycle = new RotationCycleState(
                Enabled: !pureNoRot && (i % 2 == 0),
                PeriodMs: 1000,
                AxisX: 0.0, AxisY: 0.0, AxisZ: z2,
                AngleDegrees: angle2);

            var scaleCycle = new ScaleCycleState(
                Enabled: (i % 3 != 0),
                PeriodMs: 1000,
                ScaleX: Next(random, -2.5, 2.5),
                ScaleY: Next(random, -2.5, 2.5),
                ScaleZ: Next(random, -2.5, 2.5));

            var transCycle = new TranslationCycleState(
                Enabled: (i % 4 != 0),
                PeriodMs: 1000,
                TranslateX: Next(random, -400, 400),
                TranslateY: Next(random, -400, 400),
                TranslateZ: Next(random, -400, 400));

            Affine2D expected = OracleBuild4x4(t, rotCycle, scaleCycle, transCycle);
            Affine2D actual = Transform2DMath.Build(t, rotCycle, scaleCycle, transCycle);

            Assert.Equal(expected.XX, actual.XX, 11);
            Assert.Equal(expected.XY, actual.XY, 11);
            Assert.Equal(expected.YX, actual.YX, 11);
            Assert.Equal(expected.YY, actual.YY, 11);
            Assert.Equal(expected.TX, actual.TX, 10);
            Assert.Equal(expected.TY, actual.TY, 10);
        }
    }

    // =========================================================================
    // Part C: MocPose dirty-parameter & deformer hierarchy skipping
    // =========================================================================

    [Fact]
    public void MocPose_DirtyParameterSkipping_MatchesFreshPoseBitForBitIncludingVisibilityToggles()
    {
        var w = new MocTestWriter();
        float[] uvs = [0f, 0f, 1f, 0f, 0f, 1f];
        MocModel model = MocReader.Read(w.File(m => m.Model(
            () => m.Array(
                () => m.ParamDef("P_HEAD", -1, 1, 0),
                () => m.ParamDef("P_EYE", 0, 1, 0),
                () => m.ParamDef("P_BODY", -1, 1, 0)),
            () => m.Array(
                () => m.Part("HEAD", false, true,
                    () => m.Array(
                        () => m.Rotation("ROT_HEAD", "DST_BASE", () => m.Pivots(("P_HEAD", [-1f, 1f])),
                            [() => m.Affine(10f, 10f, 1f, 1f, -30f), () => m.Affine(30f, 20f, 1.2f, 1.2f, 30f)]),
                        () => m.Warp("WARP_EYE", "ROT_HEAD", 1, 1, () => m.Pivots(("P_EYE", [0f, 1f])),
                            [[0, 0, 20, 0, 0, 20, 20, 20], [2, 1, 22, 1, 2, 21, 22, 21]])),
                    () => m.Array(
                        () => m.Mesh("M_EYE", "WARP_EYE", () => m.Pivots(("P_EYE", [0f, 1f])), 500, [500, 500], [1f, 0.8f],
                            texture: 0, pointCount: 3, indices: [0, 1, 2],
                            points: [[0.1f, 0.1f, 0.9f, 0.1f, 0.1f, 0.9f], [0.2f, 0.2f, 0.8f, 0.2f, 0.2f, 0.8f]], uvs: uvs))),
                () => m.Part("BODY", false, true,
                    () => m.Array(
                        () => m.Rotation("ROT_BODY", "DST_BASE", () => m.Pivots(("P_BODY", [-1f, 1f])),
                            [() => m.Affine(0f, 0f, 1f, 1f, -15f), () => m.Affine(5f, 5f, 1f, 1f, 15f)])),
                    () => m.Array(
                        () => m.Mesh("M_BODY", "ROT_BODY", () => m.Pivots(), 400, [400], [1f],
                            texture: 0, pointCount: 3, indices: [0, 1, 2],
                            points: [[0, 0, 10, 0, 0, 10]], uvs: uvs)))),
            128, 128)));

        var incremental = new MocPose(model);
        incremental.Update();
        AssertBitExactPose(model, incremental, 0f, 0f, 0f, 1f, 1f);

        // Step 1: Mutate ONLY P_EYE -> ROT_HEAD and ROT_BODY and M_BODY must NOT re-evaluate!
        int defInterpBefore = incremental.DeformerInterpolateCount;
        int defTransBefore = incremental.DeformerTransformCount;
        int meshTransBefore = incremental.MeshTransformCount;

        incremental.Parameters.Set(1, 0.6f); // P_EYE
        incremental.Update();

        Assert.Equal(defInterpBefore + 1, incremental.DeformerInterpolateCount); // only WARP_EYE
        Assert.Equal(defTransBefore + 1, incremental.DeformerTransformCount);    // only WARP_EYE
        Assert.Equal(meshTransBefore + 1, incremental.MeshTransformCount);       // only M_EYE
        AssertBitExactPose(model, incremental, 0f, 0.6f, 0f, 1f, 1f);

        // Step 2: Hide HEAD part (opacity = 0), mutate P_HEAD while HEAD is hidden, then restore HEAD opacity = 1
        // with NO parameter change on the restore frame -> M_EYE MUST still pick up the new ROT_HEAD transform!
        incremental.SetPartOpacity("HEAD", 0f);
        incremental.Parameters.Set(0, 0.75f); // P_HEAD
        incremental.Update();
        AssertBitExactPose(model, incremental, 0.75f, 0.6f, 0f, 0f, 1f);

        incremental.SetPartOpacity("HEAD", 1f);
        incremental.Update();
        AssertBitExactPose(model, incremental, 0.75f, 0.6f, 0f, 1f, 1f);
    }

    // =========================================================================
    // Part C: ReferenceRenderer transition scene caching & 4-entry dynamic color-key cache
    // =========================================================================

    [Fact]
    public void ReferenceRenderer_CachesStaticTransitionScenesAndInvalidatesOnAnyMutation()
    {
        var canvas = new Sys4LogicalCanvas(8, 8);
        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, canvas);

        // Create two distinct dynamic surfaces (slots 1 and 2) and render-target snapshots (slots 10 and 11).
        graphics.CreateSurface(1, 8, 8);
        graphics.PublishSurfacePixels(1, Solid(8, 8, 200, 40, 20, 255));
        graphics.CreateSurface(2, 8, 8);
        graphics.PublishSurfacePixels(2, Solid(8, 8, 20, 80, 220, 255));
        graphics.CreateSurface(10, 8, 8);
        graphics.CreateSurface(11, 8, 8);

        graphics.State.BindDraw(100, 1, 0, 0, 8, 8, 0, 0);
        graphics.State.SelectRenderTarget(10);
        graphics.PresentFrame();

        graphics.State.BindDraw(100, 2, 0, 0, 8, 8, 0, 0);
        graphics.State.SelectRenderTarget(11);
        graphics.PresentFrame();
        graphics.State.SelectRenderTarget(-1);

        graphics.StartSurfaceCrossfade(10, 11, intervalArgument: 10, forceEndpoint: false);

        var cachedRenderer = new ReferenceRenderer(canvas);
        var freshRenderer = new ReferenceRenderer(canvas);

        // Step across 5 mid-transition frames of the crossfade: Source & Target should only rasterize ONCE each!
        for (int step = 1; step <= 5; step++)
        {
            clock.Advance(0.02);
            FrameDescription frame = graphics.LowerFrame(clock.NowMs);
            Assert.NotNull(frame.ScreenTransition);
            Assert.InRange(frame.ScreenTransition!.Alpha, 1, 255);
            cachedRenderer.Draw(frame);
            freshRenderer.ForgetPreparedPixels();
            freshRenderer.Draw(frame);
            Assert.Equal(freshRenderer.Pixels, cachedRenderer.Pixels);
        }

        Assert.Equal(1, cachedRenderer.TransitionSourceRenderCount);
        Assert.Equal(1, cachedRenderer.TransitionTargetRenderCount);

        // Mutating slot 2 pixels bumps SurfaceVersion -> target cache MUST invalidate and reflect new pixels!
        graphics.PublishSurfacePixels(2, Solid(8, 8, 50, 240, 60, 255));
        clock.Advance(0.02);
        FrameDescription afterMutation = graphics.LowerFrame(clock.NowMs);
        Assert.NotNull(afterMutation.ScreenTransition);
        Assert.InRange(afterMutation.ScreenTransition!.Alpha, 1, 255);
        cachedRenderer.Draw(afterMutation);
        freshRenderer.ForgetPreparedPixels();
        freshRenderer.Draw(afterMutation);
        Assert.Equal(freshRenderer.Pixels, cachedRenderer.Pixels);
        Assert.Equal(2, cachedRenderer.TransitionTargetRenderCount);
    }

    [Fact]
    public void ReferenceRenderer_DynamicColorKey4EntryCache_SurvivesInterleavingAndFramesAndInvalidatesOnVersionBump()
    {
        var canvas = new Sys4LogicalCanvas(4, 4);
        var renderer = new ReferenceRenderer(canvas);

        // 4 distinct dynamic surfaces with color key 0x00ff00.
        RgbaImage[] surfaces = new RgbaImage[4];
        for (int s = 0; s < 4; s++)
        {
            byte[] px = new byte[2 * 2 * 4];
            // Pixel (0,0) matches color key 0x00ff00; pixel (1,0) is unique per surface.
            px[0] = 0; px[1] = 255; px[2] = 0; px[3] = 255;
            px[4] = (byte)(40 + s * 50); px[5] = 10; px[6] = 20; px[7] = 255;
            px[8] = 15; px[9] = 25; px[10] = 35; px[11] = 255;
            px[12] = 0; px[13] = 255; px[14] = 0; px[15] = 255;
            surfaces[s] = new RgbaImage(2, 2, px);
        }

        FrameDescription BuildFrame(long surfaceVersion)
        {
            var frame = new FrameDescription { Width = 4, Height = 4, BackgroundRgb = 0x050607, SurfaceVersion = surfaceVersion };
            // Interleave all 4 dynamic color-keyed surfaces TWICE in z-order.
            for (int pass = 0; pass < 2; pass++)
            for (int s = 0; s < 4; s++)
            {
                frame.Items.Add(new FrameItem(
                    FrameItemKind.Texture, surfaces[s], AssetId: int.MinValue + s, Dynamic: true, DynamicKey: s,
                    ColorKey: 0x00ff00, SourceX: 0, SourceY: 0, Width: 2, Height: 2,
                    Matrix: new Affine2D(1, 0, 0, 1, (s % 2) * 2, (s / 2) * 2),
                    Opacity: 1f, Tint: 0xffffff, TintStrength: 0, MultiplyTint: false, Blend: BlendKind.Alpha));
            }
            return frame;
        }

        // Frame 1 & Frame 2 at SurfaceVersion = 10: all 4 surfaces baked ONCE total (not 16 times!).
        renderer.Draw(BuildFrame(surfaceVersion: 10));
        Assert.Equal(4, renderer.DynamicColorKeyBakeCount);
        // Color-keyed pixel (0,0) reveals background 0x050607; pixel (1,0) shows surface 0's (40,10,20).
        Assert.Equal((5, 6, 7, 255), (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2], renderer.Pixels[3]));
        Assert.Equal((40, 10, 20, 255), (renderer.Pixels[4], renderer.Pixels[5], renderer.Pixels[6], renderer.Pixels[7]));

        renderer.Draw(BuildFrame(surfaceVersion: 10));
        Assert.Equal(4, renderer.DynamicColorKeyBakeCount);

        // Mutate surface 0 in place and bump SurfaceVersion to 11 -> must re-bake and display new pixel!
        surfaces[0].Pixels[4] = 211;
        renderer.Draw(BuildFrame(surfaceVersion: 11));
        Assert.Equal(8, renderer.DynamicColorKeyBakeCount);
        Assert.Equal((211, 10, 20, 255), (renderer.Pixels[4], renderer.Pixels[5], renderer.Pixels[6], renderer.Pixels[7]));

        // Unversioned frame (SurfaceVersion = -1): in-place mutation between draws MUST be observed immediately.
        surfaces[0].Pixels[4] = 99;
        renderer.Draw(BuildFrame(surfaceVersion: -1));
        Assert.Equal((99, 10, 20, 255), (renderer.Pixels[4], renderer.Pixels[5], renderer.Pixels[6], renderer.Pixels[7]));
    }

    [Fact]
    public void GfxPolygon_FadeColorReusesClippedBaseVerticesAndMatchesExactModulation()
    {
        var gfx = new GfxState();
        // Triangle partially crossing z=0..1 depth range so Sutherland-Hodgman clipping runs.
        gfx.CreatePolygon(50,
        [
            new(0, 0, -0.5f, 0xff80c040, 0, 0),
            new(10, 0, 0.5f, 0xffff4080, 1, 0),
            new(0, 10, 0.5f, 0xff4080ff, 0, 1),
        ], flags: 0);
        gfx.FadePolygonColor(50, delayMs: 0, durationMs: 100, target: 0x40804020);

        RenderObject t0 = Assert.Single(gfx.SnapshotVisibleObjects(0));
        GfxState.GfxPolygon poly = gfx.TryGetPolygon(50)!;
        FramePolygonVertex[]? baseVerts = poly.ClippedBaseVertices;
        Assert.NotNull(baseVerts);

        RenderObject t50 = Assert.Single(gfx.SnapshotVisibleObjects(50));
        // Base clipped vertices array identity must be reused across fade frames!
        Assert.Same(baseVerts, poly.ClippedBaseVertices);
        Assert.NotSame(t0.Polygon!.Value.Geometry, t50.Polygon!.Value.Geometry);

        uint shown = poly.ShownColor;
        FramePolygonVertex[] modulated = t50.Polygon!.Value.Geometry.Vertices;
        Assert.Equal(baseVerts!.Length, modulated.Length);
        for (int i = 0; i < baseVerts.Length; i++)
        {
            Assert.Equal(baseVerts[i].X, modulated[i].X);
            Assert.Equal(baseVerts[i].Y, modulated[i].Y);
            Assert.Equal(GfxState.ModulatePolygonColor(baseVerts[i].Argb, shown), modulated[i].Argb);
        }
    }

    [Fact]
    public void LegacyScreenTransitionComposite_NonDestructiveRevealMatchesInPlaceAndPreservesSourceAndTarget()
    {
        const int w = 6, h = 6;
        byte[] source = new byte[w * h * 4];
        byte[] target = new byte[w * h * 4];
        for (int i = 0; i < w * h; i++)
        {
            source[i * 4] = (byte)(i * 3); source[i * 4 + 1] = 10; source[i * 4 + 2] = 20; source[i * 4 + 3] = 128;
            target[i * 4] = (byte)(255 - i * 3); target[i * 4 + 1] = 200; target[i * 4 + 2] = 150; target[i * 4 + 3] = 64;
        }
        byte[] sourceSnap = (byte[])source.Clone();
        byte[] targetSnap = (byte[])target.Clone();

        FrameRect[] rects =
        [
            new(0, 0, w, 1),          // adjacent full-width bands -> coalesced
            new(0, 1, w, 3),
            new(-2, 4, 3, 7),         // partial + out-of-bounds clipping
        ];

        byte[] dst = new byte[w * h * 4];
        LegacyScreenTransitionComposite.RevealTargetOverSource(dst, source, target, w, h, rects);

        // Source and target buffers must remain completely unmodified!
        Assert.Equal(sourceSnap, source);
        Assert.Equal(targetSnap, target);

        // Must match the original 5-arg in-place overload bit-for-bit!
        byte[] expectedTarget = (byte[])targetSnap.Clone();
        byte[] scratchSource = (byte[])sourceSnap.Clone();
        LegacyScreenTransitionComposite.RevealTargetOverSource(expectedTarget, scratchSource, w, h, rects);
        Assert.Equal(expectedTarget, dst);
    }

    [Fact]
    public void MocMotionQueue_CachesTrackIndicesAcrossFramesAndMatchesDirectEvaluation()
    {
        var parameters = new MocParameters(
        [
            new MocParameter("PARAM_A", -10f, 10f, 0f),
            new MocParameter("PARAM_B", 0f, 1f, 0f),
        ]);
        MtnMotion mtn = MtnReader.Read(System.Text.Encoding.ASCII.GetBytes(
            "# Live2D Animator Motion Data\n" +
            "$fps=30\n" +
            "$fadein=0\n" +
            "$fadeout=0\n" +
            "PARAM_A=0,5,10\n" +
            "PARAM_B=0,0.5,1\n" +
            "PARAM_UNKNOWN=1,2,3\n"));
        var motion = new MocMotion(mtn) { Loop = true };
        var queue = new MocMotionQueue();
        queue.Start(motion, 0);

        // Step multiple times including past loop boundary; cached track indices stay valid.
        queue.Update(parameters, 0);
        Assert.Equal(0f, parameters[0], 4);
        Assert.Equal(0f, parameters[1], 4);
        Assert.NotNull(motion.TrackTargetIndices);
        int[] cachedRef = motion.TrackTargetIndices!;

        queue.Update(parameters, 34); // ~1 frame at 30 fps
        Assert.Same(cachedRef, motion.TrackTargetIndices);
        Assert.InRange(parameters[0], 4.5f, 5.5f);
        Assert.InRange(parameters[1], 0.45f, 0.55f);

        queue.Update(parameters, 67); // ~2 frames
        Assert.Same(cachedRef, motion.TrackTargetIndices);
        Assert.Equal(10f, parameters[0], 3);
        Assert.Equal(1f, parameters[1], 3);
    }

    // =========================================================================
    // Part A (Fix 3): Dirty SAVE.DAT flush (post-0x19e metadata + newest slot)
    //                 and 0x1af pre-bind alpha=0 thumbnail visibility
    // =========================================================================

    [Fact]
    public void SharedProfile_PostNumberedSaveMetadataFlush_SurvivesSimulatedCrashWithoutDispose()
    {
        string root = Path.Combine(Path.GetTempPath(), "ome-savedat-flush-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var store = new DirectoryNativeDatStore(root, Identity);
            var clock = FrameClock.StartRealTime();
            var canvas = new Sys4LogicalCanvas(4, 4);
            var graphics = new Graphics(null, clock, canvas);
            graphics.PublishSurfacePixels(7, Solid(4, 4, 0x10, 0x80, 0xE0, 0xFF));

            var profile = new SharedProfile();
            var saves = new SavesAndSettings(profile: profile, store: store);
            var skip = SkipAndAuto.WithSystemClock(new SkipAndAutoSettings(0, false, 1000, 1000));
            var audio = new Audio(new SilentAudioDevice(), NoAudioAssets.Instance, clock, skip, new AudioMixerSettings());
            var tick = new EngineTick(audio);
            var movies = Movies.Headless(graphics);
            var shell = new ShellServices();
            var locator = PageLocatorState.Open("SAVE_FLOW", null, out _);
            var text = new TextManager(graphics, skip, clock, devices: null, RubyLayoutRules.FixedOffsets);
            using var waits = new InputAndWaits(
                skip, audio, tick, graphics, movies, shell, text, clock, locator,
                synchronizeExplicitPresentation: false, saves: saves);

            int mov = Table.ByLabel("mov")!.Value;
            var script = ScriptAssembler.Assemble(Table, "SAVE_FLOW",
            [
                (0x1ad, []),                                              // snapshot state for numbered save
                (0x19e, [G(100), I(2)]),                                  // save numbered slot 2
                (0x1ae, [G(101), I(2), I(7)]),                            // write thumbnail for slot 2
                (mov, [G(0x700), I(2)]),                                  // newest slot = 2
                (0x1a2, [G(0x700)]),                                      // store newest slot in SAVE.DAT
                (mov, [G(0x701), I(20261218)]),                           // slot 2 metadata int
                (0x1a2, [G(0x701)]),
                (mov, [new Operand(5, 0x800), new Operand(2, 0)]),        // GS[0x800] = slot 2 label
                (0x1a9, [new Operand(5, 0x800)]),                         // store slot 2 metadata string in SAVE.DAT
                (0xc8, [I(1)]),                                           // yield through InputAndWaits.Sleep -> flushes SAVE.DAT!
                (0x2, []),
            ], ["第2章 創刻の動脈"]);

            var vm = new VirtualMachine(
                script, Table, waits, saves: saves, shell: shell, skipAndAuto: skip,
                audio: audio, tick: tick, graphics: graphics, movies: movies, text: text);
            vm.Run();

            Assert.Equal("exit", vm.HaltReason);
            Assert.Equal(0, vm.Globals[100]);
            Assert.Equal(0, vm.Globals[101]);
            Assert.False(profile.HasDirtyCells);

            // Simulate hard termination (Switch HOME -> Close) WITHOUT calling Dispose() or FlushSharedProfileOnShutdown():
            var reloaded = new SharedProfile();
            Assert.True(reloaded.Load(store));
            Assert.Equal(2, reloaded.LoadInteger(0x700));
            Assert.Equal(20261218, reloaded.LoadInteger(0x701));
            Assert.Equal("第2章 創刻の動脈", reloaded.LoadString(0x800));

            // Dirty flush must NOT have set _shutdownHandled; clean shutdown flush must still persist later changes.
            profile.StoreInteger(0x702, 777);
            Assert.True(profile.HasDirtyCells);
            SharedProfileShutdownFlushResult shutdown = saves.FlushSharedProfileOnShutdown();
            Assert.Equal(SharedProfileShutdownFlushOutcome.Saved, shutdown.Outcome);

            var reloadedAfterShutdown = new SharedProfile();
            Assert.True(reloadedAfterShutdown.Load(store));
            Assert.Equal(777, reloadedAfterShutdown.LoadInteger(0x702));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void SharedProfile_PeriodicThrottleAndResetSceneFlush()
    {
        string root = Path.Combine(Path.GetTempPath(), "ome-savedat-throttle-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var store = new DirectoryNativeDatStore(root, Identity);
            var time = new ManualTimeProvider();
            var profile = new SharedProfile();
            var saves = new SavesAndSettings(profile: profile, store: store, playClock: time);

            // First dirty write flushes immediately when unthrottled (_lastSharedProfileFlushMs == long.MinValue).
            profile.StoreInteger(0x10, 111);
            Assert.True(saves.FlushSharedProfileIfDirty(force: false));
            Assert.False(profile.HasDirtyCells);

            // Unchanged cell write must NOT re-mark dirty.
            profile.StoreInteger(0x10, 111);
            Assert.False(profile.HasDirtyCells);

            // Ordinary ADV dirty write within 2000ms without a preceding save/delete/copy/thumbnail is throttled.
            profile.StoreInteger(0x10, 222);
            time.AdvanceMs(500);
            Assert.False(saves.FlushSharedProfileIfDirty(force: false));
            Assert.True(profile.HasDirtyCells);
            var disk = new SharedProfile();
            Assert.True(disk.Load(store));
            Assert.Equal(111, disk.LoadInteger(0x10));

            // Once >= 2000ms elapse, non-forced flush writes SAVE.DAT.
            time.AdvanceMs(1600);
            Assert.True(saves.FlushSharedProfileIfDirty(force: false));
            Assert.False(profile.HasDirtyCells);
            disk = new SharedProfile();
            Assert.True(disk.Load(store));
            Assert.Equal(222, disk.LoadInteger(0x10));

            // ResetScene (op 0x9 Return-to-Title) flushes immediately even within the 2000ms window.
            profile.StoreInteger(0x10, 333);
            time.AdvanceMs(100);
            saves.ResetScene();
            Assert.False(profile.HasDirtyCells);
            disk = new SharedProfile();
            Assert.True(disk.Load(store));
            Assert.Equal(333, disk.LoadInteger(0x10));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(false)] // never-allocated slot
    [InlineData(true)]  // previously created and released slot
    public void Op1af_PreBindAlphaZeroWhite_RendersOpaqueThumbnail_WhilePostBindHidesAndOp202Fades(bool releaseFirst)
    {
        var clock = new FrameClock();
        var canvas = new Sys4LogicalCanvas(4, 4);
        var graphics = new Graphics(null, clock, canvas);
        GfxState gfx = graphics.State;

        if (releaseFirst)
        {
            graphics.CreateSurface(20, 4, 4);
            graphics.ReleaseSurface(20);
        }

        // Exact Soukoku no Arterial SAVE.BIN pattern:
        // 1) Pre-bind 0x203(handle, mode=0, alpha=0, rgb=0xffffff) BEFORE 0x1fb + 0x1af.
        gfx.SetStaticObjectColorResolved(100, mode: 0, alpha: 0, rgb: 0xffffff);
        gfx.BindDraw(100, 20, 0, 0, 4, 4, 0, 0);

        // Also check 0x203(mode=0, alpha=255, rgb=0xffffff) on a sibling object.
        gfx.SetStaticObjectColorResolved(101, mode: 0, alpha: 255, rgb: 0xffffff);
        gfx.BindDraw(101, 20, 0, 0, 4, 4, 0, 0);

        byte[] thumb = Solid(4, 4, 0xD0, 0x60, 0x20, 0xFF).Pixels;
        Assert.True(graphics.ReplaceSurfacePixels(20, 4, 4, thumb));

        var renderer = new ReferenceRenderer(canvas);

        // Hide 101 so we test ONLY handle 100 (pre-bind 0x203(0, 0, 0xffffff)):
        gfx.EraseRange(101, 1);
        FrameDescription framePreBindZero = graphics.LowerFrame(clock.NowMs);
        framePreBindZero.BackgroundRgb = 0x3f544d;
        renderer.Draw(framePreBindZero);
        // Must render OPAQUE thumbnail RGB (0xD0, 0x60, 0x20), NOT invisible #3f544d background!
        Assert.Equal((0xD0, 0x60, 0x20, 0xFF),
            (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2], renderer.Pixels[3]));

        // Verify handle 101 with pre-bind 0x203(0, 255, 0xffffff) also renders opaque thumbnail RGB:
        gfx.EraseRange(100, 1);
        gfx.SetStaticObjectColorResolved(101, mode: 0, alpha: 255, rgb: 0xffffff);
        gfx.BindDraw(101, 20, 0, 0, 4, 4, 0, 0);
        FrameDescription framePreBind255 = graphics.LowerFrame(clock.NowMs);
        framePreBind255.BackgroundRgb = 0x3f544d;
        renderer.Draw(framePreBind255);
        Assert.Equal((0xD0, 0x60, 0x20, 0xFF),
            (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2], renderer.Pixels[3]));

        // Post-bind 0x203(0, 0, 0xffffff) AFTER surface is loaded and bound MUST hide the object!
        gfx.SetStaticObjectColorResolved(101, mode: 0, alpha: 0, rgb: 0xffffff);
        FrameDescription framePostBindHide = graphics.LowerFrame(clock.NowMs);
        framePostBindHide.BackgroundRgb = 0x3f544d;
        renderer.Draw(framePostBindHide);
        Assert.Equal((0x3F, 0x54, 0x4D, 0xFF),
            (renderer.Pixels[0], renderer.Pixels[1], renderer.Pixels[2], renderer.Pixels[3]));

        // Op 0x202 color fade (alpha 255 -> 0 over 100ms) blends smoothly at midpoint t=50ms!
        gfx.SetStaticObjectColorResolved(101, mode: 0, alpha: 255, rgb: 0xffffff);
        gfx.SetAnimatedObjectColorResolved(101, delayMs: 0, durationMs: 100, alpha: 0, rgb: 0xffffff);
        // Kick start at t=0, then sample midpoint at t=50.
        _ = graphics.LowerFrame(0);
        FrameDescription frameFadeMid = graphics.LowerFrame(50);
        frameFadeMid.BackgroundRgb = 0x3f544d;
        renderer.Draw(frameFadeMid);
        // Midpoint red channel between 0xD0 (208) and 0x3F (63) should be around ~135.
        Assert.InRange(renderer.Pixels[0], (byte)120, (byte)150);
    }

    // =========================================================================
    // Part B (Fix 3): LowerLeaves parity + double-buffered zero-LOH + native hook,
    //                 RenderObjectExtras, TryClipToImage, RevealRects, per-slot CK cache
    // =========================================================================

    [Fact]
    public void LowerLeaves_SingleAndMultiMaterialParity_DoubleBufferedReuse_AndNativeHook()
    {
        const string multiMatX = """
            xof 0303txt 0032
            Mesh {
             4;
             -0.1;-0.1;0.0;,
             0.0;0.1;0.0;,
             0.1;-0.1;0.0;,
             0.2;0.1;0.0;;
             2;
             3;0,1,2;,
             3;2,1,3;;
             MeshNormals {
              1;
              0.0;0.0;-1.0;;
              2;
              3;0,0,0;,
              3;0,0,0;;
             }
             MeshMaterialList {
              2;
              2;
              0,
              1;;
              Material { 0.5;1.0;0.25;1.0;; 0.0; 0.0;0.0;0.0;; 0.0;0.0;0.0;; }
              Material { 1.0;0.5;0.0;1.0;; 0.0; 0.0;0.0;0.0;; 0.1;0.0;0.2;; }
             }
            }
            """;
        XMesh multiMesh = XMeshDecoder.Decode(Encoding.ASCII.GetBytes(multiMatX), "MULTI.X");
        Assert.Equal(14, multiMesh.MaterialParamsArray.Length);

        var graphics = new Graphics(null, new FrameClock(), new Sys4LogicalCanvas(1024, 576), gameRandom: new CrtRandom(3));
        graphics.SetCameraLookAt((0, 2.5f, -10), (0, 2.5f, 0));
        graphics.SetAmbientLight(0xff404040);
        graphics.SetLight(0, 3, (0, 0, 0), (0, 0, 1), 0xff808080, 1000);
        graphics.Scene3D.SetMesh(0, new Scene3DMesh(1, "MULTI.X", multiMesh));
        graphics.SetEffectHandles(2, 2);
        graphics.SetLeafEffect(1, [0]);
        graphics.Scene3D.Leaf!.Place(0, new Scene3DLeaf(new Vector3(0, 2.5f, 0), Vector3.Zero, Vector3.Zero,
                                                        Vector3.Zero, 1f, 0));

        // Double-buffered frames 0..3: frame 0 and 1 use distinct VertexBuffer arrays; frame 2 reuses frame 0's!
        FramePolygonGeometry g0 = Assert.Single(graphics.LowerFrame(0).Items, i => i.Kind == FrameItemKind.Polygon).Polygon!;
        FramePolygonGeometry g1 = Assert.Single(graphics.LowerFrame(0).Items, i => i.Kind == FrameItemKind.Polygon).Polygon!;
        FramePolygonGeometry g2 = Assert.Single(graphics.LowerFrame(0).Items, i => i.Kind == FrameItemKind.Polygon).Polygon!;
        FramePolygonGeometry g3 = Assert.Single(graphics.LowerFrame(0).Items, i => i.Kind == FrameItemKind.Polygon).Polygon!;

        Assert.Equal(6, g0.VertexCount);
        Assert.Equal(6, g0.VertexSpan.Length);
        Assert.NotSame(g0.VertexBuffer, g1.VertexBuffer);
        Assert.Same(g0.VertexBuffer, g2.VertexBuffer);
        Assert.Same(g1.VertexBuffer, g3.VertexBuffer);

        // Triangle 0 uses material 0 (diffuse 0.5, 1, 0.25) -> (96, 192, 48) = 0xff60c030.
        // Triangle 1 uses material 1 (diffuse 1, 0.5, 0 + emissive 0.1, 0, 0.2):
        //   light = 64/255 + 128/255 = 192/255; R = (192/255 + 0.1) * 255 = 217.5 -> rounds to 218 (0xDA),
        //   G = 192 * 0.5 = 96 (0x60), B = 0.2 * 255 = 51 (0x33) => 0xffda6033.
        for (int i = 0; i < 3; i++)
            Assert.Equal(0xff60c030u, g0.VertexSpan[i].Argb);
        for (int i = 3; i < 6; i++)
            Assert.Equal(0xffda6033u, g0.VertexSpan[i].Argb);

        // Verify NativeAcceleration.LowerLeaf hook is invoked and fallback runs cleanly on negative return.
        FramePolygonVertex[] baseline = g0.VertexSpan.ToArray();
        NativeAcceleration.LowerLeafDelegate? savedHook = NativeAcceleration.LowerLeaf;
        try
        {
            int hookCalls = 0;
            NativeAcceleration.LowerLeaf = (XMeshVertex[] verts, int[] indices, int[] triMats, float[] mats, int matCount,
                                            in Matrix4x4 rotM, in Matrix4x4 clipM, ReadOnlySpan<float> lights, int lightCount,
                                            Span<FramePolygonVertex> outVerts, uint leafColorArgb,
                                            float vw, float vh, float invScale, float fade, float ar, float ag, float ab) =>
            {
                hookCalls++;
                Assert.Equal(4, verts.Length);
                Assert.Equal(6, indices.Length);
                Assert.Equal(2, matCount);
                Assert.Equal(1, lightCount);
                Assert.Equal(1024f, vw);
                Assert.Equal(576f, vh);
                outVerts[0] = new FramePolygonVertex(1f, 2f, 0xff112233u, 0f, 0f);
                outVerts[1] = new FramePolygonVertex(3f, 4f, 0xff112233u, 0f, 0f);
                outVerts[2] = new FramePolygonVertex(5f, 6f, 0xff112233u, 0f, 0f);
                return 3;
            };
            FramePolygonGeometry hooked = Assert.Single(graphics.LowerFrame(0).Items, i => i.Kind == FrameItemKind.Polygon).Polygon!;
            Assert.Equal(1, hookCalls);
            Assert.Equal(3, hooked.VertexCount);
            Assert.Equal(0xff112233u, hooked.VertexSpan[0].Argb);

            // Returning < 0 falls back to managed lowering with exact parity!
            NativeAcceleration.LowerLeaf = (XMeshVertex[] _, int[] _, int[] _, float[] _, int _,
                                            in Matrix4x4 _, in Matrix4x4 _, ReadOnlySpan<float> _, int _,
                                            Span<FramePolygonVertex> _, uint _, float _, float _, float _, float _,
                                            float _, float _, float _) => -1;
            FramePolygonGeometry fallback = Assert.Single(graphics.LowerFrame(0).Items, i => i.Kind == FrameItemKind.Polygon).Polygon!;
            Assert.Equal(baseline.Length, fallback.VertexCount);
            for (int i = 0; i < baseline.Length; i++)
                Assert.Equal(baseline[i], fallback.VertexSpan[i]);
        }
        finally
        {
            NativeAcceleration.LowerLeaf = savedHook;
        }
    }

    [Fact]
    public void RenderObjectExtras_CompactStructSize_NullExtrasOnNormalObjects_AndValueEquality()
    {
        Assert.True(Unsafe.SizeOf<RenderObject>() <= 240,
            $"RenderObject grew to {Unsafe.SizeOf<RenderObject>()} bytes (expected <= 240 bytes)");

        var gfx = new GfxState();
        gfx.CreateSurface(1);
        gfx.BindDraw(10, 1, 0, 0, 32, 32, 0, 0);
        Assert.False(gfx.HasActiveBlurs);

        RenderObject a = Assert.Single(gfx.SnapshotVisibleObjects(0));
        RenderObject b = Assert.Single(gfx.SnapshotVisibleObjects(0));
        Assert.Null(a.Extras);
        Assert.Equal(a, b);
        Assert.True(a == b);

        // Adding a color transition allocates Extras and preserves structural equality.
        gfx.SetAnimatedObjectColorResolved(10, delayMs: 0, durationMs: 100, alpha: 128, rgb: 0x804020);
        RenderObject c = Assert.Single(gfx.SnapshotVisibleObjects(50));
        RenderObject d = Assert.Single(gfx.SnapshotVisibleObjects(50));
        Assert.NotNull(c.Extras);
        Assert.Equal(c, d);
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void FrameItem_TryClipToImage_FastPathAndOverhangClipping()
    {
        RgbaImage img = Solid(16, 16, 10, 20, 30, 255);

        // In-bounds fast path: exact same geometry and matrix.
        var inside = new FrameItem(
            FrameItemKind.Texture, img, AssetId: 1, Dynamic: false, DynamicKey: 0, ColorKey: 0,
            SourceX: 2, SourceY: 3, Width: 10, Height: 8,
            Matrix: new Affine2D(1, 0, 0, 1, 50, 60),
            Opacity: 1f, Tint: 0xffffff, TintStrength: 0, MultiplyTint: false, Blend: BlendKind.Alpha);
        Assert.True(inside.TryClipToImage(out FrameItem clippedInside));
        Assert.Equal(inside, clippedInside);

        // Overhanging all four sides: clips source rect to [0..16, 0..16] and shifts TX/TY by +2/+3.
        var overhang = inside with { SourceX = -2, SourceY = -3, Width = 24, Height = 24 };
        Assert.True(overhang.TryClipToImage(out FrameItem clippedOverhang));
        Assert.Equal((0, 0, 16, 16), (clippedOverhang.SourceX, clippedOverhang.SourceY, clippedOverhang.Width, clippedOverhang.Height));
        Assert.Equal(52.0, clippedOverhang.Matrix.TX, 6);
        Assert.Equal(63.0, clippedOverhang.Matrix.TY, 6);

        // Completely outside image bounds: returns false.
        var outside = inside with { SourceX = 20, SourceY = 0, Width = 4, Height = 4 };
        Assert.False(outside.TryClipToImage(out _));
    }

    [Fact]
    public void LegacyScreenTransitionComposite_RevealRectsDispatchesToNativeHookAndFallsBackCleanly()
    {
        const int w = 4, h = 4;
        byte[] source = Solid(w, h, 10, 20, 30, 255).Pixels;
        byte[] target = Solid(w, h, 200, 150, 100, 255).Pixels;
        var rects = new List<FrameRect> { new(1, 1, 3, 3) };

        byte[] expected = new byte[w * h * 4];
        LegacyScreenTransitionComposite.RevealTargetOverSource(expected, source, target, w, h, rects);

        NativeAcceleration.RevealRectsDelegate? saved = NativeAcceleration.RevealRects;
        try
        {
            int calls = 0;
            NativeAcceleration.RevealRects = (byte[] d, byte[] s, int rw, int rh, ReadOnlySpan<FrameRect> rs) =>
            {
                calls++;
                Assert.Equal(w, rw);
                Assert.Equal(h, rh);
                Assert.Equal(1, rs.Length);
                Assert.Equal(new FrameRect(1, 1, 3, 3), rs[0]);
                // Sentinel fill proves native hook ran instead of managed fallback.
                d[0] = 0xAA;
                return true;
            };
            byte[] hookedDst = new byte[w * h * 4];
            LegacyScreenTransitionComposite.RevealTargetOverSource(hookedDst, source, target, w, h, rects);
            Assert.Equal(1, calls);
            Assert.Equal(0xAA, hookedDst[0]);

            // Returning false falls back cleanly with bit-exact parity.
            NativeAcceleration.RevealRects = (_, _, _, _, _) => false;
            byte[] fallbackDst = new byte[w * h * 4];
            LegacyScreenTransitionComposite.RevealTargetOverSource(fallbackDst, source, target, w, h, rects);
            Assert.Equal(expected, fallbackDst);
        }
        finally
        {
            NativeAcceleration.RevealRects = saved;
        }
    }

    [Fact]
    public void ReferenceRenderer_PerSlotDynamicColorKeyVersion_DoesNotInvalidateUnrelatedSlot()
    {
        var canvas = new Sys4LogicalCanvas(4, 4);
        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, canvas);
        var renderer = new ReferenceRenderer(canvas);

        static RgbaImage KeyedTile(byte r)
        {
            byte[] px = new byte[2 * 2 * 4];
            px[0] = 0; px[1] = 255; px[2] = 0; px[3] = 255;       // color-key transparent pixel (0x00ff00)
            px[4] = r; px[5] = 10; px[6] = 20; px[7] = 255;       // opaque pixel
            px[8] = r; px[9] = 10; px[10] = 20; px[11] = 255;
            px[12] = 0; px[13] = 255; px[14] = 0; px[15] = 255;
            return new RgbaImage(2, 2, px);
        }

        graphics.CreateSurface(1, 2, 2);
        graphics.PublishSurfacePixels(1, KeyedTile(40));
        graphics.State.SetSurface(1, resId: 0, colorKey: 0x00ff00);
        graphics.CreateSurface(2, 2, 2);
        graphics.PublishSurfacePixels(2, KeyedTile(90));
        graphics.State.SetSurface(2, resId: 0, colorKey: 0x00ff00);

        graphics.State.BindDraw(10, 1, 0, 0, 2, 2, 0, 0);
        graphics.State.BindDraw(11, 2, 0, 0, 2, 2, 2, 0);

        // Frame 1: both slot 1 and slot 2 baked once -> total 2.
        FrameDescription f1 = graphics.LowerFrame(0);
        f1.BackgroundRgb = 0x010203;
        renderer.Draw(f1);
        Assert.Equal(2, renderer.DynamicColorKeyBakeCount);
        Assert.Equal((40, 10, 20, 255), (renderer.Pixels[4], renderer.Pixels[5], renderer.Pixels[6], renderer.Pixels[7]));
        Assert.Equal((90, 10, 20, 255), (renderer.Pixels[12], renderer.Pixels[13], renderer.Pixels[14], renderer.Pixels[15]));

        // Frame 2 (no mutation): both cached -> still 2.
        FrameDescription f2 = graphics.LowerFrame(0);
        f2.BackgroundRgb = 0x010203;
        renderer.Draw(f2);
        Assert.Equal(2, renderer.DynamicColorKeyBakeCount);

        // Mutate ONLY slot 2: ONLY slot 2 re-bakes (count 2 -> 3, NOT 4!), while slot 1 stays cached!
        graphics.PublishSurfacePixels(2, KeyedTile(210));
        FrameDescription f3 = graphics.LowerFrame(0);
        f3.BackgroundRgb = 0x010203;
        renderer.Draw(f3);
        Assert.Equal(3, renderer.DynamicColorKeyBakeCount);
        Assert.Equal((40, 10, 20, 255), (renderer.Pixels[4], renderer.Pixels[5], renderer.Pixels[6], renderer.Pixels[7]));
        Assert.Equal((210, 10, 20, 255), (renderer.Pixels[12], renderer.Pixels[13], renderer.Pixels[14], renderer.Pixels[15]));
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => _ticks;
        public void AdvanceMs(long ms) => _ticks += ms;
    }

    // ---- Helpers ----

    private static RgbaImage Solid(int w, int h, byte r, byte g, byte b, byte a)
    {
        byte[] px = new byte[w * h * 4];
        for (int i = 0; i < w * h; i++)
        {
            px[i * 4] = r; px[i * 4 + 1] = g; px[i * 4 + 2] = b; px[i * 4 + 3] = a;
        }
        return new RgbaImage(w, h, px);
    }

    private static void AssertBitExactPose(MocModel model, MocPose actual, float pHead, float pEye, float pBody,
                                           float headOp, float bodyOp)
    {
        var fresh = new MocPose(model);
        fresh.Parameters.Set(0, pHead);
        fresh.Parameters.Set(1, pEye);
        fresh.Parameters.Set(2, pBody);
        fresh.SetPartOpacity("HEAD", headOp);
        fresh.SetPartOpacity("BODY", bodyOp);
        fresh.Update();

        Assert.Equal(fresh.Draws.Count, actual.Draws.Count);
        for (int i = 0; i < fresh.Draws.Count; i++)
        {
            MocMeshDraw e = fresh.Draws[i];
            MocMeshDraw a = actual.Draws[i];
            Assert.Equal(e.Mesh.Id, a.Mesh.Id);
            Assert.Equal(BitConverter.SingleToInt32Bits(e.Opacity), BitConverter.SingleToInt32Bits(a.Opacity));
            Assert.Equal(e.Points.Length, a.Points.Length);
            for (int p = 0; p < e.Points.Length; p++)
                Assert.Equal(BitConverter.SingleToInt32Bits(e.Points[p]), BitConverter.SingleToInt32Bits(a.Points[p]));
        }
    }

    private static double Next(Random random, double min, double max) => min + random.NextDouble() * (max - min);

    private static Affine2D OracleBuild4x4(TransformState t, RotationCycleState cycle,
                                           ScaleCycleState scaleCycle, TranslationCycleState transCycle)
    {
        double[] m = [1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1];
        m = Mul(m, [1,0,0,0, 0,1,0,0, 0,0,1,0, -t.AnchorX,-t.AnchorY,-t.AnchorZ,1]);
        m = Mul(m, [t.ScaleX,0,0,0, 0,t.ScaleY,0,0, 0,0,t.ScaleZ,0, 0,0,0,1]);
        m = Mul(m, AxisAngle(t.RotationAxisX, t.RotationAxisY, t.RotationAxisZ, t.RotationAngleDegrees));
        m = Mul(m, [1,0,0,0, 0,1,0,0, 0,0,1,0, t.TranslateX,t.TranslateY,t.TranslateZ,1]);
        if (scaleCycle.Enabled)
            m = Mul(m, [scaleCycle.ScaleX,0,0,0, 0,scaleCycle.ScaleY,0,0, 0,0,scaleCycle.ScaleZ,0, 0,0,0,1]);
        if (cycle.Enabled)
            m = Mul(m, AxisAngle(cycle.AxisX, cycle.AxisY, cycle.AxisZ, cycle.AngleDegrees));
        if (transCycle.Enabled)
            m = Mul(m, [1,0,0,0, 0,1,0,0, 0,0,1,0, transCycle.TranslateX,transCycle.TranslateY,transCycle.TranslateZ,1]);
        m = Mul(m, [1,0,0,0, 0,1,0,0, 0,0,1,0, t.AnchorX,t.AnchorY,t.AnchorZ,1]);
        return new(m[0], m[1], m[4], m[5], m[12], m[13]);

        static double[] AxisAngle(double x, double y, double z, double degrees)
        {
            double len = Math.Sqrt(x * x + y * y + z * z);
            if (len < 1e-12 || Math.Abs(degrees) < 1e-12)
                return [1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1];
            x /= len; y /= len; z /= len;
            double r = degrees * Math.PI / 180.0, c = Math.Cos(r), s = Math.Sin(r), q = 1 - c;
            return
            [
                x*x*q+c,   x*y*q+z*s, x*z*q-y*s, 0,
                x*y*q-z*s, y*y*q+c,   y*z*q+x*s, 0,
                x*z*q+y*s, y*z*q-x*s, z*z*q+c,   0,
                0,0,0,1,
            ];
        }

        static double[] Mul(double[] a, double[] b)
        {
            var o = new double[16];
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 4; c++)
                    for (int k = 0; k < 4; k++)
                        o[r * 4 + c] += a[r * 4 + k] * b[k * 4 + c];
            return o;
        }
    }
}
