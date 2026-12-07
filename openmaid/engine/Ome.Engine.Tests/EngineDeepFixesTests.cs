using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text;
using Ome.Engine.Devices;
using Ome.Engine.Hosting;
using Ome.Engine.Localization;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Persistence;
using Ome.Engine.Profiles;
using Ome.Engine.Sys4;
using Ome.Engine.Text;
using Ome.Engine.Vm;
using Xunit;

namespace Ome.Engine.Tests;

using Script = Ome.Engine.Model.Script;

/// <summary>
/// Regression tests covering the confirmed deep engine fixes:
/// 1. Bounded LRU + WeakReference AST cache in <see cref="Sys4ScriptProvider"/>
/// 2. Chinese-patched <c>SYS4INI.BIN</c> mounting official Shift-JIS <c>*.AAI</c> append packs
/// 3. Late-SYS4 (4.82J/4.85S) D2D/DWrite surface pool isolation, cleanup, bitmap brush, release isolation,
///    text alpha/alignment/wrapping, and stroked ellipse rings
/// 4. <c>CONFIG.BIN</c> sample text preview staying visible after op <c>0x301</c> rewind
/// 5. <see cref="ExtendedFaceGlyphRasterizer"/> guarding CP932 raw codes under CP936 while preserving EUDC PUA
/// 6. Chinese punctuation kinsoku under CP936/word.mai and proportional Latin widening under <c>AspectMode != 0</c>
/// 7. <c>soukai1</c> (4.13C) cold reload restoring visible asset-backed unflagged surface slots over blank render targets
/// </summary>
[Collection("Sys4TextEncoding")]
public sealed class EngineDeepFixesTests
{
    private const int Imm = 0, Float = 1, Str = 2, GlobalInt = 3, GlobalFloat = 4;

    private static Operand I(long value) => new(Imm, value);
    private static Operand F(float value) => new(Float, unchecked((uint)BitConverter.SingleToInt32Bits(value)));
    private static Operand S(int index) => new(Str, index);
    private static Operand GF(int address) => new(GlobalFloat, address);

    // =========================================================================
    // 1. Sys4ScriptProvider Bounded LRU + WeakReference Cache + Thread Safety
    // =========================================================================

    [Fact]
    public void ScriptProviderBoundsStrongCacheWhileServingWeakHitsAndAllowingGcEviction()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4415");
        string[] names = Enumerable.Range(0, 8).Select(i => $"S{i}.BIN").ToArray();
        Sys4AssetCatalog catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(names, "S4IC415 ", "CacheTest"));

        var payloadByName = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < names.Length; i++)
            payloadByName[names[i]] = BuildRawScript(table, Encoding.ASCII.GetBytes($"Script_{i}_" + new string('X', 256)));

        var store = new CountingMemoryAssetStore(payloadByName);
        var provider = new Sys4ScriptProvider(table, catalog, store, cacheBudgetBytes: 1L << 20, maxCachedScripts: 3);

        // Unified packed-id cache: GetByName and GetById parse once and return the same instance.
        Script s0 = provider.RequireByName("S0.BIN");
        Assert.Same(s0, provider.GetById(s0.PackedId));
        Assert.Equal(1, store.ReadCount("S0.BIN"));
        Assert.Equal(1, provider.StrongCachedScriptCount);
        Assert.True(provider.StrongCachedEstimatedBytes > 0);

        // Hold s0 strongly while loading 4 more scripts, evicting s0 from the 3-entry strong LRU.
        _ = provider.RequireByName("S1.BIN");
        _ = provider.RequireByName("S2.BIN");
        _ = provider.RequireByName("S3.BIN");
        _ = provider.RequireByName("S4.BIN");
        Assert.Equal(3, provider.StrongCachedScriptCount);

        // Because s0 is still strongly referenced by caller (like an active ExecFrame), WeakReference hits with zero re-parse.
        Assert.Same(s0, provider.RequireByName("S0.BIN"));
        Assert.Equal(1, store.ReadCount("S0.BIN"));
        Assert.Equal(3, provider.StrongCachedScriptCount);

        // Byte-budget eviction: set a budget smaller than 2 scripts so only the MRU script remains strongly pinned.
        long singleEstimate = provider.StrongCachedEstimatedBytes / 3;
        var tightProvider = new Sys4ScriptProvider(table, catalog, store,
            cacheBudgetBytes: Math.Max(1, singleEstimate), maxCachedScripts: 32);
        _ = tightProvider.RequireByName("S0.BIN");
        _ = tightProvider.RequireByName("S1.BIN");
        _ = tightProvider.RequireByName("S2.BIN");
        Assert.Equal(1, tightProvider.StrongCachedScriptCount);

        // ClearCache drops strong pins while allowing dead scripts to be GC-reclaimed and cleanly re-parsed on demand.
        WeakReference<Script> deadRef = LoadAndDrop(provider, "S5.BIN");
        provider.ClearCache();
        Assert.Equal(0, provider.StrongCachedScriptCount);
        Assert.Equal(0, provider.StrongCachedEstimatedBytes);

        // Live s0 is STILL served via weak cache without re-reading the asset store.
        int readsBefore = store.ReadCount("S0.BIN");
        Assert.Same(s0, provider.RequireByName("S0.BIN"));
        Assert.Equal(readsBefore, store.ReadCount("S0.BIN"));
        GC.KeepAlive(s0);

        // Unreferenced S5.BIN becomes eligible for GC and re-parses cleanly when requested again.
        for (int attempt = 0; attempt < 4 && deadRef.TryGetTarget(out _); attempt++)
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
        }
        Script reloadedS5 = provider.RequireByName("S5.BIN");
        Assert.NotNull(reloadedS5);
        Assert.True(reloadedS5.Instructions.Count > 0);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<Script> LoadAndDrop(Sys4ScriptProvider provider, string name)
        => new(provider.RequireByName(name));

    [Fact]
    public void ScriptProviderHandlesConcurrentReadsSafelyUnderEviction()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4415");
        string[] names = Enumerable.Range(0, 8).Select(i => $"C{i}.BIN").ToArray();
        Sys4AssetCatalog catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(names, "S4IC415 ", "Concurrency"));
        var payloadByName = names.ToDictionary(
            n => n,
            n => BuildRawScript(table, Encoding.ASCII.GetBytes(n)),
            StringComparer.OrdinalIgnoreCase);

        var provider = new Sys4ScriptProvider(table, catalog, new CountingMemoryAssetStore(payloadByName),
            cacheBudgetBytes: 1L << 20, maxCachedScripts: 3);

        Parallel.For(0, 64, i =>
        {
            string name = names[i % names.Length];
            Script? byName = provider.GetByName(name);
            Assert.NotNull(byName);
            Script? byId = provider.GetById(byName!.PackedId);
            Assert.NotNull(byId);
            Assert.True(byId!.Instructions.Count > 0);
        });
        Assert.InRange(provider.StrongCachedScriptCount, 1, 3);
    }

    // =========================================================================
    // 2. Sys4AssetCatalog.MountAppend — GBK-Translated SYS4INI + Shift-JIS *.AAI
    // =========================================================================

    [Theory]
    [InlineData("天结城堡大师", "天結いキャッスルマイスター")] // fails strict CP932
    [InlineData("魔导巧壳", "魔導巧殻")]                     // decodes as CP932 half-width katakana, valid GBK CJK
    public void MountAppendAllowsOfficialShiftJisAppendOnGbkTranslatedBaseCatalog(string gbkBaseTitle, string sjisAppendTitle)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding cp936 = Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        Encoding cp932 = Encoding.GetEncoding(932, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

        byte[] baseBytes = BuildCatalogWithRawTitle("S4IC448 ", cp936.GetBytes(gbkBaseTitle), isAppend: false, packId: 0, ["SYSTEM4.BIN"]);
        byte[] appendBytes = BuildCatalogWithRawTitle("S4AC448 ", cp932.GetBytes(sjisAppendTitle), isAppend: true, packId: 1, ["$1$SC9999.BIN"]);

        Sys4AssetCatalog baseCatalog = Sys4AssetCatalog.Parse(baseBytes, "SYS4INI.BIN");
        Sys4AssetCatalog appendCatalog = Sys4AssetCatalog.Parse(appendBytes, "APPEND01.AAI");

        Assert.Equal(gbkBaseTitle, baseCatalog.GbkTitle);
        Assert.Equal(cp936.GetBytes(gbkBaseTitle), baseCatalog.RawTitleBytes.ToArray());

        // Strict title check still rejects mismatched titles when requested explicitly.
        Assert.Throws<InvalidDataException>(() => baseCatalog.MountAppend(appendCatalog, strictTitle: true));

        // Default MountAppend succeeds because the base title is GBK-translated and both belong to the S4 family.
        baseCatalog.MountAppend(appendCatalog);
        AssetEntry? mounted = baseCatalog.ResolveMountedName("$1$SC9999.BIN");
        Assert.NotNull(mounted);
        Assert.Equal(1, mounted!.PackId);
    }

    [Fact]
    public void MountAppendStillRejectsMismatchedUntranslatedJapaneseAsciiOrCrossFamilyAppends()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding cp932 = Encoding.GetEncoding(932, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

        // Two distinct native Japanese Shift-JIS games must still throw "append title mismatch".
        Sys4AssetCatalog himegari = Sys4AssetCatalog.Parse(
            BuildCatalogWithRawTitle("S4IC424 ", cp932.GetBytes("姫狩りダンジョンマイスター"), false, 0, ["SYSTEM4.BIN"]));
        Sys4AssetCatalog kamidoriAppend = Sys4AssetCatalog.Parse(
            BuildCatalogWithRawTitle("S4AC433 ", cp932.GetBytes("神採りアルケミーマイスター"), true, 1, ["$1$SC01.BIN"]));
        var jpMismatch = Assert.Throws<InvalidDataException>(() => himegari.MountAppend(kamidoriAppend));
        Assert.Contains("append title mismatch", jpMismatch.Message);

        // Two distinct ASCII titles must still throw "append title mismatch".
        Sys4AssetCatalog alpha = Sys4AssetCatalog.Parse(
            BuildCatalogWithRawTitle("S4IC424 ", Encoding.ASCII.GetBytes("GameAlpha"), false, 0, ["SYSTEM4.BIN"]));
        Sys4AssetCatalog betaAppend = Sys4AssetCatalog.Parse(
            BuildCatalogWithRawTitle("S4AC424 ", Encoding.ASCII.GetBytes("GameBeta"), true, 1, ["$1$SC01.BIN"]));
        var asciiMismatch = Assert.Throws<InvalidDataException>(() => alpha.MountAppend(betaAppend));
        Assert.Contains("append title mismatch", asciiMismatch.Message);

        // Cross-family (S4IC base + S3AC append) must throw even if base title is GBK-translated.
        Encoding cp936 = Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        Sys4AssetCatalog s4Gbk = Sys4AssetCatalog.Parse(
            BuildCatalogWithRawTitle("S4IC448 ", cp936.GetBytes("天结城堡大师"), false, 0, ["SYSTEM4.BIN"]));
        Sys4AssetCatalog s3Append = Sys4AssetCatalog.Parse(
            BuildCatalogWithRawTitle("S3AC324 ", cp932.GetBytes("戦女神２"), true, 1, ["$1$SC01.BIN"]));
        Assert.Throws<InvalidDataException>(() => s4Gbk.MountAppend(s3Append));
    }

    [Fact]
    public void Sys5MountAppendRejectsMismatchedJapaneseTitlesAndAllowsTranslatedBase()
    {
        static byte[] BuildSys5Catalog(string magic, string title, bool isAppend, int packId, string fileName)
        {
            // Expanded body: 1 archive (512-byte UTF-16LE name) + 1 file record (144 bytes: 128-byte UTF-16LE name + 4 uints).
            // Base catalog has an empty startup trailer (12 bytes of zeros: 0 fonts, 0 extra entries, etc. via ParseLeniently or minimal trailer).
            // Using S5IN (uncompressed base) or S5IC/S5AC (LZSS-compressed): use LiteralLzss with exact SYS5 header offsets.
            int bodySize = 4 + 512 + 4 + 144;
            byte[] expanded = new byte[bodySize];
            int p = 0;
            BinaryPrimitives.WriteUInt32LittleEndian(expanded.AsSpan(p, 4), 1); p += 4;
            Encoding.Unicode.GetBytes("DATA0.ALF").CopyTo(expanded, p); p += 512;
            BinaryPrimitives.WriteUInt32LittleEndian(expanded.AsSpan(p, 4), 1); p += 4;
            Encoding.Unicode.GetBytes(fileName).CopyTo(expanded, p);

            byte[] packed = LiteralLzss(expanded);
            int headerSize = isAppend ? 0x220 : 0x228;
            byte[] catalog = new byte[headerSize + packed.Length];
            Encoding.Unicode.GetBytes(magic).CopyTo(catalog, 0);
            Encoding.Unicode.GetBytes(title).CopyTo(catalog, 0x10);
            if (isAppend)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(catalog.AsSpan(0x210, 4), checked((uint)packId));
                BinaryPrimitives.WriteUInt32LittleEndian(catalog.AsSpan(0x214, 4), checked((uint)expanded.Length));
                BinaryPrimitives.WriteUInt32LittleEndian(catalog.AsSpan(0x21c, 4), checked((uint)packed.Length));
            }
            else
            {
                BinaryPrimitives.WriteUInt32LittleEndian(catalog.AsSpan(0x21c, 4), checked((uint)expanded.Length));
                BinaryPrimitives.WriteUInt32LittleEndian(catalog.AsSpan(0x224, 4), checked((uint)packed.Length));
            }
            packed.CopyTo(catalog, headerSize);
            return catalog;
        }

        // Two distinct native Japanese SYS5 games must throw "append title mismatch" (UTF-8 RawTitleBytes must not bypass).
        Sys4AssetCatalog jpBase = Sys4AssetCatalog.ParseLeniently(
            BuildSys5Catalog("S5IC500 ", "百千の定にかわたれし剋", false, 0, "SYSTEM5.BIN"), "SYS5INI.BIN", out _, out _);
        Sys4AssetCatalog jpOtherAppend = Sys4AssetCatalog.Parse(
            BuildSys5Catalog("S5AC500 ", "別のゲームタイトル", true, 1, "$1$SC01.BIN"), "APPEND01.AAI");
        var jpMismatch = Assert.Throws<InvalidDataException>(() => jpBase.MountAppend(jpOtherAppend));
        Assert.Contains("append title mismatch", jpMismatch.Message);

        // Chinese-translated SYS5 base + official Japanese SYS5 append mounts cleanly unless strictTitle is set.
        Sys4AssetCatalog cnBase = Sys4AssetCatalog.ParseLeniently(
            BuildSys5Catalog("S5IC500 ", "百千定数之黄昏时刻", false, 0, "SYSTEM5.BIN"), "SYS5INI.BIN", out _, out _);
        Sys4AssetCatalog jpAppend = Sys4AssetCatalog.Parse(
            BuildSys5Catalog("S5AC500 ", "百千の定にかわたれし剋", true, 1, "$1$SC01.BIN"), "APPEND01.AAI");
        Assert.Throws<InvalidDataException>(() => cnBase.MountAppend(jpAppend, strictTitle: true));
        cnBase.MountAppend(jpAppend);
    }

    // =========================================================================
    // 3. Late-SYS4 (4.82J / 4.85S) Direct2D / DirectWrite Fixes
    // =========================================================================

    [Fact]
    public void LateSys4D2DSurfacePoolIsolatesFromScriptSlotsEvictsOnWrapAndSweepsDeadSlots()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4485");
        var ops = new List<(int, Operand[])>
        {
            (0x384, [I(0), I(255), I(0x112233)]), // create solid brush 0
        };
        // Draw 100 ellipses (> D2DSurfacePoolCount == 96) to force wrap-around eviction.
        for (int i = 0; i < 100; i++)
            ops.Add((0x390, [I(5000 + i), I(0), F(10f), F(10f), F(4f), F(4f), F(0f)]));
        ops.Add((0x002, []));

        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(64, 64));
        // Seed script slot 900 (the old colliding pool start!) with distinctive pixels.
        graphics.CreateSurface(900, 2, 2);
        byte[] sentinel = [11, 22, 33, 255, 11, 22, 33, 255, 11, 22, 33, 255, 11, 22, 33, 255];
        graphics.ReplaceSurfacePixels(900, 2, 2, sentinel);

        var vm = new VirtualMachine(
            ScriptAssembler.Assemble(table, "D2D_POOL", ops, []),
            table, new RecordingWaits(), graphics: graphics, build: EngineBuilds.Age485S);
        vm.Run();
        Assert.Equal("exit", vm.HaltReason);

        // Script slot 900 must be 100% untouched.
        Assert.True(graphics.TryGetSurfaceRgba(900, out int sw, out int sh, out byte[] s900));
        Assert.Equal((2, 2), (sw, sh));
        Assert.Equal(sentinel, s900);

        // Every D2D object lives inside [D2DSurfacePoolStart, D2DSurfacePoolStart + D2DSurfacePoolCount).
        for (int i = 0; i < 100; i++)
        {
            Assert.True(vm.Gfx.TryGetSourceSlot(5000 + i, out int slot));
            Assert.InRange(slot, VirtualMachine.D2DSurfacePoolStart,
                VirtualMachine.D2DSurfacePoolStart + VirtualMachine.D2DSurfacePoolCount - 1);
        }
        Assert.Equal(VirtualMachine.D2DSurfacePoolCount,
            graphics.LiveSurfaceSlots().Count(s => s >= VirtualMachine.D2DSurfacePoolStart));

        // Erasing the retained objects and releasing a D2D resource sweeps and frees all dead D2D pool surfaces.
        var sweepOps = new List<(int, Operand[])>
        {
            (0x1f7, [I(5000), I(100)]), // gfx-elem-erase(5000, 100)
            (0x392, [I(0)]),            // d2d-release-resource(0) -> triggers SweepDeadSurfaceSlots
            (0x002, []),
        };
        var vm2 = new VirtualMachine(
            ScriptAssembler.Assemble(table, "D2D_SWEEP", sweepOps, []),
            table, new RecordingWaits(), graphics: graphics, build: EngineBuilds.Age485S);
        vm2.Run();
        Assert.Equal("exit", vm2.HaltReason);
        Assert.Equal(0, graphics.LiveSurfaceSlots().Count(s => s >= VirtualMachine.D2DSurfacePoolStart));

        // ReadSaveRecords(..., releaseAllSurfaces: true) must also reclaim D2D pool surfaces >= 2048.
        graphics.CreateSurface(VirtualMachine.D2DSurfacePoolStart, 4, 4);
        Assert.Contains(VirtualMachine.D2DSurfacePoolStart, graphics.LiveSurfaceSlots());
        graphics.ReadSaveRecords(graphics.State.CapturePersistenceSnapshot(), releaseAllSurfaces: true);
        Assert.DoesNotContain(VirtualMachine.D2DSurfacePoolStart, graphics.LiveSurfaceSlots());
    }

    [Fact]
    public void LateSys4D2DBitmapBrushSamplesSourceTexturePixelsInEllipseAndPolyline()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4485");
        var ops = new (int, Operand[])[]
        {
            (0x391, [I(1), I(10)]),                                         // bitmap brush 1 from surface slot 10
            (0x390, [I(6000), I(1), F(10f), F(10f), F(6f), F(6f), F(0f)]), // filled ellipse with bitmap brush
            (0x393, [I(6001), I(1), GF(0), GF(10), I(2), F(4f)]),          // polyline with bitmap brush
            (0x002, []),
        };

        var clock = new FrameClock();
        var graphics = new Graphics(null, clock, new Sys4LogicalCanvas(64, 64));
        // 2x2 source pattern: Red, Green, Blue, Yellow (no white pixels!).
        graphics.CreateSurface(10, 2, 2);
        graphics.ReplaceSurfacePixels(10, 2, 2, [
            255, 0, 0, 255,   0, 255, 0, 255,
            0, 0, 255, 255,   255, 255, 0, 255,
        ]);

        var vm = new VirtualMachine(
            ScriptAssembler.Assemble(table, "D2D_BMP", ops, []),
            table, new RecordingWaits(), graphics: graphics, build: EngineBuilds.Age485S);
        // Line from (0, 2) to (12, 2)
        vm.GlobalFloats[0] = BitConverter.SingleToInt32Bits(0f);
        vm.GlobalFloats[1] = BitConverter.SingleToInt32Bits(12f);
        vm.GlobalFloats[10] = BitConverter.SingleToInt32Bits(2f);
        vm.GlobalFloats[11] = BitConverter.SingleToInt32Bits(2f);
        vm.Run();
        Assert.Equal("exit", vm.HaltReason);

        foreach (long handle in new[] { 6000L, 6001L })
        {
            Assert.True(vm.Gfx.TryGetSourceSlot(handle, out int slot));
            Assert.True(graphics.TryGetSurfaceRgba(slot, out int w, out int h, out byte[] px));
            var colors = new HashSet<(byte R, byte G, byte B)>();
            for (int i = 0; i < w * h; i++)
            {
                if (px[i * 4 + 3] == 0) continue;
                colors.Add((px[i * 4], px[i * 4 + 1], px[i * 4 + 2]));
            }
            Assert.DoesNotContain(((byte)255, (byte)255, (byte)255), colors);
            Assert.Contains(((byte)255, (byte)0, (byte)0), colors);
            Assert.Contains(((byte)0, (byte)255, (byte)0), colors);
            Assert.Contains(((byte)0, (byte)0, (byte)255), colors);
            Assert.Contains(((byte)255, (byte)255, (byte)0), colors);
        }
    }

    [Fact]
    public void LateSys4D2DReleaseResourceDoesNotCrossDeleteOtherNamespaces()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4485");
        string[] strings = ["", "AB", "CD"];
        var ops = new (int, Operand[])[]
        {
            (0x384, [I(0), I(255), I(0xff0000)]),                          // Brush 0 (red)
            (0x387, [I(0), S(0), F(16f), I(400), I(5), I(0), I(0), I(0)]), // Format 0 (16px)
            (0x389, [I(0), I(0), F(80f), F(32f), S(1), I(0)]),             // Layout 0 using Format 0
            (0x392, [I(0)]),                                               // Releases Layout 0 only (LIFO), preserving Brush 0 + Format 0
            (0x389, [I(1), I(0), F(80f), F(32f), S(2), I(0)]),             // Layout 1 referencing surviving Format 0
            (0x38f, [I(6100), I(0), I(1), F(0f), F(0f), I(0)]),            // Draw Layout 1 with surviving Brush 0
            (0x002, []),
        };

        var vm = TestText.Vm(
            ScriptAssembler.Assemble(table, "D2D_RELEASE", ops, strings),
            table, new RecordingWaits(), TestText.Glyphs(TestText.Fixed(16, 8)), EngineBuilds.Age485S);
        vm.Run();
        Assert.Equal("exit", vm.HaltReason);

        Assert.True(vm.Gfx.TryGetSourceSlot(6100, out int slot));
        Assert.True(vm.Graphics.TryGetSurfaceRgba(slot, out int w, out int h, out byte[] px));
        bool sawRed = false;
        for (int i = 0; i < w * h; i++)
        {
            if (px[i * 4 + 3] > 0)
            {
                Assert.Equal((255, 0, 0), (px[i * 4], px[i * 4 + 1], px[i * 4 + 2]));
                sawRed = true;
            }
        }
        Assert.True(sawRed, "Expected Brush 0 (red) and Format 0 to survive releasing Layout 0.");
    }

    [Fact]
    public void LateSys4D2DTextLayoutHonorsAlphaAlignmentWrappingAndStrokedEllipse()
    {
        OpcodeTable table = OpcodeTableJson.LoadEmbedded("SYS4485");
        string[] strings = ["", "AB\nCD"];
        var ops = new (int, Operand[])[]
        {
            (0x384, [I(1), I(128), I(0x00ff00)]),                          // Semi-transparent green brush (alpha = 128)
            (0x387, [I(1), S(0), F(16f), I(400), I(5), I(0), I(0), I(0)]), // Format 1 (16px)
            (0x388, [I(1), I(1), I(1)]),                                   // TextAlign = 1 (Right), ParagraphAlign = 1 (Bottom)
            (0x389, [I(1), I(1), F(128f), F(80f), S(1), I(0)]),            // 128x80 layout with explicit newline "AB\nCD"
            (0x38f, [I(6200), I(1), I(1), F(0f), F(0f), I(0)]),            // Draw text layout
            (0x390, [I(6201), I(1), F(30f), F(30f), F(20f), F(20f), F(4f)]), // Stroked ellipse ring (strokeW = 4)
            (0x002, []),
        };

        var vm = TestText.Vm(
            ScriptAssembler.Assemble(table, "D2D_TEXT_ELLIPSE", ops, strings),
            table, new RecordingWaits(), TestText.Glyphs(TestText.Fixed(16, 8)), EngineBuilds.Age485S);
        vm.Run();
        Assert.Equal("exit", vm.HaltReason);

        // Verify text layout: alpha=128, right-aligned (x >= 64), bottom-aligned (y >= 32), two distinct rows.
        Assert.True(vm.Gfx.TryGetSourceSlot(6200, out int textSlot));
        Assert.True(vm.Graphics.TryGetSurfaceRgba(textSlot, out int tw, out int th, out byte[] tpx));
        int minX = tw, minY = th, maxX = -1, maxY = -1;
        byte maxAlpha = 0;
        var inkedRows = new List<int>();
        for (int y = 0; y < th; y++)
        {
            bool rowHasInk = false;
            for (int x = 0; x < tw; x++)
            {
                int idx = (y * tw + x) * 4;
                byte a = tpx[idx + 3];
                if (a == 0) continue;
                rowHasInk = true;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
                if (a > maxAlpha) maxAlpha = a;
            }
            if (rowHasInk) inkedRows.Add(y);
        }
        Assert.True(minX >= 64, $"Expected Right alignment (minX >= 64), got {minX}.");
        Assert.True(minY >= 32, $"Expected Bottom alignment (minY >= 32), got {minY}.");
        Assert.InRange(maxAlpha, (byte)120, (byte)132);
        // Two lines separated by lineStep (~20px) -> vertical span must exceed a single 16px line.
        Assert.True(maxY - minY >= 24, $"Expected two wrapped lines (vertical span >= 24), got {maxY - minY}.");

        // Verify stroked ellipse: center is hollow (alpha == 0) while ring at radius rx is inked (alpha == 128).
        Assert.True(vm.Gfx.TryGetSourceSlot(6201, out int ellSlot));
        Assert.True(vm.Graphics.TryGetSurfaceRgba(ellSlot, out int ew, out int eh, out byte[] epx));
        int centerIdx = ((eh / 2) * ew + (ew / 2)) * 4;
        Assert.Equal(0, epx[centerIdx + 3]);
        bool ringHasInk = false;
        for (int x = ew - 6; x < ew; x++)
        {
            int idx = ((eh / 2) * ew + x) * 4;
            if (epx[idx + 3] == 128) { ringHasInk = true; break; }
        }
        Assert.True(ringHasInk, "Expected stroked ellipse outer ring to contain alpha=128 pixels.");
    }

    // =========================================================================
    // 4. CONFIG.BIN Sample Text Preview Blank After op 0x301 Rewind
    // =========================================================================

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    public void ConfigPreviewLayoutNineRemainsVisibleAfterOp301Rewind(int messageDelayMs)
    {
        OpcodeTable table = OpcodeTableJson.Load(Paths.OpcodesJson, "SYS4448");
        string[] strings = ["テスト"];
        var ops = new (int, Operand[])[]
        {
            (0x070, [I(9), I(400), I(120), I(40), I(40)]), // define layout 9 (CONFIG sample preview slot)
            (0x080, [I(9)]),                               // select layout 9 as current (like CONFIG.BIN)
            (0x213, [I(9), I(200), I(64)]),                // bind handles 200..263
            (0x075, [I(16)]),                              // font size 16
            (0x1b5, [I(messageDelayMs)]),                  // message speed
            (0x06e, [I(0), S(0)]),                         // show sample text
            (0x301, [I(9)]),                               // CONFIG rewind layout 9 while _scene.Reveal == null
            (0x002, []),
        };

        var host = new CompletingRevealHost();
        VirtualMachine vm = TestText.Vm(
            ScriptAssembler.Assemble(table, "CONFIG_PREVIEW", ops, strings),
            table, host, TestText.Glyphs(TestText.Fixed(20, 10)), EngineBuilds.Age448I);
        vm.Run();
        Assert.Equal("exit", vm.HaltReason);

        int boundGlyphs = Enumerable.Range(200, 64).Count(handle => vm.Gfx.TryGet(handle) != null);
        Assert.Equal(3, boundGlyphs);
    }

    private sealed class CompletingRevealHost : RecordingWaits, IInputAndWaits
    {
        void IInputAndWaits.WaitForTextReveal(GfxState gfx, TextManager text)
        {
            text.CompleteReveal();
            while (text.ServiceReveal(gfx) != null) { }
        }
    }

    // =========================================================================
    // 5. ExtendedFaceGlyphRasterizer CP936 Guard vs EUDC PUA
    // =========================================================================

    [Fact]
    public void ExtendedFaceRasterizerDoesNotHijackGbkHanziUnderCp936ButPreservesEudcPua()
    {
        var recording = new RecordingFaceRasterizer();
        var rasterizer = new ExtendedFaceGlyphRasterizer(recording, "AGE Extend");

        int prevCodePage = Sys4TextEncoding.ActiveCodePage;
        try
        {
            // Under CP936: raw GBK code 0xF1A2 ('齄') MUST NOT route to "AGE Extend".
            Sys4TextEncoding.SetActiveCodePage(936);
            Assert.False(ExtendedFaceGlyphRasterizer.IsExtended((ushort)0xF1A2));
            var gbkHanzi = new GlyphRasterRequest("Noto Sans SC", 24, 0, 400, '齄', 0xF1A2,
                GlyphRasterPolicy.PortableUnicode, true);
            Assert.False(ExtendedFaceGlyphRasterizer.IsExtended(gbkHanzi));
            rasterizer.Rasterize(gbkHanzi);
            Assert.Equal(["Noto Sans SC"], recording.RequestedFaces);

            // Under CP936: genuine Shift-JIS EUDC PUA scalar U+E001 STILL routes to "AGE Extend".
            recording.RequestedFaces.Clear();
            var eudcPua = new GlyphRasterRequest("Noto Sans SC", 24, 0, 400, 0xE001, 0xF041,
                GlyphRasterPolicy.PortableUnicode, true);
            Assert.True(ExtendedFaceGlyphRasterizer.IsExtended(eudcPua));
            rasterizer.Rasterize(eudcPua);
            Assert.Contains("AGE Extend", recording.RequestedFaces);

            // Under CP932: raw code 0xF040 routes to "AGE Extend" as before.
            recording.RequestedFaces.Clear();
            Sys4TextEncoding.SetActiveCodePage(932);
            Assert.True(ExtendedFaceGlyphRasterizer.IsExtended((ushort)0xF040));
            var cp932Eudc = new GlyphRasterRequest("ＭＳ ゴシック", 24, 0, 400, 0xE000, 0xF040,
                GlyphRasterPolicy.NativeCp932Gray4, true);
            rasterizer.Rasterize(cp932Eudc);
            Assert.Contains("AGE Extend", recording.RequestedFaces);
        }
        finally
        {
            Sys4TextEncoding.SetActiveCodePage(prevCodePage);
        }
    }

    private sealed class RecordingFaceRasterizer : IGlyphMaskRasterizer
    {
        public readonly List<string> RequestedFaces = [];

        public GlyphMask Rasterize(GlyphRasterRequest request)
        {
            RequestedFaces.Add(request.FontFace);
            return new GlyphMask(12, 20, 12, 0, 20, 20, 0, 20, 24, new byte[12 * 20], 20);
        }
    }

    // =========================================================================
    // 6. Chinese Kinsoku Line-Wrapping + AspectMode Proportional Latin Widening
    // =========================================================================

    [Fact]
    public void ChineseKinsokuKeepsClosingPunctuationOnOverflowingLineUnderCp936AndWordMai()
    {
        var style = AdvTextStyle.Default with { PrimaryFontSize = 20, LineSpacing = 0 };
        var engine = new RetainedGlyphLayoutEngine(TestText.Unicode(20, 10), lineEnd: LineEndCharacters.FixedThree);

        int prevCodePage = Sys4TextEncoding.ActiveCodePage;
        try
        {
            // Case A: CP936 GBK mode — 3 full-width cells (width = 60px), 4th char is Chinese punctuation.
            Sys4TextEncoding.SetActiveCodePage(936);
            LineEndCharacters catalogRules = LineEndCharacters.Of(["，", "。"]);
            Assert.NotEmpty(catalogRules.Codes);

            foreach (string punct in new[] { "，", "。", "！", "？", "》" })
            {
                string text = "测试中" + punct + "下";
                var image = new RgbaImage(120, 60, new byte[120 * 60 * 4]);
                IReadOnlyList<GlyphRasterRequest> requests = ImmediateSurfaceTextRenderer.CreateRequests(
                    text, style, GlyphRasterPolicy.PortableUnicode);

                GlyphTextLayoutResult result = engine.Render(
                    image,
                    new GlyphTextLayoutOptions(0, 0, 0, 60, 60, true, style),
                    requests);

                Assert.Equal(5, result.Records.Count);
                Assert.Equal(0, result.Records[3].Top);  // punctuation stays on row 0 (does not dangle at line start)
                Assert.True(result.Records[4].Top > 0);  // following character wraps onto row 1
                Assert.Equal(0, result.Records[4].Left);
            }

            // Case B: mai/word.mai mode (ActiveCodePage == 932, IsWordMaiActive == true).
            byte[] wordMai = new byte[0x10000];
            foreach (char ch in "测试中，。！？》下") wordMai[ch] = 1;
            Sys4TextEncoding.SetWordMaiTable(wordMai);
            Assert.True(Sys4TextEncoding.IsWordMaiActive);

            var wmImage = new RgbaImage(120, 60, new byte[120 * 60 * 4]);
            IReadOnlyList<GlyphRasterRequest> wmRequests = ImmediateSurfaceTextRenderer.CreateRequests(
                "测试中！下", style, GlyphRasterPolicy.PortableUnicode);
            GlyphTextLayoutResult wmResult = engine.Render(
                wmImage,
                new GlyphTextLayoutOptions(0, 0, 0, 60, 60, true, style),
                wmRequests);

            Assert.Equal(5, wmResult.Records.Count);
            Assert.Equal(0, wmResult.Records[3].Top);
            Assert.True(wmResult.Records[4].Top > 0);
        }
        finally
        {
            Sys4TextEncoding.ClearWordMaiTable();
            Sys4TextEncoding.SetActiveCodePage(prevCodePage);
        }
    }

    [Fact]
    public void AspectModeWidensOverwidePortableUnicodeLatinGlyphsWhilePreservingNativeCp932Cells()
    {
        var style = AdvTextStyle.Default with
        {
            PrimaryFontSize = 20,
            AspectMode = 1,
            FontFace = "Noto Sans",
        };
        var engine = new RetainedGlyphLayoutEngine(new WideLatinRasterizer());

        // PortableUnicode: 'M' and 'W' ink is 16px wide (originX 1, advance 17) vs half-em 10px -> widens so glyphs do not overlap.
        var unicodeImage = new RgbaImage(100, 30, new byte[100 * 30 * 4]);
        IReadOnlyList<GlyphRasterRequest> unicodeGlyphs = ImmediateSurfaceTextRenderer.CreateRequests(
            "MW", style, GlyphRasterPolicy.PortableUnicode);
        GlyphTextLayoutResult unicodeResult = engine.Render(
            unicodeImage,
            new GlyphTextLayoutOptions(0, 0, 0, 100, 30, true, style),
            unicodeGlyphs);

        Assert.Equal(2, unicodeResult.Records.Count);
        Assert.True(unicodeResult.Records[1].Left >= unicodeResult.Records[0].Left + 16,
            $"Expected widened Latin advance >= 16 to avoid overlap, got {unicodeResult.Records[1].Left - unicodeResult.Records[0].Left}.");
        Assert.True(unicodeResult.Records[1].Left <= unicodeResult.Records[0].Left + 20);

        // NativeCp932Gray4: preserves exact native half-cell step (10px).
        var nativeImage = new RgbaImage(100, 30, new byte[100 * 30 * 4]);
        IReadOnlyList<GlyphRasterRequest> nativeGlyphs = ImmediateSurfaceTextRenderer.CreateRequests(
            "MW", style, GlyphRasterPolicy.NativeCp932Gray4);
        GlyphTextLayoutResult nativeResult = engine.Render(
            nativeImage,
            new GlyphTextLayoutOptions(0, 0, 0, 100, 30, true, style),
            nativeGlyphs);

        Assert.Equal(2, nativeResult.Records.Count);
        Assert.Equal(10, nativeResult.Records[1].Left - nativeResult.Records[0].Left);
    }

    [Fact]
    public void GlyphRoomMatchesRenderAdvanceForWideProportionalAspectModePresentedText()
    {
        var style = AdvTextStyle.Default with
        {
            PrimaryFontSize = 20,
            AspectMode = 1,
            FontFace = "Noto Sans",
        };
        var engine = new RetainedGlyphLayoutEngine(new WideLatinRasterizer());
        const string text = "MM MM";
        IReadOnlyList<GlyphRasterRequest> requests = ImmediateSurfaceTextRenderer.CreateRequests(
            text, style, GlyphRasterPolicy.PortableUnicode);

        // Room.Of must return the exact same widened advance as Render (not un-widened half-cell 10).
        GlyphRoom room = engine.Room(style, GlyphRasterPolicy.PortableUnicode, antialias: false);
        (int roomAdv, int roomWidth) = room.Of(requests[0]);
        Assert.Equal(17, roomAdv);
        Assert.Equal(17, roomWidth);

        // With RightBound=40 and 17px-wide 'M' glyphs, two 'M's = 34px fit, but four 'M's = 68px must wrap!
        // Previously Room.Of reported 10px so the planner kept all 4 on one line and Render overran RightBound=40.
        bool[] opps = PresentedLineBreaks.Opportunities(text, LineBreakMode.Words);
        PresentedRunPlacement placement = PresentedTextPlacement.Place(
            text, opps, requests, room,
            cursorX: 0, lineOriginX: 0, rightBound: 40,
            TextAlign.Start, TextFit.None, source: null, sourceRows: 0, minFitScale: 1.0);

        Assert.NotEmpty(placement.Plan.BreaksBefore);
        var image = new RgbaImage(80, 60, new byte[80 * 60 * 4]);
        GlyphTextLayoutResult rendered = engine.Render(
            image,
            new GlyphTextLayoutOptions(0, 0, 0, RightBound: int.MaxValue, BottomBound: 60,
                                       WrapHorizontally: false, style,
                                       LineBreaksBefore: placement.Plan.BreaksBefore,
                                       RowShiftsX: placement.RowShiftsX),
            placement.Plan.Glyphs);
        Assert.All(rendered.Records, rec => Assert.True(rec.Left + rec.Width <= 40,
            $"Glyph at x={rec.Left} w={rec.Width} overran planned RightBound=40."));
    }

    private sealed class WideLatinRasterizer : IGlyphMaskRasterizer
    {
        public GlyphMask Rasterize(GlyphRasterRequest request)
        {
            if (request.FontFace == AspectFontRealization.ReferenceFace)
                return new GlyphMask(18, 20, 20, 1, 20, 20, 0, 20, 20, Enumerable.Repeat((byte)16, 20 * 20).ToArray(), 20);
            // Wide proportional Latin 'M'/'W': 16px ink width, originX=1, cellAdvanceX=17 (exceeds halfCell=10).
            return new GlyphMask(16, 20, 16, 1, 20, 17, 0, 17, 20, Enumerable.Repeat((byte)16, 16 * 20).ToArray(), 20);
        }
    }

    // =========================================================================
    // 7. soukai1 (4.13C) Cold Reload Black Background Fix
    // =========================================================================

    [Fact]
    public void ColdReloadRestoresVisibleAssetBackedUnflaggedSlotOverBlankRenderTarget()
    {
        // Build a synthetic catalog with EV019A.AGF at resource index 47 and UNUSED.AGF at resource index 48.
        var fileNames = new string[49];
        for (int i = 0; i < fileNames.Length; i++) fileNames[i] = $"PAD{i:D2}.BIN";
        fileNames[47] = "EV019A.AGF";
        fileNames[48] = "UNUSED.AGF";
        Sys4AssetCatalog catalog = Sys4AssetCatalog.Parse(SyntheticCatalog.Build(fileNames, "S4IC413 ", "soukai1"));

        byte[] blueAgf = BuildSolidAgf24(4, 4, r: 0x10, g: 0x80, b: 0xF0);
        byte[] greenAgf = BuildSolidAgf24(4, 4, r: 0x00, g: 0xEE, b: 0x20);
        var store = new CountingMemoryAssetStore(new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["EV019A.AGF"] = blueAgf,
            ["UNUSED.AGF"] = greenAgf,
        });
        var resources = new ResourceMap(catalog, store);
        var canvas = new Sys4LogicalCanvas(16, 16);

        // Session 1: reproduce SYSTEM4.BIN blank kind-2 slot 0 + SC0100.BIN loading EV019A.AGF into slot 0 without op 0x258.
        var liveClock = new FrameClock();
        var liveGraphics = new Graphics(resources, liveClock, canvas);
        liveGraphics.CreateSurface(0, 16, 16, kind: 2);
        Assert.Null(liveGraphics.LoadSurface(0, 47, -1));   // EV019A.AGF into slot 0, ReloadOnRestore stays false
        Assert.Null(liveGraphics.LoadSurface(2, 48, -1));   // UNUSED.AGF into slot 2, unreferenced and unflagged
        liveGraphics.State.SnapshotSurfaceRecords();        // page op 0x71
        liveGraphics.State.BindDraw(10010, 0, 0, 0, 4, 4, 0, 0);
        liveGraphics.State.SnapshotVisibleObjects(10010);

        NativeNumberedSaveState baseState = NativeNumberedSaveCodec.Empty(
            [new NativeSavedScriptFrame(0, 0x400, [], -1, -1)]);
        NativeNumberedSaveState saved = liveGraphics.WriteSaveRecords(baseState, NativeGfxSaveLayout.BaseRecordSize, []);
        GfxPersistenceSnapshot decoded = NativeGfxPersistenceCodec.Decode(saved);

        GfxSurfacePersistenceState savedSlot0 = Assert.Single(decoded.Surfaces, s => s.Slot == 0);
        Assert.Equal(47, savedSlot0.ResourceId);
        Assert.False(savedSlot0.ReloadOnRestore);

        // Session 2 (Cold boot): SYSTEM4.BIN allocates a fresh blank opaque-black kind-2 render target in slot 0.
        var coldClock = new FrameClock();
        var coldGraphics = new Graphics(resources, coldClock, canvas);
        coldGraphics.CreateSurface(0, 16, 16, kind: 2);
        byte[] black = new byte[16 * 16 * 4];
        for (int i = 0; i < 16 * 16; i++) black[i * 4 + 3] = 255;
        coldGraphics.ReplaceSurfacePixels(0, 16, 16, black);

        int unusedReadsBefore = store.ReadCount("UNUSED.AGF");
        coldGraphics.ReadSaveRecords(decoded, releaseAllSurfaces: false);

        // Unreferenced unflagged slot 2 must NOT be needlessly reloaded (preserves native AutoFreeTex semantics).
        Assert.Equal(unusedReadsBefore, store.ReadCount("UNUSED.AGF"));

        // Visible object 10010's backing slot 0 MUST have reloaded EV019A.AGF and rendered bright blue, NOT black!
        var renderer = new ReferenceRenderer(canvas);
        renderer.Draw(coldGraphics.LowerFrame(0));
        int off = (1 * 16 + 1) * 4;
        Assert.Equal((0x10, 0x80, 0xF0, 0xFF),
            (renderer.Pixels[off], renderer.Pixels[off + 1], renderer.Pixels[off + 2], renderer.Pixels[off + 3]));
    }

    // =========================================================================
    // Helpers
    // =========================================================================

    private sealed class CountingMemoryAssetStore(Dictionary<string, byte[]> files) : IAssetStore
    {
        private readonly ConcurrentDictionary<string, int> _reads = new(StringComparer.OrdinalIgnoreCase);

        public int ReadCount(string name) => _reads.GetValueOrDefault(name);

        public Stream Open(AssetEntry entry) => new MemoryStream(ReadAll(entry), writable: false);

        public byte[] ReadAll(AssetEntry entry)
        {
            _reads.AddOrUpdate(entry.Name, 1, (_, n) => n + 1);
            return files[entry.Name];
        }
    }

    private static byte[] BuildRawScript(OpcodeTable table, params byte[][] rawStrings)
    {
        int argc6e = table.Argc(0x6e);
        int codeLen = rawStrings.Length * (1 + 2 * argc6e) + 1;
        var strDwords = new List<uint>();
        var strOffsets = new int[rawStrings.Length];
        for (int i = 0; i < rawStrings.Length; i++)
        {
            strOffsets[i] = codeLen + strDwords.Count;
            byte[] s = rawStrings[i];
            int padded = ((s.Length + 1) + 3) & ~3;
            byte[] buf = new byte[padded];
            s.CopyTo(buf, 0);
            for (int b = 0; b < padded; b += 4)
                strDwords.Add(BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(b, 4)) ^ 0xFFFF_FFFFu);
        }

        var body = new List<uint>(codeLen + strDwords.Count);
        for (int i = 0; i < rawStrings.Length; i++)
        {
            body.Add(0x6eu);
            for (int a = 0; a < argc6e; a++)
            {
                body.Add(a == 0 ? 2u : 0u);
                body.Add(a == 0 ? (uint)strOffsets[i] : 0u);
            }
        }
        body.Add(0x02u);
        body.AddRange(strDwords);

        byte[] result = new byte[0x3c + body.Count * 4];
        Encoding.ASCII.GetBytes("SYS4415 ").CopyTo(result, 0);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 + 8 * 4, 4), codeLen);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 + 10 * 4, 4), codeLen);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 + 12 * 4, 4), codeLen);
        for (int i = 0; i < body.Count; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(0x3c + i * 4, 4), body[i]);
        return result;
    }

    private static byte[] BuildCatalogWithRawTitle(string magic, byte[] rawTitle, bool isAppend, int packId, IReadOnlyList<string> fileNames)
    {
        byte[] expanded = SyntheticCatalog.Expanded([], includeTrailer: !isAppend, fileNames: fileNames);
        byte[] packed = LiteralLzss(expanded);
        int headerSize = isAppend ? 0x118 : 0x138;
        var catalog = new byte[headerSize + packed.Length];
        Encoding.ASCII.GetBytes(magic).CopyTo(catalog, 0);
        rawTitle.CopyTo(catalog, 8);
        if (isAppend)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(catalog.AsSpan(0x108, 4), checked((uint)packId));
            BinaryPrimitives.WriteUInt32LittleEndian(catalog.AsSpan(0x110, 4), checked((uint)expanded.Length));
            BinaryPrimitives.WriteUInt32LittleEndian(catalog.AsSpan(0x114, 4), checked((uint)packed.Length));
        }
        else
        {
            BinaryPrimitives.WriteUInt32LittleEndian(catalog.AsSpan(0x12c, 4), checked((uint)expanded.Length));
            BinaryPrimitives.WriteUInt32LittleEndian(catalog.AsSpan(0x134, 4), checked((uint)packed.Length));
        }
        packed.CopyTo(catalog, headerSize);
        return catalog;
    }

    private static byte[] LiteralLzss(byte[] source)
    {
        var packed = new List<byte>();
        for (int offset = 0; offset < source.Length;)
        {
            int count = Math.Min(8, source.Length - offset);
            packed.Add((byte)((1 << count) - 1));
            for (int i = 0; i < count; i++) packed.Add(source[offset++]);
        }
        return packed.ToArray();
    }

    private static byte[] BuildSolidAgf24(int width, int height, byte r, byte g, byte b)
    {
        int stride = ((width * 3) + 3) & ~3;
        var pixels = new byte[stride * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int p = y * stride + x * 3;
                pixels[p] = b;
                pixels[p + 1] = g;
                pixels[p + 2] = r;
            }
        var info = new byte[0x38];
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(0x14), width);
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(0x18), height);
        BinaryPrimitives.WriteInt16LittleEndian(info.AsSpan(0x1c), 1);
        BinaryPrimitives.WriteInt16LittleEndian(info.AsSpan(0x1e), 24);

        var file = new byte[0x18 + info.Length + 12 + pixels.Length];
        "ACGF"u8.CopyTo(file);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(0x0c), info.Length);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(0x14), info.Length);
        info.CopyTo(file, 0x18);
        int q = 0x18 + info.Length;
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(q + 4), pixels.Length);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(q + 8), pixels.Length);
        pixels.CopyTo(file, q + 12);
        return file;
    }

    [Fact]
    public void Sys4LoaderRescuesUntranslatedShiftJisScriptWhenCp936ActiveWithoutHurtingGbk()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding cp932 = Encoding.GetEncoding(932);
        Encoding cp936 = Encoding.GetEncoding(936);

        // Build two valid minimal SYS4 scripts with raw XOR-0xFF inline string pools:
        // 1) Untranslated Japanese script (Shift-JIS, like an archive DATA1.ALF script missing from a CP936 patch).
        byte[] jpBytes = BuildSingleStringSys4Script(cp932.GetBytes("チュートリアルを開始します。操作方法を確認してください。"));
        // 2) Translated Chinese script (GBK, including characters from both GB2312 L1 and GBK/3 Traditional range).
        byte[] cnBytes = BuildSingleStringSys4Script(cp936.GetBytes("威斯海德的魔导巧壳部队准备出击，騎士団前进！"));

        int prevCp = Sys4TextEncoding.ActiveCodePage;
        OpcodeTable table = OpcodeTableJson.Load(Paths.OpcodesJson);
        try
        {
            Sys4TextEncoding.SetActiveCodePage(936);
            Script jpScript = Sys4Loader.Parse(jpBytes, table, "TUTORIAL.BIN");
            Script cnScript = Sys4Loader.Parse(cnBytes, table, "SC0000.BIN");

            Assert.Contains("チュートリアルを開始します。", jpScript.Strings.Values.Single());
            Assert.Contains("威斯海德的魔导巧壳部队准备出击，騎士団前进！", cnScript.Strings.Values.Single());

            // 3) GBK-majority script with `僅僅` (83 48 83 48), Traditional Chinese `偵測設備` (82 C9 9C 79 D4 4F 82 E4),
            //    AND an untranslated Shift-JIS UI label `セーブ` (83 5A 81 5B 83 75):
            //    `僅僅` and `偵測設備` MUST stay CP936 while `セーブ` rescues cleanly to `セーブ` (never `僙乕僽`)!
            byte[] gbkExtBytes = cp936.GetBytes("僅僅");
            Assert.Equal([0x83, 0x48, 0x83, 0x48], gbkExtBytes);
            byte[] tradCnBytes = cp936.GetBytes("偵測設備");
            Assert.Equal([0x82, 0xC9, 0x9C, 0x79, 0xD4, 0x4F, 0x82, 0xE4], tradCnBytes);
            byte[] saveLabelSjis = cp932.GetBytes("セーブ");
            Assert.Equal([0x83, 0x5A, 0x81, 0x5B, 0x83, 0x75], saveLabelSjis);
            byte[] cnWithExtAndSave = BuildRawScript(
                table,
                cp936.GetBytes("中文对话内容测试"),
                cp936.GetBytes("更多的汉化文本行"),
                gbkExtBytes,
                tradCnBytes,
                saveLabelSjis);
            Script cnExtScript = Sys4Loader.Parse(cnWithExtAndSave, table, "SC0001.BIN");
            Assert.Contains("僅僅", cnExtScript.Strings.Values);
            Assert.DoesNotContain("ォォ", cnExtScript.Strings.Values);
            Assert.Contains("偵測設備", cnExtScript.Strings.Values);
            Assert.Contains("セーブ", cnExtScript.Strings.Values);
            Assert.DoesNotContain("僙乕僽", cnExtScript.Strings.Values);

            byte[] standaloneExt = BuildRawScript(table, gbkExtBytes);
            Script standaloneExtScript = Sys4Loader.Parse(standaloneExt, table, "SC0002.BIN");
            Assert.Equal("僅僅", standaloneExtScript.Strings.Values.Single());

            // 4) Mixed script (mostly untranslated Shift-JIS with one translated GBK Chinese string):
            //    Japanese lines decode as CP932 while the GBK Chinese string preserves CP936!
            byte[] mixed = BuildRawScript(
                table,
                cp932.GetBytes("システムメニューを開きます。"),
                cp932.GetBytes("設定を保存してもよろしいですか？"),
                cp936.GetBytes("已保存中文设置"));
            Script mixedScript = Sys4Loader.Parse(mixed, table, "MIXED.BIN");
            Assert.Contains("システムメニューを開きます。", mixedScript.Strings.Values);
            Assert.Contains("設定を保存してもよろしいですか？", mixedScript.Strings.Values);
            Assert.Contains("已保存中文设置", mixedScript.Strings.Values);
        }
        finally
        {
            Sys4TextEncoding.SetActiveCodePage(prevCp);
        }
    }

    [Fact]
    public void MountAppendRejectsUnrelatedShiftJisAppendEvenInCp936Mode()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding cp932 = Encoding.GetEncoding(932);
        byte[] veritaCatalogBytes = BuildCatalogWithRawTitle(
            "S4IC413 ", cp932.GetBytes("戦女神VERITA"), isAppend: false, packId: 0, ["BASE.BIN"]);
        byte[] unrelatedAppendBytes = BuildCatalogWithRawTitle(
            "S4AC413 ", cp932.GetBytes("神採りアルケミーマイスター"), isAppend: true, packId: 1, ["WRONG.BIN"]);

        int prevCp = Sys4TextEncoding.ActiveCodePage;
        try
        {
            Sys4TextEncoding.SetActiveCodePage(936);
            Sys4AssetCatalog baseCat = Sys4AssetCatalog.Parse(veritaCatalogBytes, "SYS4INI.BIN");
            Sys4AssetCatalog unrelatedAppend = Sys4AssetCatalog.Parse(unrelatedAppendBytes, "APPEND01.AAI");

            // Neither catalog header title is translated — an unrelated game's append pack MUST be rejected!
            Assert.Throws<InvalidDataException>(() => baseCat.MountAppend(unrelatedAppend));
        }
        finally
        {
            Sys4TextEncoding.SetActiveCodePage(prevCp);
        }
    }

    [Fact]
    public void GameTextEntryValidatesByEncodedBytesAndActiveCodePageAcrossProfiles()
    {
        int prevCp = Sys4TextEncoding.ActiveCodePage;
        try
        {
            GameTextEntry himegari = GameProfileRegistry.BuiltIn.Find("himegari")!.TextEntry;
            GameTextEntry arterial = GameProfileRegistry.BuiltIn.Find("arterial")!.TextEntry;
            GameTextEntry amayui = GameProfileRegistry.BuiltIn.Find("amayui")!.TextEntry;

            // CP932: 8 full-width chars (16 bytes) valid; 9 full-width chars (18 bytes) TooLong; ASCII NonDoubleByte.
            Sys4TextEncoding.SetActiveCodePage(932);
            Assert.Equal(FullwidthTextValidationError.None, himegari.Check("あいうえおかきく").Error);
            Assert.Equal(FullwidthTextValidationError.TooLong, himegari.Check("あいうえおかきくけ").Error);
            Assert.Equal(FullwidthTextValidationError.NonDoubleByteCharacter, himegari.Check("abc").Error);
            Assert.Equal(FullwidthTextValidationError.None, arterial.Check("123456789012345678901234").Error);
            Assert.Equal(FullwidthTextValidationError.TooLong, arterial.Check("1234567890123456789012345").Error);

            // Amayui width rule with MaxCharacters=18 allows 18 full-width chars (must not clip at 16).
            GameTextEntry amayui18 = amayui.WithMaxCharacters(18);
            string eighteenFullwidth = new string('あ', 18);
            Assert.Equal(eighteenFullwidth, amayui18.Check(eighteenFullwidth).Text);
            Assert.Equal(eighteenFullwidth, amayui18.Check(eighteenFullwidth + "い").Text);

            // CP936: 8 Simplified Chinese chars (16 GBK bytes) valid; 9 Simplified Chinese chars (18 bytes) TooLong!
            Sys4TextEncoding.SetActiveCodePage(936);
            Assert.Equal(FullwidthTextValidationError.None, himegari.Check("战女神零汉化测试").Error);
            Assert.Equal(FullwidthTextValidationError.TooLong, himegari.Check("战女神零汉化测试超").Error);
            Assert.Equal(FullwidthTextValidationError.NonDoubleByteCharacter, himegari.Check("战女神a").Error);
            string eighteenCn = "天结神缘存档备注测试十八个全角汉字啦";
            Assert.Equal(18, eighteenCn.Length);
            Assert.Equal(eighteenCn, amayui18.Check(eighteenCn).Text);

            // word.mai active (CP932 + remapped Simplified Chinese Hanzi absent from stock CP932, e.g. '测' U+6D4B):
            // WidthPrefix MUST count mapped Hanzi as double-byte (not '?' single-byte) and preserve Unicode when clipping!
            byte[] wordMai = new byte[0x10000];
            wordMai['测'] = 1;
            Sys4TextEncoding.SetWordMaiTable(wordMai);
            string nineteenMapped = new string('测', 19);
            string clippedMapped = amayui18.Check(nineteenMapped).Text;
            Assert.Equal(new string('测', 18), clippedMapped);
            Assert.Equal(FullwidthTextValidationError.None, himegari.Check(new string('测', 8)).Error);
            Assert.Equal(FullwidthTextValidationError.TooLong, himegari.Check(new string('测', 9)).Error);
        }
        finally
        {
            Sys4TextEncoding.ClearWordMaiTable();
            Sys4TextEncoding.SetActiveCodePage(prevCp);
        }
    }

    [Fact]
    public void Cp936TextRendering_GuardsShiftJisDashJoinAndFullwidthSpaceCode()
    {
        int prevCp = Sys4TextEncoding.ActiveCodePage;
        try
        {
            Sys4TextEncoding.SetActiveCodePage(932);
            Assert.True(ExtendedDashJoin.Applies(ExtendedDashJoin.BothSides));
            Assert.True(ExtendedDashJoin.Applies(ExtendedDashJoin.LeftOnly));

            Sys4TextEncoding.SetActiveCodePage(936);
            // Under CP936, 0xF042 ('鸺') and 0xF043 ('鸻') are GBK Hanzi, not Shift-JIS EUDC dashes.
            Assert.False(ExtendedDashJoin.Applies(ExtendedDashJoin.BothSides));
            Assert.False(ExtendedDashJoin.Applies(ExtendedDashJoin.LeftOnly));

            // Under CP936, '　' (U+3000, GBK 0xA1A1) must be skipped as blank while '丂' (U+4E02, GBK 0x8140)
            // must be rasterized normally rather than mistaken for CP932 full-width space 0x8140.
            var seenScalars = new List<int>();
            var rasterizer = new TrackingGlyphRasterizer(seenScalars);
            var renderer = new ImmediateSurfaceTextRenderer(rasterizer);
            var style = AdvTextStyle.Default with { PrimaryFontSize = 16, AspectMode = 0 };
            renderer.Render(destination: null, x: 0, y: 0, text: "　丂", style);

            Assert.DoesNotContain(0x3000, seenScalars);
            Assert.Contains(0x4E02, seenScalars);
        }
        finally
        {
            Sys4TextEncoding.SetActiveCodePage(prevCp);
        }
    }

    private sealed class TrackingGlyphRasterizer(List<int> seenScalars) : IGlyphMaskRasterizer
    {
        public GlyphMask Rasterize(GlyphRasterRequest request)
        {
            seenScalars.Add(request.UnicodeScalar);
            return new GlyphMask(
                width: 1, height: 1, stride: 1,
                originX: 0, originY: request.PixelHeight,
                cellAdvanceX: 8, cellAdvanceY: 0,
                cellWidth: 8, cellHeight: request.PixelHeight,
                coverage: [16]);
        }
    }

    private static byte[] BuildSingleStringSys4Script(byte[] rawString)
    {
        int strOffDwords = 4; // 3 dwords for 1-arg op + 1 dword for op 0x02 (exit)
        int strDwords = (rawString.Length / 4) + 1;
        int totalDwords = strOffDwords + strDwords;
        var bytes = new byte[0x3c + totalDwords * 4];
        "SYS4443 "u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8 + 8 * 4), totalDwords);  // F8 = T1 table offset
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8 + 10 * 4), totalDwords); // F10 = T2 table offset
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8 + 12 * 4), totalDwords); // F12 = T3 table offset

        // Find any 1-arg opcode in Table (op 0x08f call has argc=1; op 0x055 mov has argc=2).
        int oneArgOp = 0x08f;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0x3c + 0 * 4), (uint)oneArgOp);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0x3c + 1 * 4), 2u); // operand type 2 = inline string
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0x3c + 2 * 4), (uint)strOffDwords);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0x3c + 3 * 4), 0x02u); // exit

        // Write XOR-0xFF null-terminated string starting at strOffDwords.
        int strByteOff = 0x3c + strOffDwords * 4;
        for (int i = 0; i < strDwords * 4; i++)
        {
            byte b = i < rawString.Length ? rawString[i] : (byte)0;
            bytes[strByteOff + i] = (byte)(b ^ 0xFF);
        }
        return bytes;
    }
}
