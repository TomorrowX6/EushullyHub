using System;
using System.Collections.Generic;
using System.Linq;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Modding;
using Ome.Engine.Natives;
using Ome.Engine.Persistence;
using Ome.Engine.Sys4;
using Ome.Engine.Vm;
using Xunit;

public class VmPerformanceTests
{
    private const int T_IMM = 0, T_GINT = 3, T_GSTR = 5, T_LINT = 9;
    private const long NoJump = 0xFFFFFFFF;

    private static readonly OpcodeTable Table = OpcodeTableJson.Load(Paths.OpcodesJson);

    private static int Op(string canonicalLabel)
        => Table.Entries.First(e => e.CanonicalLabel == canonicalLabel).Opcode;

    // -------------------------------------------------------------------------
    // ScriptMemory: Paged Integer Bank, Overflow, DenseIntegers, Save/Load, Reset
    // -------------------------------------------------------------------------

    [Fact]
    public void PagedScriptMemory_HandlesPageBoundariesExplicitZeroAndOverflow()
    {
        var memory = new ScriptMemory();
        Assert.Empty(memory.Integers);
        Assert.Equal(0, memory.Integer(0));
        Assert.Equal(0, memory.Integer(4096));
        Assert.Equal(0, memory.Integer(-5));
        Assert.Equal(0, memory.Integer(ScriptMemory.PagedIntegerBank.PageCapacity + 7));

        // Write across page boundaries, high sankai-scale address, explicit zero, and 32-bit sign-extension edge.
        memory.SetInteger(0, 11);
        memory.SetInteger(4095, 22);
        memory.SetInteger(4096, 33);
        memory.SetInteger(4097, 0); // explicit zero must be present in Integers dictionary
        memory.SetInteger(3_500_000, 0x8000_0000L); // normalizes to int.MinValue
        memory.SetInteger(ScriptMemory.PagedIntegerBank.PageCapacity - 1, -77);

        // Overflow addresses: negative and >= PageCapacity.
        memory.SetInteger(-1, 501);
        memory.SetInteger(-9999, -502);
        memory.SetInteger(ScriptMemory.PagedIntegerBank.PageCapacity, 601);
        memory.SetInteger(10_000_000, 602);

        Assert.Equal(10, memory.Integers.Count);
        Assert.Equal(11, memory.Integer(0));
        Assert.Equal(22, memory.Integer(4095));
        Assert.Equal(33, memory.Integer(4096));
        Assert.Equal(0, memory.Integer(4097));
        Assert.Equal(int.MinValue, memory.Integer(3_500_000));
        Assert.Equal(-77, memory.Integer(ScriptMemory.PagedIntegerBank.PageCapacity - 1));
        Assert.Equal(501, memory.Integer(-1));
        Assert.Equal(-502, memory.Integer(-9999));
        Assert.Equal(601, memory.Integer(ScriptMemory.PagedIntegerBank.PageCapacity));
        Assert.Equal(602, memory.Integer(10_000_000));

        // Presence semantics: explicit 0 is present; untouched neighbor is absent.
        Assert.True(memory.Integers.ContainsKey(4097));
        Assert.Equal(0, memory.Integers[4097]);
        Assert.True(memory.Integers.TryGetValue(4097, out long explicitZero));
        Assert.Equal(0, explicitZero);
        Assert.False(memory.Integers.ContainsKey(4098));
        Assert.False(memory.Integers.TryGetValue(4098, out _));
        Assert.Throws<KeyNotFoundException>(() => memory.Integers[4098]);

        // Overwrite existing entries does not change Count.
        memory.SetInteger(4096, 333);
        memory.SetInteger(-1, 555);
        Assert.Equal(10, memory.Integers.Count);
        Assert.Equal(333, memory.Integer(4096));
        Assert.Equal(555, memory.Integer(-1));

        // Enumeration, Keys, and Values match exactly.
        var expected = new Dictionary<int, long>
        {
            [0] = 11,
            [4095] = 22,
            [4096] = 333,
            [4097] = 0,
            [3_500_000] = int.MinValue,
            [ScriptMemory.PagedIntegerBank.PageCapacity - 1] = -77,
            [-1] = 555,
            [-9999] = -502,
            [ScriptMemory.PagedIntegerBank.PageCapacity] = 601,
            [10_000_000] = 602,
        };
        Assert.Equal(expected, memory.Integers.ToDictionary(kv => kv.Key, kv => kv.Value));
        Assert.Equal(expected.Keys.OrderBy(k => k), memory.Integers.Keys.OrderBy(k => k));
        Assert.Equal(expected.Values.OrderBy(v => v), memory.Integers.Values.OrderBy(v => v));

        // PutBack removal restores absent state and zero invariant (both paged and overflow).
        memory.PutBack(JournalBank.Integer, 4096, present: false, number: 0, text: null);
        memory.PutBack(JournalBank.Integer, -1, present: false, number: 0, text: null);
        Assert.Equal(8, memory.Integers.Count);
        Assert.False(memory.Integers.ContainsKey(4096));
        Assert.Equal(0, memory.Integer(4096));
        Assert.False(memory.Integers.ContainsKey(-1));
        Assert.Equal(0, memory.Integer(-1));
    }

    [Fact]
    public void PagedScriptMemory_DenseIntegersAndSaveRoundTripAndReset()
    {
        var memory = new ScriptMemory();
        memory.SetInteger(0, 7);
        memory.SetInteger(4095, -12);
        memory.SetInteger(4096, 42);
        memory.SetInteger(12290, 999);   // page 3, leaving pages 1..2 partially empty / page 2 empty
        memory.SetInteger(20000, 12345); // past the 13000-slot save prefix
        memory.SetInteger(-5, 88);       // negative overflow must not appear in dense prefix
        memory.SetFloat(2, BitConverter.SingleToInt32Bits(3.5f));
        memory.SetString(1, "テスト");
        memory.SetPointer(3, 0x200);

        int[] dense = memory.DenseIntegers(13000);
        Assert.Equal(13000, dense.Length);
        Assert.Equal(7, dense[0]);
        Assert.Equal(-12, dense[4095]);
        Assert.Equal(42, dense[4096]);
        Assert.Equal(0, dense[8192]);
        Assert.Equal(999, dense[12290]);
        Assert.Equal(0, dense[12999]);
        Assert.Empty(memory.DenseIntegers(0));

        var dims = new NativeSaveBankDimensions(13000, 10, 4, 5, 1, 1);
        NativeNumberedSaveState saved = memory.WriteSaveRecords(
            NativeNumberedSaveCodec.Empty([]), dims, keepsFloats: true);

        var loaded = new ScriptMemory();
        loaded.SetInteger(99, 777);      // must be wiped by ReadSaveRecords
        loaded.SetInteger(20000, 888);   // past prefix, must be wiped by ReadSaveRecords
        loaded.ReadSaveRecords(saved, keepsFloats: true);

        Assert.Equal(
            new Dictionary<int, long> { [0] = 7, [4095] = -12, [4096] = 42, [12290] = 999 },
            loaded.Integers.ToDictionary(kv => kv.Key, kv => kv.Value));
        Assert.Equal(0, loaded.Integer(99));
        Assert.Equal(0, loaded.Integer(20000));
        Assert.Equal(BitConverter.SingleToInt32Bits(3.5f), loaded.Float(2));
        Assert.Equal("テスト", loaded.String(1));
        Assert.Equal(0x200, loaded.IntegerPointer(3));

        // ResetScene wipes everything cleanly.
        loaded.ResetScene();
        Assert.Empty(loaded.Integers);
        Assert.Equal(0, loaded.Integer(0));
        Assert.Equal(0, loaded.Integer(12290));
        Assert.All(loaded.DenseIntegers(5000), v => Assert.Equal(0, v));
    }

    [Fact]
    public void ScriptMemory_ResetQueueAndStackReuseCollectionsCleanly()
    {
        var memory = new ScriptMemory();
        for (int round = 0; round < 5; round++)
        {
            Assert.Equal(ScriptCollectionStatus.Done, memory.ResetQueue(1));
            Assert.Equal(ScriptCollectionStatus.Done, memory.Enqueue(1, round * 10 + 1));
            Assert.Equal(ScriptCollectionStatus.Done, memory.Enqueue(1, round * 10 + 2));
            Assert.Equal(ScriptCollectionStatus.Done, memory.QueueCount(1, out int qCount));
            Assert.Equal(2, qCount);
            Assert.Equal(ScriptCollectionStatus.Done, memory.TryDequeue(1, out bool ok, out int v1));
            Assert.True(ok);
            Assert.Equal(round * 10 + 1, v1);

            Assert.Equal(ScriptCollectionStatus.Done, memory.ResetStack(2));
            Assert.Equal(ScriptCollectionStatus.Done, memory.Push(2, round * 10 + 3));
            Assert.Equal(ScriptCollectionStatus.Done, memory.Push(2, round * 10 + 4));
            Assert.Equal(ScriptCollectionStatus.Done, memory.TryPop(2, out ok, out int s1));
            Assert.True(ok);
            Assert.Equal(round * 10 + 4, s1);
        }
        Assert.Equal(ScriptCollectionStatus.Done, memory.ResetQueue(1));
        Assert.Equal(ScriptCollectionStatus.Done, memory.QueueCount(1, out int afterReset));
        Assert.Equal(0, afterReset);
        Assert.Equal(ScriptCollectionStatus.Done, memory.ResetStack(2));
        Assert.Equal(ScriptCollectionStatus.Done, memory.TryPop(2, out bool popped, out _));
        Assert.False(popped);
    }

    // -------------------------------------------------------------------------
    // Frame: Inline Locals [0..31] + Overflow + Reset/Overwrite
    // -------------------------------------------------------------------------

    [Fact]
    public void Frame_InlineAndOverflowLocalsPreserveExactDictionarySemantics()
    {
        var frame = new Frame();
        Assert.Empty(frame.I);
        Assert.Equal(0, frame.GetInteger(0));
        Assert.Equal(0, frame.GetInteger(31));
        Assert.Equal(0, frame.GetInteger(32));
        Assert.Equal(0, frame.GetInteger(-1));

        // Populate all inline slots plus overflow slots.
        int cap = Frame.InlineIntegerCapacity;
        for (int i = 0; i < cap; i++)
            frame.SetInteger(i, i == 5 ? 0 : i * 100);
        frame.SetInteger(cap, cap * 100);
        frame.SetInteger(cap + 96, 0x8000_0000L); // normalizes to int.MinValue
        frame.SetInteger(-3, -300);

        Assert.Equal(cap + 3, frame.I.Count);
        Assert.True(frame.I.ContainsKey(5));
        Assert.Equal(0, frame.I[5]);
        Assert.Equal((cap - 1) * 100, frame.GetInteger(cap - 1));
        Assert.Equal(cap * 100, frame.GetInteger(cap));
        Assert.Equal(int.MinValue, frame.GetInteger(cap + 96));
        Assert.Equal(-300, frame.GetInteger(-3));
        Assert.False(frame.I.ContainsKey(cap + 1));
        Assert.Throws<KeyNotFoundException>(() => frame.I[cap + 1]);

        // Overwriting inline and overflow slots updates values without changing Count.
        frame.SetInteger(0, -1);
        frame.SetInteger(cap - 1, 999);
        frame.SetInteger(cap, 4444);
        Assert.Equal(cap + 3, frame.I.Count);
        Assert.Equal(-1, frame.I[0]);
        Assert.Equal(999, frame.I[cap - 1]);
        Assert.Equal(4444, frame.I[cap]);

        // Enumeration covers every written inline and overflow key.
        var materialized = frame.I.ToDictionary(kv => kv.Key, kv => kv.Value);
        Assert.Equal(cap + 3, materialized.Count);
        Assert.Equal(-1, materialized[0]);
        Assert.Equal(0, materialized[5]);
        Assert.Equal(999, materialized[cap - 1]);
        Assert.Equal(4444, materialized[cap]);
        Assert.Equal(int.MinValue, materialized[cap + 96]);
        Assert.Equal(-300, materialized[-3]);

        // ClearIntegers resets both inline and overflow storage cleanly.
        frame.ClearIntegers();
        Assert.Empty(frame.I);
        Assert.Equal(0, frame.GetInteger(0));
        Assert.Equal(0, frame.GetInteger(cap - 1));
        Assert.Equal(0, frame.GetInteger(cap));
        Assert.Equal(0, frame.GetInteger(-3));
        Assert.False(frame.TryGetInteger(5, out _));
        Assert.False(frame.TryGetInteger(cap, out _));
    }

    // -------------------------------------------------------------------------
    // Jump Target Cache & Indirect Call Safety & Instruction/Script Concrete Arrays
    // -------------------------------------------------------------------------

    [Fact]
    public void InstructionAndScript_ConcreteArraysStayInSyncWithReadOnlyViews()
    {
        var listArgs = new List<Operand> { new(T_GINT, 1), new(T_IMM, 42) };
        var ins = new Instruction(10, 0x55, listArgs);
        Assert.Equal(2, ins.ArgArray.Length);
        Assert.Equal(42, ins.ArgArray[1].Value);

        var updated = ins with { Args = new[] { new Operand(T_LINT, 3) } };
        Assert.Single(updated.ArgArray);
        Assert.Equal(3, updated.ArgArray[0].Value);
        Assert.NotEqual(ins, updated);

        var (off, op, args) = updated;
        Assert.Equal((10, 0x55, 1), (off, op, args.Count));
    }

    [Fact]
    public void JumpTargetCache_HandlesLoopsBranchesDirectAndIndirectCalls()
    {
        int mov = Op("mov"), add = Op("add"), lt = Op("lt"), jcc = Op("jcc"),
            jmp = Op("jmp"), call = Op("call"), ret = Op("ret"), exit = Op("exit");

        // Program:
        //   0 (off 0):  mov L[0], 0           ; loop counter i = 0
        //   1 (off 10): mov L[1], 0           ; sum = 0
        //   2 (off 20): mov L[2], 0           ; alternating flag
        //   3 (off 30): lt  L[3], L[0], 100   ; L[3] = (i < 100)
        //   4 (off 40): jcc L[3], 50, 140     ; true -> off 50 (body), false -> off 140 (done)
        //   5 (off 50): call 160              ; direct call: L[1] += 1
        //   6 (off 60): jcc L[2], 80, 70      ; alternate true/false targets on every iteration!
        //   7 (off 70): mov L[4], 180         ; dynamic callee A (adds 2)
        //   8 (off 80): mov L[2], 1           ; (wait: jmp past 90 if came from 70) -> structure cleanly below
        // Let's lay out exact non-overlapping blocks:
        //   0  (0):   mov L[0], 0             ; i = 0
        //   1  (10):  mov L[1], 0             ; sum = 0
        //   2  (20):  mov L[2], 0             ; toggle = 0
        //   3  (30):  lt  L[3], L[0], 50      ; i < 50?
        //   4  (40):  jcc L[3], 50, 150       ; true -> 50, false -> 150 (exit)
        //   5  (50):  call 170                ; direct call -> sum += 1
        //   6  (60):  jcc L[2], 100, 70       ; toggle != 0 -> 100, else -> 70
        //   7  (70):  mov L[4], 190           ; indirect target A (sum += 2)
        //   8  (80):  mov L[2], 1             ; toggle = 1
        //   9  (90):  jmp 120                 ; merge
        //   10 (100): mov L[4], 210           ; indirect target B (sum += 5)
        //   11 (110): mov L[2], 0             ; toggle = 0
        //   12 (120): call *L[4]              ; indirect dynamic call switching between 190 and 210!
        //   13 (130): add L[0], L[0], 1       ; i++
        //   14 (140): jmp 30                  ; back to loop header
        //   15 (150): mov G[0x10], L[1]       ; store final sum in G[0x10]
        //   16 (160): exit
        //   17 (170): add L[1], L[1], 1       ; direct callee
        //   18 (180): ret
        //   19 (190): add L[1], L[1], 2       ; indirect callee A
        //   20 (200): ret
        //   21 (210): add L[1], L[1], 5       ; indirect callee B
        //   22 (220): ret
        Operand L(int i) => new(T_LINT, i);
        Operand G(int i) => new(T_GINT, i);
        Operand I(long v) => new(T_IMM, v);

        var instructions = new[]
        {
            new Instruction(0,   mov,  new[] { L(0), I(0) }),
            new Instruction(10,  mov,  new[] { L(1), I(0) }),
            new Instruction(20,  mov,  new[] { L(2), I(0) }),
            new Instruction(30,  lt,   new[] { L(3), L(0), I(50) }),
            new Instruction(40,  jcc,  new[] { L(3), I(50), I(150) }),
            new Instruction(50,  call, new[] { I(170) }),
            new Instruction(60,  jcc,  new[] { L(2), I(100), I(70) }),
            new Instruction(70,  mov,  new[] { L(4), I(190) }),
            new Instruction(80,  mov,  new[] { L(2), I(1) }),
            new Instruction(90,  jmp,  new[] { I(120) }),
            new Instruction(100, mov,  new[] { L(4), I(210) }),
            new Instruction(110, mov,  new[] { L(2), I(0) }),
            new Instruction(120, call, new[] { L(4) }),
            new Instruction(130, add,  new[] { L(0), L(0), I(1) }),
            new Instruction(140, jmp,  new[] { I(30) }),
            new Instruction(150, mov,  new[] { G(0x10), L(1) }),
            new Instruction(160, exit, Array.Empty<Operand>()),
            new Instruction(170, add,  new[] { L(1), L(1), I(1) }),
            new Instruction(180, ret,  Array.Empty<Operand>()),
            new Instruction(190, add,  new[] { L(1), L(1), I(2) }),
            new Instruction(200, ret,  Array.Empty<Operand>()),
            new Instruction(210, add,  new[] { L(1), L(1), I(5) }),
            new Instruction(220, ret,  Array.Empty<Operand>()),
        };
        var indexByOffset = instructions.Select((ins, idx) => (ins.Offset, idx)).ToDictionary(x => x.Offset, x => x.idx);
        var script = new Script
        {
            Name = "LOOPTEST.BIN",
            Header = new ScriptHeader(0, 0, 0, 0, 0, 0),
            Instructions = instructions,
            IndexByOffset = indexByOffset,
            Strings = new Dictionary<int, string>(),
        };

        // Run twice on the SAME Script instance so the second run hits the warmed jump target cache from step 1.
        for (int run = 0; run < 2; run++)
        {
            var vm = new VirtualMachine(script, Table, new HeadlessWaits());
            vm.Run();
            Assert.Equal("exit", vm.HaltReason);
            // 50 iterations: direct call adds 1*50=50; 25 even iterations add 2*25=50; 25 odd iterations add 5*25=125 => 225.
            Assert.Equal(225, vm.Globals[0x10]);
        }

        // Verify NoJump fallthrough and missing-target fallback also work cleanly.
        var fallbackScript = new Script
        {
            Name = "FALLBACK.BIN",
            Header = new ScriptHeader(0, 0, 0, 0, 0, 0),
            Instructions = new[]
            {
                new Instruction(0,  jcc,  new[] { I(1), I(NoJump), I(9999) }), // true -> NoJump -> pc+1
                new Instruction(10, call, new[] { I(9999) }),                  // unresolved direct call -> no-op
                new Instruction(20, jmp,  new[] { I(9999) }),                  // unresolved jmp -> pc+1
                new Instruction(30, mov,  new[] { G(0x20), I(77) }),
                new Instruction(40, exit, Array.Empty<Operand>()),
            },
            IndexByOffset = new Dictionary<int, int> { [0] = 0, [10] = 1, [20] = 2, [30] = 3, [40] = 4 },
            Strings = new Dictionary<int, string>(),
        };
        var vm2 = new VirtualMachine(fallbackScript, Table, new HeadlessWaits());
        vm2.Run();
        Assert.Equal("exit", vm2.HaltReason);
        Assert.Equal(77, vm2.Globals[0x20]);
    }

    // -------------------------------------------------------------------------
    // ArrayPool Ops: OpCopyDwords & OpSortIndicesByKeySum + Fullwidth Widening
    // -------------------------------------------------------------------------

    [Fact]
    public void PooledMemoryCollectionOpsAndFullwidthStringConversion_WorkCorrectly()
    {
        int copyDwords = Op("copy-dwords");
        int sortIndices = Op("sort-indices-by-key-sum");
        int mov = Op("mov");
        int exit = Op("exit");

        Operand G(int i) => new(T_GINT, i);
        Operand GS(int i) => new(T_GSTR, i);
        Operand I(long v) => new(T_IMM, v);

        // 1. Overlapping copy-dwords (source 4090..4109 -> dest 4095..4114 across page boundary)
        // 2. Stable sort-indices-by-key-sum with ties and negative keys, plus count=0 edge case
        // 3. AsciiToFullwidth via mov GS[0], -1234
        var instructions = new[]
        {
            new Instruction(0,  copyDwords,  new[] { G(4090), G(4095), I(20) }),
            new Instruction(10, copyDwords,  new[] { G(4090), G(4095), I(0) }),
            new Instruction(20, sortIndices, new[] { G(5000), G(5100), G(5200), I(5) }),
            new Instruction(30, sortIndices, new[] { G(5300), G(5100), G(5200), I(0) }),
            new Instruction(40, mov,         new[] { GS(0), I(-1234) }),
            new Instruction(50, exit,        Array.Empty<Operand>()),
        };
        var script = new Script
        {
            Name = "POOLOPS.BIN",
            Header = new ScriptHeader(0, 0, 0, 0, 0, 0),
            Instructions = instructions,
            IndexByOffset = new Dictionary<int, int> { [0] = 0, [10] = 1, [20] = 2, [30] = 3, [40] = 4, [50] = 5 },
            Strings = new Dictionary<int, string>(),
        };

        var vm = new VirtualMachine(script, Table, new HeadlessWaits());
        for (int i = 0; i < 20; i++) vm.SeedGlobal(4090 + i, 100 + i);
        // Keys: idx0: 10+(-5)=5, idx1: -10+0=-10, idx2: 2+3=5 (tie with idx0), idx3: 0+(-10)=-10 (tie with idx1), idx4: 1+1=2
        int[] keyA = { 10, -10, 2, 0, 1 };
        int[] keyB = { -5, 0, 3, -10, 1 };
        for (int i = 0; i < 5; i++)
        {
            vm.SeedGlobal(5100 + i, keyA[i]);
            vm.SeedGlobal(5200 + i, keyB[i]);
        }
        vm.SeedGlobal(5300, 999); // count=0 sort must still seed output[0] = 0

        vm.Run();
        Assert.Equal("exit", vm.HaltReason);

        // Verify overlapping copy preserved original source values in dest[4095..4114].
        for (int i = 0; i < 20; i++)
            Assert.Equal(100 + i, vm.Globals[4095 + i]);

        // Verify stable ascending permutation: sums (-10: 1, 3), (2: 4), (5: 0, 2).
        Assert.Equal(new long[] { 1, 3, 4, 0, 2 }, Enumerable.Range(0, 5).Select(i => vm.Globals[5000 + i]).ToArray());
        // Verify count=0 seeded element 0 to 0.
        Assert.Equal(0, vm.Globals[5300]);
        // Verify fullwidth widening without LINQ.
        Assert.Equal("－１２３４", vm.GlobalStrings[0]);
    }

    // -------------------------------------------------------------------------
    // ZeroIntegerRange: Verita BTL.BIN 1,000,000-element clear with 0 empty-page allocs
    // -------------------------------------------------------------------------

    [Fact]
    public void ZeroIntegerRange_ClearsOneMillionCellsWithZeroEmptyPageAllocationsAndPreservesOverflowCheck()
    {
        var memory = new ScriptMemory();

        // 1. Clearing 1,000,000 empty cells (Verita BTL.BIN@0098 pattern) allocates 0 pages!
        memory.ZeroIntegerRange(0x27b7a8, 1_000_000);
        Assert.Equal(0, memory.AllocatedIntegerPages);
        Assert.Empty(memory.Integers);

        // 2. Write a few cells inside and outside the range, across multiple pages + overflow.
        memory.SetInteger(0x27b7a7, 111); // 1 before range: must survive
        memory.SetInteger(0x27b7a8, 222); // start of range: must become 0 (present!)
        memory.SetInteger(0x280000, 333); // middle page: must become 0 (present!)
        memory.SetInteger(0x27b7a8 + 999_999, 444); // end of range: must become 0 (present!)
        memory.SetInteger(0x27b7a8 + 1_000_000, 555); // 1 past range: must survive
        int pagesBefore = memory.AllocatedIntegerPages;
        Assert.Equal(3, pagesBefore); // page of 0x27b7a7/0x27b7a8, page of 0x280000, page of end/end+1

        memory.ZeroIntegerRange(0x27b7a8, 1_000_000);

        // No additional pages allocated during the 1M-cell clear!
        Assert.Equal(pagesBefore, memory.AllocatedIntegerPages);
        Assert.Equal(111, memory.Integer(0x27b7a7));
        Assert.Equal(0, memory.Integer(0x27b7a8));
        Assert.Equal(0, memory.Integers[0x27b7a8]); // Present bit preserved
        Assert.Equal(0, memory.Integers[0x280000]); // Present bit preserved
        Assert.Equal(0, memory.Integers[0x27b7a8 + 999_999]);
        Assert.Equal(555, memory.Integer(0x27b7a8 + 1_000_000));

        // 3. Overflow addresses inside range are zeroed; neighbors outside survive.
        int ovStart = ScriptMemory.PagedIntegerBank.PageCapacity - 2;
        memory.SetInteger(ovStart, 10);
        memory.SetInteger(ovStart + 2, 20); // PageCapacity (overflow)
        memory.SetInteger(ovStart + 5, 30); // outside range
        memory.ZeroIntegerRange(ovStart, 4);
        Assert.Equal(0, memory.Integers[ovStart]);
        Assert.Equal(0, memory.Integers[ovStart + 2]);
        Assert.Equal(30, memory.Integers[ovStart + 5]);

        // 4. Checked int32 overflow throws OverflowException, while count==1 at int.MaxValue succeeds.
        memory.SetInteger(int.MaxValue, 99);
        memory.ZeroIntegerRange(int.MaxValue, 1);
        Assert.Equal(0, memory.Integers[int.MaxValue]);
        Assert.Throws<OverflowException>(() => memory.ZeroIntegerRange(int.MaxValue, 2));

        // 5. Via VM OpZeroIntRange (0x6c) on 1,000,000 elements.
        int zeroRange = Op("zero-int-range");
        int exit = Op("exit");
        var script = new Script
        {
            Name = "VERITA_BTL_ZERO.BIN",
            Header = new ScriptHeader(0, 0, 0, 0, 0, 0),
            Instructions = new[]
            {
                new Instruction(0, zeroRange, new[] { new Operand(T_GINT, 0x27b7a8), new Operand(T_IMM, 1_000_000) }),
                new Instruction(10, exit, Array.Empty<Operand>()),
            },
            IndexByOffset = new Dictionary<int, int> { [0] = 0, [10] = 1 },
            Strings = new Dictionary<int, string>(),
        };
        var vm = new VirtualMachine(script, Table, new HeadlessWaits());
        vm.SeedGlobal(0x27b7a8, 777);
        vm.SeedGlobal(0x27b7a7, 888);
        vm.Run();
        Assert.Equal("exit", vm.HaltReason);
        Assert.Equal(0, vm.Globals[0x27b7a8]);
        Assert.Equal(888, vm.Globals[0x27b7a7]);
        Assert.Equal(1, vm.Memory.AllocatedIntegerPages);
    }
}
