using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using System.Text;
using Ome.Engine.Devices;
using Ome.Engine.Hosting;
using Ome.Engine.Moc;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Sys4;
using Xunit;
using static GraphicsTestSupport;

namespace Ome.Engine.Tests;

public sealed class GraphicsAuditFixesTests
{
    // ---- 1. Op 0x23 (StartSurfaceFadeInFromWhite) vs Op 0x24 (StartSurfaceWhiteFade) ----

    [Fact]
    public void Op23_StartSurfaceFadeInFromWhite_FadesFromWhiteToCaptured_AndOp24FadesCapturedToWhite()
    {
        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(4, 2));
        GfxState gfx = graphics.State;

        // Capture a dark blue (20, 40, 80) scene into render target surface 5.
        graphics.CreateSurface(2, 4, 2);
        graphics.PublishSurfacePixels(2, Image(4, 2, (_, _) => [20, 40, 80, 255]));
        graphics.CreateSurface(5, 4, 2);
        gfx.BindDraw(20, 2, 0, 0, 4, 2, 0, 0);
        gfx.SelectRenderTarget(5);
        graphics.PresentFrame();
        gfx.SelectRenderTarget(-1);

        var renderer = new ReferenceRenderer(new Sys4LogicalCanvas(4, 2));

        // Op 0x23: fade IN from WHITE (0xffffff) -> captured (20, 40, 80).
        ScreenTransitionStart startIn = graphics.StartSurfaceFadeInFromWhite(5, 100, forceEndpoint: false);
        Assert.True(startIn.DurationMs > 0);

        // Progress = 0: must be pure WHITE (255, 255, 255, 255), NOT black!
        renderer.Draw(graphics.LowerFrame(startIn.StartMs));
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, renderer.Pixels[..4]);

        // Progress = 0.5 (alpha = 128): midpoint between WHITE (255,255,255) and captured (20,40,80).
        renderer.Draw(graphics.LowerFrame(startIn.StartMs + startIn.DurationMs / 2));
        Assert.Equal(new byte[]
        {
            (byte)((255 * 128 + 20 * 128) >> 8),
            (byte)((255 * 128 + 40 * 128) >> 8),
            (byte)((255 * 128 + 80 * 128) >> 8),
            255,
        }, renderer.Pixels[..4]);

        // Endpoint (forced): exact captured color (20, 40, 80, 255).
        Assert.True(graphics.ForceScreenTransition());
        renderer.Draw(graphics.LowerFrame(startIn.StartMs + startIn.DurationMs));
        Assert.Equal(new byte[] { 20, 40, 80, 255 }, renderer.Pixels[..4]);

        // Op 0x24: StartSurfaceWhiteFade stays untouched and fades captured (20, 40, 80) -> WHITE (255, 255, 255).
        ScreenTransitionStart startOut = graphics.StartSurfaceWhiteFade(5, 100, forceEndpoint: false);
        renderer.Draw(graphics.LowerFrame(startOut.StartMs));
        Assert.Equal(new byte[] { 20, 40, 80, 255 }, renderer.Pixels[..4]);

        renderer.Draw(graphics.LowerFrame(startOut.StartMs + startOut.DurationMs / 2));
        Assert.Equal(new byte[]
        {
            (byte)((20 * 128 + 255 * 128) >> 8),
            (byte)((40 * 128 + 255 * 128) >> 8),
            (byte)((80 * 128 + 255 * 128) >> 8),
            255,
        }, renderer.Pixels[..4]);

        Assert.True(graphics.ForceScreenTransition());
        renderer.Draw(graphics.LowerFrame(startOut.StartMs + startOut.DurationMs));
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, renderer.Pixels[..4]);
    }

    // ---- 2. RgbaSurfaceOps.TintRect 32-bit Overflow Guard & Live2D Channel Clamp ----

    [Fact]
    public void TintRect_LargeExtentNearIntMax_DoesNotOverflowAndClipsCleanly()
    {
        RgbaImage src = Image(8, 6, (_, _) => [100, 120, 140, 255]);
        RgbaImage dst = Image(8, 6, (_, _) => [0, 0, 0, 255]);

        // x + width and y + height overflow 32-bit signed int without long arithmetic.
        bool wrote = RgbaSurfaceOps.TintRect(src, dst, x: 4, y: 2, width: int.MaxValue, height: int.MaxValue,
                                             alpha: 16, rgb: 0x204060);
        Assert.True(wrote);

        // Outside (0, 0) remains untouched; inside (4, 2) and (7, 5) tinted to 0x204060.
        Assert.Equal(new byte[] { 0, 0, 0, 255 }, dst.Pixels[..4]);
        Assert.Equal(new byte[] { 0x20, 0x40, 0x60, 255 }, dst.Pixels.AsSpan((2 * 8 + 4) * 4, 4).ToArray());
        Assert.Equal(new byte[] { 0x20, 0x40, 0x60, 255 }, dst.Pixels.AsSpan((5 * 8 + 7) * 4, 4).ToArray());
    }

    [Fact]
    public void Live2D_OutOfRangeTextureColorChannels_ClampInsteadOfWrapping()
    {
        var w = new MocTestWriter();
        MocModel model = MocReader.Read(w.File(m => m.Model(
            () => m.Array(),
            () => m.Array(() => m.Part("PARTS", false, true, () => m.Array(),
                () => m.Array(() => m.Mesh("M", "DST_BASE", () => m.Pivots(), 500, [500], [1f],
                    texture: 0, pointCount: 3, indices: [0, 1, 2],
                    points: [[0, 0, 10, 0, 0, 10]], uvs: [0, 0, 1, 0, 0, 1])))),
            64, 64)));

        var gfx = new GfxState { Live2DScreen = (64, 64) };
        gfx.LoadLive2DModel(0, 0x100, model);
        gfx.LoadLive2DTexture(0, 0, 0x200);
        gfx.SetLive2DModelSlot(10, 0);

        // Values > 1.0, < 0.0, and NaN must clamp to [0, 255] instead of wrapping modulo 256.
        Assert.True(gfx.SetLive2DTextureColor(0, 1.5f, -0.5f, float.NaN));
        FramePolygonVertex[] verts = Assert.Single(gfx.SnapshotVisibleObjects(0)).Live2D!.Meshes[0].Geometry.Vertices;
        Assert.All(verts, v => Assert.Equal(0xffff0000u, v.Argb));

        Assert.True(gfx.SetLive2DTextureColor(0, float.PositiveInfinity, float.NegativeInfinity, 2.0f));
        verts = Assert.Single(gfx.SnapshotVisibleObjects(0)).Live2D!.Meshes[0].Geometry.Vertices;
        Assert.All(verts, v => Assert.Equal(0xffff00ffu, v.Argb));
    }

    // ---- 3. PngDecoder Bit-Exact 8-bit RGB & RGBA Streaming Decode ----

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void PngDecoder_Streaming8BitRgbaAndRgb_BitExactAcrossAllRowFiltersAndTrns(int filter)
    {
        const int width = 37, height = 29;
        var expectedRgba = new byte[width * height * 4];
        var rgbaRows = new List<byte[]>(height);
        var rgbRows = new List<byte[]>(height);
        var expectedRgbOpaque = new byte[width * height * 4];
        var expectedRgbTrns = new byte[width * height * 4];

        const byte keyR = 0x12, keyG = 0x34, keyB = 0x56;
        for (int y = 0; y < height; y++)
        {
            var row4 = new byte[width * 4];
            var row3 = new byte[width * 3];
            for (int x = 0; x < width; x++)
            {
                bool isKey = (x + y) % 11 == 0;
                byte r = isKey ? keyR : (byte)((x * 41 + y * 13) & 0xff);
                byte g = isKey ? keyG : (byte)((x * 7 + y * 59) & 0xff);
                byte b = isKey ? keyB : (byte)((255 - x * 19 + y * 3) & 0xff);
                byte a = (byte)((x * 23 + y * 31 + 5) & 0xff);

                row4[x * 4] = r; row4[x * 4 + 1] = g; row4[x * 4 + 2] = b; row4[x * 4 + 3] = a;
                row3[x * 3] = r; row3[x * 3 + 1] = g; row3[x * 3 + 2] = b;

                int dst = (y * width + x) * 4;
                expectedRgba[dst] = r; expectedRgba[dst + 1] = g; expectedRgba[dst + 2] = b; expectedRgba[dst + 3] = a;

                expectedRgbOpaque[dst] = r; expectedRgbOpaque[dst + 1] = g; expectedRgbOpaque[dst + 2] = b; expectedRgbOpaque[dst + 3] = 255;

                bool matchesKey = r == keyR && g == keyG && b == keyB;
                expectedRgbTrns[dst] = r; expectedRgbTrns[dst + 1] = g; expectedRgbTrns[dst + 2] = b;
                expectedRgbTrns[dst + 3] = matchesKey ? (byte)0 : (byte)255;
            }
            rgbaRows.Add(row4);
            rgbRows.Add(row3);
        }

        byte[] pngRgba = BuildPng(width, height, depth: 8, colour: 6, FilterRows(rgbaRows, 4, filter));
        Assert.Equal(expectedRgba, PngDecoder.Decode(pngRgba, "rgba.png").Pixels);

        byte[] pngRgb = BuildPng(width, height, depth: 8, colour: 2, FilterRows(rgbRows, 3, filter));
        Assert.Equal(expectedRgbOpaque, PngDecoder.Decode(pngRgb, "rgb.png").Pixels);

        byte[] pngRgbTrns = BuildPng(width, height, depth: 8, colour: 2, FilterRows(rgbRows, 3, filter),
            ("tRNS", [0, keyR, 0, keyG, 0, keyB]));
        Assert.Equal(expectedRgbTrns, PngDecoder.Decode(pngRgbTrns, "rgb_trns.png").Pixels);
    }

    // ---- 4. ReferenceRenderer Fast Clear & SoftwareAffineRasterizer Opaque-Run / Flat-Triangle Equivalence ----

    [Fact]
    public void ReferenceRenderer_VectorizedClear_MatchesOpaqueBackgroundAndTransparentBlack()
    {
        var canvas = new Sys4LogicalCanvas(17, 9);
        var renderer = new ReferenceRenderer(canvas);

        var colored = new FrameDescription { Width = 17, Height = 9, BackgroundRgb = 0x336699, PreserveExistingPixels = false };
        renderer.Draw(colored);
        for (int i = 0; i < renderer.Pixels.Length; i += 4)
            Assert.Equal(new byte[] { 0x33, 0x66, 0x99, 255 }, renderer.Pixels.AsSpan(i, 4).ToArray());

        var black = new FrameDescription { Width = 17, Height = 9, BackgroundRgb = 0, PreserveExistingPixels = false };
        renderer.Draw(black);
        Assert.All(renderer.Pixels, b => Assert.Equal((byte)0, b));
    }

    [Fact]
    public void SoftwareAffineRasterizer_OpaqueRunsAndFlatTriangles_MatchScalarReferenceBitExactly()
    {
        var rng = new Random(0x5a17);

        // A. Translated unmodulated blit across all-opaque, all-transparent, and mixed runs.
        byte[] src = new byte[20 * 12 * 4];
        rng.NextBytes(src);
        for (int y = 0; y < 12; y++)
        for (int x = 0; x < 20; x++)
        {
            int idx = (y * 20 + x) * 4 + 3;
            src[idx] = y < 4 ? (byte)255
                     : y < 8 ? (byte)((x % 5) switch { 0 => 0, 1 => 255, 2 => 255, 3 => 128, _ => 0 })
                     : (byte)0;
        }
        byte[] expectedBlit = new byte[24 * 16 * 4];
        rng.NextBytes(expectedBlit);
        byte[] actualBlit = (byte[])expectedBlit.Clone();

        // Scalar oracle via non-integer translation fallback would differ in filter; use per-pixel BlendUnmodulated oracle.
        for (int y = 0; y < 12; y++)
        for (int x = 0; x < 20; x++)
        {
            int dx = x + 2, dy = y + 3;
            int si = (y * 20 + x) * 4, di = (dy * 24 + dx) * 4;
            int sa = src[si + 3];
            if (sa == 0) continue;
            if (sa == 255)
            {
                Buffer.BlockCopy(src, si, expectedBlit, di, 4);
            }
            else
            {
                float a = sa / 255f, inv = 1f - a;
                expectedBlit[di]     = SoftwareAffineRasterizer.Unorm(src[si] * a + expectedBlit[di] * inv);
                expectedBlit[di + 1] = SoftwareAffineRasterizer.Unorm(src[si + 1] * a + expectedBlit[di + 1] * inv);
                expectedBlit[di + 2] = SoftwareAffineRasterizer.Unorm(src[si + 2] * a + expectedBlit[di + 2] * inv);
                expectedBlit[di + 3] = SoftwareAffineRasterizer.Unorm(sa * a + expectedBlit[di + 3] * inv);
            }
        }
        SoftwareAffineRasterizer.BlitRgba(actualBlit, 24, 16, src, 20, 12, 0, 0, 20, 12,
                                          new Affine2D(1, 0, 0, 1, 2, 3), 0xffffff, 0, 1);
        Assert.Equal(expectedBlit, actualBlit);

        // B. Flat-color untextured, flat-color single-textured (white & tinted), dual-textured, and Gouraud triangles.
        byte[] tex1 = new byte[8 * 8 * 4];
        byte[] tex2 = new byte[8 * 8 * 4];
        rng.NextBytes(tex1);
        rng.NextBytes(tex2);
        FramePolygonBlend[] blends = [FramePolygonBlend.Alpha, FramePolygonBlend.Additive, FramePolygonBlend.Subtractive, FramePolygonBlend.Replace];

        foreach (FramePolygonBlend blend in blends)
        {
            FramePolygonVertex[][] cases =
            [
                // Flat untextured / textured white
                [new(2.25f, 1.5f, 0xc0ffffff, 0f, 0f), new(14.75f, 3.25f, 0xc0ffffff, 1f, 0f), new(5.5f, 13.5f, 0xc0ffffff, 0.25f, 1f)],
                // Flat tinted (CCW winding to exercise winding flip too)
                [new(1.5f, 2.5f, 0xb080c040, 0.1f, 0.2f), new(4.0f, 14.0f, 0xb080c040, 0.2f, 0.9f), new(15.0f, 5.0f, 0xb080c040, 0.9f, 0.3f)],
                // Gouraud shaded
                [new(2.0f, 1.0f, 0xffff2020, 0f, 0f), new(15.0f, 4.0f, 0x8020ff20, 1f, 0.2f), new(6.0f, 14.0f, 0xc02020ff, 0.3f, 1f)],
            ];

            foreach (FramePolygonVertex[] tri in cases)
            {
                // Untextured
                AssertTriangleMatchesReference(16, 16, tri, blend, 0.75f, null, 0, 0, null, 0, 0, rng);
                // Single-textured
                AssertTriangleMatchesReference(16, 16, tri, blend, 0.85f, tex1, 8, 8, null, 0, 0, rng);
                // Single-textured unit opacity
                AssertTriangleMatchesReference(16, 16, tri, blend, 1.0f, tex1, 8, 8, null, 0, 0, rng);
                // Dual-textured
                AssertTriangleMatchesReference(16, 16, tri, blend, 0.65f, tex1, 8, 8, tex2, 8, 8, rng);
            }
        }
    }

    // ---- 5. Batched Scene3D Lowering + LowerSnow GPU Static Texture Index + HasActiveScene3DEffects ----

    [Fact]
    public void Scene3D_BatchedLowering_EmitsSingleItemPerEffectGroup_PreservingOrderAndStaticGpuSnowIndex()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["ID0.AGF", "SNOW.AGF"]));
        long snowResId = catalog.EnumerateAssets().Single(a => a.Asset.Name == "SNOW.AGF").PackedId;
        var store = new CountingAssetStore(new Dictionary<string, byte[]>
        {
            ["SNOW.AGF"] = PngWriter.Write(Image(4, 4, (_, _) => [255, 255, 255, 255])),
        });
        var gpuIndex = new RecordingGpuTextureIndex();
        gpuIndex.MarkStaticResident((int)snowResId, -1, 4, 4);

        var graphics = new Graphics(new ResourceMap(catalog, store), new FrameClock(),
                                    new Sys4LogicalCanvas(1024, 576), gameRandom: new CrtRandom(1))
        {
            DeferDecodeOnLoad = true,
        };
        graphics.AttachGpuStaticTextureIndex(gpuIndex);

        Assert.False(graphics.HasActiveScene3DEffects);
        graphics.TakePresentationRequest();

        // Setup camera, ambient, rain (2 rings + 2 streaks), snow (3 flakes, 1 behind viewer), leaves (2 leaves).
        graphics.SetCameraLookAt((0, 2.5f, -10), (0, 2.5f, 0));
        graphics.SetAmbientLight(0xff404040);
        Assert.False(graphics.PresentationRequested); // no active effects yet

        graphics.SetRainEffect(4);
        Assert.True(graphics.HasActiveScene3DEffects);
        Assert.True(graphics.PresentationRequested);
        graphics.TakePresentationRequest();

        graphics.Scene3D.Rain!.Place(0, new Scene3DRainDrop(new Vector3(-1, 0.01f, 0), Vector3.Zero, Vector3.Zero, Vector3.Zero, 0.1f, true, 5, 20));
        graphics.Scene3D.Rain!.Place(1, new Scene3DRainDrop(new Vector3(1, 0.01f, 0), Vector3.Zero, Vector3.Zero, Vector3.Zero, 0.1f, true, 10, 20));
        graphics.Scene3D.Rain!.Place(2, new Scene3DRainDrop(new Vector3(-1, 5f, 0), Vector3.Zero, Vector3.Zero, Vector3.Zero, 1f, false, 0, 0));
        graphics.Scene3D.Rain!.Place(3, new Scene3DRainDrop(new Vector3(1, 3f, 0), Vector3.Zero, Vector3.Zero, Vector3.Zero, 1f, false, 0, 0));

        Assert.Null(graphics.LoadSurface(40, snowResId, -1));
        Assert.True(graphics.SetSnowEffect(3, 40, 1f, 0));
        graphics.Scene3D.Snow!.Place(0, new Scene3DSnowFlake(new Vector3(0, 0, 5), 0.03f));
        graphics.Scene3D.Snow!.Place(1, new Scene3DSnowFlake(new Vector3(0, 0, 15), 0.04f));
        graphics.Scene3D.Snow!.Place(2, new Scene3DSnowFlake(new Vector3(0, 0, -5), 0.05f)); // behind viewer

        XMesh leafMesh = XMeshDecoder.Decode(Encoding.ASCII.GetBytes("""
            xof 0303txt 0032
            Mesh {
             3; -0.1;-0.1;0.0;, 0.0;0.1;0.0;, 0.1;-0.1;0.0;;
             1; 3;0,1,2;;
             MeshNormals { 1; 0.0;0.0;-1.0;; 1; 3;0,0,0;; }
             MeshMaterialList { 1; 1; 0;; Material { 1.0;1.0;1.0;1.0;; 0.0; 0.0;0.0;0.0;; 0.0;0.0;0.0;; } }
            }
            """), "LEAF.X");
        graphics.Scene3D.SetMesh(0, new Scene3DMesh(1, "LEAF.X", leafMesh));
        graphics.SetLeafEffect(2, [0]);
        graphics.Scene3D.Leaf!.Place(0, new Scene3DLeaf(new Vector3(-1, 2.5f, 0), Vector3.Zero, Vector3.Zero, Vector3.Zero, 1f, 0));
        graphics.Scene3D.Leaf!.Place(1, new Scene3DLeaf(new Vector3(1, 2.5f, 0), Vector3.Zero, Vector3.Zero, Vector3.Zero, 1f, 0));
        graphics.SetEffectHandles(5, 11);

        // Mutating blend/camera while effects are active requests presentation.
        graphics.TakePresentationRequest();
        graphics.SetEffectBlendAndColor(1, 0xffffffff);
        Assert.True(graphics.PresentationRequested);

        FrameDescription frame = graphics.LowerFrame(0);

        // Exactly 4 batched items: [0]=rain rings (2*96=192 verts), [1]=rain streaks (2*6=12 verts),
        // [2]=snow (2*6=12 verts, GPU-resident static texture with Pixels==null), [3]=leaves (2*3=6 verts).
        Assert.Equal(4, frame.Items.Count);
        Assert.Equal(192, frame.Items[0].Polygon!.Vertices.Length);
        Assert.Equal(12, frame.Items[1].Polygon!.Vertices.Length);
        Assert.Equal(12, frame.Items[2].Polygon!.Vertices.Length);
        Assert.Equal(6, frame.Items[3].Polygon!.Vertices.Length);

        // Snow used the GPU static texture index without decoding SNOW.AGF onto CPU heap!
        FrameItem snowItem = frame.Items[2];
        Assert.Null(snowItem.Pixels);
        Assert.False(snowItem.Dynamic);
        Assert.Equal((int)snowResId, snowItem.AssetId);
        Assert.Equal(4, snowItem.TextureWidth);
        Assert.Equal(4, snowItem.TextureHeight);
        // Farthest flake (depth 15) comes first (vertices 0..5), nearer flake (depth 5) second (vertices 6..11).
        float farWidth = snowItem.Polygon!.Vertices[1].X - snowItem.Polygon.Vertices[0].X;
        float nearWidth = snowItem.Polygon.Vertices[7].X - snowItem.Polygon.Vertices[6].X;
        Assert.True(farWidth < nearWidth);

        // Releasing effects clears HasActiveScene3DEffects and requests presentation.
        graphics.TakePresentationRequest();
        graphics.ReleaseEffects();
        Assert.False(graphics.HasActiveScene3DEffects);
        Assert.True(graphics.PresentationRequested);
    }

    // ---- 6. CoW Ping-Pong Reuse, Dynamic Surface Release Hook, RestoreBackbufferClearPending & MocPose Dirty Skip ----

    [Fact]
    public void CopyOnWrite_PingPongReusesAlternateBufferAfterFrameClear_AndNotifiesDynamicRelease()
    {
        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(16, 16));
        var gpuIndex = new RecordingGpuTextureIndex();
        graphics.AttachGpuStaticTextureIndex(gpuIndex);

        graphics.CreateSurface(5, 8, 8);
        graphics.State.BindDraw(100, 5, 0, 0, 8, 8, 0, 0);

        // Frame 1: buffer A
        graphics.FillSurfaceRect(new SurfaceRectFill(5, 0, 0, 8, 8, 255, 0x110000));
        FrameDescription f1 = graphics.LowerFrame(0);
        byte[] bufA = Assert.Single(f1.Items).Pixels!.Pixels;
        f1.Clear(); // simulates render thread completing frame 1

        // Frame 2: buffer B (distinct from A)
        graphics.FillSurfaceRect(new SurfaceRectFill(5, 0, 0, 8, 8, 255, 0x002200));
        FrameDescription f2 = graphics.LowerFrame(16);
        byte[] bufB = Assert.Single(f2.Items).Pixels!.Pixels;
        Assert.NotSame(bufA, bufB);
        f2.Clear();

        // Frame 3: ping-pong reuses bufA without allocating a third buffer!
        graphics.FillSurfaceRect(new SurfaceRectFill(5, 0, 0, 8, 8, 255, 0x000033));
        FrameDescription f3 = graphics.LowerFrame(32);
        byte[] bufC = Assert.Single(f3.Items).Pixels!.Pixels;
        Assert.Same(bufA, bufC);
        Assert.Equal(new byte[] { 0x00, 0x00, 0x33, 255 }, bufC[..4]);
        f3.Clear();

        // ReleaseSurface notifies IGpuStaticTextureIndex.OnDynamicSurfaceReleased(5).
        graphics.ReleaseSurface(5);
        Assert.Contains(5, gpuIndex.ReleasedDynamicSlots);

        // RestoreBackbufferClearPending forces next LowerFrame to start clean.
        graphics.PresentFrame();
        _ = graphics.LowerFrame(48);
        graphics.RestoreBackbufferClearPending();
        FrameDescription cleanRetry = graphics.LowerFrame(64);
        Assert.False(cleanRetry.PreserveExistingPixels);
    }

    [Fact]
    public void MocPose_DirtyTracking_SkipsUnchangedUpdatesAndRecomputesOnParamOrPartChange()
    {
        var w = new MocTestWriter();
        MocModel model = MocReader.Read(w.File(m => m.Model(
            () => m.Array(() => m.ParamDef("PARAM_A", 0, 1, 0)),
            () => m.Array(() => m.Part("PARTS", false, true, () => m.Array(),
                () => m.Array(() => m.Mesh("M", "DST_BASE", () => m.Pivots(("PARAM_A", [0f, 1f])),
                    500, [500, 500], [1f, 1f], texture: 0, pointCount: 3, indices: [0, 1, 2],
                    points: [[0, 0, 10, 0, 0, 10], [20, 0, 30, 0, 20, 10]], uvs: [0, 0, 1, 0, 0, 1])))),
            64, 64)));
        var pose = new MocPose(model);

        pose.Update();
        Assert.Equal(0f, Assert.Single(pose.Draws).Points[0]);

        // Second Update with unchanged parameters is a no-op and preserves Draws.
        pose.Update();
        Assert.Equal(0f, Assert.Single(pose.Draws).Points[0]);

        // Mutating parameter triggers recomputation.
        pose.Parameters.Set(0, 0.5f);
        pose.Update();
        Assert.Equal(10f, Assert.Single(pose.Draws).Points[0], 5);

        // Mutating part opacity triggers recomputation.
        pose.SetPartOpacity("PARTS", 0.25f);
        pose.Update();
        Assert.Equal(0.25f, Assert.Single(pose.Draws).Opacity, 5);
        Assert.Equal(3, pose.PoseGeneration);
    }

    // ---- 7. Package D/E Native Engine Optimizations Regression Tests ----

    [Fact]
    public void UseFadeScratch_MarksRecordCreatedWithoutAllocatingScratchPixels()
    {
        var graphics = new Graphics(null, new FrameClock(), new Sys4LogicalCanvas(1024, 576));
        int allocCalls = 0;
        graphics.RawPixelAllocatorForTesting = n =>
        {
            allocCalls++;
            return new byte[n];
        };

        graphics.UseFadeScratch(Graphics.CompositeSurface);

        Assert.Equal(0, allocCalls);
        Assert.DoesNotContain(Graphics.ScratchSurface, graphics.LiveSurfaceSlots());
        graphics.State.SnapshotSurfaceRecords();
        byte[] records = graphics.State.CaptureNativeSurfaceRecords();
        Assert.Equal(-1, BitConverter.ToInt32(records, Graphics.ScratchSurface * 20));
        Assert.Equal(1, BitConverter.ToInt32(records, Graphics.ScratchSurface * 20 + 0x10));
    }

    [Fact]
    public void AcquireOrCreateWriteTarget_CopyPixelsFalse_ReusesPrivateAndCowBackBuffersCleared()
    {
        var graphics = new Graphics(null, new FrameClock(), new Sys4LogicalCanvas(16, 16));
        graphics.CreateSurface(5, 8, 8);
        graphics.State.BindDraw(100, 5, 0, 0, 8, 8, 0, 0);

        // Private buffer reused in-place and cleared when copyPixels: false.
        graphics.FillSurfaceRect(new SurfaceRectFill(5, 0, 0, 8, 8, 255, 0x112233));
        RgbaImage priv = graphics.AcquireOrCreateWriteTarget(5, 8, 8, out bool inPlace1, copyPixels: false);
        Assert.True(inPlace1);
        Assert.Equal(0, priv.Pixels[0]);
        Assert.Equal(0, priv.Pixels[3]);
        priv.Pixels[0] = 0xAA;
        priv.Pixels[3] = 0xFF;
        graphics.CommitPrivateWriteTarget(5, priv, inPlace1);

        // Expose to frame 1 -> becomes shared.
        FrameDescription f1 = graphics.LowerFrame(0);
        byte[] bufA = Assert.Single(f1.Items).Pixels!.Pixels;
        Assert.Same(priv.Pixels, bufA);
        f1.Clear();

        // Next redraw gets alternate buffer B, cleared.
        RgbaImage second = graphics.AcquireOrCreateWriteTarget(5, 8, 8, out bool inPlace2, copyPixels: false);
        Assert.False(inPlace2);
        Assert.NotSame(bufA, second.Pixels);
        Assert.Equal(0, second.Pixels[0]);
        second.Pixels[0] = 0xBB;
        second.Pixels[3] = 0xFF;
        graphics.CommitPrivateWriteTarget(5, second, inPlace2);
        FrameDescription f2 = graphics.LowerFrame(16);
        byte[] bufB = Assert.Single(f2.Items).Pixels!.Pixels;
        Assert.Same(second.Pixels, bufB);
        f2.Clear();

        // Third redraw reuses retired bufA with zero allocation and clears its stale bytes!
        RgbaImage third = graphics.AcquireOrCreateWriteTarget(5, 8, 8, out bool inPlace3, copyPixels: false);
        Assert.False(inPlace3);
        Assert.Same(bufA, third.Pixels);
        Assert.Equal(0, third.Pixels[0]);
        Assert.Equal(0, third.Pixels[3]);
    }

    [Fact]
    public void Live2DModelCache_EnforcesEstimatedByteBudgetInsteadOfFlatCount()
    {
        var w = new MocTestWriter();
        byte[] mocBytes = w.File(m => m.Model(
            () => m.Array(() => m.ParamDef("PARAM_A", 0, 1, 0)),
            () => m.Array(() => m.Part("PARTS", false, true, () => m.Array(), () => m.Array(
                () => m.Mesh("M", "DST_BASE", () => m.Pivots(("PARAM_A", [0f, 1f])),
                             500, [500, 500], [1f, 1f], texture: 0, pointCount: 3, indices: [0, 1, 2],
                             points: [[0, 0, 10, 0, 0, 10], [5, 0, 15, 0, 5, 10]], uvs: [0, 0, 1, 0, 0, 1])))),
            64, 64));

        Sys4AssetCatalog catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["A.MOC", "B.MOC"], "S4IC460 ", "L2dBudget"));
        var store = new CountingAssetStore(new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["A.MOC"] = mocBytes,
            ["B.MOC"] = mocBytes,
        });
        var graphics = new Graphics(new ResourceMap(catalog, store), new FrameClock(), new Sys4LogicalCanvas(64, 64));
        long idA = catalog.ResolveName("A.MOC")!.PackedId;
        long idB = catalog.ResolveName("B.MOC")!.PackedId;

        MocModel parsed = MocReader.Read(mocBytes);
        long modelBytes = Graphics.EstimateMocModelBytes(parsed);
        Assert.True(modelBytes >= 1024);

        // Set budget large enough for 1 model but smaller than 2 models.
        graphics.SetLive2DModelCacheBudget(modelBytes + 128);
        Assert.True(graphics.LoadLive2DModel(0, idA, out _));
        Assert.Equal(1, graphics.Live2DModelCacheCount);
        Assert.Equal(modelBytes, graphics.Live2DModelCacheBytes);

        // Loading B must evict A under byte budget!
        Assert.True(graphics.LoadLive2DModel(1, idB, out _));
        Assert.Equal(1, graphics.Live2DModelCacheCount);
        Assert.Equal(modelBytes, graphics.Live2DModelCacheBytes);
    }

    [Fact]
    public void ConsumePresentationReasons_FastPathTracksContinuousOneShotAndSrcAnimAcrossLifecycle()
    {
        var gfx = new GfxState();
        gfx.SetSurface(1, 0x100, -1);
        for (long h = 1; h <= 200; h++)
            gfx.BindDraw(h, 1, 0, 0, 16, 16, 0, 0);

        // Initial mutation consumed; steady-state idle has zero animated objects -> None.
        Assert.Equal(GfxPresentationReason.RetainedMutation, gfx.ConsumePresentationReasons(0));
        Assert.Equal(GfxPresentationReason.None, gfx.ConsumePresentationReasons(16));

        // Arm one-shot translation on handle 50 -> ContinuousChannel until completed.
        gfx.SetTranslationChannel(50, 0, 100, (10, 0, 0));
        GfxPresentationReason r1 = gfx.ConsumePresentationReasons(100);
        Assert.True((r1 & GfxPresentationReason.RetainedMutation) != 0);
        Assert.True((r1 & GfxPresentationReason.ContinuousChannel) != 0);
        Assert.Equal(GfxPresentationReason.ContinuousChannel, gfx.ConsumePresentationReasons(150));

        // Snapshot at 100 seeds start=100; snapshot at 250 finishes the one-shot channel.
        _ = gfx.SnapshotVisibleObjects(100);
        _ = gfx.SnapshotVisibleObjects(250);
        Assert.Equal(GfxPresentationReason.None, gfx.ConsumePresentationReasons(266));

        // Arm discrete SrcAnim on handle 75 (period 50ms, 4 frames) -> DiscreteSourceCell only on cell boundary.
        gfx.SetSrcRect(75, frameCount: 4, columns: 4, period: 50);
        GfxPresentationReason r2 = gfx.ConsumePresentationReasons(300);
        Assert.True((r2 & GfxPresentationReason.RetainedMutation) != 0);
        Assert.Equal(GfxPresentationReason.None, gfx.ConsumePresentationReasons(320));
        Assert.Equal(GfxPresentationReason.DiscreteSourceCell, gfx.ConsumePresentationReasons(360));

        // Clearing cyclic animation returns steady-state to None.
        gfx.ResetCyclicAnimationChannels(75);
        _ = gfx.ConsumePresentationReasons(370);
        Assert.Equal(GfxPresentationReason.None, gfx.ConsumePresentationReasons(500));
    }

    [Fact]
    public void PngDecoder_MultiIdatAndSingleIdatWithAllRowFiltersDecodeIdentically()
    {
        byte[][] rows = new byte[8][];
        for (int y = 0; y < 8; y++)
        {
            rows[y] = new byte[12 * 4];
            for (int x = 0; x < 12; x++)
            {
                rows[y][x * 4] = (byte)((x * 19 + y * 7) & 0xff);
                rows[y][x * 4 + 1] = (byte)((x * 3 + y * 29) & 0xff);
                rows[y][x * 4 + 2] = (byte)((x * 11 ^ y * 13) & 0xff);
                rows[y][x * 4 + 3] = (byte)(128 + ((x + y) & 0x7f));
            }
        }
        byte[] raw = FilterRows(rows, 4, filter: 4);
        byte[] singleIdatPng = BuildPng(12, 8, 8, 6, raw);
        RgbaImage decodedSingle = PngDecoder.Decode(singleIdatPng, "single.png");

        // Build equivalent PNG split across 5 tiny IDAT chunks to exercise the pre-sized multi-IDAT path.
        using var multiMs = new MemoryStream();
        multiMs.Write(PngDecoder.Signature);
        void WriteChunk(string type, ReadOnlySpan<byte> data)
        {
            Span<byte> word = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
            multiMs.Write(word);
            byte[] body = new byte[4 + data.Length];
            for (int i = 0; i < 4; i++) body[i] = (byte)type[i];
            data.CopyTo(body.AsSpan(4));
            multiMs.Write(body);
            uint crc = 0xffffffffu;
            foreach (byte b in body)
            {
                crc ^= b;
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xedb88320u ^ (crc >> 1) : crc >> 1;
            }
            BinaryPrimitives.WriteUInt32BigEndian(word, crc ^ 0xffffffffu);
            multiMs.Write(word);
        }
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, 12);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), 8);
        ihdr[8] = 8;
        ihdr[9] = 6;
        WriteChunk("IHDR", ihdr);
        byte[] compressed;
        using (var zOut = new MemoryStream())
        {
            using (var zlib = new ZLibStream(zOut, CompressionLevel.Fastest, leaveOpen: true))
                zlib.Write(raw);
            compressed = zOut.ToArray();
        }
        int step = Math.Max(1, compressed.Length / 5);
        for (int off = 0; off < compressed.Length; off += step)
            WriteChunk("IDAT", compressed.AsSpan(off, Math.Min(step, compressed.Length - off)));
        WriteChunk("IEND", []);

        RgbaImage decodedMulti = PngDecoder.Decode(multiMs.ToArray(), "multi.png");
        Assert.Equal(decodedSingle.Width, decodedMulti.Width);
        Assert.Equal(decodedSingle.Height, decodedMulti.Height);
        Assert.Equal(decodedSingle.Pixels, decodedMulti.Pixels);
    }

    // ---- helpers ----

    private sealed class RecordingGpuTextureIndex : IGpuStaticTextureIndex
    {
        private readonly Dictionary<(int, long), (int, int)> _resident = new();
        public List<int> ReleasedDynamicSlots { get; } = new();

        public void MarkStaticResident(int assetId, long colorKey, int width, int height)
            => _resident[(assetId, colorKey)] = (width, height);

        public bool TryGetResidentStaticTexture(int assetId, long colorKey, out int width, out int height)
        {
            if (_resident.TryGetValue((assetId, colorKey), out var dims))
            {
                (width, height) = dims;
                return true;
            }
            width = height = 0;
            return false;
        }

        public void InvalidateStaticTextures() => _resident.Clear();
        public void OnDynamicSurfaceReleased(int slot) => ReleasedDynamicSlots.Add(slot);
    }

    private static void AssertTriangleMatchesReference(
        int dstW, int dstH, FramePolygonVertex[] tri, FramePolygonBlend blend, float alphaScale,
        byte[]? first, int firstW, int firstH, byte[]? second, int secondW, int secondH, Random rng)
    {
        byte[] expected = new byte[dstW * dstH * 4];
        rng.NextBytes(expected);
        byte[] actual = (byte[])expected.Clone();

        ReferenceDrawTriangle(expected, dstW, dstH, tri[0], tri[1], tri[2], blend, alphaScale,
                              first, firstW, firstH, second, secondW, secondH);
        SoftwareAffineRasterizer.DrawPolygonRgba(actual, dstW, dstH, tri, blend, alphaScale,
                                                 first, firstW, firstH, second, secondW, secondH);
        Assert.Equal(expected, actual);
    }

    private static void ReferenceDrawTriangle(
        byte[] dst, int dstW, int dstH, FramePolygonVertex a, FramePolygonVertex b, FramePolygonVertex c,
        FramePolygonBlend blend, float alphaScale,
        byte[]? first, int firstW, int firstH, byte[]? second, int secondW, int secondH)
    {
        static long Snap(float coord) => (long)Math.Clamp(Math.Round((double)coord * 256.0), -(double)(1L << 30), 1L << 30);
        static bool TopLeft(long dx, long dy) => dy < 0 || (dy == 0 && dx > 0);
        static float Chan(uint ca, uint cb, uint cc, int shift, double wa, double wb, double wc)
        {
            double val = ((ca >> shift) & 0xff) * wa + ((cb >> shift) & 0xff) * wb + ((cc >> shift) & 0xff) * wc;
            return val <= 0 ? 0 : val >= 255 ? 255 : (float)val;
        }
        static void Sample(byte[] tex, int w, int h, double u, double v, out int r, out int g, out int b2, out int a2)
        {
            static void Tap(double pos, int size, out int f, out int s, out int wt)
            {
                double centred = pos - 0.5;
                double fl = Math.Floor(centred);
                int idx = (int)fl;
                wt = (int)Math.Round((centred - fl) * 256);
                int last = size - 1;
                f = idx < 0 ? 0 : idx > last ? last : idx;
                int nx = idx + 1;
                s = nx < 0 ? 0 : nx > last ? last : nx;
            }
            Tap(u * w, w, out int xa, out int xb, out int wx);
            Tap(v * h, h, out int ya, out int yb, out int wy);
            int i00 = (ya * w + xa) * 4, i10 = (ya * w + xb) * 4;
            int i01 = (yb * w + xa) * 4, i11 = (yb * w + xb) * 4;
            int ux = 256 - wx, uy = 256 - wy;
            int w00 = ux * uy, w10 = wx * uy, w01 = ux * wy, w11 = wx * wy;
            r  = (tex[i00] * w00 + tex[i10] * w10 + tex[i01] * w01 + tex[i11] * w11 + 32768) >> 16;
            g  = (tex[i00 + 1] * w00 + tex[i10 + 1] * w10 + tex[i01 + 1] * w01 + tex[i11 + 1] * w11 + 32768) >> 16;
            b2 = (tex[i00 + 2] * w00 + tex[i10 + 2] * w10 + tex[i01 + 2] * w01 + tex[i11 + 2] * w11 + 32768) >> 16;
            a2 = (tex[i00 + 3] * w00 + tex[i10 + 3] * w10 + tex[i01 + 3] * w01 + tex[i11 + 3] * w11 + 32768) >> 16;
        }

        long ax = Snap(a.X), ay = Snap(a.Y), bx = Snap(b.X), by = Snap(b.Y), cx = Snap(c.X), cy = Snap(c.Y);
        long area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
        if (area == 0) return;
        if (area < 0) { (b, c) = (c, b); (bx, cx) = (cx, bx); (by, cy) = (cy, by); area = -area; }
        int x0 = (int)Math.Max(0, Math.Min(ax, Math.Min(bx, cx)) >> 8);
        int y0 = (int)Math.Max(0, Math.Min(ay, Math.Min(by, cy)) >> 8);
        int x1 = (int)Math.Min(dstW - 1L, Math.Max(ax, Math.Max(bx, cx)) >> 8);
        int y1 = (int)Math.Min(dstH - 1L, Math.Max(ay, Math.Max(by, cy)) >> 8);
        long biasAb = TopLeft(bx - ax, by - ay) ? 0 : -1;
        long biasBc = TopLeft(cx - bx, cy - by) ? 0 : -1;
        long biasCa = TopLeft(ax - cx, ay - cy) ? 0 : -1;
        double invArea = 1.0 / area;

        for (int y = y0; y <= y1; y++)
        {
            long py = ((long)y << 8) + 128;
            for (int x = x0; x <= x1; x++)
            {
                long px = ((long)x << 8) + 128;
                long ab = (bx - ax) * (py - ay) - (by - ay) * (px - ax);
                long bc = (cx - bx) * (py - by) - (cy - by) * (px - bx);
                long ca2 = (ax - cx) * (py - cy) - (ay - cy) * (px - cx);
                if (ab + biasAb < 0 || bc + biasBc < 0 || ca2 + biasCa < 0) continue;

                double wa = bc * invArea, wb = ca2 * invArea, wc = ab * invArea;
                float alpha = Chan(a.Argb, b.Argb, c.Argb, 24, wa, wb, wc);
                float red = Chan(a.Argb, b.Argb, c.Argb, 16, wa, wb, wc);
                float green = Chan(a.Argb, b.Argb, c.Argb, 8, wa, wb, wc);
                float blue = Chan(a.Argb, b.Argb, c.Argb, 0, wa, wb, wc);
                if (first != null)
                {
                    double u = a.U * wa + b.U * wb + c.U * wc, v = a.V * wa + b.V * wb + c.V * wc;
                    Sample(first, firstW, firstH, u, v, out int r0, out int g0, out int b0, out int a0);
                    float tr = r0, tg = g0, tb = b0, ta = a0;
                    if (second != null)
                    {
                        Sample(second, secondW, secondH, u, v, out int sr, out int sg, out int sb, out int sa);
                        float over = sa / 255f, under = 1 - over;
                        tr = sr * over + tr * under; tg = sg * over + tg * under;
                        tb = sb * over + tb * under; ta = sa * over + ta * under;
                    }
                    red = tr * red / 255f; green = tg * green / 255f;
                    blue = tb * blue / 255f; alpha = ta * alpha / 255f;
                }
                int fr = SoftwareAffineRasterizer.FragmentUnorm(red);
                int fg = SoftwareAffineRasterizer.FragmentUnorm(green);
                int fb = SoftwareAffineRasterizer.FragmentUnorm(blue);
                int fa = SoftwareAffineRasterizer.FragmentUnorm(alpha * alphaScale);
                int di = (y * dstW + x) * 4;
                if (blend == FramePolygonBlend.Replace)
                {
                    dst[di] = (byte)fr; dst[di + 1] = (byte)fg; dst[di + 2] = (byte)fb; dst[di + 3] = (byte)fa;
                }
                else if (fa != 0)
                {
                    float af = fa / 255f;
                    if (blend == FramePolygonBlend.Additive)
                    {
                        dst[di] = SoftwareAffineRasterizer.Unorm(dst[di] + fr * af);
                        dst[di + 1] = SoftwareAffineRasterizer.Unorm(dst[di + 1] + fg * af);
                        dst[di + 2] = SoftwareAffineRasterizer.Unorm(dst[di + 2] + fb * af);
                        dst[di + 3] = SoftwareAffineRasterizer.Unorm(dst[di + 3] + fa * af);
                    }
                    else if (blend == FramePolygonBlend.Subtractive)
                    {
                        dst[di] = SoftwareAffineRasterizer.Unorm(dst[di] - fr * af);
                        dst[di + 1] = SoftwareAffineRasterizer.Unorm(dst[di + 1] - fg * af);
                        dst[di + 2] = SoftwareAffineRasterizer.Unorm(dst[di + 2] - fb * af);
                        dst[di + 3] = SoftwareAffineRasterizer.Unorm(dst[di + 3] - fa * af);
                    }
                    else
                    {
                        float inv = 1 - af;
                        dst[di] = SoftwareAffineRasterizer.Unorm(fr * af + dst[di] * inv);
                        dst[di + 1] = SoftwareAffineRasterizer.Unorm(fg * af + dst[di + 1] * inv);
                        dst[di + 2] = SoftwareAffineRasterizer.Unorm(fb * af + dst[di + 2] * inv);
                        dst[di + 3] = SoftwareAffineRasterizer.Unorm(fa * af + dst[di + 3] * inv);
                    }
                }
            }
        }
    }

    private static byte[] FilterRows(IReadOnlyList<byte[]> rows, int bpp, int filter)
    {
        using var output = new MemoryStream();
        byte[] previous = new byte[rows[0].Length];
        foreach (byte[] row in rows)
        {
            output.WriteByte((byte)filter);
            for (int i = 0; i < row.Length; i++)
            {
                int a = i >= bpp ? row[i - bpp] : 0, b = previous[i], c = i >= bpp ? previous[i - bpp] : 0;
                int predictor = filter switch
                {
                    1 => a,
                    2 => b,
                    3 => (a + b) >> 1,
                    4 => Paeth(a, b, c),
                    _ => 0,
                };
                output.WriteByte((byte)(row[i] - predictor));
            }
            previous = row;
        }
        return output.ToArray();

        static int Paeth(int a, int b, int c)
        {
            int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }
    }

    private static byte[] BuildPng(int width, int height, int depth, int colour, byte[] scanlines,
                                   params (string Type, byte[] Data)[] before)
    {
        using var output = new MemoryStream();
        output.Write(PngDecoder.Signature);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = (byte)depth;
        header[9] = (byte)colour;
        WriteChunk(output, "IHDR", header);
        foreach (var (type, data) in before) WriteChunk(output, type, data);
        using (var raw = new MemoryStream())
        {
            using (var zlib = new ZLibStream(raw, CompressionLevel.Fastest, leaveOpen: true)) zlib.Write(scanlines);
            WriteChunk(output, "IDAT", raw.ToArray());
        }
        WriteChunk(output, "IEND", []);
        return output.ToArray();

        static void WriteChunk(Stream output, string type, byte[] data)
        {
            var word = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
            output.Write(word);
            byte[] body = [.. type.Select(ch => (byte)ch), .. data];
            output.Write(body);
            uint crc = 0xffffffffu;
            foreach (byte b in body)
            {
                crc ^= b;
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xedb88320u ^ (crc >> 1) : crc >> 1;
            }
            BinaryPrimitives.WriteUInt32BigEndian(word, crc ^ 0xffffffffu);
            output.Write(word);
        }
    }

    private sealed class CountingAssetStore(Dictionary<string, byte[]> files) : IAssetStore
    {
        private readonly Dictionary<string, int> _reads = new(StringComparer.OrdinalIgnoreCase);

        public int ReadCount(string name) => _reads.GetValueOrDefault(name);

        public Stream Open(AssetEntry entry) => new MemoryStream(files[entry.Name], writable: false);

        public byte[] ReadAll(AssetEntry entry)
        {
            _reads[entry.Name] = _reads.GetValueOrDefault(entry.Name) + 1;
            return (byte[])files[entry.Name].Clone();
        }

        public (byte[] Bytes, bool Png) ReadImage(AssetEntry entry) => (ReadAll(entry), true);
    }
}
