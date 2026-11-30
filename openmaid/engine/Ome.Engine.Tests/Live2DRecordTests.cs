using System.Numerics;
using System.Text;
using Ome.Engine.Model;
using Ome.Engine.Moc;
using Xunit;

namespace Ome.Engine.Tests;

// A Live2D record's world matrix and its timed translation (live2d design §2.2, §3.3): gfx_model_compose_world_matrix
// as AGE 4.60B's 0x4a07f0 runs it at each draw.
public sealed class Live2DRecordTests
{
    private const long Handle = 7;

    // A record drawn from slot 0, which holds a model.
    private static GfxState DrawnRecord()
    {
        var gfx = new GfxState();
        gfx.LoadLive2DModel(0, 0x1234);
        gfx.SetLive2DModelSlot(Handle, 0);
        return gfx;
    }

    private static Vector3 Apply(Matrix4x4 matrix, Vector3 point) => Vector3.Transform(point, matrix);

    [Fact]
    public void TheMatrixScalesAndTurnsAboutThePivotThenTranslates()
    {
        var record = new GfxState.GfxModel
        {
            Pivot = new Vector3(10, 0, 0),
            Scale = Matrix4x4.CreateScale(2),
            AxisRotation = Matrix4x4.CreateRotationZ(MathF.PI / 2),
            Translation = Matrix4x4.CreateTranslation(0, 100, 0),
        };

        // T(-pivot): (1, 0); the quarter turn: (0, 1); the scaling: (0, 2); the translation: (0, 102); T(pivot).
        Vector3 point = Apply(record.ComposeWorldMatrix(0), new Vector3(11, 0, 0));

        Assert.Equal(10, point.X, 4);
        Assert.Equal(102, point.Y, 4);
    }

    [Fact]
    public void ATimedTranslationHoldsThroughItsDelayThenBlendsToItsTargetAndEnds()
    {
        GfxState gfx = DrawnRecord();
        gfx.SetLive2DModelTranslation(Handle, 0, 0, 0);
        gfx.StartLive2DModelTranslationTween(Handle, 100, 200, 40, -20, 0);
        GfxState.GfxModel record = gfx.TryGetLive2DModel(Handle)!;

        // The first compose takes the clock as the start.
        Assert.Equal(Vector3.Zero, Apply(record.ComposeWorldMatrix(1000), Vector3.Zero));
        Assert.Equal(1000, record.TweenStartMs);
        // At the delay's end the current value still holds (the window opens after start + delay).
        Assert.Equal(Vector3.Zero, Apply(record.ComposeWorldMatrix(1100), Vector3.Zero));
        // 50 of 200 milliseconds in: (50 × target + 150 × current) × (1 / 200).
        Assert.Equal(new Vector3(10, -5, 0), Apply(record.ComposeWorldMatrix(1150), Vector3.Zero));
        Assert.True(record.Tweening);
        Assert.Equal(Matrix4x4.Identity, record.Translation);
        // At the end the target becomes the translation and the record stops tweening.
        Assert.Equal(new Vector3(40, -20, 0), Apply(record.ComposeWorldMatrix(1300), Vector3.Zero));
        Assert.False(record.Tweening);
        Assert.Equal((0L, 0L, 0L), (record.TweenStartMs, record.TranslationDelayMs, record.TranslationDurationMs));
        Assert.Equal(Matrix4x4.Identity, record.TranslationTarget);
        Assert.Equal(new Vector3(40, -20, 0), Apply(record.ComposeWorldMatrix(5000), Vector3.Zero));
    }

    [Fact]
    public void TheRotationTurnsAfterTheScalingAndBeforeTheTranslation()
    {
        // world = T(-pivot) × axis rotations × scaling × rotation × translation × T(pivot).
        var record = new GfxState.GfxModel
        {
            Scale = Matrix4x4.CreateScale(2, 1, 1),
            Rotation = Matrix4x4.CreateRotationZ(MathF.PI / 2),
            Translation = Matrix4x4.CreateTranslation(0, 100, 0),
        };

        // (1, 0) scaled to (2, 0), turned to (0, 2), moved to (0, 102).
        Vector3 point = Apply(record.ComposeWorldMatrix(0), new Vector3(1, 0, 0));

        Assert.Equal(0, point.X, 4);
        Assert.Equal(102, point.Y, 4);
    }

    [Fact]
    public void ATimedScalingAndRotationBlendFromTheirStartAndEndAtTheirTargets()
    {
        GfxState gfx = DrawnRecord();
        gfx.StartLive2DModelScaleTween(Handle, 0, 200, 3, 3, 1);
        gfx.StartLive2DModelRotationTween(Handle, 100, 100, 0, 0, 1, 90);
        GfxState.GfxModel record = gfx.TryGetLive2DModel(Handle)!;

        Assert.Equal(new Vector3(1, 0, 0), Apply(record.ComposeWorldMatrix(1000), new Vector3(1, 0, 0)));
        // 100 of 200 ms into the scaling: (100 × 3 + 100 × 1) / 200 = 2; the rotation's delay has not ended.
        Vector3 point = Apply(record.ComposeWorldMatrix(1100), new Vector3(1, 0, 0));
        Assert.Equal(2, point.X, 5);
        Assert.Equal(0, point.Y, 5);
        // 150 ms: the scaling at 2.5; the rotation halfway, about (1 / 100) × (50 × 0 + 50 × axis), by 45 degrees.
        point = Apply(record.ComposeWorldMatrix(1150), new Vector3(1, 0, 0));
        Assert.Equal(2.5f * MathF.Cos(MathF.PI / 4), point.X, 4);
        Assert.Equal(2.5f * MathF.Sin(MathF.PI / 4), point.Y, 4);
        Assert.True(record.TimedTransformRunning(1150));
        Assert.Equal(Matrix4x4.Identity, record.Scale);           // the current values do not change while they run
        // At the end the targets become the current values, and the record stops tweening.
        point = Apply(record.ComposeWorldMatrix(1200), new Vector3(1, 0, 0));
        Assert.Equal(0, point.X, 4);
        Assert.Equal(3, point.Y, 4);
        Assert.False(record.Tweening);
        Assert.Equal((90f, new Vector3(0, 0, 1), 0f, Vector3.Zero),
                     (record.Angle, record.Axis, record.AngleTarget, record.AxisTarget));
        Assert.Equal((Matrix4x4.Identity, Matrix4x4.Identity), (record.ScaleTarget, record.RotationTarget));
        Assert.False(record.TimedTransformRunning(1200));
    }

    [Fact]
    public void TheForceCompleteRequestEndsEveryTimedTransform()
    {
        GfxState gfx = DrawnRecord();
        gfx.StartLive2DModelScaleTween(Handle, 300, 500, 2, 2, 1);
        gfx.StartLive2DModelRotationTween(Handle, 300, 500, 0, 0, 1, 180);
        gfx.SnapshotVisibleObjects(2000);

        Assert.True(gfx.HasActiveTimedPresentation(2001));
        Assert.True(gfx.ForceCompleteTimedPresentationForFastForward(2001) >= 1);

        GfxState.GfxModel record = gfx.TryGetLive2DModel(Handle)!;
        Assert.False(record.Tweening);
        Assert.Equal(Matrix4x4.CreateScale(2, 2, 1), record.Scale);
        Assert.Equal(180f, record.Angle);
        Assert.False(gfx.HasActiveTimedPresentation(2001));
    }

    [Fact]
    public void ASnapshotStepsADrawnRecordAndTheWaitsSeeItRun()
    {
        GfxState gfx = DrawnRecord();
        gfx.StartLive2DModelTranslationTween(Handle, 0, 500, 100, 0, 0);

        Assert.True(gfx.HasActiveTimedPresentation(0));    // its start is not taken yet
        gfx.SnapshotVisibleObjects(2000);
        Assert.Equal(2000, gfx.TryGetLive2DModel(Handle)!.TweenStartMs);
        Assert.True(gfx.HasActiveTimedPresentation(2499));
        Assert.False(gfx.HasActiveTimedPresentation(2500));
    }

    [Fact]
    public void ARecordWhoseSlotHoldsNoModelIsNotDrawnAndDoesNotRun()
    {
        var gfx = new GfxState();
        gfx.SetLive2DModelSlot(Handle, 3);
        gfx.StartLive2DModelTranslationTween(Handle, 0, 500, 100, 0, 0);

        gfx.SnapshotVisibleObjects(2000);

        Assert.Equal(0, gfx.TryGetLive2DModel(Handle)!.TweenStartMs);
        Assert.False(gfx.HasActiveTimedPresentation(2000));
    }

    [Fact]
    public void TheForceCompleteRequestEndsATimedTranslationAtItsTarget()
    {
        GfxState gfx = DrawnRecord();
        gfx.StartLive2DModelTranslationTween(Handle, 300, 500, 100, 50, 0);
        gfx.SnapshotVisibleObjects(2000);

        Assert.True(gfx.ForceCompleteTimedPresentationForFastForward(2001) >= 1);

        GfxState.GfxModel record = gfx.TryGetLive2DModel(Handle)!;
        Assert.False(record.Tweening);
        Assert.Equal(Matrix4x4.CreateTranslation(100, 50, 0), record.Translation);
        Assert.False(gfx.HasActiveTimedPresentation(2001));
    }

    [Fact]
    public void EachDrawPlaysTheSlotsMotionsAndAnOp0x34eFadesOutWhatPlayed()
    {
        // age_live2d_model_update_and_draw@0x4783d0: the queue writes the parameters at each draw of the record.
        var w = new MocTestWriter();
        MocModel model = MocReader.Read(w.File(m => m.Model(() => m.Array(() => m.ParamDef("PARAM_A", 0, 10, 0)),
                                                             () => m.Array(), 64, 64)));
        var gfx = new GfxState();
        gfx.LoadLive2DModel(0, 0x1234, model);
        gfx.SetLive2DModelSlot(Handle, 0);
        MtnMotion first = MtnReader.Read(Encoding.ASCII.GetBytes("$fps=10\n$fadein=0\n$fadeout=0\nPARAM_A=2,4\n"));
        MtnMotion second = MtnReader.Read(Encoding.ASCII.GetBytes("$fadein=0\n$fadeout=0\nPARAM_A=7\n"));

        gfx.SetLive2DFadeOverride(0, 1, 500);             // the next motion fades out over 500 ms
        Assert.True(gfx.LoadLive2DMotion(0, 1, 0, true, first, 1000));
        gfx.SnapshotVisibleObjects(1000);
        GfxState.Live2DSlot slot = gfx.TryGetLive2DSlot(0)!;
        Assert.Equal(2f, slot.Pose!.Parameters[0]);
        gfx.SnapshotVisibleObjects(1050);
        Assert.Equal(3f, slot.Pose.Parameters[0]);
        Assert.Equal((500, true), (slot.LoadedMotionA!.FadeOutMs, slot.LoadedMotionA.Loop));

        Assert.True(gfx.LoadLive2DMotion(0, 2, 0, true, second, 2000));
        Assert.Equal(2, slot.Queue.Count);
        gfx.SnapshotVisibleObjects(2600);                 // past the first's fade-out: it goes, the second holds
        Assert.Equal(1, slot.Queue.Count);
        Assert.Equal(7f, slot.Pose.Parameters[0]);
    }

    [Fact]
    public void ASecondSnapshotAtOneMomentDoesNotStepTheMotionsAgain()
    {
        // A fading motion blends over the value the last step left, so a second step at one moment would blend twice;
        // a snapshot that is not a draw (a query, a transition's sample) leaves the pose as the draw left it.
        var w = new MocTestWriter();
        MocModel model = MocReader.Read(w.File(m => m.Model(() => m.Array(() => m.ParamDef("PARAM_A", 0, 10, 0)),
                                                             () => m.Array(), 64, 64)));
        var gfx = new GfxState();
        gfx.LoadLive2DModel(0, 0x1234, model);
        gfx.SetLive2DModelSlot(Handle, 0);
        MtnMotion motion = MtnReader.Read(Encoding.ASCII.GetBytes("$fadein=1000\n$fadeout=0\nPARAM_A=8\n"));
        Assert.True(gfx.LoadLive2DMotion(0, 1, 0, true, motion, 1000));
        GfxState.Live2DSlot slot = gfx.TryGetLive2DSlot(0)!;

        gfx.SnapshotVisibleObjects(1000);
        gfx.SnapshotVisibleObjects(1500);
        float once = slot.Pose!.Parameters[0];
        Assert.InRange(once, 0.01f, 7.99f);                // halfway through the fade-in
        gfx.SnapshotVisibleObjects(1500);
        Assert.Equal(once, slot.Pose.Parameters[0]);
        gfx.SnapshotVisibleObjects(1600);
        Assert.True(slot.Pose.Parameters[0] > once);
    }

    // A model of one parameter, PARAM_A from 0 to 10, on slot 0 and drawn by the record Handle.
    private static (GfxState Gfx, GfxState.Live2DSlot Slot) MotionSlot()
    {
        var w = new MocTestWriter();
        MocModel model = MocReader.Read(w.File(m => m.Model(() => m.Array(() => m.ParamDef("PARAM_A", 0, 10, 0)),
                                                             () => m.Array(), 64, 64)));
        var gfx = new GfxState();
        gfx.LoadLive2DModel(0, 0x1234, model);
        gfx.SetLive2DModelSlot(Handle, 0);
        return (gfx, gfx.TryGetLive2DSlot(0)!);
    }

    private static MtnMotion Motion(string lines) =>
        MtnReader.Read(Encoding.ASCII.GetBytes("$fadein=0\n$fadeout=0\n" + lines));

    [Fact]
    public void WhenTheQueueEmptiesMotionBEndsThenALoopingMotionAStartsAgain()
    {
        // age_live2d_model_update_and_draw@0x4783d0, at each draw before the queue updates: when the queue has
        // finished, motion B ends; else a looping motion A starts again; else motion A ends.
        var (gfx, slot) = MotionSlot();
        Assert.True(gfx.LoadLive2DMotion(0, 1, 0, true, Motion("$fps=10\nPARAM_A=1,2\n"), 1000));
        gfx.SnapshotVisibleObjects(1000);
        Assert.Equal(1f, slot.Pose!.Parameters[0]);

        Assert.True(gfx.LoadLive2DMotion(0, 2, 1, false, Motion("PARAM_A=9\n"), 1100));   // B fades A out at once
        gfx.SnapshotVisibleObjects(1100);
        Assert.Equal(9f, slot.Pose.Parameters[0]);
        Assert.Equal((true, true), (slot.MotionAPlaying, slot.MotionBPlaying));
        gfx.SnapshotVisibleObjects(1300);                 // B's one frame is past: the update finishes both entries
        gfx.SnapshotVisibleObjects(1400);                 // the queue is empty: B ends
        Assert.Equal((true, false), (slot.MotionAPlaying, slot.MotionBPlaying));
        Assert.Equal(9f, slot.Pose.Parameters[0]);
        gfx.SnapshotVisibleObjects(1500);                 // still empty: the looping A starts again, at its first frame
        Assert.Equal(1f, slot.Pose.Parameters[0]);
    }

    [Fact]
    public void AMotionANotLoopingEndsAndThenNothingWritesTheParameters()
    {
        var (gfx, slot) = MotionSlot();
        Assert.True(gfx.LoadLive2DMotion(0, 1, 0, false, Motion("PARAM_A=3\n"), 1000));
        gfx.SnapshotVisibleObjects(1000);
        gfx.SnapshotVisibleObjects(1200);                 // its one frame is past: the entry finishes
        gfx.SnapshotVisibleObjects(1300);                 // the queue is empty and A does not loop: A ends
        Assert.False(slot.MotionAPlaying);

        slot.Pose!.Parameters.Set(0, 5f);
        gfx.SnapshotVisibleObjects(1400);
        Assert.Equal(5f, slot.Pose.Parameters[0]);
    }

    [Fact]
    public void TwoRecordsOnOneSlotStepItsMotionsOncePerMoment()
    {
        // Native steps the slot at each record's draw, twice a frame here; the port once per clock value (live2d
        // design §4).
        float StepAt1500(bool twoRecords)
        {
            var (gfx, slot) = MotionSlot();
            if (twoRecords) gfx.SetLive2DModelSlot(Handle + 1, 0);
            gfx.LoadLive2DMotion(0, 1, 0, true, MtnReader.Read(Encoding.ASCII.GetBytes("$fadein=1000\n$fadeout=0\nPARAM_A=8\n")),
                                 1000);
            gfx.SnapshotVisibleObjects(1000);
            Assert.Equal(twoRecords ? 2 : 1, gfx.SnapshotVisibleObjects(1500).Count(item => item.Live2D != null));
            return slot.Pose!.Parameters[0];
        }

        Assert.Equal(StepAt1500(false), StepAt1500(true));
    }

    [Fact]
    public void Op0x244RestartsATimedTranslation()
    {
        // gfx_clear_fade_state_by_flag@0x4ad9f0 zeroes the start (+0x18) of each Live2D record with flag bit 1.
        GfxState gfx = DrawnRecord();
        gfx.StartLive2DModelTranslationTween(Handle, 0, 500, 100, 0, 0);
        gfx.SnapshotVisibleObjects(2000);

        gfx.RestartArmedColorFades();

        Assert.Equal(0, gfx.TryGetLive2DModel(Handle)!.TweenStartMs);
        gfx.SnapshotVisibleObjects(9000);
        Assert.Equal(9000, gfx.TryGetLive2DModel(Handle)!.TweenStartMs);
    }
}
