using System.Numerics;
using Ome.Engine.Devices;
using Ome.Engine.Model;
using Ome.Engine.Moc;
using Xunit;

namespace Ome.Engine.Tests;

// A model's evaluation (live2d design §2.3, §3.1) and its lowering (§3.4), on models the tests write: native's
// ModelContext update, pivot manager, interpolators, BDAffine, BDBoxGrid, DDTexture and DrawParam_D3D.
public sealed class MocPoseTests
{
    private static readonly int[] Triangle = [0, 1, 2];
    private static readonly float[] TriangleUvs = [0f, 0f, 1f, 0f, 0f, 1f];

    // A model with the given parameters, one visible part of the given deformers and meshes.
    private static MocModel Model(Action<MocTestWriter> parameters, Action<MocTestWriter> deformers,
                                  Action<MocTestWriter> meshes, bool visible = true, int canvas = 64)
    {
        var w = new MocTestWriter();
        return MocReader.Read(w.File(m => m.Model(() => parameters(m),
            () => m.Array(() => m.Part("PARTS", false, visible, () => deformers(m), () => meshes(m))), canvas, canvas)));
    }

    // A one-triangle mesh on the given deformer, keyed on PARAM_A at 0 and 1 when its two point sets are given.
    private static void TriangleMesh(MocTestWriter m, string id, string target, float[][] points, int[]? drawOrder = null,
                                     float[]? opacity = null, int option = 0x20)
    {
        bool keyed = points.Length == 2;
        m.Mesh(id, target, keyed ? () => m.Pivots(("PARAM_A", [0f, 1f])) : () => m.Pivots(), 500,
               drawOrder ?? (keyed ? [500, 500] : [500]), opacity ?? (keyed ? [1f, 1f] : [1f]), texture: 1,
               pointCount: 3, indices: Triangle, points: points, uvs: TriangleUvs, option: option);
    }

    private static void ParameterA(MocTestWriter m) => m.Array(() => m.ParamDef("PARAM_A", -1, 2, 0));

    private static float[] PointsAt(MocPose pose, float a)
    {
        pose.Parameters.Set(0, a);
        pose.Update();
        return Assert.Single(pose.Draws).Points;
    }

    [Fact]
    public void AMeshInterpolatesBetweenItsPivotsAndIsHiddenOutsideThem()
    {
        var pose = new MocPose(Model(ParameterA, m => m.Array(),
            m => m.Array(() => TriangleMesh(m, "D", "DST_BASE", [[0, 0, 10, 0, 0, 10], [4, 0, 14, 0, 4, 10]]))));

        Assert.Equal([1f, 0f, 11f, 0f, 1f, 10f], PointsAt(pose, 0.25f));
        // Within 1e-4 of a pivot is on it; a value past the last pivot is outside, and the mesh is not drawn.
        Assert.Equal([4f, 0f, 14f, 0f, 4f, 10f], PointsAt(pose, 1.00005f));
        pose.Parameters.Set(0, 1.5f);
        pose.Update();
        Assert.Empty(pose.Draws);
        pose.Parameters.Set(0, -0.5f);
        pose.Update();
        Assert.Empty(pose.Draws);
    }

    [Fact]
    public void TwoParametersWeighTheirFourCornersTheFirstVaryingFastest()
    {
        MocModel model = Model(m => m.Array(() => m.ParamDef("PARAM_A", 0, 1, 0), () => m.ParamDef("PARAM_B", 0, 1, 0)),
            m => m.Array(),
            m => m.Array(() => m.Mesh("D", "DST_BASE", () => m.Pivots(("PARAM_A", [0f, 1f]), ("PARAM_B", [0f, 1f])),
                500, [500, 500, 500, 500], [1f, 1f, 1f, 1f], texture: 0, pointCount: 3, indices: Triangle,
                // Corners (A, B): (0, 0), (1, 0), (0, 1), (1, 1); only the first point moves.
                points: [[0, 0, 1, 1, 2, 2], [10, 0, 1, 1, 2, 2], [0, 20, 1, 1, 2, 2], [10, 20, 1, 1, 2, 2]],
                uvs: TriangleUvs)));
        var pose = new MocPose(model);
        pose.Parameters.Set(0, 0.5f);
        pose.Parameters.Set(1, 0.25f);

        pose.Update();

        float[] points = Assert.Single(pose.Draws).Points;
        Assert.Equal(5f, points[0], 5);
        Assert.Equal(5f, points[1], 5);
    }

    [Fact]
    public void ARotationDeformerScalesTurnsReflectsAndMovesToItsOrigin()
    {
        MocModel Rotated(bool reflectX) => Model(m => m.Array(), m => m.Array(() => m.Rotation("R", "DST_BASE",
                () => m.Pivots(), [() => m.Affine(100, 200, 2, 5, 90, reflectX)])),
            m => m.Array(() => TriangleMesh(m, "D", "R", [[1, 0, 0, 1, 0, 0]])));

        var pose = new MocPose(Rotated(false));
        pose.Update();
        float[] points = Assert.Single(pose.Draws).Points;
        // A quarter turn, scaled by the x scale only: (1, 0) to (0, 2), (0, 1) to (-2, 0).
        Assert.Equal(100f, points[0], 4);
        Assert.Equal(202f, points[1], 4);
        Assert.Equal(98f, points[2], 4);
        Assert.Equal(200f, points[3], 4);

        pose = new MocPose(Rotated(true));
        pose.Update();
        points = Assert.Single(pose.Draws).Points;
        Assert.Equal(100f, points[0], 4);
        Assert.Equal(198f, points[1], 4);
    }

    private static void Grid(MocTestWriter m, string id, string target, float[] corners)
        => m.Warp(id, target, 1, 1, () => m.Pivots(), [corners]);

    [Fact]
    public void AWarpMapsItsCellsItsBandAndBeyond()
    {
        // A grid that scales by 10: (0, 0), (10, 0), (0, 10), (10, 10), row by row.
        var pose = new MocPose(Model(m => m.Array(), m => m.Array(() => Grid(m, "W", "DST_BASE", [0, 0, 10, 0, 0, 10, 10, 10])),
            m => m.Array(() => TriangleMesh(m, "D", "W", [[0.25f, 0.25f, 0.5f, 0.75f, 5, 5]]))));
        pose.Update();
        float[] points = Assert.Single(pose.Draws).Points;
        // The lower triangle, the upper one, and far outside the affine fit of the corners.
        Assert.Equal([2.5f, 2.5f, 5f, 7.5f, 50f, 50f], points);

        // The band between the grid and the fit at -2 and 3: an affine grid stays affine there.
        pose = new MocPose(Model(m => m.Array(), m => m.Array(() => Grid(m, "W", "DST_BASE", [0, 0, 10, 0, 0, 10, 10, 10])),
            m => m.Array(() => TriangleMesh(m, "D", "W", [[-1f, 0.5f, 2f, -1.5f, 0.5f, 2.5f]]))));
        pose.Update();
        points = Assert.Single(pose.Draws).Points;
        float[] expected = [-10f, 5f, 20f, -15f, 5f, 25f];
        for (int i = 0; i < expected.Length; i++) Assert.Equal(expected[i], points[i], 4);
    }

    [Fact]
    public void ARotationInAWarpTakesTheWarpsTurnFromAProbeButNotItsScale()
    {
        // A warp that turns a quarter and scales by 10: (u, v) to (-10v, 10u).
        var pose = new MocPose(Model(m => m.Array(), m => m.Array(
                () => Grid(m, "W", "DST_BASE", [0, 0, 0, 10, -10, 0, -10, 10]),
                () => m.Rotation("R", "W", () => m.Pivots(), [() => m.Affine(0.5f, 0.5f, 1, 1, 0)])),
            m => m.Array(() => TriangleMesh(m, "D", "R", [[1, 0, 0, 0, 0, 0]]))));

        pose.Update();

        // The origin goes to (-5, 5); the probe (0, -0.1) comes back as (1, 0), so the rotation turns by 90 degrees.
        float[] points = Assert.Single(pose.Draws).Points;
        Assert.Equal(-5f, points[0], 4);
        Assert.Equal(6f, points[1], 4);
        Assert.Equal(-5f, points[2], 4);
        Assert.Equal(5f, points[3], 4);
    }

    [Fact]
    public void DeformersSortAfterTheirTargetsAndOneWithNoTargetIsDropped()
    {
        // The rotation comes first in the file but sits in the warp; a second rotation sits in a deformer no part has.
        var pose = new MocPose(Model(m => m.Array(), m => m.Array(
                () => m.Rotation("R", "W", () => m.Pivots(), [() => m.Affine(0.5f, 0.5f, 1, 1, 0)]),
                () => m.Rotation("LOST", "NOWHERE", () => m.Pivots(), [() => m.Affine(0, 0, 1, 1, 0)]),
                () => Grid(m, "W", "DST_BASE", [0, 0, 10, 0, 0, 10, 10, 10])),
            m => m.Array(() => TriangleMesh(m, "D", "R", [[0, 0, 1, 0, 0, 1]]),
                         () => TriangleMesh(m, "E", "LOST", [[3, 3, 4, 4, 5, 5]]))));

        pose.Update();

        Assert.Equal(["D", "E"], pose.Draws.Select(d => d.Mesh.Id));
        Assert.Equal(5f, pose.Draws[0].Points[0], 4);
        // A mesh in a dropped deformer is drawn from points nothing wrote, as native draws it.
        Assert.Equal(new float[6], pose.Draws[1].Points);
    }

    [Fact]
    public void MeshesDrawInTheirInterpolatedDrawOrderTiesInMeshOrder()
    {
        var pose = new MocPose(Model(ParameterA, m => m.Array(), m => m.Array(
            () => TriangleMesh(m, "FIRST", "DST_BASE", [[0, 0, 1, 0, 0, 1], [0, 0, 1, 0, 0, 1]], drawOrder: [600, 400]),
            () => TriangleMesh(m, "SECOND", "DST_BASE", [[0, 0, 1, 0, 0, 1]]),
            () => TriangleMesh(m, "THIRD", "DST_BASE", [[0, 0, 1, 0, 0, 1]]))));

        pose.Update();
        Assert.Equal(["SECOND", "THIRD", "FIRST"], pose.Draws.Select(d => d.Mesh.Id));
        // At 0.5 the first's order is trunc(-200 × 0.5 + 600) = 500, a tie it wins by its place.
        pose.Parameters.Set(0, 0.5f);
        pose.Update();
        Assert.Equal(["FIRST", "SECOND", "THIRD"], pose.Draws.Select(d => d.Mesh.Id));
    }

    [Fact]
    public void AMeshsOpacityIsItsDeformersTimesItsPartsTimesItsOwn()
    {
        MocModel Faded(bool visible) => Model(m => m.Array(), m => m.Array(
                () => m.Rotation("R", "DST_BASE", () => m.Pivots(), [() => m.Affine(0, 0, 1, 1, 0)], [0.5f])),
            m => m.Array(() => TriangleMesh(m, "D", "R", [[0, 0, 1, 0, 0, 1]], opacity: [0.5f])), visible);

        var pose = new MocPose(Faded(true));
        pose.Update();
        Assert.Equal(0.25f, Assert.Single(pose.Draws).Opacity);

        // A part the file does not mark visible starts at 0 and is culled until op 0x351 raises its opacity above 0.
        pose = new MocPose(Faded(false));
        pose.Update();
        Assert.Equal(0f, pose.GetPartOpacity("PARTS"));
        Assert.Empty(pose.Draws);
        pose.SetPartOpacity("PARTS", 2f);
        pose.Update();
        Assert.Equal(0.5f, Assert.Single(pose.Draws).Opacity);
    }

    [Fact]
    public void AMeshInADeformerThatIsOutsideIsNotDrawn()
    {
        var pose = new MocPose(Model(ParameterA, m => m.Array(() => m.Rotation("R", "DST_BASE",
                () => m.Pivots(("PARAM_A", [0f, 1f])), [() => m.Affine(0, 0, 1, 1, 0), () => m.Affine(0, 0, 1, 1, 0)])),
            m => m.Array(() => TriangleMesh(m, "D", "R", [[0, 0, 1, 0, 0, 1]]))));

        pose.Update();
        Assert.Single(pose.Draws);
        pose.Parameters.Set(0, 2f);
        pose.Update();
        Assert.Empty(pose.Draws);
    }

    // The lowering, through the state: a drawn record whose slot holds the model.
    private static (GfxState Gfx, GfxState.Live2DSlot Slot) Drawn(MocModel model)
    {
        var gfx = new GfxState { Live2DScreen = (1280, 720) };
        gfx.LoadLive2DModel(0, 0x1234, model);
        gfx.LoadLive2DTexture(0, 1, 0x99);
        gfx.SetLive2DModelSlot(7, 0);
        return (gfx, gfx.TryGetLive2DSlot(0)!);
    }

    [Fact]
    public void AModelLowersToScreenPixelsWithItsTextureOpacityAndBlend()
    {
        var (gfx, _) = Drawn(Model(m => m.Array(), m => m.Array(), m => m.Array(
            () => TriangleMesh(m, "D", "DST_BASE", [[0, 0, 10, 0, 0, 10]], opacity: [0.5f], option: 0x22))));

        RenderObject item = Assert.Single(gfx.SnapshotVisibleObjects(0));

        Live2DMeshRenderState mesh = Assert.Single(item.Live2D!.Meshes);
        Assert.Equal(0x99, mesh.TextureResourceId);
        Assert.Equal(FramePolygonBlend.Additive, mesh.Geometry.Blend);
        // The 64-pixel canvas centred on the 1280 by 720 screen, its bottom on the screen's, plus half a pixel; the
        // opacity's byte truncated, 127; the texture colour white.
        Assert.Equal([new FramePolygonVertex(608.5f, 656.5f, 0x7fffffff, 0, 0),
                      new FramePolygonVertex(618.5f, 656.5f, 0x7fffffff, 1, 0),
                      new FramePolygonVertex(608.5f, 666.5f, 0x7fffffff, 0, 1)], mesh.Geometry.Vertices);
    }

    [Fact]
    public void TheRecordsMatrixAppliesOnceATransformOpHasSetIt()
    {
        var (gfx, _) = Drawn(Model(m => m.Array(), m => m.Array(), m => m.Array(
            () => TriangleMesh(m, "D", "DST_BASE", [[0, 0, 10, 0, 0, 10]]))));
        gfx.TryGetLive2DModel(7)!.Translation = Matrix4x4.CreateTranslation(100, 0, 0);
        Assert.Equal(608.5f, Assert.Single(gfx.SnapshotVisibleObjects(0)).Live2D!.Meshes[0].Geometry.Vertices[0].X);

        gfx.SetLive2DModelTranslation(7, 100, 0, 0);
        Assert.Equal(708.5f, Assert.Single(gfx.SnapshotVisibleObjects(0)).Live2D!.Meshes[0].Geometry.Vertices[0].X);
    }

    [Fact]
    public void AMeshThatCullsDropsItsCounterClockwiseTriangles()
    {
        // Two triangles: clockwise on the y-down screen, then counter-clockwise. Option bit 5 clear: culling on.
        var w = new MocTestWriter();
        MocModel model = MocReader.Read(w.File(m => m.Model(() => m.Array(),
            () => m.Array(() => m.Part("PARTS", false, true, () => m.Array(), () => m.Array(
                () => m.Mesh("D", "DST_BASE", () => m.Pivots(), 500, [500], [1f], texture: 1, pointCount: 3,
                             indices: [0, 1, 2, 0, 2, 1], points: [[0, 0, 10, 0, 0, 10]], uvs: TriangleUvs, option: 0)))),
            64, 64)));
        var (gfx, _) = Drawn(model);

        FramePolygonVertex[] vertices = Assert.Single(gfx.SnapshotVisibleObjects(0)).Live2D!.Meshes[0].Geometry.Vertices;

        Assert.Equal(3, vertices.Length);
        Assert.Equal(618.5f, vertices[1].X);
    }

    // Native's order inside each sum and product (engine-re.md, "4.60B's Live2D"). Each test's inputs are ones for
    // which a plain left-to-right order rounds to another float, which the test checks, so a change of order fails it.

    // A 1 by 1 warp's corners (0, 0), (1, 0), (0, 1), (1, 1), each x then y.
    private static readonly float[] OrderGrid =
        [-14.81659f, 18.514595f, 40.083595f, 37.110126f, -8.284686f, 29.0532f, 36.347267f, 7.28075f];

    private static float GridAt(int ix, int iy, int k) => OrderGrid[2 * (iy * 2 + ix) + k];

    // The warp's affine fit of its corners for component k: native sums x's corners and y's in two orders.
    private static (float A, float B, float C) Fit(int k, bool native)
    {
        float p00 = GridAt(0, 0, k), pw0 = GridAt(1, 0, k), p0h = GridAt(0, 1, k), pwh = GridAt(1, 1, k);
        float d1 = pwh - p00, d2 = pw0 - p0h;
        float a = (d1 + d2) * 0.5f, b = (d1 - d2) * 0.5f;
        float sum = !native ? ((p00 + pw0) + p0h) + pwh
            : k == 0 ? ((pw0 + p00) + pwh) + p0h
            : ((pwh + pw0) + p0h) + p00;
        return (a, b, sum * 0.25f - (a + b) * 0.5f);
    }

    private static float[] WarpedPoints(float[] points)
    {
        var pose = new MocPose(Model(m => m.Array(), m => m.Array(() => Grid(m, "W", "DST_BASE", OrderGrid)),
            m => m.Array(() => TriangleMesh(m, "D", "W", [points]))));
        pose.Update();
        return Assert.Single(pose.Draws).Points;
    }

    [Fact]
    public void AWarpsTrianglesSumTheirCornersInNativesOrder()
    {
        float lx = 0.28307155f, ly = 0.29354677f, ux = 0.58208084f, uy = 0.80576175f;
        float[] points = WarpedPoints([lx, ly, ux, uy, 0.5f, 0.5f]);
        bool lowerDiffers = false, upperDiffers = false;
        for (int k = 0; k < 2; k++)
        {
            float a = (1f - lx) - ly;
            float lower = (GridAt(0, 1, k) * ly + GridAt(1, 0, k) * lx) + GridAt(0, 0, k) * a;
            lowerDiffers |= lower != (GridAt(0, 0, k) * a + GridAt(1, 0, k) * lx) + GridAt(0, 1, k) * ly;
            Assert.Equal(lower, points[k]);
            float ua = (ux - 1f) + uy, ub = 1f - ux, uc = 1f - uy;
            float upper = (GridAt(1, 1, k) * ua + GridAt(0, 1, k) * ub) + GridAt(1, 0, k) * uc;
            upperDiffers |= upper != (GridAt(1, 0, k) * uc + GridAt(0, 1, k) * ub) + GridAt(1, 1, k) * ua;
            Assert.Equal(upper, points[2 + k]);
        }
        Assert.True(lowerDiffers && upperDiffers);
    }

    [Fact]
    public void AWarpsFitSumsItsCornersInNativesOrder()
    {
        // (5, 5) is beyond the band: the fit itself, (a x + b y) + c.
        float[] points = WarpedPoints([5f, 5f, 0.25f, 0.25f, 0.5f, 0.5f]);
        bool differs = false;
        for (int k = 0; k < 2; k++)
        {
            var (a, b, c) = Fit(k, native: true);
            float expected = (a * 5f + b * 5f) + c;
            var (pa, pb, pc) = Fit(k, native: false);
            differs |= expected != (pa * 5f + pb * 5f) + pc;
            Assert.Equal(expected, points[k]);
        }
        Assert.True(differs);
    }

    [Fact]
    public void AWarpsBandTakesEachCornerOfTheFitInNativesOrder()
    {
        // Left of and above the grid: the band's cell from (-2, -2) to (0, 0), its lower triangle.
        float x = -1.4000316f, y = -1.8235333f;
        float[] points = WarpedPoints([x, y, 0.25f, 0.25f, 0.5f, 0.5f]);
        float u = (x + 2f) * 0.5f, v = (y + 2f) * 0.5f;
        bool differs = false;
        for (int k = 0; k < 2; k++)
        {
            var (a, b, c) = Fit(k, native: true);
            float left = c - (a + a);
            float c00 = left - (b + b), c10 = c - (b + b), c01 = left;
            float expected = (u * (c10 - c00) + v * (c01 - c00)) + c00;
            // A plain order: each corner (a x + b y) + c, then c00 + u (c10 - c00) + v (c01 - c00).
            var (pa, pb, pc) = Fit(k, native: false);
            float At(float px, float py) => (pa * px + pb * py) + pc;
            float p00 = At(-2, -2), p10 = At(0, -2), p01 = At(-2, 0);
            differs |= expected != (p00 + u * (p10 - p00)) + v * (p01 - p00);
            Assert.Equal(expected, points[k]);
        }
        Assert.True(differs);
    }

    private static readonly string[] OrderParameters = ["PARAM_A", "PARAM_B", "PARAM_C", "PARAM_D"];

    // A one-triangle mesh keyed on t.Length parameters at 0 and 1, the first varying fastest, at the values t; its
    // points.
    private static float[] InterpolatedPoints(float[] t, float[][] corners)
    {
        string[] ids = OrderParameters[..t.Length];
        MocModel model = Model(m => m.Array(ids.Select(id => (Action)(() => m.ParamDef(id, 0, 1, 0))).ToArray()),
            m => m.Array(),
            m => m.Array(() => m.Mesh("D", "DST_BASE", () => m.Pivots(ids.Select(id => (id, new[] { 0f, 1f })).ToArray()),
                500, Enumerable.Repeat(500, corners.Length).ToArray(), Enumerable.Repeat(1f, corners.Length).ToArray(),
                texture: 0, pointCount: 3, indices: Triangle, points: corners, uvs: TriangleUvs)));
        var pose = new MocPose(model);
        for (int i = 0; i < t.Length; i++) pose.Parameters.Set(i, t[i]);
        pose.Update();
        return Assert.Single(pose.Draws).Points;
    }

    // A plain order: each corner's weight its factors multiplied from the first parameter, the corners summed from the
    // first.
    private static float PlainSum(float[] t, float[][] corners, int i)
    {
        float sum = 0f;
        for (int j = 0; j < corners.Length; j++)
        {
            float weight = 1f;
            for (int k = 0; k < t.Length; k++) weight *= (j >> k & 1) != 0 ? t[k] : 1f - t[k];
            sum += corners[j][i] * weight;
        }
        return sum;
    }

    [Fact]
    public void PointsFromTwoParametersSumFromTheLastCornerDown()
    {
        float t0 = 0.8827023f, t1 = 0.2350597f;
        float[][] p =
        [
            [2.7462409f, -16.93255f, -9.015143f, -30.969112f, -37.535744f, 3.0103495f],
            [-11.921517f, -48.769863f, 17.910196f, 41.858086f, 43.577126f, -3.3153424f],
            [12.8260565f, -2.449996f, 9.986112f, -43.610477f, 8.050077f, 19.176966f],
            [-49.593765f, -30.18026f, -29.826654f, 35.830044f, 19.010033f, -46.767273f],
        ];
        float[] points = InterpolatedPoints([t0, t1], p);
        float w0 = (1f - t1) * (1f - t0), w1 = (1f - t1) * t0, w2 = (1f - t0) * t1, w3 = t1 * t0;
        for (int i = 0; i < 6; i++)
        {
            Assert.Equal(((p[3][i] * w3 + p[2][i] * w2) + p[1][i] * w1) + p[0][i] * w0, points[i]);
            Assert.NotEqual(PlainSum([t0, t1], p, i), points[i]);
        }
    }

    [Fact]
    public void PointsFromThreeParametersWeighAndSumInNativesOrder()
    {
        float t0 = 0.624839f, t1 = 0.74582726f, t2 = 0.6117543f;
        float[][] p =
        [
            [-39.26003f, 35.147526f, -34.503986f, 27.683683f, -29.774288f, 28.825926f],
            [36.540043f, -3.9589844f, 5.64265f, 11.571919f, 19.07729f, 29.334673f],
            [22.09513f, 17.011467f, -48.80583f, -21.869991f, 18.527641f, 44.762104f],
            [6.9984145f, 46.463448f, -14.027816f, 22.356451f, -34.190586f, -23.794388f],
            [19.496723f, 46.131943f, 25.355446f, -37.72337f, 33.729042f, -6.76835f],
            [-14.497564f, 14.351008f, -46.206078f, -28.425888f, -43.05806f, 6.8229823f],
            [23.813898f, 11.370258f, 28.986126f, 41.15273f, -49.02798f, 35.72525f],
            [-29.669647f, -6.9120355f, 25.079252f, -17.054396f, -1.1479826f, 1.9274054f],
        ];
        float[] points = InterpolatedPoints([t0, t1, t2], p);
        float u0 = 1f - t0, u1 = 1f - t1, u2 = 1f - t2;
        float[] w = [u2 * u1 * u0, u2 * u1 * t0, u2 * u0 * t1, u2 * t1 * t0,
                     u1 * u0 * t2, u1 * t2 * t0, u0 * t2 * t1, t0 * (t1 * t2)];
        for (int i = 0; i < 6; i++)
        {
            float expected = p[7][i] * w[7];
            for (int j = 6; j >= 0; j--) expected += p[j][i] * w[j];
            Assert.Equal(expected, points[i]);
            Assert.NotEqual(PlainSum([t0, t1, t2], p, i), points[i]);
        }
    }

    [Fact]
    public void PointsFromFourParametersNestPairsAlongEachParameter()
    {
        float t0 = 0.20228998f, t1 = 0.82263446f, t2 = 0.33997265f, t3 = 0.8789721f;
        float[][] p =
        [
            [-44.418407f, 21.179296f, -17.75971f, -7.2615886f, -15.377252f, -4.126455f],
            [-13.0075445f, -17.861897f, -30.786879f, 10.463801f, 48.263073f, 14.513082f],
            [-45.409565f, 20.023733f, -21.322657f, -10.1663265f, 45.87386f, -1.9221877f],
            [-22.602371f, 20.052876f, -22.612799f, 40.49519f, -11.223185f, -48.981785f],
            [42.206257f, -16.617146f, -6.9657845f, 42.424877f, -13.026567f, 31.528486f],
            [26.230137f, -27.431482f, -7.502083f, -5.8016253f, -30.182796f, 22.336021f],
            [-13.090012f, 44.7228f, 2.9249341f, 20.734283f, 47.276466f, 12.697096f],
            [10.705835f, -48.854267f, 37.37056f, 16.576986f, -30.543377f, 32.504826f],
            [-14.447419f, -16.218674f, 38.821056f, 37.522434f, 6.8714104f, -3.8314705f],
            [-11.367161f, -6.1264305f, -37.79891f, -1.3019977f, -42.02695f, 41.493748f],
            [-45.789993f, 13.312735f, 30.02328f, 7.805263f, 3.412484f, -42.424507f],
            [23.127565f, -41.514584f, 31.718847f, 16.346643f, -33.093822f, -26.643122f],
            [-20.993551f, -39.145763f, 26.368557f, -31.445858f, 9.139508f, 30.45685f],
            [-24.890654f, 28.402761f, 45.45539f, -45.948616f, -27.909101f, 20.895521f],
            [15.149159f, 34.82683f, 33.532806f, 48.08953f, -0.056398403f, 20.931538f],
            [-27.726076f, -27.46983f, 29.985891f, -13.340846f, -39.199303f, 40.970943f],
        ];
        float[] points = InterpolatedPoints([t0, t1, t2, t3], p);
        float u0 = 1f - t0, u1 = 1f - t1, u2 = 1f - t2, u3 = 1f - t3;
        for (int i = 0; i < 6; i++)
        {
            float Pair(int b) => p[b][i] * u0 + p[b + 1][i] * t0;
            float Two(int b) => Pair(b) * u1 + Pair(b + 2) * t1;
            float Three(int b) => Two(b) * u2 + Two(b + 4) * t2;
            Assert.Equal(Three(0) * u3 + Three(8) * t3, points[i]);
            Assert.NotEqual(PlainSum([t0, t1, t2, t3], p, i), points[i]);
        }
    }
}
