using Ome.Engine.Natives;
using Ome.Engine.Persistence;

/// <summary>
/// The script memory native (Ome.Engine/Natives/ScriptMemory*.cs; engine layering milestone 9, plan addition 3) on its
/// own: the five banks, the engine's string bytes, the queues and stacks of ops 0x132 to 0x139, op 0x9's reset and the
/// banks' sections of a numbered save.
/// </summary>
public class ScriptMemoryTests
{
    [Fact]
    public void UnsetCellsReadZeroAndAPointerCellFallsBackToTheIntegerCell()
    {
        var memory = new ScriptMemory();
        memory.SetInteger(7, 0x1234);

        Assert.Equal(0, memory.Integer(3));
        Assert.Equal("", memory.String(3));
        Assert.Equal(0x1234, memory.IntegerPointer(7));   // never set as a pointer: the banks overlap
        memory.SetPointer(7, 0x40);
        Assert.Equal(0x40, memory.IntegerPointer(7));
        Assert.Equal(0x1234, memory.StringPointer(7));
    }

    [Fact]
    public void AStringsLengthIsItsCp932BytesUpToTheFirstNul()
    {
        var memory = new ScriptMemory();

        Assert.Equal(4, memory.ByteLength("魔王"));
        Assert.Equal(3, memory.ByteLength("abc\0魔王"));
    }

    [Fact]
    public void QueuesAndStacksReportTheirStatus()
    {
        var memory = new ScriptMemory();

        // Every queue is there, empty, before any reset: native builds them when the engine starts.
        Assert.Equal(ScriptCollectionStatus.Done, memory.TryDequeue(3, out bool none, out _));
        Assert.False(none);
        Assert.Equal(ScriptCollectionStatus.Done, memory.Enqueue(3, 4));
        Assert.Equal(ScriptCollectionStatus.OutOfRange, memory.ResetQueue(11));
        Assert.Equal(ScriptCollectionStatus.OutOfRange, memory.Push(-1, 5));
        Assert.Equal(ScriptCollectionStatus.Done, memory.ResetQueue(2));
        memory.Enqueue(2, 5);
        memory.Enqueue(2, 6);
        memory.Push(2, 7);   // a stack is ready from the start
        memory.Push(2, 8);

        Assert.Equal(ScriptCollectionStatus.Done, memory.TryDequeue(2, out bool taken, out int value));
        Assert.True(taken);
        Assert.Equal(5, value);
        memory.TryPop(2, out taken, out value);
        Assert.Equal(8, value);
        memory.TryDequeue(2, out _, out _);
        memory.TryDequeue(2, out taken, out _);
        Assert.False(taken);
    }

    [Fact]
    public void ASceneResetClearsTheBanksTheQueuesAndTheStacks()
    {
        var memory = new ScriptMemory();
        memory.SetInteger(1, 2);
        memory.SetFloat(1, 3);
        memory.SetString(1, "x");
        memory.SetPointer(1, 4);
        memory.SetStringPointer(1, 5);
        memory.ResetQueue(0);
        memory.Enqueue(0, 9);
        memory.Push(0, 9);

        memory.ResetScene();

        Assert.Empty(memory.Integers);
        Assert.Empty(memory.Floats);
        Assert.Empty(memory.Strings);
        Assert.Empty(memory.Pointers);
        Assert.Empty(memory.StringPointers);
        memory.TryPop(0, out bool popped, out _);
        Assert.False(popped);
        memory.TryDequeue(0, out bool dequeued, out _);
        Assert.False(dequeued);
    }

    [Fact]
    public void TheBanksSaveAsDensePrefixesAndALoadReplacesThemWhole()
    {
        var memory = new ScriptMemory();
        memory.SetInteger(0, 1);
        memory.SetInteger(2, 3);
        memory.SetInteger(9, 99);   // past the saved prefix
        memory.SetString(1, "保存");
        memory.SetPointer(0, 0x30);
        var dimensions = new NativeSaveBankDimensions(4, 1, 2, 1, 1, 1);

        NativeNumberedSaveState saved = memory.WriteSaveRecords(NativeNumberedSaveCodec.Empty([]), dimensions,
                                                               keepsFloats: false);

        Assert.Equal([1, 0, 3, 0], saved.IntegerGlobals);
        Assert.Equal(["", "保存"], saved.StringGlobals);
        Assert.Equal([0x30], saved.PointerGlobals);

        var loaded = new ScriptMemory();
        loaded.SetInteger(9, 99);   // a load zeroes the whole bank first
        loaded.ReadSaveRecords(saved, keepsFloats: false);

        Assert.Equal(new Dictionary<int, long> { [0] = 1, [2] = 3 }, loaded.Integers);
        Assert.Equal("保存", loaded.String(1));
        Assert.Equal(0x30, loaded.IntegerPointer(0));
        Assert.Empty(loaded.Floats);
    }

    [Fact]
    public void HighGlobalAddressesUpToSixteenMillionStayInPagedStorage()
    {
        Assert.True(ScriptMemory.PagedIntegerBank.PageCapacity >= 0x1000000);
        var memory = new ScriptMemory();
        int[] highAddresses = [0x8DC258, 0x8DC25F, 0x903CB0, 0xF45D8D];
        for (int i = 0; i < highAddresses.Length; i++)
            memory.SetInteger(highAddresses[i], 1000 + i);

        for (int i = 0; i < highAddresses.Length; i++)
            Assert.Equal(1000 + i, memory.Integer(highAddresses[i]));

        memory.ZeroIntegerRange(0x8DC258, 8);
        Assert.Equal(0, memory.Integer(0x8DC258));
        Assert.Equal(0, memory.Integer(0x8DC25F));
        Assert.Equal(1002, memory.Integer(0x903CB0));
        Assert.Equal(1003, memory.Integer(0xF45D8D));
    }

    /// <summary>Layout 3's six sections (docs/sys4-format-notes.md, the six counts): the floats are written and come
    /// back only on a build that keeps them, and the string pointers never.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheFloatsAreSavedOnlyWhereTheBuildKeepsThemAndTheStringPointersNever(bool keepsFloats)
    {
        int bits = BitConverter.SingleToInt32Bits(2.5f);
        var memory = new ScriptMemory();
        memory.SetFloat(0, bits);
        memory.SetStringPointer(0, 0x44);
        var dimensions = new NativeSaveBankDimensions(1, 1, 1, 1, 1, 1);

        NativeNumberedSaveState saved = memory.WriteSaveRecords(NativeNumberedSaveCodec.Empty([]), dimensions, keepsFloats);

        Assert.Equal([keepsFloats ? bits : 0], saved.FloatGlobals);
        Assert.Equal([0], saved.FloatPointers);
        Assert.Equal([0], saved.StringPointers);

        // A save that holds something in every section, as a native one may where its buffer was not clear.
        NativeNumberedSaveState full = saved with { FloatGlobals = [bits], FloatPointers = [7], StringPointers = [-1] };
        var loaded = new ScriptMemory();
        loaded.SetFloat(0, BitConverter.SingleToInt32Bits(9f));
        loaded.SetStringPointer(0, 0x55);
        loaded.ReadSaveRecords(full, keepsFloats);

        Assert.Equal(keepsFloats ? bits : 0, loaded.Float(0));
        Assert.Empty(loaded.StringPointers);
    }

    [Fact]
    public void ScanIntegersExactSkipsUnallocatedPagesAndRespectsLimitsAndCaps()
    {
        var memory = new ScriptMemory();
        memory.SetInteger(5, 777);
        memory.SetInteger(4096, 777);      // start of page 1
        memory.SetInteger(4097, 777);      // second slot of page 1
        memory.SetInteger(0x100000, 777);  // high page
        memory.SetInteger(0x100001, int.MinValue);
        int pagesBefore = memory.AllocatedIntegerPages;

        var results = new List<int>();
        int found = memory.ScanIntegersExact(777, 0x200000, 100, results);
        Assert.Equal(4, found);
        Assert.Equal([5, 4096, 4097, 0x100000], results);
        Assert.Equal(pagesBefore, memory.AllocatedIntegerPages);

        // Limit clips upper matches cleanly (inclusive of 4096, exclusive of 4097)
        results.Clear();
        found = memory.ScanIntegersExact(777, 4097, 100, results);
        Assert.Equal(2, found);
        Assert.Equal([5, 4096], results);

        // MaxMatches cap stops early
        results.Clear();
        found = memory.ScanIntegersExact(777, 0x200000, 2, results);
        Assert.Equal(2, found);
        Assert.Equal([5, 4096], results);

        // Negative / int.MinValue target works
        results.Clear();
        found = memory.ScanIntegersExact(int.MinValue, 0x200000, 100, results);
        Assert.Equal(1, found);
        Assert.Equal([0x100001], results);

        // Zero scan finds untouched and zeroed slots without allocating pages and stops at maxMatches
        memory.ZeroIntegerRange(4096, 1);
        results.Clear();
        found = memory.ScanIntegersExact(0, 10_000, 10, results);
        Assert.Equal(10, found);
        Assert.Equal([0, 1, 2, 3, 4, 6, 7, 8, 9, 10], results);
        Assert.Equal(pagesBefore, memory.AllocatedIntegerPages);
    }
}
