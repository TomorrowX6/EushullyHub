using System.Text;
using Ome.Engine.Moc;
using Xunit;

namespace Ome.Engine.Tests;

// The .MTN reader and the motion queue (live2d design §2.4, §3.1), on motions the tests write: native's
// live2d_Live2DMotion_loadMotion@0x4be490, AMotion::updateParam@0x4bfff0 and updateParamExe@0x4bdb40.
public sealed class MtnMotionTests
{
    private static MtnMotion Read(string text) => MtnReader.Read(Encoding.ASCII.GetBytes(text));

    private static MocParameters Parameters(params (string Id, float Min, float Max, float Default)[] parameters)
        => new(parameters.Select(p => new MocParameter(p.Id, p.Min, p.Max, p.Default)));

    [Fact]
    public void TheKeysTheirDefaultsAndTheirLimits()
    {
        MtnMotion motion = Read("# Live2D Animator Motion Data\r\n$fps=60\r\n\r\n$fadein=250.9\r\n$fadeout=0\r\nA=1\r\n");
        Assert.Equal((60f, 250, 0), (motion.Fps, motion.FadeInMs, motion.FadeOutMs));

        // An fps outside (5, 121) and a negative or missing fade leave the defaults; a key takes the line's last number.
        motion = Read("$fps=121\n$fadein=-5\n$fadeout=\nA=1\n");
        Assert.Equal((30f, 1000, 1000), (motion.Fps, motion.FadeInMs, motion.FadeOutMs));
        Assert.Equal(24f, Read("$fps=30,24\n").Fps);
        Assert.Equal(30f, Read("$fps =24\n").Fps);
    }

    [Fact]
    public void LinesKeepTheirNamesAndValuesAndTheLongestGivesTheLength()
    {
        MtnMotion motion = Read("PARAM_A=0,0.5,-1.25\n VISIBLE:PARTS_X=1\nLAYOUT:SCALE_X=1\nB=2\n#C=1,2,3,4,5\n");

        Assert.Equal(["PARAM_A", "VISIBLE:PARTS_X", "SCALE_X", "B"], motion.Tracks.Select(t => t.Name));
        Assert.Equal([MtnTrackKind.Parameter, MtnTrackKind.Visible, MtnTrackKind.Layout, MtnTrackKind.Parameter],
                     motion.Tracks.Select(t => t.Kind));
        Assert.Equal([0f, 0.5f, -1.25f], motion.Tracks[0].Values);
        Assert.Equal(3, motion.MaxFrames);
        Assert.Equal(100, motion.LoopDurationMs);      // 3 × 1000 / 30
    }

    [Fact]
    public void ANumberHasNoExponentAndItsFractionIsBuiltByTenths()
    {
        // 1e-5 reads as 1, then e is skipped and -5 is a second value.
        Assert.Equal([1f, -5f], Read("A=1e-5\n").Tracks[0].Values);
        // 0.58 is 0.5 + 8 × (0.1 × 0.1) in floats.
        float expected = 5 * 0.1f;
        expected += 8 * (0.1f * 0.1f);
        Assert.Equal(expected, Read("A=0.58\n").Tracks[0].Values[0]);
    }

    [Fact]
    public void ALineMayHaveFadesOfItsOwn()
    {
        MtnMotion motion = Read("$fadein:B=300\n$fadeout:B=\nA=1\nB=1\n");

        Assert.Equal((-1, -1), (motion.Tracks[0].FadeInMs, motion.Tracks[0].FadeOutMs));
        Assert.Equal((300, -1), (motion.Tracks[1].FadeInMs, motion.Tracks[1].FadeOutMs));
    }

    [Fact]
    public void AMotionInterpolatesItsFramesAndStepsOverALargeJump()
    {
        MocParameters parameters = Parameters(("A", 0, 10, 0), ("B", 0, 10, 0));
        var motion = new MocMotion(Read("$fps=10\n$fadein=0\n$fadeout=0\nA=0,2,4\nB=0,9,9\n")) { Loop = true };
        var queue = new MocMotionQueue();
        queue.Start(motion, 1000);

        queue.Update(parameters, 1000);                 // the first update starts it, at frame 0
        Assert.Equal((0f, 0f), (parameters[0], parameters[1]));
        queue.Update(parameters, 1050);                 // half a frame: A is halfway, B's jump of 9 is over 40% of 10
        Assert.Equal((1f, 0f), (parameters[0], parameters[1]));
        queue.Update(parameters, 1250);                 // frame 2.5: past the last value, each line holds it
        Assert.Equal((4f, 9f), (parameters[0], parameters[1]));
    }

    [Fact]
    public void ALoopingMotionRestartsAndAOneShotFinishes()
    {
        MocParameters parameters = Parameters(("A", 0, 10, 0));
        MtnMotion data = Read("$fps=10\n$fadein=0\n$fadeout=0\nA=1,2\n");
        var looping = new MocMotionQueue();
        looping.Start(new MocMotion(data) { Loop = true }, 0);
        looping.Update(parameters, 0);
        looping.Update(parameters, 200);                // frame 2 >= 2 frames: it restarts at the next update
        Assert.Equal(2f, parameters[0]);
        looping.Update(parameters, 200);
        Assert.Equal(1f, parameters[0]);
        Assert.Equal(1, looping.Count);

        var once = new MocMotionQueue();
        once.Start(new MocMotion(data), 0);
        once.Update(parameters, 0);
        once.Update(parameters, 200);
        Assert.Equal(0, once.Count);
        Assert.True(once.IsFinished);
    }

    [Fact]
    public void AMotionFadesInByTheEase()
    {
        MocParameters parameters = Parameters(("A", 0, 10, 0));
        var queue = new MocMotionQueue();
        queue.Start(new MocMotion(Read("$fadein=1000\n$fadeout=0\nA=10\n")) { Loop = true }, 0);

        queue.Update(parameters, 0);
        Assert.Equal(0f, parameters[0]);
        queue.Update(parameters, 500);                  // weight 0.5 - cos(0.5 × 3.1415) × 0.5, from 0
        Assert.Equal(10 * MocMotionQueue.Ease(0.5f), parameters[0], 5);
        Assert.Equal(0.5f, MocMotionQueue.Ease(0.5f), 3);
        Assert.Equal((0f, 1f), (MocMotionQueue.Ease(-1), MocMotionQueue.Ease(2)));
    }

    [Fact]
    public void StartingAMotionFadesOutTheOnesQueued()
    {
        MocParameters parameters = Parameters(("A", 0, 10, 0));
        var queue = new MocMotionQueue();
        var first = new MocMotion(Read("$fadein=0\n$fadeout=100\nA=4\n")) { Loop = true };
        queue.Start(first, 0);
        queue.Update(parameters, 0);
        Assert.Equal(4f, parameters[0]);

        queue.Start(new MocMotion(Read("$fadein=0\n$fadeout=0\nA=8\n")) { Loop = true }, 1000);
        queue.Update(parameters, 1050);                 // the first at half its fade-out, then the second over it
        Assert.Equal(8f, parameters[0]);
        Assert.Equal(2, queue.Count);
        queue.Update(parameters, 1101);                 // past the first's end: it goes
        Assert.Equal(1, queue.Count);
    }

    [Fact]
    public void ALineWithFadesOfItsOwnLeavesOutTheQueuesWeightAndTruncatesTheMotionsFades()
    {
        // updateParamExe@0x4bdb40: a line with a fade of its own weighs by (fade-out × the motion's weight) × fade-in,
        // its own fades or the motion's truncated to integers, and not by the queue's weight.
        MocParameters parameters = Parameters(("A", 0, 10, 0), ("B", 0, 10, 0), ("C", 0, 10, 0));
        var queue = new MocMotionQueue();
        queue.Start(new MocMotion(Read("$fadein=1000\n$fadeout=0\nA=10\nB=10\nC=10\n$fadein:A=0\n$fadeout:C=5000\n"))
                    { Loop = true }, 0);

        queue.Update(parameters, 0);
        queue.Update(parameters, 500);

        Assert.Equal(10f, parameters[0]);                                   // its own fade-in of 0: full weight
        Assert.Equal(10 * MocMotionQueue.Ease(0.5f), parameters[1], 5);     // the queue's weight, half way in
        Assert.Equal(0f, parameters[2]);                                    // the motion's fade-in truncated to 0
    }

    [Fact]
    public void AValueIsClampedAndAnUnknownNameAddsAParameter()
    {
        MocParameters parameters = Parameters(("A", 0, 1, 0));
        var queue = new MocMotionQueue();
        queue.Start(new MocMotion(Read("$fadein=0\n$fadeout=0\nA=5\nVISIBLE:P=1\nLAYOUT:X=3\n")) { Loop = true }, 0);

        queue.Update(parameters, 0);

        Assert.Equal(1f, parameters[0]);
        Assert.Equal(2, parameters.Count);              // VISIBLE:P, at weight 1; the layout line is never applied
        Assert.Equal(("VISIBLE:P", 1f), (parameters.Id(1), parameters[1]));
        Assert.Equal(-1, parameters.Find("X"));
    }
}
