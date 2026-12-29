using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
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
using Ome.NativeHost;
using Xunit;

namespace Ome.Engine.Tests;

[Collection("NativeAccelerationStaticHooks")]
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
                                            in Matrix4x4 viewProj, ReadOnlySpan<float> lights, int lightCount,
                                            float vw, float vh,
                                            float posX, float posY, float posZ,
                                            float rotYaw, float rotPitch, float rotRoll,
                                            float scale, float fade,
                                            float ar, float ag, float ab,
                                            uint leafColorArgb,
                                            Span<FramePolygonVertex> outVerts) =>
            {
                hookCalls++;
                Assert.Equal(4, verts.Length);
                Assert.Equal(6, indices.Length);
                Assert.Equal(2, matCount);
                Assert.Equal(1, lightCount);
                Assert.Equal(1024f, vw);
                Assert.Equal(576f, vh);
                Assert.Equal(0f, posX);
                Assert.Equal(2.5f, posY);
                Assert.Equal(0f, posZ);
                Assert.Equal(0f, rotYaw);
                Assert.Equal(0f, rotPitch);
                Assert.Equal(0f, rotRoll);
                Assert.Equal(1f, scale);
                Assert.Equal(1f, fade);
                Assert.True(viewProj.M44 != 0f || viewProj.M34 != 0f);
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
                                            in Matrix4x4 _, ReadOnlySpan<float> _, int _,
                                            float _, float _,
                                            float _, float _, float _,
                                            float _, float _, float _,
                                            float _, float _,
                                            float _, float _, float _,
                                            uint _,
                                            Span<FramePolygonVertex> _) => -1;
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

    // =========================================================================
    // Part D (Fix 4): Stream-copy save persistence + error logging, ABI v4
    //                 granular hook registration, Scene3D scalar math,
    //                 flattened blur range, pooled RenderObjectExtras/GfxPolygon,
    //                 and native clears / sub-rect mosaic
    // =========================================================================

    [Fact]
    public void SavePersistence_RepeatedNumberedSavesCopyAndReload_WithBackupsSidecarsAndLogCallback()
    {
        string root = Path.Combine(Path.GetTempPath(), "ome-fix4-persist-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var dirStore = new DirectoryNativeDatStore(root, Identity);
            var sidecarStore = new SidecarNativeDatStore(dirStore, root, ".mods.toml", "stack = ['base-v1']");
            var logged = new List<string>();
            var profile = new SharedProfile();
            var saves = new SavesAndSettings(profile: profile, store: sidecarStore, log: logged.Add);

            var clock = FrameClock.StartRealTime();
            var canvas = new Sys4LogicalCanvas(4, 4);
            var graphics = new Graphics(null, clock, canvas);
            var skip = SkipAndAuto.WithSystemClock(new SkipAndAutoSettings(0, false, 1000, 1000));
            var audio = new Audio(new SilentAudioDevice(), NoAudioAssets.Instance, clock, skip, new AudioMixerSettings());
            var tick = new EngineTick(audio);
            var movies = Movies.Headless(graphics);
            var shell = new ShellServices();
            var locator = PageLocatorState.Open("SAVE_MULTI", null, out _);
            var text = new TextManager(graphics, skip, clock, devices: null, RubyLayoutRules.FixedOffsets);
            using var waits = new InputAndWaits(
                skip, audio, tick, graphics, movies, shell, text, clock, locator,
                synchronizeExplicitPresentation: false, saves: saves);

            // Distinct thumbnail surfaces for each save iteration: slot 0, 1, 2, and overwrite 0.
            graphics.PublishSurfacePixels(10, Solid(4, 4, 0x10, 0x20, 0x30, 0xFF));
            graphics.PublishSurfacePixels(11, Solid(4, 4, 0x40, 0x50, 0x60, 0xFF));
            graphics.PublishSurfacePixels(12, Solid(4, 4, 0x70, 0x80, 0x90, 0xFF));
            graphics.PublishSurfacePixels(13, Solid(4, 4, 0xE0, 0xB0, 0x20, 0xFF));

            // Record & commit read text twice so RT.DAT AND RT.BAK are both committed via CopyFileThrough!
            profile.ReadText.QueueMessage(1u, 0, 16);
            profile.ReadText.CommitPending();
            profile.ReadText.Save(dirStore);
            profile.ReadText.QueueMessage(1u, 1, 16);
            profile.ReadText.CommitPending();
            profile.ReadText.Save(dirStore);

            int mov = Table.ByLabel("mov")!.Value;
            // Save slots 0 -> 1 -> 2 -> overwrite 0, each with 0x1ad + 0x19e + 0x1ae + 0x1a2 + 0x1a9 + yield,
            // plus copy slot 2 -> slot 3 (0x1a0)!
            var script = ScriptAssembler.Assemble(Table, "SAVE_MULTI",
            [
                // Slot 0 (first write)
                (mov, [G(10), I(100)]),
                (0x1ad, []),
                (0x19e, [G(200), I(0)]),
                (0x1ae, [G(201), I(0), I(10)]),
                (mov, [G(0x700), I(0)]),
                (0x1a2, [G(0x700)]),
                (mov, [new Operand(5, 0x800), new Operand(2, 0)]),
                (0x1a9, [new Operand(5, 0x800)]),
                (0xc8, [I(1)]),

                // Slot 1
                (mov, [G(10), I(101)]),
                (0x1ad, []),
                (0x19e, [G(202), I(1)]),
                (0x1ae, [G(203), I(1), I(11)]),
                (mov, [G(0x700), I(1)]),
                (0x1a2, [G(0x700)]),
                (mov, [new Operand(5, 0x801), new Operand(2, 1)]),
                (0x1a9, [new Operand(5, 0x801)]),
                (0xc8, [I(1)]),

                // Slot 2
                (mov, [G(10), I(102)]),
                (0x1ad, []),
                (0x19e, [G(204), I(2)]),
                (0x1ae, [G(205), I(2), I(12)]),
                (mov, [G(0x700), I(2)]),
                (0x1a2, [G(0x700)]),
                (mov, [new Operand(5, 0x802), new Operand(2, 2)]),
                (0x1a9, [new Operand(5, 0x802)]),
                (0xc8, [I(1)]),

                // Overwrite slot 0 (exercises backup creation + overwrite paths!)
                (mov, [G(10), I(999)]),
                (0x1ad, []),
                (0x19e, [G(206), I(0)]),
                (0x1ae, [G(207), I(0), I(13)]),
                (mov, [G(0x700), I(0)]),
                (0x1a2, [G(0x700)]),
                (mov, [new Operand(5, 0x800), new Operand(2, 3)]),
                (0x1a9, [new Operand(5, 0x800)]),
                (0xc8, [I(1)]),

                (0x2, []),
            ], ["slot0-v1", "slot1", "slot2", "slot0-overwritten"]);

            var vm = new VirtualMachine(
                script, Table, waits, saves: saves, shell: shell, skipAndAuto: skip,
                audio: audio, tick: tick, graphics: graphics, movies: movies, text: text);
            vm.Run();

            Assert.Equal("exit", vm.HaltReason);
            Assert.Empty(logged);
            for (int g = 200; g <= 207; g++)
                Assert.Equal(0, vm.Globals[g]);

            // Copy slot 2 -> slot 3 via CopyNumbered (exercises DirectoryNativeDatStore.TryCopy + SidecarNativeDatStore.CopyNumberedPair),
            // then copy slot 0 -> slot 3 again to test overwriting an existing destination!
            Assert.False(profile.HasDirtyCells); // already flushed by VM yield!
            Assert.Equal(0, saves.CopyNumbered(2, 3));
            Assert.Equal(0, saves.CopyNumbered(0, 3));
            profile.StoreInteger(0x705, 555);
            Assert.True(saves.FlushSharedProfileIfDirty(force: true));

            // Verify SAVE.DAT, SAVE.BAK, RT.DAT, RT.BAK, SAVE00..03.DAT, SAVE00..03.STH, and sidecars all exist on disk.
            Assert.True(File.Exists(Path.Combine(root, "SAVE.DAT")));
            Assert.True(File.Exists(Path.Combine(root, "SAVE.BAK")));
            Assert.True(File.Exists(Path.Combine(root, "RT.DAT")));
            Assert.True(File.Exists(Path.Combine(root, "RT.BAK")));
            for (int s = 0; s <= 3; s++)
            {
                Assert.True(File.Exists(Path.Combine(root, $"SAVE{s:00}.DAT")));
                Assert.True(File.Exists(Path.Combine(root, $"SAVE{s:00}.STH")));
                Assert.Equal("stack = ['base-v1']", File.ReadAllText(Path.Combine(root, $"SAVE{s:00}.mods.toml")));
            }

            // Reload SharedProfile cleanly from disk and verify all metadata + read-text survived!
            var reloadedProfile = new SharedProfile();
            Assert.True(reloadedProfile.Load(dirStore));
            Assert.Equal(0, reloadedProfile.LoadInteger(0x700));
            Assert.Equal("slot0-overwritten", reloadedProfile.LoadString(0x800));
            Assert.Equal("slot1", reloadedProfile.LoadString(0x801));
            Assert.Equal("slot2", reloadedProfile.LoadString(0x802));
            Assert.True(reloadedProfile.ReadText.Load(dirStore));
            Assert.True(reloadedProfile.ReadText.IsMessageRead(1u, 0));
            Assert.True(reloadedProfile.ReadText.IsMessageRead(1u, 1));

            // Reload numbered saves 0, 1, 2, 3 and verify thumbnails & serialized payloads are readable!
            for (int s = 0; s <= 3; s++)
            {
                Assert.NotNull(dirStore.LoadNumbered(s));
                Assert.NotNull(dirStore.LoadNumberedThumbnail(s));
            }
            // Slot 3 was overwritten by copying slot 0 -> thumbnails must match byte-for-byte.
            Assert.Equal(dirStore.LoadNumberedThumbnail(0), dirStore.LoadNumberedThumbnail(3));

            // Verify CopyFileThrough truncates cleanly when overwriting a larger destination with a smaller source.
            string srcFile = Path.Combine(root, "copy_src.bin");
            string dstFile = Path.Combine(root, "copy_dst.bin");
            File.WriteAllBytes(dstFile, new byte[4096]);
            byte[] smallPayload = [1, 2, 3, 4, 5, 6, 7];
            File.WriteAllBytes(srcFile, smallPayload);
            DirectoryNativeDatStore.CopyFileThrough(srcFile, dstFile, flushToDisk: true);
            Assert.Equal(smallPayload, File.ReadAllBytes(dstFile));

            // Verify persistence errors invoke the injected log callback (and report Failed on shutdown flush).
            var failLogs = new List<string>();
            var failingProfile = new SharedProfile();
            failingProfile.StoreInteger(0x20, 42);
            var failingSaves = new SavesAndSettings(
                profile: failingProfile,
                store: new ThrowingNativeDatStore(Identity),
                log: failLogs.Add);
            Assert.False(failingSaves.FlushSharedProfileIfDirty(force: true));
            Assert.NotEmpty(failLogs);
            Assert.Contains(failLogs, m => m.Contains("FlushSharedProfileIfDirty", StringComparison.Ordinal)
                                        && m.Contains("simulated ENOSYS", StringComparison.Ordinal));
            Assert.Equal(2, failingSaves.CopyNumbered(0, 1));
            Assert.Contains(failLogs, m => m.Contains("CopyNumbered(source=0, destination=1)", StringComparison.Ordinal));
            SharedProfileShutdownFlushResult shutdown = failingSaves.FlushSharedProfileOnShutdown();
            Assert.Equal(SharedProfileShutdownFlushOutcome.Failed, shutdown.Outcome);
            Assert.Contains("simulated ENOSYS", shutdown.Error);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class ThrowingNativeDatStore(NativeSaveIdentity identity) : INativeDatStore
    {
        private static IOException Boom() => new("simulated ENOSYS failure");
        public NativeSaveIdentity Identity { get; } = identity;
        public NativeSaveDocument? LoadShared() => throw Boom();
        public void SaveShared(ReadOnlySpan<byte> payload, NativeSystemTime timestamp, uint accumulatedPlaySeconds) => throw Boom();
        public ReadTextDatabaseSnapshot? LoadReadText() => throw Boom();
        public void SaveReadText(ReadTextDatabaseSnapshot snapshot) => throw Boom();
        public NativeSaveDocument? LoadNumbered(int slot) => throw Boom();
        public NativeSaveMetadata? QueryNumberedMetadata(int slot) => throw Boom();
        public bool HasNumberedSave(int slot) => false;
        public void SaveNumbered(int slot, ReadOnlySpan<byte> payload, NativeSystemTime timestamp, uint accumulatedPlaySeconds) => throw Boom();
        public byte[]? LoadNumberedThumbnail(int slot) => throw Boom();
        public bool HasNumberedThumbnail(int slot) => false;
        public void SaveNumberedThumbnail(int slot, ReadOnlySpan<byte> data) => throw Boom();
        public int DeleteNumberedPair(int slot) => throw Boom();
        public int CopyNumberedPair(int sourceSlot, int destinationSlot) => throw Boom();
        public IReadOnlyList<string> SetAsideUnreadable(NativeProfileFile file) => [];
    }

    private static int s_stubSurfaceOpLastOp;
    private static int s_stubSurfaceOpLastAlpha;
    private static int s_stubSurfaceOpLastFlags;
    private static int s_stubSurfaceOpLastSx;
    private static int s_stubSurfaceOpLastSy;
    private static int s_stubSurfaceOpLastDx;
    private static int s_stubSurfaceOpLastDy;
    private static int s_stubBufferOpLastOp;
    private static int s_stubBufferOpLastArg0;
    private static int s_stubBufferOpLastAgercSubOp;
    private static int s_stubBufferOpLastAgercCount;
    private static float s_stubLeafLastPosX;
    private static float s_stubLeafLastPosY;
    private static float s_stubLeafLastRotYaw;
    private static float s_stubLeafLastScale;
    private static uint s_stubLeafLastColor;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void StubBlitRgba(NativeExports.SwitchBlitArgs* _) { }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void StubFillRgba(NativeExports.SwitchFillArgs* _) { }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void StubDrawPolygon(NativeExports.SwitchPolygonArgs* _) { }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe int StubBufferOp(NativeExports.SwitchBufferOpArgs* a)
    {
        if (a == null) return 0;
        s_stubBufferOpLastOp = a->Op;
        s_stubBufferOpLastArg0 = a->Arg0;
        if (a->Op == 10 && a->Arg64 != 0)
        {
            var ag = (NativeExports.SwitchAgercOpArgs*)(nuint)unchecked((ulong)a->Arg64);
            s_stubBufferOpLastAgercSubOp = ag->SubOp;
            s_stubBufferOpLastAgercCount = ag->Count;
            if (ag->SubOp == 0 && ag->OutResult != null)
            {
                ag->OutResult[0] = 7;
                ag->OutResult[1] = 2;
                ag->OutResult[2] = 111;
                ag->OutResult[3] = 222;
                ag->OutResult[4] = 333;
                ag->OutResult[5] = 444;
                ag->OutResult[6] = 1;
                return 1;
            }
            if (ag->SubOp == 1)
                return 42;
        }
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe int StubDrawGlyph(NativeExports.SwitchGlyphArgs* _) => 1;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe int StubLzssDecode(NativeExports.SwitchLzssArgs* _) => 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void StubAgfConvert(NativeExports.SwitchAgfConvertArgs* _) { }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe int StubPngDecode(NativeExports.SwitchPngDecodeArgs* _) => -1;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe int StubSurfaceOp(NativeExports.SwitchSurfaceOpArgs* a)
    {
        if (a == null) return 0;
        s_stubSurfaceOpLastOp = a->Op;
        s_stubSurfaceOpLastAlpha = a->Alpha;
        s_stubSurfaceOpLastFlags = a->Flags;
        s_stubSurfaceOpLastSx = a->Sx;
        s_stubSurfaceOpLastSy = a->Sy;
        s_stubSurfaceOpLastDx = a->Dx;
        s_stubSurfaceOpLastDy = a->Dy;
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void StubConfigureEngineThread() { }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe int StubLowerLeaf(NativeExports.SwitchLeafArgs* a)
    {
        if (a == null || a->OutCap < 3 || a->OutVerts == null) return -1;
        s_stubLeafLastPosX = a->PosX;
        s_stubLeafLastPosY = a->PosY;
        s_stubLeafLastRotYaw = a->RotYaw;
        s_stubLeafLastScale = a->Scale;
        s_stubLeafLastColor = a->LeafColorArgb;
        a->OutVerts[0] = new FramePolygonVertex(10f, 20f, a->LeafColorArgb, 0f, 0f);
        a->OutVerts[1] = new FramePolygonVertex(30f, 40f, a->LeafColorArgb, 0f, 0f);
        a->OutVerts[2] = new FramePolygonVertex(50f, 60f, a->LeafColorArgb, 0f, 0f);
        return 3;
    }

    [Fact]
    public unsafe void SwitchRegisterNativeAccel_AbiV4GranularBitmask_AndHookDispatch()
    {
        // Exact ABI v4 layout sizes must match native/switch/switch_raster.h _Static_asserts!
        Assert.Equal(136, sizeof(NativeExports.SwitchLeafArgs));
        Assert.Equal(104, sizeof(NativeExports.SwitchAgercOpArgs));
        Assert.Equal(20, sizeof(FramePolygonVertex));
        Assert.Equal(16, sizeof(FrameRect));

        // Null pointer or wrong ABI version returns < 0.
        Assert.True(NativeExports.SwitchRegisterNativeAccel(null) < 0);
        var badAbi = new NativeExports.SwitchNativeAccelTable { AbiVersion = 3 };
        Assert.True(NativeExports.SwitchRegisterNativeAccel(&badAbi) < 0);
        badAbi.AbiVersion = 5;
        Assert.True(NativeExports.SwitchRegisterNativeAccel(&badAbi) < 0);

        // Save all static hooks so we restore them immediately after each registration check.
        var sBlit = SoftwareAffineRasterizer.NativeBlit;
        var sFill = SoftwareAffineRasterizer.NativeFill;
        var sPoly = SoftwareAffineRasterizer.NativeDrawPolygon;
        var sClip = SoftwareAffineRasterizer.NativeSetClipRect;
        var sBake = ReferenceRenderer.NativeBakeColorKey;
        var sBlend = LegacyScreenTransitionComposite.NativeBlendTargetOverSource;
        var sFillU32 = NativeAcceleration.FillU32;
        var sOpaque = NativeAcceleration.SetAlphaOpaque;
        var sNonOpaque = NativeAcceleration.HasNonOpaqueAlpha;
        var sMosaic = NativeAcceleration.Mosaic;
        var sCrcMsb = NativeAcceleration.Crc32Msb;
        var sCrcRef = NativeAcceleration.Crc32Reflected;
        var sGlyph = NativeAcceleration.DrawGlyph;
        var sLzss = NativeAcceleration.LzssDecode;
        var sAgf = NativeAcceleration.AgfConvert;
        var sPng = NativeAcceleration.PngDecode;
        var sSurfFill = NativeAcceleration.SurfaceFillRect;
        var sSurfCopy = NativeAcceleration.SurfaceCopyRect;
        var sSurfBlit = NativeAcceleration.SurfaceBlitAlphaKey;
        var sSurfScaleBlit = NativeAcceleration.SurfaceScaleBlitAlphaKey;
        var sSurfScaleCopy = NativeAcceleration.SurfaceScaleCopyRect;
        var sSurfTint = NativeAcceleration.SurfaceTintRect;
        var sSurfAlpha = NativeAcceleration.SurfaceAlphaBlendOver;
        var sSurfAdd = NativeAcceleration.SurfaceAdditiveBlendOver;
        var sSurfMasked = NativeAcceleration.SurfaceMaskedBlendOver;
        var sMaskExtract = NativeAcceleration.MovieMaskExtract;
        var sMaskApply = NativeAcceleration.MovieMaskApply;
        var sMosaicRect = NativeAcceleration.MosaicRect;
        var sThread = NativeAcceleration.ConfigureEngineThread;
        var sLeaf = NativeAcceleration.LowerLeaf;
        var sReveal = NativeAcceleration.RevealRects;
        var sAgercClash = NativeAcceleration.AgercFindClash;
        var sAgercPip = NativeAcceleration.AgercPointInPolygons;
        int sMaxCatchUps = VirtualMachine.MaxQueuedCatchUpsLimit;

        void RestoreAll()
        {
            SoftwareAffineRasterizer.NativeBlit = sBlit;
            SoftwareAffineRasterizer.NativeFill = sFill;
            SoftwareAffineRasterizer.NativeDrawPolygon = sPoly;
            SoftwareAffineRasterizer.NativeSetClipRect = sClip;
            ReferenceRenderer.NativeBakeColorKey = sBake;
            LegacyScreenTransitionComposite.NativeBlendTargetOverSource = sBlend;
            NativeAcceleration.FillU32 = sFillU32;
            NativeAcceleration.SetAlphaOpaque = sOpaque;
            NativeAcceleration.HasNonOpaqueAlpha = sNonOpaque;
            NativeAcceleration.Mosaic = sMosaic;
            NativeAcceleration.Crc32Msb = sCrcMsb;
            NativeAcceleration.Crc32Reflected = sCrcRef;
            NativeAcceleration.DrawGlyph = sGlyph;
            NativeAcceleration.LzssDecode = sLzss;
            NativeAcceleration.AgfConvert = sAgf;
            NativeAcceleration.PngDecode = sPng;
            NativeAcceleration.SurfaceFillRect = sSurfFill;
            NativeAcceleration.SurfaceCopyRect = sSurfCopy;
            NativeAcceleration.SurfaceBlitAlphaKey = sSurfBlit;
            NativeAcceleration.SurfaceScaleBlitAlphaKey = sSurfScaleBlit;
            NativeAcceleration.SurfaceScaleCopyRect = sSurfScaleCopy;
            NativeAcceleration.SurfaceTintRect = sSurfTint;
            NativeAcceleration.SurfaceAlphaBlendOver = sSurfAlpha;
            NativeAcceleration.SurfaceAdditiveBlendOver = sSurfAdd;
            NativeAcceleration.SurfaceMaskedBlendOver = sSurfMasked;
            NativeAcceleration.MovieMaskExtract = sMaskExtract;
            NativeAcceleration.MovieMaskApply = sMaskApply;
            NativeAcceleration.MosaicRect = sMosaicRect;
            NativeAcceleration.ConfigureEngineThread = sThread;
            NativeAcceleration.LowerLeaf = sLeaf;
            NativeAcceleration.RevealRects = sReveal;
            NativeAcceleration.AgercFindClash = sAgercClash;
            NativeAcceleration.AgercPointInPolygons = sAgercPip;
            VirtualMachine.MaxQueuedCatchUpsLimit = sMaxCatchUps;
        }

        var fullTable = new NativeExports.SwitchNativeAccelTable
        {
            AbiVersion = 4,
            BlitRgba = &StubBlitRgba,
            FillRgba = &StubFillRgba,
            DrawPolygon = &StubDrawPolygon,
            BufferOp = &StubBufferOp,
            DrawGlyph = &StubDrawGlyph,
            LzssDecode = &StubLzssDecode,
            AgfConvert = &StubAgfConvert,
            PngDecode = &StubPngDecode,
            SurfaceOp = &StubSurfaceOp,
            ConfigureEngineThread = &StubConfigureEngineThread,
            LowerLeaf = &StubLowerLeaf,
        };

        int maskAll;
        int catchUpsAfter;
        NativeAcceleration.SurfaceMosaicRectDelegate? capturedMosaicRect;
        NativeAcceleration.SurfaceCopyRectDelegate? capturedCopyRect;
        NativeAcceleration.LowerLeafDelegate? capturedLowerLeaf;
        NativeAcceleration.RevealRectsDelegate? capturedReveal;
        NativeAcceleration.AgercFindClashDelegate? capturedAgercClash;
        NativeAcceleration.AgercPointInPolygonsDelegate? capturedAgercPip;
        bool corePresent;
        try
        {
            maskAll = NativeExports.SwitchRegisterNativeAccel(&fullTable);
            catchUpsAfter = VirtualMachine.MaxQueuedCatchUpsLimit;
            capturedMosaicRect = NativeAcceleration.MosaicRect;
            capturedCopyRect = NativeAcceleration.SurfaceCopyRect;
            capturedLowerLeaf = NativeAcceleration.LowerLeaf;
            capturedReveal = NativeAcceleration.RevealRects;
            capturedAgercClash = NativeAcceleration.AgercFindClash;
            capturedAgercPip = NativeAcceleration.AgercPointInPolygons;
            corePresent = SoftwareAffineRasterizer.NativeBlit != null
                && SoftwareAffineRasterizer.NativeFill != null
                && SoftwareAffineRasterizer.NativeDrawPolygon != null
                && SoftwareAffineRasterizer.NativeSetClipRect != null
                && NativeAcceleration.FillU32 != null
                && NativeAcceleration.DrawGlyph != null
                && NativeAcceleration.LzssDecode != null
                && NativeAcceleration.AgfConvert != null
                && NativeAcceleration.PngDecode != null
                && NativeAcceleration.ConfigureEngineThread != null;
        }
        finally
        {
            RestoreAll();
        }

        Assert.Equal(0xFFF, maskAll);
        Assert.Equal(4, catchUpsAfter);
        Assert.True(corePresent);
        Assert.NotNull(capturedMosaicRect);
        Assert.NotNull(capturedCopyRect);
        Assert.NotNull(capturedLowerLeaf);
        Assert.NotNull(capturedReveal);
        Assert.NotNull(capturedAgercClash);
        Assert.NotNull(capturedAgercPip);

        // Invoke captured MosaicRect, SurfaceCopyRect, AgercFindClash, AgercPointInPolygons & LowerLeaf directly!
        byte[] srcPx = new byte[8 * 8 * 4];
        byte[] dstPx = new byte[8 * 8 * 4];
        Assert.True(capturedMosaicRect!(srcPx, 8, 8, dstPx, 8, 8, 1, 2, 3, 4, 4, 4, dot: 3, opaque: true));
        Assert.Equal(10, s_stubSurfaceOpLastOp);
        Assert.Equal(3, s_stubSurfaceOpLastAlpha);
        Assert.Equal(1, s_stubSurfaceOpLastFlags);

        Assert.True(capturedCopyRect!(srcPx, 8, 8, dstPx, 8, 8, sx: 2, sy: 3, sw: 4, sh: 5, dx: 1, dy: 2));
        Assert.Equal(11, s_stubSurfaceOpLastOp);
        Assert.Equal((2, 3, 1, 2), (s_stubSurfaceOpLastSx, s_stubSurfaceOpLastSy, s_stubSurfaceOpLastDx, s_stubSurfaceOpLastDy));

        int[] agX = new int[100], agY = new int[100], agPts = new int[200], agBox = new int[4], agCnt = new int[1], agCol = new int[1];
        Span<int> agOut = stackalloc int[7];
        int agToX = 50, agToY = 60;
        Assert.Equal(1, capturedAgercClash!(agX, agY, agPts, agBox, agCnt, agCol, 1, 10, 20, ref agToX, ref agToY, 5, 25, 0, 0, agOut));
        Assert.Equal((10, 0, 0, 1), (s_stubBufferOpLastOp, s_stubBufferOpLastArg0, s_stubBufferOpLastAgercSubOp, s_stubBufferOpLastAgercCount));
        Assert.Equal((333, 444), (agToX, agToY));
        Assert.Equal((7, 2, 111, 222, 1), (agOut[0], agOut[1], agOut[2], agOut[3], agOut[6]));

        Assert.Equal(42, capturedAgercPip!(agPts, agBox, agCnt, 1, 12, 34));
        Assert.Equal((10, 1, 1, 1), (s_stubBufferOpLastOp, s_stubBufferOpLastArg0, s_stubBufferOpLastAgercSubOp, s_stubBufferOpLastAgercCount));

        XMeshVertex[] leafVerts =
        [
            new(new Vector3(0, 0, 0), new Vector3(0, 0, -1)),
            new(new Vector3(1, 0, 0), new Vector3(0, 0, -1)),
            new(new Vector3(0, 1, 0), new Vector3(0, 0, -1)),
        ];
        int[] leafIndices = [0, 1, 2];
        int[] leafTriMats = [0];
        float[] leafMats = [1f, 1f, 1f, 1f, 0f, 0f, 0f];
        float[] leafLights = [0f, 0f, -1f, 1f, 1f, 1f];
        var outBuf = new FramePolygonVertex[6];
        Matrix4x4 vp = Matrix4x4.Identity;
        int written = capturedLowerLeaf!(
            leafVerts, leafIndices, leafTriMats, leafMats, 1, in vp, leafLights, 1,
            1024f, 576f, 1.25f, 2.5f, 3.75f, 0.5f, 0.25f, 0.125f, 2.0f, 0.75f,
            0.2f, 0.3f, 0.4f, 0xFFEEDDCCu, outBuf);
        Assert.Equal(3, written);
        Assert.Equal(1.25f, s_stubLeafLastPosX);
        Assert.Equal(2.5f, s_stubLeafLastPosY);
        Assert.Equal(0.5f, s_stubLeafLastRotYaw);
        Assert.Equal(2.0f, s_stubLeafLastScale);
        Assert.Equal(0xFFEEDDCCu, s_stubLeafLastColor);
        Assert.Equal(0xFFEEDDCCu, outBuf[0].Argb);

        // Granular registration: NULL LowerLeaf MUST still register bits 0..9 and 11 (mask 0xBFF)!
        NativeExports.SwitchNativeAccelTable noLeafTable = fullTable;
        noLeafTable.LowerLeaf = null;
        int maskNoLeaf;
        bool noLeafHooksValid;
        try
        {
            maskNoLeaf = NativeExports.SwitchRegisterNativeAccel(&noLeafTable);
            noLeafHooksValid = NativeAcceleration.LowerLeaf == null
                && SoftwareAffineRasterizer.NativeBlit != null
                && NativeAcceleration.FillU32 != null
                && NativeAcceleration.MosaicRect != null
                && NativeAcceleration.RevealRects != null;
        }
        finally
        {
            RestoreAll();
        }
        Assert.Equal(0xBFF, maskNoLeaf);
        Assert.True(noLeafHooksValid);

        // Partial table with only BlitRgba (bit 0) + SurfaceOp (bit 8) returns 0x101.
        var partialTable = new NativeExports.SwitchNativeAccelTable
        {
            AbiVersion = 4,
            BlitRgba = &StubBlitRgba,
            SurfaceOp = &StubSurfaceOp,
        };
        int maskPartial;
        bool partialValid;
        try
        {
            maskPartial = NativeExports.SwitchRegisterNativeAccel(&partialTable);
            partialValid = SoftwareAffineRasterizer.NativeBlit != null
                && NativeAcceleration.MosaicRect != null
                && NativeAcceleration.SurfaceCopyRect != null
                && SoftwareAffineRasterizer.NativeFill == null
                && NativeAcceleration.FillU32 == null
                && NativeAcceleration.LowerLeaf == null
                && NativeAcceleration.RevealRects == null
                && NativeAcceleration.AgercFindClash == null
                && NativeAcceleration.AgercPointInPolygons == null;
        }
        finally
        {
            RestoreAll();
        }
        Assert.Equal(0x101, maskPartial);
        Assert.True(partialValid);
    }

    [Fact]
    public void Scene3D_ScalarMatrixMath_LeafStepPhysics_AndRainSnowLoweringParity()
    {
        // 1. Scalar Matrix4x4 multiply matches System.Numerics.Matrix4x4 operator *.
        Matrix4x4 view = Graphics.LookAtLeftHanded(new Vector3(1.5f, 3.2f, -9.5f), new Vector3(0.2f, 2.0f, 1.0f), Vector3.UnitY);
        Matrix4x4 proj = Graphics.Projection(1280, 720, new Scene3DProjection(45f, 1f, 500f));
        Matrix4x4 expectedVp = view * proj;
        Matrix4x4 actualVp = Graphics.MultiplyMatrix4x4Scalar(in view, in proj);
        Assert.Equal(expectedVp.M11, actualVp.M11, 5);
        Assert.Equal(expectedVp.M12, actualVp.M12, 5);
        Assert.Equal(expectedVp.M22, actualVp.M22, 5);
        Assert.Equal(expectedVp.M33, actualVp.M33, 5);
        Assert.Equal(expectedVp.M34, actualVp.M34, 5);
        Assert.Equal(expectedVp.M41, actualVp.M41, 5);
        Assert.Equal(expectedVp.M42, actualVp.M42, 5);
        Assert.Equal(expectedVp.M43, actualVp.M43, 5);
        Assert.Equal(expectedVp.M44, actualVp.M44, 5);

        // 2. Scene3DLeafEffect.Step scalar physics moves leaves deterministically and respawns out-of-bounds leaves.
        var leafRng = new CrtRandom(17);
        var dummyMesh = new XMesh(
            [new(new Vector3(0, 0, 0), new Vector3(0, 0, -1)), new(new Vector3(1, 0, 0), new Vector3(0, 0, -1)), new(new Vector3(0, 1, 0), new Vector3(0, 0, -1))],
            [0, 1, 2],
            [0],
            [new XMeshMaterial(new Vector4(1, 1, 1, 1), 0f, Vector3.Zero, Vector3.Zero)]);
        var leafEffect = new Scene3DLeafEffect(count: 3, [new Scene3DMesh(1, "LEAF.X", dummyMesh)], leafRng);
        leafEffect.Place(0, new Scene3DLeaf(new Vector3(0f, 0.01f, 0f), new Vector3(0.01f, -0.02f, 0.005f),
            new Vector3(0.1f, 0.2f, 0.3f), new Vector3(0.02f, 0.03f, 0.01f), 1.5f, 0));
        Vector3 beforePos = leafEffect.Leaves[0].Position;
        leafEffect.Step(leafRng, 1);
        Assert.NotEqual(beforePos, leafEffect.Leaves[0].Position);
        // Stepping past the floor respawns leaf cleanly back near Height with finite state.
        leafEffect.Step(leafRng, 20);
        Assert.True(leafEffect.Leaves[0].Position.Y > 1f, $"Expected leaf respawn near top, got Y={leafEffect.Leaves[0].Position.Y}");
        foreach (Scene3DLeaf leaf in leafEffect.Leaves)
        {
            Assert.True(float.IsFinite(leaf.Position.X) && float.IsFinite(leaf.Position.Y) && float.IsFinite(leaf.Position.Z));
            Assert.True(float.IsFinite(leaf.Rotation.X) && float.IsFinite(leaf.Rotation.Y) && float.IsFinite(leaf.Rotation.Z));
        }

        // 3. LowerRain (rings + streaks) and LowerSnow scalar lowering emit valid geometry with double-buffered reuse.
        var graphics = new Graphics(null, new FrameClock(), new Sys4LogicalCanvas(1024, 576), gameRandom: new CrtRandom(7));
        graphics.SetCameraLookAt((0f, 3f, -10f), (0f, 2f, 0f));
        graphics.SetEffectHandles(2, 5);
        graphics.SetRainEffect(2);
        graphics.Scene3D.Rain!.Place(0, new Scene3DRainDrop(
            new Vector3(0f, 2f, 0f), new Vector3(0.05f, -0.3f, 0f), Vector3.Zero, Vector3.Zero, 1f,
            Rippling: false, RippleAge: 0, RippleLife: 0));
        graphics.Scene3D.Rain!.Place(1, new Scene3DRainDrop(
            new Vector3(0.5f, 0f, 0f), Vector3.Zero, Vector3.Zero, Vector3.Zero, 1f,
            Rippling: true, RippleAge: 5, RippleLife: 16));
        graphics.CreateSurface(40, 8, 8);
        graphics.PublishSurfacePixels(40, Solid(8, 8, 255, 255, 255, 255));
        Assert.True(graphics.SetSnowEffect(2, 40, 1.5f, 0));
        graphics.Scene3D.Snow!.Place(0, new Scene3DSnowFlake(new Vector3(0f, 2f, 0f), 1.5f));
        graphics.Scene3D.Snow!.Place(1, new Scene3DSnowFlake(new Vector3(1f, 2.5f, 1f), 1.5f));

        FrameDescription f0 = graphics.LowerFrame(0);
        FrameDescription f1 = graphics.LowerFrame(0);
        FrameDescription f2 = graphics.LowerFrame(0);

        FramePolygonGeometry[] p0 = f0.Items.Where(i => i.Kind == FrameItemKind.Polygon).Select(i => i.Polygon!).ToArray();
        FramePolygonGeometry[] p1 = f1.Items.Where(i => i.Kind == FrameItemKind.Polygon).Select(i => i.Polygon!).ToArray();
        FramePolygonGeometry[] p2 = f2.Items.Where(i => i.Kind == FrameItemKind.Polygon).Select(i => i.Polygon!).ToArray();

        // 3 polygon batches: rain rings (1st handle), rain streaks + snow (2nd handle).
        Assert.Equal(3, p0.Length);
        Assert.Equal(3, p1.Length);
        Assert.Equal(3, p2.Length);
        for (int i = 0; i < 3; i++)
        {
            Assert.True(p0[i].VertexCount >= 6);
            Assert.NotSame(p0[i].VertexBuffer, p1[i].VertexBuffer);
            Assert.Same(p0[i].VertexBuffer, p2[i].VertexBuffer);
            foreach (FramePolygonVertex v in p0[i].VertexSpan)
            {
                Assert.True(float.IsFinite(v.X) && float.IsFinite(v.Y));
            }
        }
    }

    [Fact]
    public void LowerBlurRange_FlattenedSwitchFastPath_NativeClears_AndSubRectMosaic()
    {
        var canvas = new Sys4LogicalCanvas(16, 16);
        var graphics = new Graphics(null, new FrameClock(), canvas);
        GfxState gfx = graphics.State;

        // Two opaque source objects inside blur range [10..11]: solid red background + green square in center.
        graphics.CreateSurface(1, 16, 16);
        graphics.PublishSurfacePixels(1, Solid(16, 16, 180, 30, 30, 255));
        graphics.CreateSurface(2, 8, 8);
        graphics.PublishSurfacePixels(2, Solid(8, 8, 30, 200, 50, 255));
        graphics.CreateSurface(3, 16, 16); // blur command holder surface
        graphics.PublishSurfacePixels(3, Solid(16, 16, 0, 0, 0, 255));

        gfx.BindDraw(10, 1, 0, 0, 16, 16, 0, 0);
        gfx.BindDraw(11, 2, 0, 0, 8, 8, 4, 4);
        gfx.BindDraw(50, 3, 0, 0, 16, 16, 0, 0);
        gfx.QueueDirectionalBlurRangeTransition(50, 3, 10, 2, 8, 0, 8, 0, 0, 500);
        Assert.Equal(1, gfx.StartForegroundTransitions(0));

        // 1. Desktop path (!NativeAcceleration.IsAvailable): 2 objects * 6 samples = 12 items.
        Assert.False(NativeAcceleration.IsAvailable);
        FrameDescription desktopFrame = graphics.LowerFrame(100);
        Assert.Equal(12, desktopFrame.Items.Count);

        // 2. Switch fast path (NativeAcceleration.IsAvailable via working FillU32):
        //    Flattens the 2 objects ONCE into a scratch buffer -> emits exactly 4 shifted blits!
        Action<byte[], int, uint>? savedFillU32 = NativeAcceleration.FillU32;
        NativeAcceleration.SurfaceMosaicRectDelegate? savedMosaicRect = NativeAcceleration.MosaicRect;
        try
        {
            int fillZeroCalls = 0;
            NativeAcceleration.FillU32 = (byte[] dst, int byteLen, uint packed) =>
            {
                if (packed == 0u) fillZeroCalls++;
                int safeBytes = Math.Min(byteLen, dst.Length) & ~3;
                MemoryMarshal.Cast<byte, uint>(dst.AsSpan(0, safeBytes)).Fill(packed);
            };

            FrameDescription sw0 = graphics.LowerFrame(100);
            Assert.Equal(4, sw0.Items.Count);
            byte[] buf0 = sw0.Items[0].Pixels!.Pixels;
            Assert.Same(buf0, sw0.Items[3].Pixels!.Pixels);

            // Render flattened blur with ReferenceRenderer and confirm exact directional blur weighting:
            // Pixel (11, 8) receives 3 green samples (200) + 1 red sample (30) at 25% alpha each -> G ~ 99.
            // Pixel (8, 8) receives 2 green samples + 2 red samples -> G ~ 62 (mid-blur blend of green & red).
            // Pixel (14, 1) receives 4 red background samples (180) at 25% alpha each -> R ~ 123, G ~ 21.
            var renderer = new ReferenceRenderer(canvas);
            renderer.Draw(sw0);
            int rightGreenIdx = (8 * 16 + 11) * 4;
            Assert.InRange(renderer.Pixels[rightGreenIdx + 1], (byte)90, (byte)115);
            int centerIdx = (8 * 16 + 8) * 4;
            Assert.InRange(renderer.Pixels[centerIdx + 1], (byte)55, (byte)70);
            int redOnlyIdx = (1 * 16 + 14) * 4;
            Assert.InRange(renderer.Pixels[redOnlyIdx], (byte)115, (byte)135);
            Assert.InRange(renderer.Pixels[redOnlyIdx + 1], (byte)15, (byte)28);

            // Double-buffered scratch reuse: sw1 uses a distinct buffer from sw0, sw2 reuses sw0's buffer!
            FrameDescription sw1 = graphics.LowerFrame(100);
            FrameDescription sw2 = graphics.LowerFrame(100);
            Assert.Equal(4, sw1.Items.Count);
            Assert.Equal(4, sw2.Items.Count);
            Assert.NotSame(buf0, sw1.Items[0].Pixels!.Pixels);
            Assert.Same(buf0, sw2.Items[0].Pixels!.Pixels);

            // Radial blur also flattens cleanly to 4 items.
            gfx.EraseRange(50, 1);
            gfx.BindDraw(51, 3, 0, 0, 16, 16, 0, 0);
            gfx.QueueRadialBlurRangeTransition(51, 3, 10, 2, 8, 8, 8, 8, 8, 8, 0, 500);
            Assert.Equal(1, gfx.StartForegroundTransitions(200));
            FrameDescription radialSw = graphics.LowerFrame(250);
            Assert.Equal(4, radialSw.Items.Count);

            // 3. Native clears (ClearSurfacePixels & ClearRenderTarget) dispatch through FillU32(packed == 0).
            // First ClearSurfacePixels(1) transitions externally-published slot 1 to a private CoW buffer;
            // second ClearSurfacePixels(1) clears in-place via ZeroPixelBytes -> NativeAcceleration.FillU32!
            Assert.True(graphics.ClearSurfacePixels(1));
            int beforeClearCalls = fillZeroCalls;
            Assert.True(graphics.ClearSurfacePixels(1));
            Assert.True(fillZeroCalls > beforeClearCalls);

            graphics.CreateSurface(4, 8, 8);
            graphics.PublishSurfacePixels(4, Solid(8, 8, 255, 255, 255, 255));
            gfx.SelectRenderTarget(4);
            graphics.ClearRenderTarget(); // transitions to private buffer
            int beforeRtCalls = fillZeroCalls;
            graphics.ClearRenderTarget(); // in-place native FillU32 clear!
            Assert.True(fillZeroCalls > beforeRtCalls);
            Assert.All(graphics.SurfacePixels(4)!.Pixels, b => Assert.Equal((byte)0, b));
            gfx.SelectRenderTarget(-1);

            // 4. Sub-rect MosaicSurfaceRect dispatches through NativeAcceleration.MosaicRect and falls back cleanly.
            graphics.CreateSurface(6, 8, 8);
            byte[] srcGrad = new byte[8 * 8 * 4];
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    int idx = (y * 8 + x) * 4;
                    srcGrad[idx] = (byte)(x * 30);
                    srcGrad[idx + 1] = (byte)(y * 30);
                    srcGrad[idx + 2] = 100;
                    srcGrad[idx + 3] = 255;
                }
            graphics.PublishSurfacePixels(6, new RgbaImage(8, 8, srcGrad));
            graphics.CreateSurface(7, 8, 8);
            graphics.PublishSurfacePixels(7, Solid(8, 8, 5, 5, 5, 255));
            var mosaicCopy = new SurfaceMosaicCopy(
                DestinationSurface: 7, DestinationLeft: 2, DestinationTop: 2, DestinationRight: 6, DestinationBottom: 6,
                SourceSurface: 6, SourceLeft: 1, SourceTop: 1, SourceRight: 5, SourceBottom: 5, Dot: 2);

            // Baseline via managed fallback (returning false from MosaicRect hook).
            int mosaicHookCalls = 0;
            NativeAcceleration.MosaicRect = (byte[] s, int sw, int sh, byte[] d, int dw, int dh,
                                             int sx, int sy, int dx, int dy, int rw, int rh, int dot, bool opaque) =>
            {
                mosaicHookCalls++;
                Assert.Equal((8, 8, 8, 8), (sw, sh, dw, dh));
                Assert.Equal((1, 1, 2, 2, 4, 4, 2), (sx, sy, dx, dy, rw, rh, dot));
                return false;
            };
            Assert.Equal(SurfaceMosaicOutcome.Copied, graphics.MosaicSurfaceRect(mosaicCopy).Outcome);
            Assert.Equal(1, mosaicHookCalls);
            byte[] managedResult = graphics.SurfacePixels(7)!.Pixels.ToArray();
            // Pixel (2,2) took source (1,1) = (30,30,100,255); pixel (3,3) is in the same 2x2 block!
            int p22 = (2 * 8 + 2) * 4, p33 = (3 * 8 + 3) * 4, p00 = 0;
            Assert.Equal((30, 30, 100, 255), (managedResult[p22], managedResult[p22 + 1], managedResult[p22 + 2], managedResult[p22 + 3]));
            Assert.Equal((30, 30, 100, 255), (managedResult[p33], managedResult[p33 + 1], managedResult[p33 + 2], managedResult[p33 + 3]));
            // Outside destination rect stays untouched (5,5,5,255).
            Assert.Equal((5, 5, 5, 255), (managedResult[p00], managedResult[p00 + 1], managedResult[p00 + 2], managedResult[p00 + 3]));

            // Returning true from MosaicRect hook skips managed loop.
            NativeAcceleration.MosaicRect = (byte[] s, int sw, int sh, byte[] d, int dw, int dh,
                                             int sx, int sy, int dx, int dy, int rw, int rh, int dot, bool opaque) =>
            {
                mosaicHookCalls++;
                d[(dy * dw + dx) * 4] = 0xCC;
                return true;
            };
            Assert.Equal(SurfaceMosaicOutcome.Copied, graphics.MosaicSurfaceRect(mosaicCopy).Outcome);
            Assert.Equal(2, mosaicHookCalls);
            Assert.Equal(0xCC, graphics.SurfacePixels(7)!.Pixels[p22]);
        }
        finally
        {
            NativeAcceleration.FillU32 = savedFillU32;
            NativeAcceleration.MosaicRect = savedMosaicRect;
        }
    }

    [Fact]
    public void RenderObjectExtrasPool_AndGfxPolygonPingPong_SafeAcrossNestedSnapshots()
    {
        var canvas = new Sys4LogicalCanvas(16, 16);
        var graphics = new Graphics(null, new FrameClock(), canvas);
        GfxState gfx = graphics.State;

        // Animated object so RenderObject.Extras is populated on every snapshot.
        graphics.CreateSurface(1, 8, 8);
        graphics.PublishSurfacePixels(1, Solid(8, 8, 200, 100, 50, 255));
        gfx.BindDraw(10, 1, 0, 0, 8, 8, 0, 0);
        gfx.SetAnimatedObjectColorResolved(10, delayMs: 0, durationMs: 100, alpha: 128, rgb: 0x4080c0);

        // 1. Display-frame overload SnapshotVisibleObjects(nowMs, reusableList) pools Extras in 2-slot ping-pong.
        var list = new List<RenderObject>();
        gfx.SnapshotVisibleObjects(0, list);
        RenderObjectExtras e0 = Assert.IsType<RenderObjectExtras>(Assert.Single(list).Extras);
        gfx.SnapshotVisibleObjects(25, list);
        RenderObjectExtras e1 = Assert.IsType<RenderObjectExtras>(Assert.Single(list).Extras);
        gfx.SnapshotVisibleObjects(50, list);
        RenderObjectExtras e2 = Assert.IsType<RenderObjectExtras>(Assert.Single(list).Extras);
        gfx.SnapshotVisibleObjects(75, list);
        RenderObjectExtras e3 = Assert.IsType<RenderObjectExtras>(Assert.Single(list).Extras);

        Assert.NotSame(e0, e1);
        Assert.Same(e0, e2);
        Assert.Same(e1, e3);

        // 2. Retained overload SnapshotVisibleObjects(nowMs) MUST NOT alias either pooled slot!
        RenderObject retainedAt50 = Assert.Single(gfx.SnapshotVisibleObjects(50));
        Assert.NotNull(retainedAt50.Extras);
        Assert.NotSame(e0, retainedAt50.Extras);
        Assert.NotSame(e1, retainedAt50.Extras);
        var savedColorTrans = retainedAt50.Extras!.ColorTransition;
        // Subsequent pooled display frames must NEVER mutate retainedAt50.Extras!
        gfx.SnapshotVisibleObjects(90, list);
        gfx.SnapshotVisibleObjects(100, list);
        Assert.Equal(savedColorTrans, retainedAt50.Extras.ColorTransition);

        // 3. GfxPolygon 0x323 fade ping-pongs modulated vertex buffers across Graphics.LowerFrame without
        //    per-frame array allocations or aliasing in-flight frames / retained snapshots.
        gfx.EraseRange(10, 1);
        gfx.CreatePolygon(20,
        [
            new GfxState.PolygonVertex(0f, 0f, 0.5f, 0xffffffff, 0f, 0f),
            new GfxState.PolygonVertex(10f, 0f, 0.5f, 0xffffffff, 1f, 0f),
            new GfxState.PolygonVertex(0f, 10f, 0.5f, 0xffffffff, 0f, 1f),
        ], flags: 0);
        gfx.SetPolygonColor(20, blendMode: 0, argb: 0xffffffff);
        gfx.FadePolygonColor(20, delayMs: 0, durationMs: 100, target: 0x00000000);

        // At t=0 ShownColor == 0xffffffff so LowerPolygon returns ClippedBaseVertices directly (zero allocation).
        FramePolygonGeometry pg0 = Assert.Single(graphics.LowerFrame(0).Items, i => i.Kind == FrameItemKind.Polygon).Polygon!;
        uint color0 = pg0.VertexSpan[0].Argb;
        Assert.Equal(0xffffffffu, color0);

        // Once fade modulates ShownColor != 0xffffffff, ping-pong uses slot 0 (pg1) then slot 1 (pg2),
        // then reuses slot 0 (pg3 == pg1) and slot 1 (pg4 == pg2) with ZERO new array allocations!
        FramePolygonGeometry pg1 = Assert.Single(graphics.LowerFrame(20).Items, i => i.Kind == FrameItemKind.Polygon).Polygon!;
        uint color1 = pg1.VertexSpan[0].Argb;
        FramePolygonGeometry pg2 = Assert.Single(graphics.LowerFrame(40).Items, i => i.Kind == FrameItemKind.Polygon).Polygon!;
        uint color2 = pg2.VertexSpan[0].Argb;
        // pg1 is still valid while pg2 is lowered into slot 1!
        Assert.NotSame(pg1.VertexBuffer, pg2.VertexBuffer);
        Assert.Equal(color1, pg1.VertexSpan[0].Argb);
        Assert.NotEqual(color0, color1);
        Assert.NotEqual(color1, color2);

        FramePolygonGeometry pg3 = Assert.Single(graphics.LowerFrame(60).Items, i => i.Kind == FrameItemKind.Polygon).Polygon!;
        uint color3 = pg3.VertexSpan[0].Argb;
        FramePolygonGeometry pg4 = Assert.Single(graphics.LowerFrame(80).Items, i => i.Kind == FrameItemKind.Polygon).Polygon!;
        Assert.Same(pg1.VertexBuffer, pg3.VertexBuffer);
        Assert.Same(pg2.VertexBuffer, pg4.VertexBuffer);
        Assert.NotEqual(color2, color3);

        // Retained SnapshotVisibleObjects(nowMs) allocates an unpooled polygon vertex buffer (immutable)!
        RenderObject retainedPoly = Assert.Single(gfx.SnapshotVisibleObjects(85));
        FramePolygonGeometry retainedGeom = retainedPoly.Polygon!.Value.Geometry;
        uint retainedArgb = retainedGeom.VertexSpan[0].Argb;
        Assert.NotSame(pg1.VertexBuffer, retainedGeom.VertexBuffer);
        Assert.NotSame(pg2.VertexBuffer, retainedGeom.VertexBuffer);
        _ = graphics.LowerFrame(95);
        _ = graphics.LowerFrame(100);
        Assert.Equal(retainedArgb, retainedGeom.VertexSpan[0].Argb);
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
