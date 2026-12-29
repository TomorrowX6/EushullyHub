using System.Buffers.Binary;
using System.Numerics;
using Ome.Engine.Devices;
using Ome.Engine.Hosting;
using Ome.Engine.Moc;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Sys4;
using Xunit;
using static GraphicsTestSupport;

namespace Ome.Engine.Tests;

public sealed class GraphicsPerformanceTests
{
    // ---- 1. Copy-on-Write Surfaces ----

    [Fact]
    public void CopyOnWrite_MultipleMutationsBeforeLowerFrame_ReusePrivateBufferAndCloneOnceAfterPublish()
    {
        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(32, 32));
        graphics.CreateSurface(5, 16, 16);
        graphics.State.BindDraw(100, 5, 0, 0, 16, 16, 0, 0);

        Assert.True(graphics.IsSurfacePrivate(5));
        long v0 = graphics.SurfaceVersion;

        byte[]? buf1 = null, buf2 = null, buf3 = null;
        Assert.True(graphics.MutateSurface(5, img =>
        {
            buf1 = img.Pixels;
            return RgbaSurfaceOps.FillRect(img, 0, 0, 8, 8, 255, 0xff0000);
        }));
        graphics.FillSurfaceRect(new SurfaceRectFill(5, 8, 0, 8, 8, 255, 0x00ff00));
        Assert.True(graphics.MutateSurface(5, img =>
        {
            buf2 = img.Pixels;
            return RgbaSurfaceOps.FillRect(img, 0, 8, 8, 8, 255, 0x0000ff);
        }));
        graphics.DirectAlphaBlendSurfaceRect(5, 5, 5, 0, 0, 8, 8, 0, 0, 128);
        Assert.True(graphics.MutateSurface(5, img =>
        {
            buf3 = img.Pixels;
            return RgbaSurfaceOps.FillRect(img, 8, 8, 8, 8, 255, 0xffffff);
        }));

        // All draws before LowerFrame reused the exact same private buffer with zero clones.
        Assert.NotNull(buf1);
        Assert.Same(buf1, buf2);
        Assert.Same(buf1, buf3);
        Assert.True(graphics.IsSurfacePrivate(5));
        Assert.True(graphics.SurfaceVersion >= v0 + 5);

        // LowerFrame exposes the snapshot and marks slot 5 shared.
        FrameDescription frame1 = graphics.LowerFrame(clock.NowMs);
        Assert.False(graphics.IsSurfacePrivate(5));
        RgbaImage frame1Img = Assert.Single(frame1.Items).Pixels!;
        Assert.Same(buf1, frame1Img.Pixels);
        byte[] frame1SnapshotCopy = (byte[])frame1Img.Pixels.Clone();

        // Lowering again without mutations keeps the identical array reference (zero GPU re-upload).
        FrameDescription frame1Repeat = graphics.LowerFrame(clock.NowMs);
        Assert.Same(frame1Img.Pixels, Assert.Single(frame1Repeat.Items).Pixels!.Pixels);

        // Next frame's mutations: first write clones once; subsequent writes reuse the new buffer in place.
        byte[]? frame2Buf1 = null, frame2Buf2 = null;
        Assert.True(graphics.MutateSurface(5, img =>
        {
            frame2Buf1 = img.Pixels;
            return RgbaSurfaceOps.FillRect(img, 0, 0, 16, 16, 255, 0x112233);
        }));
        Assert.True(graphics.MutateSurface(5, img =>
        {
            frame2Buf2 = img.Pixels;
            return RgbaSurfaceOps.FillRect(img, 0, 0, 4, 4, 255, 0x445566);
        }));

        Assert.NotNull(frame2Buf1);
        Assert.NotSame(frame1Img.Pixels, frame2Buf1);
        Assert.Same(frame2Buf1, frame2Buf2);
        Assert.True(graphics.IsSurfacePrivate(5));

        // Frame 1's published pixels were never mutated.
        Assert.Equal(frame1SnapshotCopy, frame1Img.Pixels);

        // Frame 2 publishes the distinct new buffer reference (GPU texture cache sees the change by identity).
        FrameDescription frame2 = graphics.LowerFrame(clock.NowMs);
        RgbaImage frame2Img = Assert.Single(frame2.Items).Pixels!;
        Assert.Same(frame2Buf1, frame2Img.Pixels);
        Assert.NotSame(frame1Img.Pixels, frame2Img.Pixels);
        Assert.Equal(new byte[] { 0x44, 0x55, 0x66, 255 }, frame2Img.Pixels[..4]);
    }

    [Fact]
    public void CopyOnWrite_PublicSurfacePixels_PreservesCallerSnapshotImmutability()
    {
        var graphics = new Graphics(null, new FrameClock(), new Sys4LogicalCanvas(16, 16));
        graphics.CreateSurface(2, 4, 4);
        graphics.FillSurfaceRect(new SurfaceRectFill(2, 0, 0, 4, 4, 255, 0xaa0000));

        // SurfacePixels hands out the buffer and marks it shared.
        RgbaImage snapshot = graphics.SurfacePixels(2)!;
        Assert.False(graphics.IsSurfacePrivate(2));
        Assert.Equal(new byte[] { 0xaa, 0x00, 0x00, 255 }, snapshot.Pixels[..4]);

        // Subsequent mutation clones once, leaving the earlier snapshot intact.
        graphics.FillSurfaceRect(new SurfaceRectFill(2, 0, 0, 4, 4, 255, 0x00bb00));
        Assert.Equal(new byte[] { 0xaa, 0x00, 0x00, 255 }, snapshot.Pixels[..4]);
        RgbaImage updated = graphics.SurfacePixels(2)!;
        Assert.NotSame(snapshot.Pixels, updated.Pixels);
        Assert.Equal(new byte[] { 0x00, 0xbb, 0x00, 255 }, updated.Pixels[..4]);
    }

    [Fact]
    public void CopyOnWrite_MutatingResourceBackedSurface_NeverMutatesDecodedImageCache()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["ID0.AGF", "BG001.AGF"]));
        long bgId = catalog.EnumerateAssets().Single(a => a.Asset.Name == "BG001.AGF").PackedId;
        var store = new CountingAssetStore(new Dictionary<string, byte[]>
        {
            ["BG001.AGF"] = PngWriter.Write(Image(4, 4, (_, _) => [10, 20, 30, 255])),
        });
        var graphics = new Graphics(new ResourceMap(catalog, store), new FrameClock(), new Sys4LogicalCanvas(16, 16));

        Assert.Null(graphics.LoadSurface(10, bgId, -1));
        Assert.Null(graphics.LoadSurface(11, bgId, -1));

        // Mutate slot 10 twice (first clones out of the decoded cache, second mutates private buffer in place).
        graphics.FillSurfaceRect(new SurfaceRectFill(10, 0, 0, 4, 4, 255, 0xff0000));
        graphics.FillSurfaceRect(new SurfaceRectFill(10, 0, 0, 2, 2, 255, 0x00ff00));

        Assert.Equal(new byte[] { 0, 255, 0, 255 }, graphics.SurfacePixels(10)!.Pixels[..4]);
        // Slot 11 and the decoded catalog cache remain untouched.
        Assert.Equal(new byte[] { 10, 20, 30, 255 }, graphics.SurfacePixels(11)!.Pixels[..4]);
        Assert.Equal(1, store.ReadCount("BG001.AGF"));
    }

    [Fact]
    public void CopyOnWrite_SelfScaledCopyAndSelfAlphaBlend_ProduceExactPixels()
    {
        var graphics = new Graphics(null, new FrameClock(), new Sys4LogicalCanvas(8, 8));
        graphics.CreateSurface(4, 4, 4);
        graphics.FillSurfaceRect(new SurfaceRectFill(4, 0, 0, 2, 2, 255, 0xff0000));
        graphics.FillSurfaceRect(new SurfaceRectFill(4, 2, 0, 2, 2, 255, 0x0000ff));

        // Self-scaled copy on a private buffer (4x2 -> 2x2 at y=2) must not corrupt source while sampling.
        Assert.True(graphics.IsSurfacePrivate(4));
        graphics.CopySurfaceRect(new SurfaceRectCopy(4, 4, 0, 0, 4, 2, 0, 2, 2, 2));
        RgbaImage scaled = graphics.CaptureSurfacePixels(4)!;
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, scaled.Pixels.AsSpan((2 * 4 + 0) * 4, 4).ToArray());
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, scaled.Pixels.AsSpan((2 * 4 + 1) * 4, 4).ToArray());

        // Self-source offset alpha blend on private buffer.
        graphics.DirectAlphaBlendSurfaceRect(4, 4, 4, 0, 0, 2, 2, 1, 0, 255);
        RgbaImage blended = graphics.CaptureSurfacePixels(4)!;
        // (1,0) and (2,0) both took source (0,0) and (1,0), which were solid red before the blend.
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, blended.Pixels.AsSpan((0 * 4 + 1) * 4, 4).ToArray());
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, blended.Pixels.AsSpan((0 * 4 + 2) * 4, 4).ToArray());
    }

    [Fact]
    public void SurfaceSlotNames_AreCachedAcrossResolveCalls()
    {
        var graphics = new Graphics(null, new FrameClock(), new Sys4LogicalCanvas(16, 16));
        graphics.CreateSurface(7, 4, 4);

        SurfaceTexture first = graphics.ResolveSurfaceTexture(7, 0)!.Value;
        SurfaceTexture second = graphics.ResolveSurfaceTexture(7, 0)!.Value;

        Assert.Equal("<surface:7>", first.Name);
        Assert.Same(first.Name, second.Name);
    }

    // ---- 2. Color-Key & Decoded ACI Alpha Mask Caching ----

    [Fact]
    public void ColorKeyCache_ReusesPreparedImageAndEnforcesBudget()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["ID0.AGF", "A.AGF", "B.AGF", "C.AGF"]));
        Dictionary<string, long> ids = catalog.EnumerateAssets()
            .ToDictionary(a => a.Asset.Name, a => (long)a.PackedId);
        // Each 4x4 RGBA image is 64 bytes; top-left pixel matches key 0x00ff00, rest are opaque red.
        byte[] MakeKeyedPng(byte r) => PngWriter.Write(Image(4, 4, (x, y) =>
            x == 0 && y == 0 ? [0, 255, 0, 255] : [r, 10, 20, 255]));
        var store = new CountingAssetStore(new Dictionary<string, byte[]>
        {
            ["A.AGF"] = MakeKeyedPng(100),
            ["B.AGF"] = MakeKeyedPng(150),
            ["C.AGF"] = MakeKeyedPng(200),
        });
        var graphics = new Graphics(new ResourceMap(catalog, store), new FrameClock(), new Sys4LogicalCanvas(16, 16));
        graphics.SetAuxiliaryCacheBudgets(colorKeyedBudgetBytes: 128, aciMaskBudgetBytes: 128);

        Assert.Null(graphics.LoadSurface(1, ids["A.AGF"], 0x00ff00));
        Assert.Null(graphics.LoadSurface(2, ids["B.AGF"], 0x00ff00));
        Assert.Null(graphics.LoadSurface(3, ids["C.AGF"], 0x00ff00));

        RgbaImage a1 = graphics.SurfacePixels(1)!;
        RgbaImage a2 = graphics.SurfacePixels(1)!;
        Assert.Same(a1, a2);
        Assert.Equal(0, a1.Pixels[3]);       // colour-keyed pixel transparent
        Assert.Equal(255, a1.Pixels[7]);     // non-keyed pixel stays opaque
        Assert.Equal(64, graphics.ColorKeyedImageBytes);
        Assert.Equal(1, graphics.ColorKeyedImageCount);

        // Load B (fills 128-byte budget), touch A so B becomes LRU, then load C -> B is evicted.
        RgbaImage b1 = graphics.SurfacePixels(2)!;
        Assert.Same(a1, graphics.SurfacePixels(1)!);
        _ = graphics.SurfacePixels(3)!;
        Assert.Equal(128, graphics.ColorKeyedImageBytes);
        Assert.Equal(2, graphics.ColorKeyedImageCount);
        Assert.Same(a1, graphics.SurfacePixels(1)!);
        RgbaImage b2 = graphics.SurfacePixels(2)!;
        Assert.NotSame(b1, b2);

        graphics.ForgetDecodedImages();
        Assert.Equal(0, graphics.ColorKeyedImageBytes);
        Assert.Equal(0, graphics.ColorKeyedImageCount);
    }

    [Fact]
    public void AciAlphaMaskCache_AvoidsRedundantDiskReadsAndEvictsLru()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["ID0.AGF", "M1.ACI", "M2.ACI", "M3.ACI"]));
        Dictionary<string, long> ids = catalog.EnumerateAssets()
            .ToDictionary(a => a.Asset.Name, a => (long)a.PackedId);
        // Each 4x4 ACI mask has a 16-byte alpha payload.
        var store = new CountingAssetStore(new Dictionary<string, byte[]>
        {
            ["M1.ACI"] = BuildUncompressedAci(4, 4, alpha: 128),
            ["M2.ACI"] = BuildUncompressedAci(4, 4, alpha: 255),
            ["M3.ACI"] = BuildUncompressedAci(4, 4, alpha: 64),
        });
        var graphics = new Graphics(new ResourceMap(catalog, store), new FrameClock(), new Sys4LogicalCanvas(16, 16));
        graphics.SetAuxiliaryCacheBudgets(colorKeyedBudgetBytes: 1024, aciMaskBudgetBytes: 32);

        graphics.CreateSurface(1, 4, 4);
        graphics.FillSurfaceRect(new SurfaceRectFill(1, 0, 0, 4, 4, 255, 0xff0000)); // red source
        graphics.CreateSurface(2, 4, 4);
        graphics.FillSurfaceRect(new SurfaceRectFill(2, 0, 0, 4, 4, 255, 0x0000ff)); // blue bg
        graphics.CreateSurface(3, 4, 4);

        // Five repeated masked blits with M1 only read and decode M1.ACI once.
        for (int i = 0; i < 5; i++)
            graphics.DirectMaskedBlendSurfaceRect(ids["M1.ACI"], 1, 2, 3, 0, 0, 4, 4, 0, 0);

        Assert.Equal(1, store.ReadCount("M1.ACI"));
        Assert.Equal(16, graphics.DecodedAlphaMaskBytes);
        Assert.Equal(1, graphics.DecodedAlphaMaskCount);
        RgbaImage dst = graphics.CaptureSurfacePixels(3)!;
        Assert.Equal((byte)((255 * 128 + 127) / 255), dst.Pixels[0]);
        Assert.Equal((byte)((255 * 127 + 127) / 255), dst.Pixels[2]);

        // Load M2 (fills 32B budget), re-touch M1 so M2 is LRU, then load M3 -> M2 evicted, M1 stays cached.
        graphics.DirectMaskedBlendSurfaceRect(ids["M2.ACI"], 1, 2, 3, 0, 0, 4, 4, 0, 0);
        graphics.DirectMaskedBlendSurfaceRect(ids["M1.ACI"], 1, 2, 3, 0, 0, 4, 4, 0, 0);
        graphics.DirectMaskedBlendSurfaceRect(ids["M3.ACI"], 1, 2, 3, 0, 0, 4, 4, 0, 0);

        Assert.Equal(32, graphics.DecodedAlphaMaskBytes);
        Assert.Equal(2, graphics.DecodedAlphaMaskCount);
        Assert.Equal(1, store.ReadCount("M1.ACI"));
        Assert.Equal(1, store.ReadCount("M2.ACI"));
        Assert.Equal(1, store.ReadCount("M3.ACI"));

        // M1 is still a cache hit; M2 was evicted so it reads again.
        graphics.DirectMaskedBlendSurfaceRect(ids["M1.ACI"], 1, 2, 3, 0, 0, 4, 4, 0, 0);
        graphics.DirectMaskedBlendSurfaceRect(ids["M2.ACI"], 1, 2, 3, 0, 0, 4, 4, 0, 0);
        Assert.Equal(1, store.ReadCount("M1.ACI"));
        Assert.Equal(2, store.ReadCount("M2.ACI"));
    }

    // ---- 3. ByteBudgetCache O(1) Intrusive LRU ----

    [Fact]
    public void ByteBudgetCache_IntrusiveLruMaintainsExactEvictionOrderAndScale()
    {
        var dropped = new List<int>();
        var cache = new ByteBudgetCache<int, int>(100, (k, _) => dropped.Add(k));

        // Insert 1..5 (25 bytes each = 125 bytes), touch 1 and 3, update 2 -> LRU order: 4, 5, 1, 3, 2.
        for (int k = 1; k <= 5; k++) cache.Set(k, k * 10, 25);
        Assert.True(cache.TryGet(1, out _));
        Assert.True(cache.TryGet(3, out _));
        cache.Set(2, 200, 30); // total 130 bytes

        cache.Trim();
        // Dropping 4 (25) leaves 105 > 100; dropping 5 (25) leaves 80 <= 100.
        Assert.Equal([4, 5], dropped);
        Assert.Equal(80, cache.Bytes);
        Assert.Equal(3, cache.Count);
        Assert.Equal(2, cache.Trimmed);

        // Stress O(1) behavior over 4000 entries and repeated touch/trim cycles.
        var stress = new ByteBudgetCache<int, int>(budgetBytes: 1000);
        for (int i = 0; i < 4000; i++)
        {
            stress.Set(i, i, 10);
            if (i >= 50) stress.TryGet(i - 50, out _);
            stress.Trim();
            Assert.True(stress.Bytes <= 1000);
        }
        Assert.Equal(100, stress.Count);
        Assert.Equal(1000, stress.Bytes);
    }

    // ---- 4. GfxState.EraseRange Batched Binary Search ----

    [Fact]
    public void EraseRange_BatchedRemovalMatchesExactSemanticsOnSparseDenseAndBoundaryRanges()
    {
        var gfx = new GfxState();
        long[] handles = [-50, -10, 0, 1, 2, 3, 4, 5, 100, 105, 500, 501, 502, 10_000, long.MaxValue - 1, long.MaxValue];
        foreach (long h in handles)
            gfx.BindDraw(h, 1, 0, 0, 4, 4, 0, 0);

        // Also populate polygons, models, and Live2D records on overlapping handles.
        GfxState.PolygonVertex[] tri =
        [
            new(0, 0, 0, 0xffffffff, 0, 0),
            new(4, 0, 0, 0xffffffff, 1, 0),
            new(0, 4, 0, 0xffffffff, 0, 1),
        ];
        gfx.CreatePolygon(2, tri, 0);
        gfx.CreatePolygon(100, tri, 0);
        gfx.CreatePolygon(501, tri, 0);
        gfx.SetLive2DModelSlot(3, 0);
        gfx.SetLive2DModelSlot(501, 0);

        // Empty gap removal does not bump MutationGeneration.
        long genBeforeGap = gfx.MutationGeneration;
        gfx.EraseRange(20, 50);
        Assert.Equal(genBeforeGap, gfx.MutationGeneration);

        // Erase before all handles and after all handles (no-op).
        gfx.EraseRange(-200, 100);
        Assert.Equal(genBeforeGap, gfx.MutationGeneration);

        // Erase single handle with count <= 1.
        gfx.EraseRange(100, 1);
        Assert.Null(gfx.TryGet(100));
        Assert.Null(gfx.TryGetPolygon(100));
        Assert.NotNull(gfx.TryGet(105));

        // Erase dense middle range [1, 5): removes 1, 2, 3, 4 and keeps 0, 5.
        gfx.EraseRange(1, 4);
        Assert.NotNull(gfx.TryGet(0));
        Assert.Null(gfx.TryGet(1));
        Assert.Null(gfx.TryGet(2));
        Assert.Null(gfx.TryGet(3));
        Assert.Null(gfx.TryGet(4));
        Assert.NotNull(gfx.TryGet(5));
        Assert.Null(gfx.TryGetPolygon(2));
        Assert.Null(gfx.TryGetLive2DModel(3));

        // Erase sparse large range [-20, 600) -> removes -10, 0, 5, 105, 500, 501, 502; keeps -50, 10_000, MaxValue-1, MaxValue.
        gfx.EraseRange(-20, 620);
        Assert.Null(gfx.TryGetPolygon(501));
        Assert.Null(gfx.TryGetLive2DModel(501));

        // Erase range overflowing past long.MaxValue -> removes long.MaxValue-1 and long.MaxValue.
        gfx.EraseRange(long.MaxValue - 1, 10);

        IReadOnlyList<RenderObject> remaining = gfx.SnapshotVisibleObjects(0);
        Assert.Equal([-50L, 10_000L], remaining.Select(o => o.Handle).ToArray());
    }

    // ---- 5. GfxState.Live2D Mesh Vertex Transform Bit-Exactness ----

    [Theory]
    [InlineData(4, 4)]     // 16 vertices (stackalloc path)
    [InlineData(20, 20)]   // 400 vertices (ArrayPool fallback path)
    public void Live2D_PreTransformedMeshVertices_AreBitExactWithPerCornerTransform(int cols, int rows)
    {
        int pointCount = cols * rows;
        var points = new float[pointCount * 2];
        var uvs = new float[pointCount * 2];
        for (int y = 0; y < rows; y++)
        for (int x = 0; x < cols; x++)
        {
            int idx = (y * cols + x) * 2;
            points[idx] = x * 3.25f - 10.5f;
            points[idx + 1] = y * 2.75f - 7.125f;
            uvs[idx] = x / (float)(cols - 1);
            uvs[idx + 1] = y / (float)(rows - 1);
        }

        // Build a grid of triangles where every interior vertex is shared by 6 triangles.
        var indexList = new List<int>((cols - 1) * (rows - 1) * 6);
        for (int y = 0; y < rows - 1; y++)
        for (int x = 0; x < cols - 1; x++)
        {
            int tl = y * cols + x;
            int tr = tl + 1;
            int bl = tl + cols;
            int br = bl + 1;
            indexList.Add(tl); indexList.Add(tr); indexList.Add(bl);
            indexList.Add(tr); indexList.Add(br); indexList.Add(bl);
        }
        int[] indices = indexList.ToArray();

        var writer = new MocTestWriter();
        MocModel model = MocReader.Read(writer.File(m => m.Model(
            () => m.Array(),
            () => m.Array(() => m.Part("PARTS", false, true,
                () => m.Array(),
                () => m.Array(() => m.Mesh("GRID", "DST_BASE", () => m.Pivots(), 500, [500], [0.75f],
                    texture: 0, pointCount: pointCount, indices: indices, points: [points], uvs: uvs)))),
            canvasWidth: 128, canvasHeight: 128)));

        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(320, 240));
        graphics.State.LoadLive2DModel(0, 0x100, model);
        graphics.State.LoadLive2DTexture(0, 0, 0x200);
        graphics.State.SetLive2DTextureColor(0, 0.9f, 0.6f, 0.3f);
        graphics.State.SetLive2DModelSlot(10, 0);
        graphics.State.SetLive2DModelScale(10, 1.35f, 0.85f, 1f);
        graphics.State.SetLive2DModelRotation(10, 0f, 0f, 1f, 27.5f);
        graphics.State.SetLive2DModelTranslation(10, 14.5f, -9.25f, 0f);

        FrameDescription frame = graphics.LowerFrame(clock.NowMs);
        FramePolygonVertex[] actual = Assert.Single(frame.Items).Polygon!.Vertices;

        // Independently compute expected per-corner transformed vertices with the exact reference formula.
        GfxState.GfxModel record = graphics.State.TryGetLive2DModel(10)!;
        Matrix4x4 world = Matrix4x4.CreateTranslation(-model.CanvasWidth * 0.5f, 240 * 0.5f - model.CanvasHeight, 0f)
                          * record.ComposeWorldMatrix(clock.NowMs);
        float offsetX = 320 * 0.5f + 0.5f, offsetY = 240 * 0.5f + 0.5f;
        uint expectedArgb = ((uint)(int)(0.75f * 255f) << 24)
                            | (((uint)(int)(0.9f * 255f) & 0xff) << 16)
                            | (((uint)(int)(0.6f * 255f) & 0xff) << 8)
                            | ((uint)(int)(0.3f * 255f) & 0xff);

        var expected = new List<FramePolygonVertex>(indices.Length);
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            FramePolygonVertex a = RefVertex(indices[i]);
            FramePolygonVertex b = RefVertex(indices[i + 1]);
            FramePolygonVertex c = RefVertex(indices[i + 2]);
            expected.Add(a);
            expected.Add(b);
            expected.Add(c);
        }

        Assert.Equal(expected.Count, actual.Length);
        for (int i = 0; i < expected.Count; i++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(expected[i].X), BitConverter.SingleToInt32Bits(actual[i].X));
            Assert.Equal(BitConverter.SingleToInt32Bits(expected[i].Y), BitConverter.SingleToInt32Bits(actual[i].Y));
            Assert.Equal(expected[i].Argb, actual[i].Argb);
            Assert.Equal(BitConverter.SingleToInt32Bits(expected[i].U), BitConverter.SingleToInt32Bits(actual[i].U));
            Assert.Equal(BitConverter.SingleToInt32Bits(expected[i].V), BitConverter.SingleToInt32Bits(actual[i].V));
        }

        FramePolygonVertex RefVertex(int index)
        {
            Vector3 p = Vector3.Transform(new Vector3(points[2 * index], points[2 * index + 1], 0f), world);
            return new FramePolygonVertex(p.X + offsetX, p.Y + offsetY, expectedArgb, uvs[2 * index], uvs[2 * index + 1]);
        }
    }

    // ---- 6. ResourceAudioAssets Short SFX LRU Cache ----

    [Fact]
    public void ResourceAudioAssets_CachesShortSfxEvictsLruAndBypassesOversizedBgmAndVoice()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build([
            "ID0.WAV", "SE001.WAV", "SE002.WAV", "SE003.WAV", "SEBIG.WAV", "BGM001.OGG", "VO001.OGG"
        ]));
        Dictionary<string, long> ids = catalog.EnumerateAssets()
            .ToDictionary(a => a.Asset.Name, a => (long)a.PackedId);

        byte[] small1 = new byte[256];
        byte[] small2 = new byte[256];
        byte[] small3 = new byte[256];
        byte[] bigSfx = new byte[ResourceAudioAssets.MaxCachedSoundEffectBytes + 1];
        byte[] bgm = new byte[256];
        byte[] voice = new byte[256];
        small1[0] = 1; small2[0] = 2; small3[0] = 3; bigSfx[0] = 4;

        var store = new CountingAssetStore(new Dictionary<string, byte[]>
        {
            ["SE001.WAV"] = small1,
            ["SE002.WAV"] = small2,
            ["SE003.WAV"] = small3,
            ["SEBIG.WAV"] = bigSfx,
            ["BGM001.OGG"] = bgm,
            ["VO001.OGG"] = voice,
        });

        // Budget of 512 bytes fits exactly two 256-byte SFX clips.
        var assets = new ResourceAudioAssets(
            new ResourceMap(catalog, store),
            soundEffectCacheBudgetBytes: 512,
            maxCachedSoundEffectBytes: ResourceAudioAssets.MaxCachedSoundEffectBytes);

        // Short SFX hits cache on repeat lookup with zero extra reads.
        AudioClip c1First = assets.SoundEffect(ids["SE001.WAV"])!;
        AudioClip c1Second = assets.SoundEffect(ids["SE001.WAV"])!;
        Assert.Same(c1First, c1Second);
        Assert.Equal(1, store.ReadCount("SE001.WAV"));
        Assert.Equal(256, assets.CachedSoundEffectBytes);
        Assert.Equal(1, assets.CachedSoundEffectCount);

        // Load SE002 (budget full at 512B), touch SE001 so SE002 is LRU, load SE003 -> SE002 evicted.
        AudioClip c2First = assets.SoundEffect(ids["SE002.WAV"])!;
        Assert.Same(c1First, assets.SoundEffect(ids["SE001.WAV"]));
        _ = assets.SoundEffect(ids["SE003.WAV"])!;
        Assert.Equal(512, assets.CachedSoundEffectBytes);
        Assert.Equal(2, assets.CachedSoundEffectCount);

        // Oversized SFX (> 512 KiB) bypasses the cache without evicting hot short SFX.
        AudioClip big1 = assets.SoundEffect(ids["SEBIG.WAV"])!;
        AudioClip big2 = assets.SoundEffect(ids["SEBIG.WAV"])!;
        Assert.NotSame(big1, big2);
        Assert.Equal(2, store.ReadCount("SEBIG.WAV"));
        Assert.Same(c1First, assets.SoundEffect(ids["SE001.WAV"]));
        Assert.Equal(1, store.ReadCount("SE001.WAV"));

        // SE002 was evicted earlier, so requesting it reads from store again.
        AudioClip c2Second = assets.SoundEffect(ids["SE002.WAV"])!;
        Assert.NotSame(c2First, c2Second);
        Assert.Equal(2, store.ReadCount("SE002.WAV"));

        // BGM and Voice bypass the SFX cache completely.
        Assert.NotNull(assets.Bgm(1));
        Assert.NotNull(assets.Bgm(1));
        Assert.Equal(2, store.ReadCount("BGM001.OGG"));

        Assert.NotNull(assets.Voice(ids["VO001.OGG"]));
        Assert.NotNull(assets.Voice(ids["VO001.OGG"]));
        Assert.Equal(2, store.ReadCount("VO001.OGG"));
    }

    [Fact]
    public void ResourceAudioAssets_OptInVoiceLruCache_HitsEvictsBypassesOversizedAndClearsOnPressure()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build([
            "ID0.WAV", "VO001.OGG", "VO002.OGG", "VO003.OGG", "VOBIG.OGG"
        ]));
        Dictionary<string, long> ids = catalog.EnumerateAssets()
            .ToDictionary(a => a.Asset.Name, a => (long)a.PackedId);

        byte[] v1 = new byte[256]; v1[0] = 11;
        byte[] v2 = new byte[256]; v2[0] = 22;
        byte[] v3 = new byte[256]; v3[0] = 33;
        byte[] vBig = new byte[ResourceAudioAssets.MaxCachedVoiceBytes + 1]; vBig[0] = 44;

        var store = new CountingAssetStore(new Dictionary<string, byte[]>
        {
            ["VO001.OGG"] = v1,
            ["VO002.OGG"] = v2,
            ["VO003.OGG"] = v3,
            ["VOBIG.OGG"] = vBig,
        });

        var assets = new ResourceAudioAssets(
            new ResourceMap(catalog, store),
            voiceCacheBudgetBytes: 512,
            maxCachedVoiceBytes: ResourceAudioAssets.MaxCachedVoiceBytes);

        // Cache hit on repeat lookup avoids redundant archive read.
        AudioClip c1First = assets.Voice(ids["VO001.OGG"])!;
        AudioClip c1Second = assets.Voice(ids["VO001.OGG"])!;
        Assert.Same(c1First, c1Second);
        Assert.Equal(1, store.ReadCount("VO001.OGG"));
        Assert.Equal(256, assets.CachedVoiceBytes);
        Assert.Equal(1, assets.CachedVoiceCount);

        // Load VO002, touch VO001, load VO003 -> VO002 evicted by LRU.
        AudioClip c2First = assets.Voice(ids["VO002.OGG"])!;
        Assert.Same(c1First, assets.Voice(ids["VO001.OGG"]));
        _ = assets.Voice(ids["VO003.OGG"])!;
        Assert.Equal(512, assets.CachedVoiceBytes);
        Assert.Equal(2, assets.CachedVoiceCount);
        Assert.Same(c1First, assets.Voice(ids["VO001.OGG"]));
        Assert.Equal(1, store.ReadCount("VO001.OGG"));

        // Oversized voice bypasses cache without evicting cached short voices.
        AudioClip big1 = assets.Voice(ids["VOBIG.OGG"])!;
        AudioClip big2 = assets.Voice(ids["VOBIG.OGG"])!;
        Assert.NotSame(big1, big2);
        Assert.Equal(2, store.ReadCount("VOBIG.OGG"));
        Assert.Same(c1First, assets.Voice(ids["VO001.OGG"]));

        // VO002 was evicted so requesting it reads from store again.
        AudioClip c2Second = assets.Voice(ids["VO002.OGG"])!;
        Assert.NotSame(c2First, c2Second);
        Assert.Equal(2, store.ReadCount("VO002.OGG"));

        // ClearVoiceCache and RecoverMemoryPressure drop cached voices cleanly.
        assets.ClearVoiceCache();
        Assert.Equal(0, assets.CachedVoiceCount);
        Assert.Equal(0, assets.CachedVoiceBytes);

        _ = assets.Voice(ids["VO001.OGG"])!;
        Assert.Equal(1, assets.CachedVoiceCount);
        assets.RecoverMemoryPressure();
        Assert.Equal(0, assets.CachedVoiceCount);
        Assert.Equal(0, assets.CachedVoiceBytes);
    }

    // ---- 7. OOM Resilience, Private CreateSurface Reuse, Inter-Frame Eviction & Bounded AGF Scratch ----

    [Fact]
    public void CreateSurface_PrivateSameSizeBuffer_ReusesAndClearsInPlace_SharedAllocatesFresh()
    {
        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(32, 32));
        graphics.CreateSurface(5, 8, 8);
        graphics.State.BindDraw(100, 5, 0, 0, 8, 8, 0, 0);

        byte[]? initialBuf = null;
        Assert.True(graphics.MutateSurface(5, img =>
        {
            initialBuf = img.Pixels;
            return RgbaSurfaceOps.FillRect(img, 0, 0, 8, 8, 255, 0x112233);
        }));
        Assert.NotNull(initialBuf);
        Assert.True(graphics.IsSurfacePrivate(5));

        // Re-creating the same slot at identical dimensions while still private reuses and zeros the buffer in place.
        graphics.CreateSurface(5, 8, 8);
        Assert.True(graphics.IsSurfacePrivate(5));
        byte[]? reusedBuf = null;
        Assert.True(graphics.MutateSurface(5, img =>
        {
            reusedBuf = img.Pixels;
            Assert.All(img.Pixels, b => Assert.Equal((byte)0, b));
            return RgbaSurfaceOps.FillRect(img, 0, 0, 8, 8, 255, 0x445566);
        }));
        Assert.Same(initialBuf, reusedBuf);

        // LowerFrame exposes slot 5 to the renderer and marks it shared.
        FrameDescription frame1 = graphics.LowerFrame(clock.NowMs);
        Assert.False(graphics.IsSurfacePrivate(5));
        RgbaImage published = Assert.Single(frame1.Items).Pixels!;
        Assert.Same(initialBuf, published.Pixels);
        byte[] publishedCopy = (byte[])published.Pixels.Clone();

        // Re-creating a shared slot MUST allocate a fresh buffer so the published frame remains immutable.
        graphics.CreateSurface(5, 8, 8);
        Assert.True(graphics.IsSurfacePrivate(5));
        RgbaImage afterRecreate = graphics.SurfacePixels(5)!;
        Assert.NotSame(published.Pixels, afterRecreate.Pixels);
        Assert.Equal(publishedCopy, published.Pixels);
        Assert.All(afterRecreate.Pixels, b => Assert.Equal((byte)0, b));
    }

    [Fact]
    public void Graphics_InterFrameLoadSurfaceAfterLowerFrame_EvictsDecodedImagesToBudget()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build([
            "ID0.AGF", "A.AGF", "B.AGF", "C.AGF", "D.AGF"
        ]));
        Dictionary<string, long> ids = catalog.EnumerateAssets()
            .ToDictionary(a => a.Asset.Name, a => (long)a.PackedId);

        byte[] pngA = PngWriter.Write(SolidImage(8, 8, 0xff0000));
        byte[] pngB = PngWriter.Write(SolidImage(8, 8, 0x00ff00));
        byte[] pngC = PngWriter.Write(SolidImage(8, 8, 0x0000ff));
        byte[] pngD = PngWriter.Write(SolidImage(8, 8, 0xffff00));
        var store = new CountingAssetStore(new Dictionary<string, byte[]>
        {
            ["A.AGF"] = pngA, ["B.AGF"] = pngB, ["C.AGF"] = pngC, ["D.AGF"] = pngD,
        });

        long singleBytes = 8 * 8 * 4;
        long budget = singleBytes * 2;
        var clock = new FrameClock();
        var graphics = new Graphics(new ResourceMap(catalog, store), clock, new Sys4LogicalCanvas(32, 32),
                                    decodedImageBudgetBytes: budget);

        graphics.LoadSurface(10, ids["A.AGF"], -1);
        graphics.LoadSurface(11, ids["B.AGF"], -1);
        graphics.State.BindDraw(1, 10, 0, 0, 8, 8, 0, 0);
        graphics.State.BindDraw(2, 11, 0, 0, 8, 8, 8, 0);
        _ = graphics.LowerFrame(clock.NowMs);

        // Inter-frame texture loads after LowerFrame must still enforce the decoded-image budget.
        graphics.LoadSurface(12, ids["C.AGF"], -1);
        graphics.LoadSurface(13, ids["D.AGF"], -1);

        Assert.True(graphics.DecodedImageBytes <= budget,
            $"Expected DecodedImageBytes ({graphics.DecodedImageBytes}) <= budget ({budget})");
        Assert.Equal(2, graphics.DecodedImageCount);
    }

    [Fact]
    public void Graphics_OutOfMemoryOnSurfaceAllocation_ShedsCachesInvokesHandlerAndRetries()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["ID0.AGF", "BG.AGF"]));
        long bgId = catalog.EnumerateAssets().Single(a => a.Asset.Name == "BG.AGF").PackedId;
        var store = new CountingAssetStore(new Dictionary<string, byte[]>
        {
            ["BG.AGF"] = PngWriter.Write(SolidImage(8, 8, 0x102030)),
        });

        var graphics = new Graphics(new ResourceMap(catalog, store), new FrameClock(), new Sys4LogicalCanvas(32, 32));
        graphics.LoadSurface(1, bgId, 0x102030);
        Assert.NotNull(graphics.SurfacePixels(1)); // populates both _images and ColorKeyedImages
        Assert.Equal(1, graphics.DecodedImageCount);
        Assert.Equal(1, graphics.ColorKeyedImageCount);

        int pressureCalls = 0;
        graphics.SetMemoryPressureHandler(() => pressureCalls++);

        int attempts = 0;
        graphics.RawPixelAllocatorForTesting = len =>
        {
            attempts++;
            if (attempts == 1) throw new OutOfMemoryException("simulated heap limit");
            return new byte[len];
        };

        graphics.CreateSurface(10, 16, 16);

        Assert.Equal(2, attempts);
        Assert.Equal(1, pressureCalls);
        Assert.Equal(0, graphics.DecodedImageCount);
        Assert.Equal(0, graphics.ColorKeyedImageCount);
        Assert.Equal((16, 16), graphics.SurfaceSize(10));
    }

    [Fact]
    public void AgfDecoder_LargeCompressedImage_DecodesCorrectlyAndReleasesScratchBuffers()
    {
        // Build a compressed 512x256 24bpp + alpha AGF (>256 KiB pixel section -> exercises bounded scratch path).
        const int w = 512, h = 256;
        byte[] info = new byte[0x38];
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(0x14, 4), w);
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(0x18, 4), h);
        BinaryPrimitives.WriteInt16LittleEndian(info.AsSpan(0x1e, 2), 24);

        byte[] rawPixels = new byte[w * h * 3];
        for (int i = 0; i < rawPixels.Length; i += 3)
        {
            rawPixels[i] = 0x33;     // B
            rawPixels[i + 1] = 0x66; // G
            rawPixels[i + 2] = 0x99; // R
        }
        byte[] packedPixels = LzssEncoder.EncodeOrVerbatim(rawPixels);
        Assert.True(packedPixels.Length < rawPixels.Length);

        byte[] rawAlpha = new byte[w * h];
        Array.Fill(rawAlpha, (byte)0x80);
        byte[] packedAlpha = LzssEncoder.EncodeOrVerbatim(rawAlpha);
        Assert.True(packedAlpha.Length < rawAlpha.Length);

        using var ms = new MemoryStream();
        using (var bw = new BinaryWriter(ms, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            bw.Write("ACGF"u8);
            bw.Write(2);            // type 2 (with alpha)
            bw.Write(0);
            bw.Write(info.Length);
            bw.Write(0);
            bw.Write(info.Length);
            bw.Write(info);

            bw.Write(0);
            bw.Write(rawPixels.Length);
            bw.Write(packedPixels.Length);
            bw.Write(packedPixels);

            byte[] acifHdr = new byte[0x24];
            "ACIF"u8.CopyTo(acifHdr);
            BinaryPrimitives.WriteInt32LittleEndian(acifHdr.AsSpan(0x10, 4), w);
            BinaryPrimitives.WriteInt32LittleEndian(acifHdr.AsSpan(0x14, 4), h);
            BinaryPrimitives.WriteInt32LittleEndian(acifHdr.AsSpan(0x1c, 4), rawAlpha.Length);
            BinaryPrimitives.WriteInt32LittleEndian(acifHdr.AsSpan(0x20, 4), packedAlpha.Length);
            bw.Write(acifHdr);
            bw.Write(packedAlpha);
        }
        byte[] agf = ms.ToArray();

        RgbaImage decoded1 = AgfDecoder.Decode(agf, "BIG_TEST.AGF");
        Assert.Equal((w, h), (decoded1.Width, decoded1.Height));
        Assert.Equal([0x99, 0x66, 0x33, 0x80], decoded1.Pixels[..4]);

        AgfDecoder.ReleaseScratchBuffers();

        RgbaImage decoded2 = AgfDecoder.Decode(agf, "BIG_TEST.AGF");
        Assert.Equal(decoded1.Pixels, decoded2.Pixels);
    }

    [Fact]
    public void Graphics_RecoverMemoryPressure_StillRetriesWhenHostHandlerThrowsOom()
    {
        var graphics = new Graphics(resources: null, new FrameClock(), new Sys4LogicalCanvas(16, 16));
        int handlerCalls = 0;
        graphics.SetMemoryPressureHandler(() =>
        {
            handlerCalls++;
            throw new OutOfMemoryException("simulated handler OOM");
        });

        int attempts = 0;
        graphics.RawPixelAllocatorForTesting = len =>
        {
            attempts++;
            if (attempts == 1) throw new OutOfMemoryException("simulated initial OOM");
            return new byte[len];
        };

        graphics.CreateSurface(1, 8, 8);
        Assert.Equal(1, handlerCalls);
        Assert.Equal(2, attempts);
        Assert.True(graphics.TryGetSurfaceSize(1, out var size));
        Assert.Equal((8, 8), size);
    }

    [Fact]
    public void Graphics_LoadSurface_ExhaustedOomRetryGracefullyPreservesExistingSlot()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["ID0.AGF", "OOM.AGF"]));
        long oomId = catalog.EnumerateAssets().Single(a => a.Asset.Name == "OOM.AGF").PackedId;
        var store = new ThrowingOomAssetStore();
        var graphics = new Graphics(new ResourceMap(catalog, store), new FrameClock(), new Sys4LogicalCanvas(16, 16));

        int pressureCalls = 0;
        graphics.SetMemoryPressureHandler(() => pressureCalls++);

        // Pre-populate slot 5 with a valid 4x4 surface.
        graphics.CreateSurface(5, 4, 4);
        Assert.True(graphics.TryGetSurfaceSize(5, out var before));
        Assert.Equal((4, 4), before);

        // Both attempts throw OOM -> recovers once, retries once, degrades gracefully without crashing VM or zeroing slot 5.
        Assert.Null(graphics.LoadSurface(5, oomId, -1));
        Assert.Equal(1, pressureCalls);
        Assert.Equal(2, store.Attempts);
        Assert.True(graphics.TryGetSurfaceSize(5, out var after));
        Assert.Equal((4, 4), after);
    }

    [Fact]
    public void Graphics_ReloadSurface_ExhaustedOomContinuesThrottlesRenderRetriesAndRecovers()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["ID0.AGF", "OOM.AGF", "OK.AGF"]));
        long oomId = catalog.EnumerateAssets().Single(a => a.Asset.Name == "OOM.AGF").PackedId;
        long okId = catalog.EnumerateAssets().Single(a => a.Asset.Name == "OK.AGF").PackedId;
        var store = new SelectiveOomAssetStore("OOM.AGF", new Dictionary<string, byte[]>
        {
            ["OOM.AGF"] = PngWriter.Write(SolidImage(8, 4, 0xff0000)),
            ["OK.AGF"] = PngWriter.Write(SolidImage(6, 5, 0x00ff00)),
        });
        var clock = new FrameClock();
        var graphics = new Graphics(new ResourceMap(catalog, store), clock, new Sys4LogicalCanvas(16, 16));
        int pressureCalls = 0;
        graphics.SetMemoryPressureHandler(() => pressureCalls++);

        // Exhausted OOM in ReloadSurface (numbered-save restore) must not throw and abort later slots.
        graphics.ReloadSurface(1, oomId, -1);
        graphics.ReloadSurface(2, okId, -1);

        Assert.Equal(2, store.OomAttempts);
        Assert.Equal(1, pressureCalls);
        Assert.Equal(1, graphics.DecodedImageCount); // Only OK.AGF is cached; OOM.AGF was not cached as null.
        Assert.True(graphics.TryGetSurfaceSize(2, out var okSize));
        Assert.Equal((6, 5), okSize);

        // Rendering both visible slots across successive frames must throttle OOM.AGF instead of
        // re-running RecoverMemoryPressure() and evicting OK.AGF on every frame.
        graphics.State.BindDraw(1, 1, 0, 0, 8, 4, 0, 0);
        graphics.State.BindDraw(2, 2, 0, 0, 6, 5, 0, 0);
        for (int f = 0; f < 3; f++)
        {
            clock.Advance(0.016); // 16 ms per 60 Hz frame
            FrameDescription frame = graphics.LowerFrame(clock.NowMs);
            Assert.Single(frame.Items); // OK.AGF renders while OOM.AGF is backed off.
        }
        Assert.Equal(2, store.OomAttempts);
        Assert.Equal(1, pressureCalls);
        Assert.Equal(1, graphics.DecodedImageCount);

        // Once the cooldown expires and memory is available, OOM.AGF decodes and backfills slot 1 dimensions.
        store.FailOom = false;
        clock.Advance(5.0); // 5 seconds (exceeds OomDecodeCooldownMs)
        FrameDescription recovered = graphics.LowerFrame(clock.NowMs);
        Assert.Equal(2, recovered.Items.Count);
        Assert.Equal(2, graphics.DecodedImageCount);
        Assert.True(graphics.TryGetSurfaceSize(1, out var recoveredSize));
        Assert.Equal((8, 4), recoveredSize);
    }

    [Fact]
    public void Graphics_ResolveSurfaceTexture_ReleasedSlotFallbackDoesNotRestoreStaleDimensions()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["ID0.AGF", "OK.AGF"]));
        long okId = catalog.EnumerateAssets().Single(a => a.Asset.Name == "OK.AGF").PackedId;
        var store = new CountingAssetStore(new Dictionary<string, byte[]>
        {
            ["OK.AGF"] = PngWriter.Write(SolidImage(6, 5, 0x00ff00)),
        });
        var graphics = new Graphics(new ResourceMap(catalog, store), new FrameClock(), new Sys4LogicalCanvas(16, 16));

        graphics.LoadSurface(7, okId, -1);
        Assert.True(graphics.TryGetSurfaceSize(7, out var loadedSize));
        Assert.Equal((6, 5), loadedSize);

        graphics.ReleaseSurface(7);
        Assert.False(graphics.TryGetSurfaceSize(7, out _));

        // Drawing a captured transition object with released slot 7 and fallback okId must still resolve pixels
        // without repopulating stale dimensions on empty slot 7.
        SurfaceTexture? fallback = graphics.ResolveSurfaceTexture(7, okId);
        Assert.NotNull(fallback);
        Assert.Equal((6, 5), (fallback.Value.Image.Width, fallback.Value.Image.Height));
        Assert.False(graphics.TryGetSurfaceSize(7, out _));
    }

    [Fact]
    public void FrameDescription_ClearAndNonTransitionLowerFrame_DropsRetainedTransitionItems()
    {
        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(32, 32));
        graphics.CreateSurface(1, 8, 8);
        graphics.FillSurfaceRect(new SurfaceRectFill(1, 0, 0, 8, 8, 255, 0xff0000));
        graphics.State.BindDraw(10, 1, 0, 0, 8, 8, 0, 0);

        // Capture source into render-target slot 10, swap live object to surface 2, and start a crossfade.
        graphics.CreateSurface(10, 32, 32, kind: 1);
        graphics.State.SelectRenderTarget(10);
        graphics.PresentFrame();
        graphics.State.SelectRenderTarget(-1);
        graphics.CreateSurface(2, 8, 8);
        graphics.FillSurfaceRect(new SurfaceRectFill(2, 0, 0, 8, 8, 255, 0x00ff00));
        graphics.State.BindDraw(10, 2, 0, 0, 8, 8, 0, 0);
        graphics.StartSurfaceCrossfade(10, 11, intervalArgument: 10, forceEndpoint: false);

        clock.Advance(0.05);
        FrameDescription transitionFrame = graphics.LowerFrame(clock.NowMs);
        FrameScreenTransition? screen = transitionFrame.ScreenTransition;
        Assert.NotNull(screen);
        Assert.NotEmpty(screen.Source);
        Assert.NotEmpty(screen.Target);

        // Clearing the finished frame drops all item references immediately.
        transitionFrame.Clear();
        Assert.Empty(transitionFrame.Items);
        Assert.Null(transitionFrame.ScreenTransition);
        Assert.Empty(screen.Source);
        Assert.Empty(screen.Target);

        // Finalize the transition (terminal frame) and lower two normal frames so both double-buffers clear their
        // transition slots.
        clock.Advance(1.0);
        Assert.True(graphics.ForceScreenTransition());
        FrameDescription terminal = graphics.LowerFrame(clock.NowMs);
        Assert.NotNull(terminal.ScreenTransition);
        terminal.Clear();

        FrameDescription normal1 = graphics.LowerFrame(clock.NowMs);
        FrameDescription normal2 = graphics.LowerFrame(clock.NowMs);
        Assert.Null(normal1.ScreenTransition);
        Assert.Null(normal2.ScreenTransition);
        Assert.Empty(screen.Source);
        Assert.Empty(screen.Target);
    }

    [Fact]
    public void Graphics_GpuResidentStaticTexture_SkipsCpuDecodeOnDisplayAndDecodesForCpuDrawObjectRange()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["ID0.AGF", "MAP.AGF"]));
        AssetEntry mapAsset = catalog.EnumerateAssets().Single(a => a.Asset.Name == "MAP.AGF").Asset;
        long mapId = mapAsset.PackedId;
        var store = new CountingAssetStore(new Dictionary<string, byte[]>
        {
            ["MAP.AGF"] = PngWriter.Write(SolidImage(16, 12, 0x336699)),
        });

        var clock = new FrameClock();
        var gpuIndex = new FakeGpuStaticTextureIndex();
        var graphics = new Graphics(new ResourceMap(catalog, store), clock, new Sys4LogicalCanvas(32, 32))
        {
            DeferDecodeOnLoad = true,
        };
        graphics.AttachGpuStaticTextureIndex(gpuIndex);

        Assert.Null(graphics.LoadSurface(10, mapId, -1));
        Assert.Equal((16, 12), graphics.SurfaceSize(10));
        Assert.Equal(0, graphics.DecodedImageCount);
        Assert.Equal(0, store.ReadAllCount("MAP.AGF")); // Only probed via stream header!

        // Mark MAP.AGF as already uploaded on GPU VRAM.
        gpuIndex.MarkResident(mapAsset.PackedId, -1, 16, 12);
        graphics.State.BindDraw(100, 10, 0, 0, 16, 12, 0, 0);

        FrameDescription frame = graphics.LowerFrame(clock.NowMs);
        FrameItem item = Assert.Single(frame.Items);
        Assert.Null(item.Pixels);
        Assert.False(item.Dynamic);
        Assert.Equal(mapAsset.PackedId, item.AssetId);
        Assert.Equal(16, item.TextureWidth);
        Assert.Equal(12, item.TextureHeight);
        Assert.Equal(0, graphics.DecodedImageCount);
        Assert.Equal(0, store.ReadAllCount("MAP.AGF"));

        // CPU render-target publication (DrawObjectRange) must still decode full pixels on demand.
        var rt = new RgbaImage(16, 12, new byte[16 * 12 * 4]);
        int drawn = graphics.DrawObjectRange(rt, graphics.State.SnapshotVisibleObjects(clock.NowMs), 100, 1);
        Assert.Equal(1, drawn);
        Assert.Equal([0x33, 0x66, 0x99, 255], rt.Pixels[..4]);
        Assert.Equal(1, store.ReadAllCount("MAP.AGF"));

        // ForgetDecodedImages must invalidate GPU static textures as well.
        graphics.ForgetDecodedImages();
        Assert.Equal(1, gpuIndex.Invalidations);
        Assert.False(gpuIndex.TryGetResidentStaticTexture(mapAsset.PackedId, -1, out _, out _));
    }

    [Fact]
    public void Graphics_DeferDecodeOnLoad_ProbesCompressedAgfAndStillRefusesInvalidHeader()
    {
        byte[] validAgf = BuildTestAgf(48, 36);
        byte[] invalidPayload = "NOT_AN_IMAGE_HEADER_AT_ALL_012345678901234567890123456"u8.ToArray();
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["ID0.AGF", "VALID.AGF", "BAD.AGF"]));
        Dictionary<string, long> ids = catalog.EnumerateAssets()
            .ToDictionary(a => a.Asset.Name, a => (long)a.PackedId);

        var store = new RawStreamAssetStore(new Dictionary<string, byte[]>
        {
            ["VALID.AGF"] = validAgf,
            ["BAD.AGF"] = invalidPayload,
        });
        var graphics = new Graphics(new ResourceMap(catalog, store, allowBmpAsAgf: true), new FrameClock(),
                                    new Sys4LogicalCanvas(64, 64))
        {
            DeferDecodeOnLoad = true,
        };

        // Valid compressed AGF: header + info section probed, exact dimensions recorded, 0 full decodes!
        Assert.Null(graphics.LoadSurface(10, ids["VALID.AGF"], -1));
        Assert.Equal((48, 36), graphics.SurfaceSize(10));
        Assert.Equal(48 * 36 * 4, graphics.TextureMemory().Others);
        Assert.Equal(0, graphics.DecodedImageCount);
        Assert.Equal(0, store.ReadAllCount("VALID.AGF"));

        // Invalid non-picture payload still produces AGE's refusal box and clears slot.
        graphics.CreateSurface(11, 8, 8);
        AgeBoxMessage? refusal = graphics.LoadSurface(11, ids["BAD.AGF"], -1);
        Assert.NotNull(refusal);
        Assert.Equal((0, 0), graphics.SurfaceSize(11));

        // Lazy decode happens cleanly on first CPU pixel read / LowerFrame.
        RgbaImage pixels = Assert.IsType<RgbaImage>(graphics.SurfacePixels(10));
        Assert.Equal((48, 36), (pixels.Width, pixels.Height));
        Assert.Equal([0x99, 0x66, 0x33, 0x80], pixels.Pixels[..4]);
        Assert.Equal(1, store.ReadAllCount("VALID.AGF"));
        Assert.Equal(1, graphics.DecodedImageCount);
    }

    [Fact]
    public void ResourceAudioAssets_OomRetryAndStreamedBgm_AvoidManagedLohAllocation()
    {
        var catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(["ID0.WAV", "BGM001.WAV", "SE001.WAV"]));
        Dictionary<string, long> ids = catalog.EnumerateAssets()
            .ToDictionary(a => a.Asset.Name, a => (long)a.PackedId);
        byte[] bgmBytes = new byte[4096];
        bgmBytes[0] = (byte)'R'; bgmBytes[1] = (byte)'I'; bgmBytes[2] = (byte)'F'; bgmBytes[3] = (byte)'F';
        byte[] sfxBytes = new byte[128];
        sfxBytes[0] = 0x42;

        // 1. Streaming BGM through IStreamedAudioDevice reads via Open() with 0 calls to ReadAll().
        var streamStore = new RawStreamAssetStore(new Dictionary<string, byte[]>
        {
            ["BGM001.WAV"] = bgmBytes,
            ["SE001.WAV"] = sfxBytes,
        });
        var streamAssets = new ResourceAudioAssets(new ResourceMap(catalog, streamStore));
        var streamedDevice = new FakeStreamedAudioDevice();
        var clock = new FrameClock();
        var skip = SkipAndAuto.WithSystemClock(new SkipAndAutoSettings(0, false, 0, 0));
        var audio = new Audio(streamedDevice, streamAssets, clock, skip, new AudioMixerSettings());
        audio.PlayBgm(1);

        Assert.Equal(1, streamedDevice.StreamedLoads);
        Assert.Equal("BGM001.WAV", streamedDevice.LastStreamedName);
        Assert.Equal(bgmBytes.Length, streamedDevice.LastStreamedBytes);
        Assert.Equal(0, streamStore.ReadAllCount("BGM001.WAV"));

        // 2. OOM on non-streamed audio read clears SFX cache, invokes recovery handler, and succeeds on retry.
        var oomStore = new FlakyOomAudioStore(new Dictionary<string, byte[]>
        {
            ["BGM001.WAV"] = bgmBytes,
            ["SE001.WAV"] = sfxBytes,
        });
        int recoveryCalls = 0;
        var oomAssets = new ResourceAudioAssets(new ResourceMap(catalog, oomStore), onMemoryPressure: () => recoveryCalls++);
        Assert.NotNull(oomAssets.SoundEffect(ids["SE001.WAV"]));
        Assert.Equal(1, oomAssets.CachedSoundEffectCount);

        oomStore.FailNextBgmOnce = true;
        AudioClip? recoveredBgm = oomAssets.Bgm(1);
        Assert.NotNull(recoveredBgm);
        Assert.Equal(1, recoveryCalls);
        Assert.Equal(0, oomAssets.CachedSoundEffectCount);
    }

    // ---- helpers ----

    private static byte[] BuildTestAgf(int w, int h)
    {
        byte[] info = new byte[0x38];
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(0x14, 4), w);
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(0x18, 4), h);
        BinaryPrimitives.WriteInt16LittleEndian(info.AsSpan(0x1e, 2), 24);
        byte[] packedInfo = LzssEncoder.EncodeOrVerbatim(info);

        byte[] rawPixels = new byte[w * h * 3];
        for (int i = 0; i < rawPixels.Length; i += 3)
        {
            rawPixels[i] = 0x33;
            rawPixels[i + 1] = 0x66;
            rawPixels[i + 2] = 0x99;
        }
        byte[] packedPixels = LzssEncoder.EncodeOrVerbatim(rawPixels);

        byte[] rawAlpha = new byte[w * h];
        Array.Fill(rawAlpha, (byte)0x80);
        byte[] packedAlpha = LzssEncoder.EncodeOrVerbatim(rawAlpha);

        using var ms = new MemoryStream();
        using (var bw = new BinaryWriter(ms, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            bw.Write("ACGF"u8);
            bw.Write(2);
            bw.Write(0);
            bw.Write(info.Length);
            bw.Write(0);
            bw.Write(packedInfo.Length);
            bw.Write(packedInfo);

            bw.Write(0);
            bw.Write(rawPixels.Length);
            bw.Write(packedPixels.Length);
            bw.Write(packedPixels);

            byte[] acifHdr = new byte[0x24];
            "ACIF"u8.CopyTo(acifHdr);
            BinaryPrimitives.WriteInt32LittleEndian(acifHdr.AsSpan(0x10, 4), w);
            BinaryPrimitives.WriteInt32LittleEndian(acifHdr.AsSpan(0x14, 4), h);
            BinaryPrimitives.WriteInt32LittleEndian(acifHdr.AsSpan(0x1c, 4), rawAlpha.Length);
            BinaryPrimitives.WriteInt32LittleEndian(acifHdr.AsSpan(0x20, 4), packedAlpha.Length);
            bw.Write(acifHdr);
            bw.Write(packedAlpha);
        }
        return ms.ToArray();
    }

    [Fact]
    public void Frame_VectorElement_OutOfRangeAndNegative_DoNotThrow()
    {
        var frame = new Ome.Engine.Vm.Frame();
        frame.SetVectorElement(-1, 42);
        frame.SetVectorElement(int.MinValue, 42);
        frame.SetVectorElement(1 << 24, 42);
        Assert.Equal(0, frame.VectorElement(-1));
        Assert.Equal(0, frame.VectorElement(int.MinValue));
        Assert.Equal(0, frame.VectorElement(1 << 24));
    }

    [Fact]
    public void Graphics_DrawDecimalGlyphsToSurface_IntMinValue_DoesNotOverflow()
    {
        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(64, 64));
        graphics.CreateSurface(0, 64, 64);
        graphics.CreateSurface(1, 160, 16);
        graphics.State.RegisterNumericGlyphStyle(0, 1, 0, 0, 8, 8, 0, 0);

        Assert.True(graphics.DrawDecimalGlyphsToSurface(0, int.MinValue, 0, 0, 0, 12, 0));
    }

    [Fact]
    public void Graphics_ClearSurfacePixelsAndAcquireWriteTarget_ReusesPrivateBufferInPlace()
    {
        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(32, 32));
        graphics.CreateSurface(5, 16, 16);
        graphics.FillSurfaceRect(new SurfaceRectFill(5, 0, 0, 16, 16, 255, 0x112233));

        Assert.True(graphics.ClearSurfacePixels(5));
        RgbaImage first = graphics.AcquireOrCreateWriteTarget(5, 16, 16, out bool inPlace1);
        Assert.True(inPlace1);
        Assert.All(first.Pixels, b => Assert.Equal((byte)0, b));
        graphics.CommitPrivateWriteTarget(5, first, inPlace1);

        RgbaImage second = graphics.AcquireOrCreateWriteTarget(5, 16, 16, out bool inPlace2);
        Assert.True(inPlace2);
        Assert.Same(first.Pixels, second.Pixels);
        graphics.CommitPrivateWriteTarget(5, second, inPlace2);
    }

    [Fact]
    public void TextManager_InvalidWaitIndicatorAndMissingSurface_DoNotThrow()
    {
        var clock = new FrameClock();
        var skip = SkipAndAuto.WithSystemClock(new SkipAndAutoSettings(0, false, 0, 0));
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(64, 64));
        var text = TextManager.Headless(graphics, skip);

        text.DrawStringToSurface(77, 0, 0, "test", AdvTextStyle.Default);

        var binding = new AdvTextLayoutPresentationBinding(1, 0x15, 100, 32, 200, 0, 0);
        var layout = new AdvTextLayoutSnapshot(1, 0, 0, 64, 64, 64, 64, 0, 0);
        text.BindAdvWaitIndicator(binding, layout);
        text.ConfigureAdvWaitIndicator(new AdvWaitIndicatorConfig(1, 0, 0, -1, 0, 0, 8, 0, 1, 100));
        Assert.Null(text.RetainedWaitIndicator(1));
    }

    private sealed class FakeGpuStaticTextureIndex : IGpuStaticTextureIndex
    {
        private readonly Dictionary<(int AssetId, long ColorKey), (int W, int H)> _entries = new();
        public int Invalidations { get; private set; }

        public void MarkResident(int assetId, long colorKey, int width, int height)
            => _entries[(assetId, colorKey)] = (width, height);

        public bool TryGetResidentStaticTexture(int assetId, long colorKey, out int width, out int height)
        {
            if (_entries.TryGetValue((assetId, colorKey), out var dims))
            {
                width = dims.W;
                height = dims.H;
                return true;
            }
            width = 0;
            height = 0;
            return false;
        }

        public void InvalidateStaticTextures()
        {
            Invalidations++;
            _entries.Clear();
        }
    }

    private sealed class RawStreamAssetStore(Dictionary<string, byte[]> files) : IAssetStore
    {
        private readonly Dictionary<string, int> _readAllCounts = new(StringComparer.OrdinalIgnoreCase);

        public int ReadAllCount(string name) => _readAllCounts.GetValueOrDefault(name);

        public Stream Open(AssetEntry entry) => new MemoryStream(files[entry.Name], writable: false);

        public byte[] ReadAll(AssetEntry entry)
        {
            _readAllCounts[entry.Name] = _readAllCounts.GetValueOrDefault(entry.Name) + 1;
            return (byte[])files[entry.Name].Clone();
        }
    }

    private sealed class FlakyOomAudioStore(Dictionary<string, byte[]> files) : IAssetStore
    {
        public bool FailNextBgmOnce { get; set; }

        public Stream Open(AssetEntry entry) => new MemoryStream(files[entry.Name], writable: false);

        public byte[] ReadAll(AssetEntry entry)
        {
            if (FailNextBgmOnce && entry.Name.StartsWith("BGM", StringComparison.OrdinalIgnoreCase))
            {
                FailNextBgmOnce = false;
                throw new OutOfMemoryException("simulated audio LOH OOM");
            }
            return (byte[])files[entry.Name].Clone();
        }
    }

    private sealed class FakeStreamedAudioDevice : IAudioDevice, IStreamedAudioDevice
    {
        public int StreamedLoads { get; private set; }
        public string? LastStreamedName { get; private set; }
        public int LastStreamedBytes { get; private set; }

        public bool TryLoadStream(int channel, AudioBus bus, string name, AudioEncoding encoding, Stream stream, long byteLength)
        {
            int total = 0;
            byte[] buf = new byte[1024];
            int n;
            while ((n = stream.Read(buf, 0, buf.Length)) > 0) total += n;
            StreamedLoads++;
            LastStreamedName = name;
            LastStreamedBytes = total;
            return total == byteLength;
        }

        public void Load(int channel, AudioBus bus, AudioClip clip) { }
        public void Play(int channel, bool loop, float volumeDb, int playId) { }
        public void Stop(int channel) { }
        public void Unload(int channel) { }
        public void SetPaused(int channel, bool paused) { }
        public void SetVolume(int channel, float volumeDb) { }
        public void SetBusVolume(AudioBus bus, float volumeDb) { }
        public void SetBusMuted(AudioBus bus, bool muted) { }
        public bool TryTakeEnded(out AudioChannelEnded ended) { ended = default; return false; }
    }

    private static RgbaImage SolidImage(int width, int height, int rgb)
    {
        var img = new RgbaImage(width, height, new byte[width * height * 4]);
        RgbaSurfaceOps.FillRect(img, 0, 0, width, height, 255, rgb);
        return img;
    }

    private static byte[] BuildUncompressedAci(int width, int height, byte alpha)
    {
        int pixels = width * height;
        byte[] data = new byte[0x24 + pixels];
        "ACIF"u8.CopyTo(data);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x10, 4), width);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x14, 4), height);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x1c, 4), pixels);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x20, 4), pixels);
        data.AsSpan(0x24, pixels).Fill(alpha);
        return data;
    }

    private sealed class CountingAssetStore(Dictionary<string, byte[]> files) : IAssetStore
    {
        private readonly Dictionary<string, int> _reads = new(StringComparer.OrdinalIgnoreCase);

        public int ReadCount(string name) => _reads.GetValueOrDefault(name);
        public int ReadAllCount(string name) => _reads.GetValueOrDefault(name);

        public Stream Open(AssetEntry entry) => new MemoryStream(files[entry.Name], writable: false);

        public byte[] ReadAll(AssetEntry entry)
        {
            _reads[entry.Name] = _reads.GetValueOrDefault(entry.Name) + 1;
            return (byte[])files[entry.Name].Clone();
        }

        public (byte[] Bytes, bool Png) ReadImage(AssetEntry entry) => (ReadAll(entry), true);
    }

    private sealed class ThrowingOomAssetStore : IAssetStore
    {
        public int Attempts { get; private set; }

        public Stream Open(AssetEntry entry) => throw new OutOfMemoryException("simulated stream OOM");

        public byte[] ReadAll(AssetEntry entry)
        {
            Attempts++;
            throw new OutOfMemoryException("simulated read OOM");
        }

        public (byte[] Bytes, bool Png) ReadImage(AssetEntry entry) => (ReadAll(entry), false);
    }

    private sealed class SelectiveOomAssetStore(string oomName, Dictionary<string, byte[]> files) : IAssetStore
    {
        public bool FailOom { get; set; } = true;
        public int OomAttempts { get; private set; }

        public Stream Open(AssetEntry entry) => new MemoryStream(ReadAll(entry));

        public byte[] ReadAll(AssetEntry entry)
        {
            if (FailOom && string.Equals(entry.Name, oomName, StringComparison.OrdinalIgnoreCase))
            {
                OomAttempts++;
                throw new OutOfMemoryException("simulated selective OOM");
            }
            return (byte[])files[entry.Name].Clone();
        }

        public (byte[] Bytes, bool Png) ReadImage(AssetEntry entry) => (ReadAll(entry), true);
    }
}
