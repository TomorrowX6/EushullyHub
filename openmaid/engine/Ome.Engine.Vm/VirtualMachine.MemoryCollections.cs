using System.Buffers;
using System.Runtime.CompilerServices;
using Ome.Engine.Model;
using Ome.Engine.Natives;

namespace Ome.Engine.Vm;

public sealed partial class VirtualMachine
{
    // 0x2c5: raw strlen(native encoded bytes)
    private StepResult OpByteStringLength(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        string text = ReadStr(a[1]);
        Write(a[0], PresentedLength(a[1], text, pc, Localization.TextLengthKind.HalfCells)
                    ?? NativeStringByteLength(text));
        return StepResult.Next;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private StepResult OpLookupArray(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        LookupStore(a[0], BaseAddr(a[1]).Offset(Read(a[2])), pc); return StepResult.Next;
    }

    private StepResult OpLookupArray2d(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        LookupStore(a[0], BaseAddr(a[1]).Offset(Read(a[2]) * Read(a[3]) + Read(a[4])), pc); return StepResult.Next;
    }

    // An operand type's vector flag: types 0x8003, 0x8005, 0x8009 and 0x800b name a global or local int or string cell as
    // a vector (AGE 4.48I, vm_operand_resolve_address@0x429d50).
    private const int VectorOperandFlag = 0x8000;

    // 0x2c9 (pointer, vector, index): bind the pointer to the vector's element, the vector grown to hold it
    // (op_0x2c9_bind_array_element_growing@0x433210, the same code since 4.24J). A negative index throws 「可変配列の
    // インデックス %d は不正です」. The port has the local int vector (0x8009), the only one 珊海王の円環 uses (HISTORY);
    // the other vector types halt.
    private StepResult OpBindVectorElement(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        long index = Read(a[2]);
        if (index < 0)
            return YesNoScriptError(AgeBoxMessage.Keyed(AgeBoxText.VectorIndexInvalid,
                                                        index.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                                    pc);
        if (a[1].Type != (VectorOperandFlag | T_LINT) || index >= Frame.VectorStride)
        {
            HaltReason ??= $"bind-vector-element:type=0x{a[1].Type:x},index={index}";
            return StepResult.Halt;
        }
        List<long> elements = _cur.Locals.IntegerVector((int)a[1].Value, out int vector);
        while (elements.Count <= index) elements.Add(0);   // new ints are 0 (native's encoded zero)
        if (!TryStoreAddress(a[0], VmAddress.LocalIntegerVector(vector, (int)index)))
        {
            HaltReason ??= $"bind-vector-element-destination-type:{a[0].Type}";
            return StepResult.Halt;
        }
        return StepResult.Next;
    }

    // 0x63: pointer destination <- underlying address of operand 2
    private StepResult OpTakeAddress(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        if (!TryStoreAddress(a[0], BaseAddr(a[1])))
        {
            HaltReason ??= $"take-address-destination-type:{a[0].Type}";
            return StepResult.Halt;
        }
        return StepResult.Next;
    }

    // 0x64: count dword followed by plain file values. Native checks neither the offset nor the count
    // (op_0x64_copy_inline_int_array@0x426b00), and a count of 0 or less copies nothing.
    private StepResult OpCopyInlineIntArray(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        long offset = Read(a[1]);
        uint[] body = _cur.Script.BodyDwordArray;
        if (IndexRefused(ins, "body offset", offset, body.Length, IndexTest.Unchecked) is { } refused) return refused;
        int off = (int)offset;
        int count = unchecked((int)body[off]);
        int available = body.Length - off - 1;
        if (count > 0 && IndexRefused(ins, "element count", count, available + 1, IndexTest.Unchecked) is { } tooMany)
            return tooMany;
        Operand dst = a[0];
        for (int i = 0; i < count; i++)
            WriteConsecutive(dst, i, unchecked((int)body[off + 1 + i]));
        return StepResult.Next;
    }

    // 0x1b0: memcpy(count * 4) across resolved integer-cell spans
    private StepResult OpCopyDwords(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        int count = checked((int)Read(a[2]));
        if (count < 0)
        {
            HaltReason ??= $"copy-dwords-negative-count:{count}";
            return StepResult.Halt;
        }
        if (count > MaxScriptRunLength)
        {
            HaltReason ??= $"copy-dwords-count-too-large:{count}";
            return StepResult.Halt;
        }
        VmAddress source = BaseAddr(a[0]);
        VmAddress destination = BaseAddr(a[1]);
        if (count == 0) return StepResult.Next;
        long[] values = ArrayPool<long>.Shared.Rent(count);
        try
        {
            for (int i = 0; i < count; i++)
                values[i] = unchecked((int)ReadIntCell(source.Offset(i)));
            for (int i = 0; i < count; i++)
                WriteIntCell(destination.Offset(i), values[i]);
        }
        finally
        {
            ArrayPool<long>.Shared.Return(values);
        }
        return StepResult.Next;
    }

    // 0x2d8: fill count consecutive resolved integer cells
    private StepResult OpFillIntArray(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        VmAddress destination = BaseAddr(a[0]);
        int value = unchecked((int)Read(a[1]));
        int count = unchecked((int)Read(a[2]));
        if (count > MaxScriptRunLength)
        {
            HaltReason ??= $"fill-int-array-count-too-large:{count}";
            return StepResult.Halt;
        }
        if (count <= 0) return StepResult.Next;
        if (value == 0 && destination.Space == VmAddressSpace.Global)
        {
            _memory.ZeroIntegerRange(destination.Address, count);
            return StepResult.Next;
        }
        for (int i = 0; i < count; i++)
            WriteIntCell(destination.Offset(i), value);
        return StepResult.Next;
    }

    private const int MaxScriptCollectionCount = 4_000_000;

    // 0x12e: inclusive rectangle intersection over addressed arrays
    private StepResult OpFindHitRectangle(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        int previous = unchecked((int)Read(a[0]));
        int count = System.Math.Clamp(unchecked((int)Read(a[7])), 0, MaxScriptCollectionCount);
        long refLeft = ReadAddressedCell(a[1], 0);
        long refRight = ReadAddressedCell(a[1], 1);
        long refTop = ReadAddressedCell(a[1], 2);
        long refBottom = ReadAddressedCell(a[1], 3);
        int match = -1;
        long startIndex = Math.Max(0L, (long)previous + 1L);
        for (long idxLong = startIndex; idxLong < count; idxLong++)
        {
            int index = (int)idxLong;
            long x = Read(a[2]) - ReadAddressedCell(a[5], index);
            long y = Read(a[3]) - ReadAddressedCell(a[6], index);
            long left = ReadAddressedCell(a[4], index * 4);
            long right = ReadAddressedCell(a[4], index * 4 + 1);
            long top = ReadAddressedCell(a[4], index * 4 + 2);
            long bottom = ReadAddressedCell(a[4], index * 4 + 3);
            bool isReferenceRectangle = AddressedCellIdentity(a[1], 0)
                == AddressedCellIdentity(a[4], index * 4);
            if (!isReferenceRectangle
                && x + refLeft <= right && x + refRight >= left
                && y + refTop <= bottom && y + refBottom >= top)
            {
                match = index;
                break;
            }
        }
        Write(a[0], match);
        return StepResult.Next;
    }

    // 0x12f: stable ascending permutation by signed key sum
    private StepResult OpSortIndicesByKeySum(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        VmAddress output = BaseAddr(a[0]);

        // Native seeds element zero, even for a count of zero or less, then insertion-sorts the indices 0..count-1
        // into the output by the signed 32-bit sum key_a[index] + key_b[index], shifting an index only past a
        // strictly greater sum: a stable order. Sorting by (sum, index) gives the same order without the insertion
        // sort's count² reads, which cost the port half a second where 天秤のLa DEA。's SETITLIST sorts its 20,000 item
        // slots on each equipment list it opens. Native fetches the count again on every pass and reads the keys as
        // it goes, but the op writes only the output's cells, and native writes those raw and encodes them in a last
        // pass, so a count or key sharing them reads garbage there; the port reads the count and keys once.
        int count = Math.Clamp(unchecked((int)Read(a[3])), 0, MaxScriptCollectionCount);
        if (count <= 0)
        {
            WriteIntCell(output, 0);
            return StepResult.Next;
        }
        long[] order = ArrayPool<long>.Shared.Rent(count);
        try
        {
            for (int index = 0; index < count; index++)
            {
                int key = unchecked((int)ReadAddressedCell(a[1], index) + (int)ReadAddressedCell(a[2], index));
                order[index] = ((long)key << 32) | (uint)index;
            }
            System.Array.Sort(order, 0, count);
            for (int position = 0; position < count; position++)
                WriteIntCell(output.Offset(position), unchecked((int)order[position]));
        }
        finally
        {
            ArrayPool<long>.Shared.Return(order);
        }
        return StepResult.Next;
    }

    // 0x147: Win32 ALTERNATE-fill polygon membership
    private StepResult OpPointInPolygon(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        int pointX = unchecked((int)Read(a[1]));
        int pointY = unchecked((int)Read(a[2]));
        int count = Math.Clamp(unchecked((int)Read(a[5])), 0, MaxScriptCollectionCount);
        bool inside = false;

        // This is the standard half-open even/odd crossing rule used by a GDI alternate-fill
        // region: top/left edges of an axis-aligned rectangle are included; bottom/right are not.
        if (count >= 3)
        {
            int previous = count - 1;
            for (int current = 0; current < count; current++)
            {
                int currentX = unchecked((int)ReadAddressedCell(a[3], current));
                int currentY = unchecked((int)ReadAddressedCell(a[4], current));
                int previousX = unchecked((int)ReadAddressedCell(a[3], previous));
                int previousY = unchecked((int)ReadAddressedCell(a[4], previous));
                if ((currentY > pointY) != (previousY > pointY)
                    && pointX < ((double)previousX - currentX) * ((double)pointY - currentY)
                                / ((double)previousY - currentY) + currentX)
                    inside = !inside;
                previous = current;
            }
        }

        Write(a[0], inside ? 1 : 0);
        return StepResult.Next;
    }

    // 0x132: ten queues; native's test admits id 10, whose queue is stack 0's
    private StepResult OpResetIntQueue(Instruction ins, int pc)
    {
        int queueId = unchecked((int)Read(ins.ArgArray[0]));
        if (CollectionIdRefused(ins, "queue", queueId, "ResetQ") is { } refused) return refused;
        return CollectionStep(_memory.ResetQueue(queueId), "queue", queueId);
    }

    // 0x133 (queue_id, value)
    private StepResult OpEnqueueInt(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        int queueId = unchecked((int)Read(a[0]));
        if (CollectionIdRefused(ins, "queue", queueId, "AddQ") is { } refused) return refused;
        return CollectionStep(_memory.Enqueue(queueId, unchecked((int)Read(a[1]))), "queue", queueId);
    }

    // 0x134 (queue_id, out_success, out_value)
    private StepResult OpTryDequeueInt(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        int queueId = unchecked((int)Read(a[0]));
        if (CollectionIdRefused(ins, "queue", queueId, "GetQ") is { } refused) return refused;
        ScriptCollectionStatus status = _memory.TryDequeue(queueId, out bool taken, out int value);
        if (status != ScriptCollectionStatus.Done) return CollectionStep(status, "queue", queueId);
        if (taken)
        {
            Write(a[1], 1);
            Write(a[2], value);
        }
        else
        {
            // Native writes success=0 and an implementation pointer to operand 3. Shipped
            // callers branch on success before reading it, so retain the prior destination.
            Write(a[1], 0);
        }
        return StepResult.Next;
    }

    // 0x13e (queue_id, out_count): native's TotalQ
    private StepResult OpQueueCount(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        int queueId = unchecked((int)Read(a[0]));
        if (CollectionIdRefused(ins, "queue", queueId, "TotalQ") is { } refused) return refused;
        ScriptCollectionStatus status = _memory.QueueCount(queueId, out int count);
        if (status != ScriptCollectionStatus.Done) return CollectionStep(status, "queue", queueId);
        Write(a[1], count);
        return StepResult.Next;
    }

    // 0x137 (stack_id)
    private StepResult OpResetIntStack(Instruction ins, int pc)
    {
        int stackId = unchecked((int)Read(ins.ArgArray[0]));
        if (CollectionIdRefused(ins, "stack", stackId, "ResetStack") is { } refused) return refused;
        return CollectionStep(_memory.ResetStack(stackId), "stack", stackId);
    }

    // 0x138 (stack_id, value)
    private StepResult OpPushIntStack(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        int stackId = unchecked((int)Read(a[0]));
        if (CollectionIdRefused(ins, "stack", stackId, "Push") is { } refused) return refused;
        return CollectionStep(_memory.Push(stackId, unchecked((int)Read(a[1]))), "stack", stackId);
    }

    // 0x139 (stack_id, out_success, out_value)
    private StepResult OpTryPopIntStack(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        int stackId = unchecked((int)Read(a[0]));
        if (CollectionIdRefused(ins, "stack", stackId, "Pop") is { } refused) return refused;
        ScriptCollectionStatus status = _memory.TryPop(stackId, out bool taken, out int value);
        if (status != ScriptCollectionStatus.Done) return CollectionStep(status, "stack", stackId);
        if (taken)
        {
            Write(a[1], 1);
            Write(a[2], value);
        }
        else
        {
            // Native writes success=0 and leaks an internal EngineCtx pointer through
            // operand 3. Preserve the destination instead of exposing host garbage.
            Write(a[1], 0);
        }
        return StepResult.Next;
    }

    /// <summary>Native's test of a queue or stack id (op_0x132_reset_int_queue@0x4217d0 and its siblings): ids 0..10
    /// pass, and the rest are traced as <c>ResetQの引数が不正です．</c> and skipped. The ten tables are followed by the
    /// next one, so id 10 reads or writes there: a queue's lands on stack 0, a stack's on glyph style 0.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private StepResult? CollectionIdRefused(Instruction ins, string kind, int id, string command)
        => (uint)id < (uint)ScriptMemory.CollectionSlots
            ? null
            : IndexRefused(ins, kind + " id", id, ScriptMemory.CollectionSlots,
                           IndexTest.Traced(BadArgumentTrace(command), 11));

    /// <summary>An integer queue or stack op's step: an id past the ten slots halts the run.</summary>
    private StepResult CollectionStep(ScriptCollectionStatus status, string kind, int id)
    {
        if (status != ScriptCollectionStatus.OutOfRange) return StepResult.Next;
        HaltReason ??= $"int-{kind}-id-out-of-range:{id}";
        return StepResult.Halt;
    }

    // Ops 0x135, 0x136 and 0x13f test the bit below 32, unsigned (op_0x135_handler@0x4296c0 and its siblings), and
    // trace the rest as SetBit, RemBit or GetBit's argument error, writing nothing.
    private StepResult OpBitSet(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        long bit = Read(a[1]);
        if ((ulong)bit >= 32
            && IndexRefused(ins, "bit", bit, 32, IndexTest.Traced(BadArgumentTrace("SetBit"), 32)) is { } refused)
            return refused;
        Write(a[0], I32(Read(a[0]) | (1L << (int)bit))); return StepResult.Next;
    }

    private StepResult OpBitReset(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        long bit = Read(a[1]);
        if ((ulong)bit >= 32
            && IndexRefused(ins, "bit", bit, 32, IndexTest.Traced(BadArgumentTrace("RemBit"), 32)) is { } refused)
            return refused;
        Write(a[0], I32(Read(a[0]) & ~(1L << (int)bit))); return StepResult.Next;
    }

    private StepResult OpCheckBit(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        long bit = Read(a[2]);
        if ((ulong)bit >= 32
            && IndexRefused(ins, "bit", bit, 32, IndexTest.Traced(BadArgumentTrace("GetBit"), 32)) is { } refused)
            return refused;
        Write(a[0], (Read(a[1]) >> (int)bit) & 1); return StepResult.Next;
    }

    private StepResult OpZeroIntRange(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        int count = (int)Math.Clamp(Read(a[1]), 0L, MaxScriptCollectionCount);
        if (count == 0) return StepResult.Next;
        Operand dst = a[0];
        if (dst.Type == T_GINT)
        {
            _memory.ZeroIntegerRange((int)dst.Value, count);
            return StepResult.Next;
        }
        if (dst.Type == T_GPTR)
        {
            _memory.ZeroIntegerRange(_memory.IntegerPointer((int)dst.Value), count);
            return StepResult.Next;
        }
        if (dst.Type == T_LPTR)
        {
            VmAddress addr = _cur.Locals.GetPointer((int)dst.Value);
            if (addr.Space == VmAddressSpace.Global)
            {
                _memory.ZeroIntegerRange(addr.Address, count);
                return StepResult.Next;
            }
        }
        for (int i = 0; i < count; i++) WriteConsecutive(dst, i, 0);
        return StepResult.Next;
    }

    // 0x60: native CRT rand() % bound
    private StepResult OpRandomModulo(Instruction ins, int pc)
    {
        Operand[] a = ins.ArgArray;
        // Native draws before it reads the bound, so a zero bound still spends a draw.
        Instruction site = _cur.Script.InstructionArray[pc];
        int drawn = _memory.DrawRandom(_cur.Script.Name, _cur.Script.PackedId, site.Offset);
        long bound = Read(a[1]);
        if (bound == 0)
        {
            // Native writes 0, then throws 「RANDOMの最大値が0になっています．」 with flags 0x10005.
            Write(a[0], 0);
            return YesNoScriptError(AgeBoxMessage.Keyed(AgeBoxText.RandomBoundZero), pc);
        }
        Write(a[0], drawn % bound);
        return StepResult.Next;
    }
}
