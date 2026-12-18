using Ome.Engine.Moc;
using Xunit;

namespace Ome.Engine.Tests;

// The .MOC reader (live2d design §3.1, §5), on models the tests write: docs/engine-re.md, "4.60B's Live2D".
public sealed class MocReaderTests
{
    // One parameter, one part holding a rotation deformer keyed on it, a warp inside the rotation and a mesh in the
    // warp.
    private static byte[] SmallModel(MocTestWriter w, bool endMarker = true) => w.File(m => m.Model(
        () => m.Array(() => m.ParamDef("PARAM_ANGLE", -30, 30, 0), () => m.ParamDef("PARAM_OPEN", 0, 1, 1)),
        () => m.Array(() => m.Part("PARTS_BODY", true, false,
            () => m.Array(
                () => m.Rotation("B_ROT", "DST_BASE", () => m.Pivots(("PARAM_ANGLE", [-30f, 0f, 30f])),
                    [() => m.Affine(100, 200, 1, 1, -10), () => m.Affine(100, 200, 1, 1, 0),
                     () => m.Affine(100, 200, 1, 1, 10, reflectX: true)], [1f, 1f, 0.5f]),
                () => m.Warp("B_WARP", "B_ROT", 1, 1, () => m.Pivots(),
                    [[0f, 0f, 1f, 0f, 0f, 1f, 1f, 1f]])),
            () => m.Array(
                () => m.Mesh("D_FACE", "B_WARP", () => m.Pivots(("PARAM_OPEN", [0f, 1f])), 500, [400, 600],
                    [0f, 1f], texture: 1, pointCount: 3, indices: [0, 1, 2],
                    points: [[0f, 0f, 1f, 0f, 0f, 1f], [0f, 0f, 1f, 0f, 0f, 0.5f]], uvs: [0f, 0f, 1f, 0f, 0f, 1f],
                    option: 0x22)))),
        1280, 720), endMarker);

    [Fact]
    public void AModelReadsWithItsPartsDeformersAndMeshes()
    {
        MocModel model = MocReader.Read(SmallModel(new MocTestWriter()));

        Assert.Equal((10, 1280, 720), (model.Version, model.CanvasWidth, model.CanvasHeight));
        Assert.Equal([new MocParameter("PARAM_ANGLE", -30, 30, 0), new MocParameter("PARAM_OPEN", 0, 1, 1)],
                     model.Parameters);
        MocPart part = Assert.Single(model.Parts);
        Assert.Equal(("PARTS_BODY", true, false), (part.Id, part.FirstBit, part.SecondBit));
        var rotation = Assert.IsType<MocRotationDeformer>(part.Deformers[0]);
        Assert.Equal(("B_ROT", "DST_BASE", 3), (rotation.Id, rotation.TargetId, rotation.Pivots.PivotCount));
        Assert.Equal(new MocAffine(100, 200, 1, 1, 10, true, false), rotation.Affines[2]);
        Assert.Equal([1f, 1f, 0.5f], rotation.PivotOpacity!);
        var warp = Assert.IsType<MocWarpDeformer>(part.Deformers[1]);
        Assert.Equal(("B_WARP", "B_ROT", 1, 1, 1), (warp.Id, warp.TargetId, warp.Columns, warp.Rows,
                                                    warp.Pivots.PivotCount));
        MocMesh mesh = Assert.Single(part.Meshes);
        Assert.Equal(("D_FACE", "B_WARP", 500, 1, 3), (mesh.Id, mesh.TargetId, mesh.AverageDrawOrder, mesh.Texture,
                                                       mesh.PointCount));
        Assert.Equal([400, 600], mesh.PivotDrawOrder);
        Assert.Equal([0, 1, 2], mesh.Indices);
        Assert.Equal(0.5f, mesh.PivotPoints[1][5]);
        Assert.Equal((0x22, MocBlend.Additive), (mesh.Option, mesh.Blend));
    }

    [Fact]
    public void BeforeVersionTenADeformerHasNoOpacityAndAKeyNoReflection()
    {
        // live2d_AffineEnt_readV2@0x4cc960 and live2d_IBaseData_readPivotOpacity@0x4cf0c0 read them from version 10.
        MocModel model = MocReader.Read(SmallModel(new MocTestWriter(9)));

        var rotation = Assert.IsType<MocRotationDeformer>(model.Parts[0].Deformers[0]);
        Assert.Null(rotation.PivotOpacity);
        Assert.False(rotation.Affines[2].ReflectX);
    }

    [Fact]
    public void BeforeVersionEightAMeshHasNoOptionsAndTheFileNoEndMarker()
    {
        // live2d_DDTexture_readV2@0x4c8a60 reads the options from version 8, and live2d_moc_load@0x4bd560 the marker.
        MocModel model = MocReader.Read(SmallModel(new MocTestWriter(7)));

        Assert.Equal((0, MocBlend.Normal), (model.Parts[0].Meshes[0].Option, model.Parts[0].Meshes[0].Blend));
    }

    [Fact]
    public void AnOptionWithBitZeroCarriesAnInt()
    {
        var w = new MocTestWriter();
        byte[] file = w.File(m => m.Model(() => m.Array(), () => m.Array(() => m.Part("P", false, true, () => m.Array(),
            () => m.Array(() => m.Mesh("D", "DST_BASE", () => m.Pivots(), 0, [0], [1f], 0, 3, [0, 1, 2],
                [[0f, 0f, 1f, 0f, 0f, 1f]], [0f, 0f, 1f, 0f, 0f, 1f], option: 0x21, optionValue: 77)))), 8, 8));

        MocMesh mesh = MocReader.Read(file).Parts[0].Meshes[0];

        Assert.Equal((0x21, 77), (mesh.Option, mesh.OptionValue));
        Assert.True(MocReader.Read(file).Parts[0].SecondBit);
    }

    [Fact]
    public void ABackReferenceReturnsAnObjectReadBefore()
    {
        // Every object but a reference joins the table once read, its contents first: in the parameter set's array,
        // the ParamID is object 0, the definition object 1, and a reference to 1 repeats the definition.
        var w = new MocTestWriter();
        byte[] file = w.File(m => m.Model(() => m.Array(() => m.ParamDef("A", 0, 1, 0), () => m.Ref(1)),
                                          () => m.Array(), 4, 4));

        MocModel model = MocReader.Read(file);

        Assert.Equal(2, model.Parameters.Count);
        Assert.Same(model.Parameters[0].Id, model.Parameters[1].Id);
    }

    [Fact]
    public void TheReaderRefusesWhatNativeCannotRead()
    {
        var w = new MocTestWriter();
        byte[] good = SmallModel(w);

        Assert.Contains("\"moc\"", Assert.Throws<MocFormatException>(() => MocReader.Read("mog"u8.ToArray())).Message);
        byte[] future = (byte[])good.Clone();
        future[3] = 11;
        Assert.Contains("version 11", Assert.Throws<MocFormatException>(() => MocReader.Read(future)).Message);
        Assert.Contains("end marker", Assert.Throws<MocFormatException>(
            () => MocReader.Read(SmallModel(new MocTestWriter(), endMarker: false).Concat(new byte[4]).ToArray()))
            .Message);
        Assert.Contains("ends inside", Assert.Throws<MocFormatException>(() => MocReader.Read(good[..^20])).Message);
        byte[] notImplemented = w.File(m => m.Num(5), endMarker: false);
        Assert.Contains("0x5", Assert.Throws<MocFormatException>(() => MocReader.Read(notImplemented)).Message);
        byte[] badReference = w.File(m => m.Ref(3), endMarker: false);
        Assert.Contains("back reference", Assert.Throws<MocFormatException>(() => MocReader.Read(badReference)).Message);
    }

    [Fact]
    public void KeysMustMatchTheirPivots()
    {
        var w = new MocTestWriter();
        byte[] file = w.File(m => m.Model(() => m.Array(), () => m.Array(() => m.Part("P", false, false,
            () => m.Array(() => m.Rotation("B", "DST_BASE", () => m.Pivots(("A", [0f, 1f])),
                                           [() => m.Affine(0, 0, 1, 1, 0)])),
            () => m.Array())), 4, 4));

        Assert.Contains("1 keys for 2 pivots", Assert.Throws<MocFormatException>(() => MocReader.Read(file)).Message);
    }

    [Fact]
    public void DeeplyNestedAndOversizedArraysThrowMocFormatException()
    {
        // F-03: > 64 nested arrays must throw MocFormatException, not StackOverflowException.
        var nested = new List<byte> { (byte)'m', (byte)'o', (byte)'c', 10 };
        for (int i = 0; i < 80; i++) { nested.Add(0x0f); nested.Add(1); }
        nested.Add(0);
        Assert.Contains("maximum depth", Assert.Throws<MocFormatException>(() => MocReader.Read(nested.ToArray())).Message);

        // F-03: huge array and double-array counts must fail bounds check before allocation.
        byte[] hugeObjArray = [(byte)'m', (byte)'o', (byte)'c', 10, 0x0f, 0xff, 0xff, 0xff, 0x7f];
        Assert.Contains("ends inside", Assert.Throws<MocFormatException>(() => MocReader.Read(hugeObjArray)).Message);

        byte[] hugeDoubleArray = [(byte)'m', (byte)'o', (byte)'c', 10, 0x1a, 0xff, 0xff, 0xff, 0x7f];
        Assert.Contains("ends inside", Assert.Throws<MocFormatException>(() => MocReader.Read(hugeDoubleArray)).Message);
    }

    [Fact]
    public void OverflowingWarpAndMeshDimensionsThrowMocFormatException()
    {
        // F-05 (MocReader): int.MaxValue x int.MaxValue warp grid must throw MocFormatException (not OverflowException).
        var w = new MocTestWriter();
        byte[] badWarp = w.File(m => m.Model(() => m.Array(), () => m.Array(() => m.Part("P", false, true,
            () => m.Array(() => m.Warp("W", "DST_BASE", int.MaxValue, int.MaxValue, () => m.Pivots(), [[]], [1f])),
            () => m.Array())), 4, 4));
        Assert.Throws<MocFormatException>(() => MocReader.Read(badWarp));

        // F-05 (MocReader): overflowing mesh points / polygons must throw MocFormatException (not OverflowException).
        byte[] badMesh = w.File(m => m.Model(() => m.Array(), () => m.Array(() => m.Part("P", false, true,
            () => m.Array(),
            () => m.Array(() => m.Mesh("M", "DST_BASE", () => m.Pivots(), 0, [0], [1f], 0,
                                       pointCount: int.MaxValue, indices: [], points: [[]], uvs: [])))), 4, 4));
        Assert.Throws<MocFormatException>(() => MocReader.Read(badMesh));
    }

    [Fact]
    public void Moc3OverflowingDimensionsAndUncheckedUvAllocationsThrowMocFormatException()
    {
        // Build a minimal valid-header MOC3 buffer with 1 deformer/warp or 1 artMesh.
        static byte[] BuildMoc3(uint warpRows, uint warpCols, int artMeshVtxCount, bool includeWarp, bool includeMesh)
        {
            const int sectionTableOff = 0x40;
            const int countInfoOff = 0x180;      // 17 * 4 = 0x44 bytes
            const int canvasInfoOff = 0x1D0;     // 21 bytes
            const int dataOff = 0x200;
            byte[] buf = new byte[0x400];
            buf[0] = (byte)'M'; buf[1] = (byte)'O'; buf[2] = (byte)'C'; buf[3] = (byte)'3';
            buf[4] = 4; buf[5] = 0; // little-endian
            void W32(int off, uint v) => System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(off, 4), v);
            void WF32(int off, float v) => System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(buf.AsSpan(off, 4), v);

            W32(sectionTableOff + 0 * 4, countInfoOff);
            W32(sectionTableOff + 1 * 4, canvasInfoOff);
            for (int s = 2; s < 80; s++) W32(sectionTableOff + s * 4, dataOff);

            // Counts: deformers=1, warpDeformers=1 or artMeshes=1
            if (includeWarp) { W32(countInfoOff + 1 * 4, 1); W32(countInfoOff + 2 * 4, 1); }
            if (includeMesh) { W32(countInfoOff + 4 * 4, 1); }

            // CanvasInfo
            WF32(canvasInfoOff + 0, 100f); WF32(canvasInfoOff + 4, 0f); WF32(canvasInfoOff + 8, 0f);
            WF32(canvasInfoOff + 12, 100f); WF32(canvasInfoOff + 16, 100f); buf[canvasInfoOff + 20] = 0;

            if (includeWarp)
            {
                W32(sectionTableOff + 11 * 4, dataOff);      // rawDeformerIds (64B zeros)
                W32(sectionTableOff + 13 * 4, dataOff + 64); // visible = 1
                W32(sectionTableOff + 14 * 4, dataOff + 64); // enabled = 1
                W32(sectionTableOff + 15 * 4, dataOff + 68); // parentPart = -1
                W32(sectionTableOff + 16 * 4, dataOff + 68); // parentDeformer = -1
                W32(sectionTableOff + 17 * 4, dataOff + 72); // type = 0 (WARP)
                W32(sectionTableOff + 18 * 4, dataOff + 72); // specIdx = 0
                W32(sectionTableOff + 23 * 4, dataOff + 76); // warpRows
                W32(sectionTableOff + 24 * 4, dataOff + 80); // warpCols
                W32(dataOff + 64, 1);
                W32(dataOff + 68, unchecked((uint)-1));
                W32(dataOff + 72, 0);
                W32(dataOff + 76, warpRows);
                W32(dataOff + 80, warpCols);
            }
            if (includeMesh)
            {
                W32(sectionTableOff + 33 * 4, dataOff);      // artMeshIds (64B zeros)
                W32(sectionTableOff + 37 * 4, dataOff + 64); // visible = 1
                W32(sectionTableOff + 38 * 4, dataOff + 64); // enabled = 1
                W32(sectionTableOff + 39 * 4, dataOff + 68); // parentPart = -1
                W32(sectionTableOff + 40 * 4, dataOff + 68); // parentDeformer = -1
                W32(sectionTableOff + 43 * 4, dataOff + 76); // artMeshVertexCounts
                W32(dataOff + 64, 1);
                W32(dataOff + 68, unchecked((uint)-1));
                W32(dataOff + 76, unchecked((uint)artMeshVtxCount));
            }
            return buf;
        }

        // F-05 (Moc3Reader): warpRows > int.MaxValue throws MocFormatException (not OverflowException).
        Assert.Throws<MocFormatException>(() => Moc3Reader.Read(BuildMoc3(0x8000_0001u, 1u, 0, true, false)));
        // F-05 (Moc3Reader): vtxCount > int.MaxValue / 2 throws MocFormatException (not OverflowException).
        Assert.Throws<MocFormatException>(() => Moc3Reader.Read(BuildMoc3(0, 0, (int.MaxValue / 2) + 1, false, true)));
        // F-05 (Moc3Reader): huge vtxCount exceeding uvCount (0) fails CheckSlice BEFORE allocating 4 GiB.
        Assert.Throws<MocFormatException>(() => Moc3Reader.Read(BuildMoc3(0, 0, 500_000_000, false, true)));
    }
}
