using System.Collections.Generic;
using System.Linq;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Sys4;
using Ome.Engine.Vm;
using Xunit;

/// <summary>
/// The ops of 神のラプソディ's scripts the port had no handler for, each as /rhapsody/4.46E's handler leaves it
/// (docs/engine-re.md, "天秤のLa DEA。 against 神のラプソディ, triaged"): the queue's count (op 0x13e, native's TotalQ), the
/// display background's picture (0x25b), and the touch points (0x2fc, 0x2fd), which the port reads as none.
/// </summary>
public class Age446EOpsTests
{
    private const int Imm = 0, GlobalInt = 3;
    private const int Exit = 0x2, Mov = 0x55, ResetQueue = 0x132, Enqueue = 0x133, Dequeue = 0x134, CountQueue = 0x13e,
                      SetBackgroundPicture = 0x25b, PrimaryTouch = 0x2fc, TouchPoints = 0x2fd;

    private static readonly OpcodeTable Table = OpcodeTableJson.Load(Paths.OpcodesJson, "SYS4446");

    private static Operand I(long value) => new(Imm, value);
    private static Operand G(int address) => new(GlobalInt, address);

    private static (VirtualMachine Vm, RecordingWaits Host) Run(params (int, Operand[])[] instructions)
    {
        var ops = new List<(int, Operand[])>(instructions) { (Exit, []) };
        var host = new RecordingWaits();
        var vm = new VirtualMachine(ScriptAssembler.Assemble(Table, "AGE446E", ops, []), Table, host,
                                    build: EngineBuilds.Age446E);
        vm.Run();
        return (vm, host);
    }

    [Fact]
    public void TheQueueCountIsTheValuesNotYetTaken()
    {
        var (vm, host) = Run(
            (CountQueue, [I(0), G(0x300)]),            // the scene reset's empty queue
            (ResetQueue, [I(3)]),
            (Enqueue, [I(3), I(7)]), (Enqueue, [I(3), I(8)]), (Enqueue, [I(3), I(9)]),
            (CountQueue, [I(3), G(0x301)]),
            (Dequeue, [I(3), G(0x310), G(0x311)]),
            (CountQueue, [I(3), G(0x302)]),
            (Dequeue, [I(3), G(0x310), G(0x311)]), (Dequeue, [I(3), G(0x310), G(0x311)]),
            (Dequeue, [I(3), G(0x310), G(0x311)]),     // empty: success 0
            (CountQueue, [I(3), G(0x303)]),
            (Mov, [G(0x304), I(-5)]),
            (CountQueue, [I(11), G(0x304)]));          // refused: traced, nothing written

        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal((0L, 3L, 2L, 0L, -5L),
            (vm.Globals[0x300], vm.Globals[0x301], vm.Globals[0x302], vm.Globals[0x303], vm.Globals[0x304]));
        Assert.Contains("TotalQの引数が不正です．", Assert.Single(host.Warnings));
    }

    [Fact]
    public void TheBackgroundPictureIsKeptUntilAColorReplacesIt()
    {
        // 神のラプソディ's scripts have no op 0x25a, so SYS4446's table has none: its part goes through the state.
        var (vm, _) = Run((SetBackgroundPicture, [I(0x4a0c)]));
        Assert.Equal(0x4a0c, vm.Gfx.DisplayBackgroundPicture);
        Assert.Equal(0, vm.Gfx.DisplayBackgroundColor);   // native keeps the color surface in a window

        vm.Gfx.SetDisplayBackgroundColor(0x102030);       // op 0x25a: mode 1
        Assert.Null(vm.Gfx.DisplayBackgroundPicture);
    }

    [Fact]
    public void WithNoTouchInputBothReadsGiveNone()
    {
        int[] cells = Enumerable.Range(0x300, 12).ToArray();
        var setup = cells.Select(cell => (Mov, new[] { G(cell), I(77) })).ToArray();
        var (vm, host) = Run([
            .. setup,
            (PrimaryTouch, [G(0x300), G(0x301), G(0x302), G(0x303), G(0x304)]),
            (TouchPoints, [G(0x305), G(0x306), G(0x307), G(0x308), G(0x309), I(2)]),
        ]);

        Assert.Equal("exit", vm.HaltReason);
        Assert.Empty(host.Warnings);
        // Operand 1 is 0 and nothing else is written, as native does with no touch record.
        Assert.Equal(0, vm.Globals[0x300]);
        Assert.Equal(0, vm.Globals[0x305]);
        Assert.All(cells.Except([0x300, 0x305]), cell => Assert.Equal(77, vm.Globals[cell]));
    }
}
