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
}
