using System.Collections;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using Ome.Engine.Modding;
using Ome.Engine.Persistence;

namespace Ome.Engine.Natives;

/// <summary>What an integer queue or stack op found at its id.</summary>
public enum ScriptCollectionStatus
{
    /// <summary>The op ran.</summary>
    Done,

    /// <summary>The id names none of the ten slots (the interpreter checks the id first).</summary>
    OutOfRange,
}

/// <summary>
/// Script memory (docs/superpowers/specs/2026-11-12-engine-layering-design.md §5.2; plan §3.2, addition 3; milestone 9):
/// the five global banks a script addresses (integers, floats, strings, and the integer and string pointer cells that
/// name other cells), the byte encoding a string op measures in, ops 0x132 to 0x139's integer queues and stacks, and
/// op 0x60's deterministic draws (<c>ScriptMemory.Random.cs</c>). It has no devices.
/// </summary>
/// <remarks>
/// <para>The banks are sparse: a cell never written reads 0 or "". The interpreter decodes operands (locals are a
/// frame's, not script memory's) and reads and writes the global cells here; tools and tests reach the banks
/// through <see cref="Integers"/> and its siblings, which the VM's public face forwards.</para>
/// <para>An integer cell holds one form, <see cref="IntegerCell"/>: the integer bank is written only through
/// <see cref="SetInteger"/>, <see cref="SeedInteger"/> and a load, and a frame's integer locals through
/// <c>Frame.SetInteger</c>.</para>
/// <para>The banks fill the first four of a numbered save's six sections (<see cref="WriteSaveRecords"/>,
/// <see cref="ReadSaveRecords"/>); the save native decides when they are written and read (spec §5.1, rule 6).</para>
/// <para>Engine thread only (spec §5.1, rule 4); the driver's <see cref="SeedDeterministicRandom"/> comes as a
/// request (InputAndWaits.Invoke).</para>
/// </remarks>
public sealed partial class ScriptMemory
{
    /// <summary>Native owns ten queues at EngineCtx +0x55130 and ten stacks at +0x55158. Its test admits id 10, which
    /// lands in the next table; the interpreter halts there (docs/engine-re.md, "Indices outside their tables").
    /// </summary>
    public const int CollectionSlots = 10;

    // Scene-lifetime state: op 0x9's reset rebuilds it (engine layering spec §5.1, rule 5).
    private sealed class Scene
    {
        public readonly PagedIntegerBank Integers = new();
        public readonly Dictionary<int, long> Floats = new();
        public readonly Dictionary<int, string> Strings = new();
        public readonly Dictionary<int, int> Pointers = new();
        public readonly Dictionary<int, int> StringPointers = new();
        // Native constructs the queues and the stacks, empty, on every scene reset and when the engine starts
        // (scene_context_init_reset: SYS4422 0x40b689, 4.38D 0x40c962), so a queue no script has reset is empty, not
        // missing: Arterial's VISEEK uses queue 0 without resetting it.
        public readonly IntQueue[] Queues = CreateQueues();
        public readonly Stack<int>[] Stacks = CreateStacks();
        // The writer record (ScriptMemory.Writers.cs), filled while it is on.
        public readonly Dictionary<GlobalCell, string> Writers = new();
    }

    private Scene _scene = new();
    // Lua scripting spec §7.3, §7.5: the cells the plan's watches cover, or null; a global write tests this reference.
    private WatchedCells? _watched;
    // Data patches plan §12.6: the running deliveries' journal, or null between deliveries.
    private CellJournal? _journal;

    private readonly Encoding _encoding;

    /// <param name="codePage">The code page the string ops measure bytes and characters in (VmOptions'
    /// NativeStringCodePage; 932 for both games).</param>
    /// <param name="gameRandom">The game's generator, which op 0x60 and Lua draw from when no seed is set: the graphics
    /// native's (<see cref="Graphics.GameRandom"/>), so the title's leaves draw from it too. A new one seeded from the
    /// tick count when none is given.</param>
    public ScriptMemory(int codePage = 932, Hosting.CrtRandom? gameRandom = null)
    {
        GameRandom = gameRandom ?? Hosting.CrtRandom.FromTickCount();
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        // Code page 932 keeps every byte of a script string (Sys4TextEncoding).
        _encoding = codePage == 932 ? Sys4.Sys4TextEncoding.Replacing : Encoding.GetEncoding(codePage);
    }

    /// <summary>The integer bank (operand type 3), each cell in its one form (<see cref="IntegerCell"/>).</summary>
    public IReadOnlyDictionary<int, long> Integers => _scene.Integers;

    /// <summary>An integer cell's one form: the signed low 32 bits of the value written. Native's cells are int32, a
    /// numbered save stores and loads them so, and Lua's writes give them (<c>CellRules.Integer</c>); so 0x80000000
    /// written from an immediate and the same bits loaded from a save are one value, -2147483648.</summary>
    public static long IntegerCell(long value) => unchecked((int)value);

    /// <summary>The float bank (operand type 4), each cell a float's bits.</summary>
    public Dictionary<int, long> Floats => _scene.Floats;

    /// <summary>The string bank (operand type 5).</summary>
    public Dictionary<int, string> Strings => _scene.Strings;

    /// <summary>The integer pointer cells (operand type 6): the integer address each names.</summary>
    public Dictionary<int, int> Pointers => _scene.Pointers;

    /// <summary>The string pointer cells (operand type 8): the string address each names.</summary>
    public Dictionary<int, int> StringPointers => _scene.StringPointers;

    /// <summary>The encoding the string ops measure in.</summary>
    public Encoding Encoding => _encoding;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long Integer(int address) => _scene.Integers.GetOrZero(address);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long Float(int address)
        => _scene.Floats.Count != 0 && _scene.Floats.TryGetValue(address, out long value) ? value : 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string String(int address)
        => _scene.Strings.Count != 0 && _scene.Strings.TryGetValue(address, out string? value) ? value : "";

    /// <summary>The integer and string setters are every write a script, a native or Lua makes to a global, so they
    /// record a write to a watched cell (Lua scripting spec §7.3). A load's banks, a scene reset's and a tool's seeding
    /// write the banks directly, which is no write. Every setter keeps the cell's value for the running deliveries'
    /// journal (data patches plan §12.6), and records its writer while the writer record is on
    /// (ScriptMemory.Writers.cs).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetInteger(int address, long value)
    {
        int cell = unchecked((int)value);
        if (_journal != null || _watched != null || RecordsWriters)
        {
            SetIntegerWithHooks(address, cell);
            return;
        }
        _scene.Integers.Set(address, cell);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void SetIntegerWithHooks(int address, int cell)
    {
        if (_journal != null)
            _journal.Keep(JournalBank.Integer, address, _scene.Integers.TryGetValue(address, out long old), old, null);
        if (_watched != null && _watched.Integer(address))
            _watched.Record(new CellWrite(CellKind.Integer, address, _scene.Integers.GetOrZero(address), cell, null, null));
        _scene.Integers.Set(address, cell);
        Wrote(GlobalBank.Integer, address);
    }

    /// <summary>A write no watch sees (Lua scripting spec §7.3): a tool's or a test's seeding, or the debugger's.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SeedInteger(int address, long value) => _scene.Integers.Set(address, unchecked((int)value));

    /// <summary>Number of currently allocated 4096-entry integer pages (for diagnostics and tests).</summary>
    internal int AllocatedIntegerPages => _scene.Integers.AllocatedPageCount;

    /// <summary>Upper exclusive bound of the fast paged integer address range (<c>0x1000000</c>).</summary>
    public const int MaxPagedIntegerCapacity = PagedIntegerBank.PageCapacity;

    /// <summary>
    /// Scans global integer addresses <c>[0, limit)</c> for cells whose signed 32-bit value equals
    /// <paramref name="targetValue"/>, appending up to <paramref name="maxMatches"/> matching addresses to
    /// <paramref name="results"/> without allocating untouched pages.
    /// </summary>
    public int ScanIntegersExact(int targetValue, int limit, int maxMatches, List<int> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        return _scene.Integers.ScanExact(targetValue, limit, maxMatches, results);
    }

    /// <summary>
    /// Fast bulk zeroing of <c>[start, start + count)</c> in the integer bank (e.g. Verita's BTL.BIN
    /// <c>OpZeroIntRange(G[0x27b7a8], 1_000_000)</c>). Validates <c>checked(start + (count - 1))</c> first so an
    /// address past <see cref="int.MaxValue"/> throws <see cref="OverflowException"/> identically to per-cell writes.
    /// When no write hooks are active, skips unallocated null pages (unwritten slots already read 0) and clears
    /// existing pages via <see cref="Array.Clear"/> while preserving existing presence bits.
    /// </summary>
    public void ZeroIntegerRange(int start, int count)
    {
        if (count <= 0) return;
        int last = checked(start + (count - 1));
        if (_journal != null || _watched != null || RecordsWriters)
        {
            for (int i = 0; i < count; i++) SetInteger(start + i, 0);
            return;
        }
        _scene.Integers.ZeroRange(start, last);
    }

    /// <summary>
    /// Fast bulk copy of global integer cells <c>[start, start + destination.Length)</c> directly from paged storage,
    /// avoiding per-cell dispatch in large AGERC table uploads (e.g. Fukan's 100,000-int wall arrays).
    /// </summary>
    public void ReadIntegerRange(int start, Span<int> destination)
        => _scene.Integers.ReadRange(start, destination);

    public void SetFloat(int address, long value)
    {
        if (_journal != null)
            _journal.Keep(JournalBank.Float, address, _scene.Floats.TryGetValue(address, out long old), old, null);
        _scene.Floats[address] = value;
        Wrote(GlobalBank.Float, address);
    }

    public void SetString(int address, string value)
    {
        if (_journal != null)
            _journal.Keep(JournalBank.String, address, _scene.Strings.TryGetValue(address, out string? old), 0, old);
        if (_watched != null && _watched.String(address))
            _watched.Record(new CellWrite(CellKind.String, address, 0, 0, String(address), value));
        _scene.Strings[address] = value;
        Wrote(GlobalBank.String, address);
    }

    /// <summary>The scripting native's watches (Lua scripting spec §7.3), or null for none.</summary>
    public void Watch(WatchedCells? watched) => _watched = watched;

    /// <summary>The running deliveries' journal (data patches plan §12.6), while one runs; null otherwise, so a write
    /// costs one test.</summary>
    internal void Journal(CellJournal? journal) => _journal = journal;

    /// <summary>A cell a failed delivery wrote gets the value its journal kept (data patches plan §12.6): through the
    /// setter for a bank a watch covers, so the watch is told of it, and a cell the bank had not held is taken out
    /// again.</summary>
    internal void PutBack(JournalBank bank, int address, bool present, long number, string? text)
    {
        switch (bank)
        {
            case JournalBank.Integer:
                SetInteger(address, number);
                if (!present) _scene.Integers.Remove(address);
                break;
            case JournalBank.String:
                SetString(address, text ?? "");
                if (!present) _scene.Strings.Remove(address);
                break;
            case JournalBank.Float:
                Restore(_scene.Floats, address, present, number);
                break;
            case JournalBank.Pointer:
                Restore(_scene.Pointers, address, present, (int)number);
                break;
            case JournalBank.StringPointer:
                Restore(_scene.StringPointers, address, present, (int)number);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(bank), bank, "a local is the interpreter's");
        }
    }

    private static void Restore<T>(Dictionary<int, T> bank, int address, bool present, T value)
    {
        if (present) bank[address] = value;
        else bank.Remove(address);
    }

    public void SetPointer(int index, int address)
    {
        if (_journal != null)
            _journal.Keep(JournalBank.Pointer, index, _scene.Pointers.TryGetValue(index, out int old), old, null);
        _scene.Pointers[index] = address;
        Wrote(GlobalBank.Pointer, index);
    }

    public void SetStringPointer(int index, int address)
    {
        if (_journal != null)
            _journal.Keep(JournalBank.StringPointer, index, _scene.StringPointers.TryGetValue(index, out int old), old, null);
        _scene.StringPointers[index] = address;
        Wrote(GlobalBank.StringPointer, index);
    }

    /// <summary>The integer address pointer cell <paramref name="index"/> names. A cell never set as a pointer reads
    /// the integer cell of that index, as native's banks overlap.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int IntegerPointer(int index)
        => _scene.Pointers.Count != 0 && _scene.Pointers.TryGetValue(index, out int value)
            ? value
            : unchecked((int)_scene.Integers.GetOrZero(index));

    /// <summary>The string address string pointer cell <paramref name="index"/> names (as
    /// <see cref="IntegerPointer"/>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int StringPointer(int index)
        => _scene.StringPointers.Count != 0 && _scene.StringPointers.TryGetValue(index, out int value)
            ? value
            : unchecked((int)_scene.Integers.GetOrZero(index));

    /// <summary>A string's length in the engine's bytes, up to its first NUL.</summary>
    public int ByteLength(string value)
    {
        int nul = value.IndexOf('\0');
        return _encoding.GetByteCount(nul < 0 ? value.AsSpan() : value.AsSpan(0, nul));
    }

    /// <summary>Op 0x132: an empty queue at <paramref name="id"/>.</summary>
    public ScriptCollectionStatus ResetQueue(int id)
    {
        if ((uint)id >= (uint)_scene.Queues.Length) return ScriptCollectionStatus.OutOfRange;
        _scene.Queues[id].Clear();
        return ScriptCollectionStatus.Done;
    }

    /// <summary>Op 0x133.</summary>
    public ScriptCollectionStatus Enqueue(int id, int value)
    {
        if ((uint)id >= (uint)_scene.Queues.Length) return ScriptCollectionStatus.OutOfRange;
        _scene.Queues[id].Enqueue(value);
        return ScriptCollectionStatus.Done;
    }

    /// <summary>Op 0x134: <paramref name="taken"/> is false when the queue is empty.</summary>
    public ScriptCollectionStatus TryDequeue(int id, out bool taken, out int value)
    {
        taken = false;
        value = 0;
        if ((uint)id >= (uint)_scene.Queues.Length) return ScriptCollectionStatus.OutOfRange;
        taken = _scene.Queues[id].TryDequeue(out value);
        return ScriptCollectionStatus.Done;
    }

    /// <summary>Op 0x13c: rewind the queue's non-destructive peek cursor to its current read head.</summary>
    public ScriptCollectionStatus ResetQueuePeek(int id)
    {
        if ((uint)id >= (uint)_scene.Queues.Length) return ScriptCollectionStatus.OutOfRange;
        _scene.Queues[id].ResetPeek();
        return ScriptCollectionStatus.Done;
    }

    /// <summary>Op 0x13d: read the next queued value without dequeuing; <paramref name="taken"/> is false at end.</summary>
    public ScriptCollectionStatus TryPeekNextQueue(int id, out bool taken, out int value)
    {
        taken = false;
        value = 0;
        if ((uint)id >= (uint)_scene.Queues.Length) return ScriptCollectionStatus.OutOfRange;
        taken = _scene.Queues[id].TryPeekNext(out value);
        return ScriptCollectionStatus.Done;
    }

    /// <summary>Op 0x13e: how many of the queue's values no op 0x134 has taken yet (native's end index less its read
    /// index, 0 when they meet).</summary>
    public ScriptCollectionStatus QueueCount(int id, out int count)
    {
        count = 0;
        if ((uint)id >= (uint)_scene.Queues.Length) return ScriptCollectionStatus.OutOfRange;
        count = _scene.Queues[id].Count;
        return ScriptCollectionStatus.Done;
    }

    /// <summary>Op 0x137: an empty stack at <paramref name="id"/>.</summary>
    public ScriptCollectionStatus ResetStack(int id)
    {
        if ((uint)id >= (uint)_scene.Stacks.Length) return ScriptCollectionStatus.OutOfRange;
        _scene.Stacks[id].Clear();
        return ScriptCollectionStatus.Done;
    }

    /// <summary>Op 0x138.</summary>
    public ScriptCollectionStatus Push(int id, int value)
    {
        if ((uint)id >= (uint)_scene.Stacks.Length) return ScriptCollectionStatus.OutOfRange;
        _scene.Stacks[id].Push(value);
        return ScriptCollectionStatus.Done;
    }

    /// <summary>Op 0x139: <paramref name="taken"/> is false when the stack is empty.</summary>
    public ScriptCollectionStatus TryPop(int id, out bool taken, out int value)
    {
        taken = false;
        value = 0;
        if ((uint)id >= (uint)_scene.Stacks.Length) return ScriptCollectionStatus.OutOfRange;
        taken = _scene.Stacks[id].TryPop(out value);
        return ScriptCollectionStatus.Done;
    }

    /// <summary>
    /// op_0x9_reset_scene_and_reload_root, after disposing the frames and before scene_context_init_reset: every
    /// integer global becomes the encoded zero, and the float, string, integer-pointer and string-pointer banks are
    /// zeroed (both bank sets under set:EnableMemFlip). Resource 0 re-authors what it needs from the configuration and
    /// the shared profile, so state a scene left behind (Kamidori's field flag 0x428c) is gone. scene_context_init_reset
    /// then constructs the queues and the stacks again, empty.
    /// </summary>
    public void ResetScene() => _scene = new();

    /// <summary>
    /// The banks' sections of a numbered save, each the dense prefix the profile's dimensions give. The integers, the
    /// strings and the integer pointers are always written. The floats are written when the build keeps them
    /// (<paramref name="keepsFloats"/>: <see cref="SaveRules.KeepsFloatSections"/>); with them native writes the float
    /// pointers, a bank the port does not have, since no script of a profiled game has a global float pointer operand
    /// (type 7), so that section is zero. The string pointers are never written. A section native steps over holds
    /// what its buffer held; the port writes zero there.
    /// </summary>
    /// <summary>Snapshot the first <paramref name="fixedCount"/> integer global cells into a dense int32 array.</summary>
    public int[] DenseIntegers(int fixedCount) => _scene.Integers.ToDenseArray(fixedCount);

    public NativeNumberedSaveState WriteSaveRecords(NativeNumberedSaveState state, NativeSaveBankDimensions dimensions,
                                                    bool keepsFloats)
        => state with
        {
            IntegerGlobals = DenseIntegers(dimensions.IntegerGlobals),
            FloatGlobals = keepsFloats ? DenseValues(_scene.Floats, dimensions.FloatGlobals)
                                       : new int[dimensions.FloatGlobals],
            StringGlobals = DenseStrings(_scene.Strings, dimensions.StringGlobals),
            PointerGlobals = DensePointerValues(_scene.Pointers, dimensions.PointerGlobals),
            FloatPointers = new int[dimensions.FloatPointers],
            StringPointers = new int[dimensions.StringPointers],
        };

    /// <summary>
    /// Layout 3 of save_data_deserialize_and_begin_restore@0x40fd10 zeroes each global bank in full, to its live size
    /// (ctx+0x53c7c..0x53c90; Himegari 1419442 integers and 18180 strings), and only then copies the saved prefixes
    /// (402459 integers, 789 strings). The cells past a prefix are therefore zero after any load until a restored frame
    /// re-authors them: every saved script re-runs its prologue from its entry to op 0xae, and SYSTEM4's (LOADCONFIG or
    /// INITCONFIG, the 0x1ca table copy, INIT2 and its *INIT data tables) precedes its 0xae. Script flags past the prefix
    /// such as G[0x62428], which SC0000 sets around its MENU.BIN call and a load from MENU never clears, read zero again
    /// (native-read 2026-11-05; docs/engine-re.md, "Native menu bar").
    /// </summary>
    public void ReadSaveRecords(NativeNumberedSaveState state, bool keepsFloats)
    {
        _scene.Integers.LoadDenseNonZero(state.IntegerGlobals);
        // The floats come back only when the build keeps their section; the string pointers never do. Both banks are
        // zeroed first either way.
        if (keepsFloats) ReplaceIntToLongBank(_scene.Floats, state.FloatGlobals);
        else _scene.Floats.Clear();
        ReplaceBank(_scene.Strings, state.StringGlobals, value => value.Length != 0);
        ReplaceBank(_scene.Pointers, state.PointerGlobals, value => value != 0);
        _scene.StringPointers.Clear();
        // No script wrote what a load brings back (ScriptMemory.Writers.cs).
        _scene.Writers.Clear();
    }

    private static IntQueue[] CreateQueues()
    {
        var queues = new IntQueue[CollectionSlots];
        for (int i = 0; i < queues.Length; i++)
            queues[i] = new IntQueue(0x100);
        return queues;
    }

    /// <summary>Native AGE <c>CIntQueue</c> semantics: FIFO read head plus an independent non-destructive peek cursor
    /// rewound by op 0x13c (<see cref="ResetPeek"/>) and advanced by op 0x13d (<see cref="TryPeekNext"/>).</summary>
    private sealed class IntQueue
    {
        private readonly List<int> _items;
        private int _readIndex;
        private int _peekIndex;

        public IntQueue(int capacity) => _items = new List<int>(capacity);

        public int Count => _items.Count - _readIndex;

        public void Clear()
        {
            _items.Clear();
            _readIndex = 0;
            _peekIndex = 0;
        }

        public void Enqueue(int value)
        {
            if (_readIndex >= 256 && _readIndex >= _items.Count - _readIndex)
            {
                _items.RemoveRange(0, _readIndex);
                _peekIndex = Math.Max(0, _peekIndex - _readIndex);
                _readIndex = 0;
            }
            _items.Add(value);
        }

        public bool TryDequeue(out int value)
        {
            if (_readIndex < _items.Count)
            {
                value = _items[_readIndex++];
                if (_peekIndex < _readIndex) _peekIndex = _readIndex;
                return true;
            }
            value = 0;
            return false;
        }

        public void ResetPeek() => _peekIndex = _readIndex;

        public bool TryPeekNext(out int value)
        {
            if (_peekIndex < _items.Count)
            {
                value = _items[_peekIndex++];
                return true;
            }
            value = 0;
            return false;
        }
    }

    private static Stack<int>[] CreateStacks()
    {
        var stacks = new Stack<int>[CollectionSlots];
        for (int i = 0; i < stacks.Length; i++)
            stacks[i] = new Stack<int>(0x100);
        return stacks;
    }

    private static void ReplaceIntToLongBank(Dictionary<int, long> bank, IReadOnlyList<int> values)
    {
        bank.Clear();
        if (values is int[] arr)
        {
            for (int i = 0; i < arr.Length; i++)
            {
                int v = arr[i];
                if (v != 0) bank[i] = v;
            }
            return;
        }
        int count = values.Count;
        for (int i = 0; i < count; i++)
        {
            int v = values[i];
            if (v != 0) bank[i] = v;
        }
    }

    private static void ReplaceBank<T>(Dictionary<int, T> bank, IReadOnlyList<T> values, Func<T, bool> retain)
    {
        bank.Clear();
        if (values is T[] arr)
        {
            for (int i = 0; i < arr.Length; i++)
            {
                T v = arr[i];
                if (retain(v)) bank[i] = v;
            }
            return;
        }
        int count = values.Count;
        for (int i = 0; i < count; i++)
        {
            T v = values[i];
            if (retain(v)) bank[i] = v;
        }
    }

    private static int[] DenseValues(IReadOnlyDictionary<int, long> source, int fixedCount)
    {
        var result = new int[fixedCount];
        foreach ((int index, long value) in source)
            if ((uint)index < (uint)result.Length) result[index] = unchecked((int)value);
        return result;
    }

    private static int[] DensePointerValues(IReadOnlyDictionary<int, int> source, int fixedCount)
    {
        var result = new int[fixedCount];
        foreach ((int index, int value) in source)
            if ((uint)index < (uint)result.Length) result[index] = value;
        return result;
    }

    private static string[] DenseStrings(IReadOnlyDictionary<int, string> source, int fixedCount)
    {
        var result = new string[fixedCount];
        Array.Fill(result, string.Empty);
        foreach ((int index, string value) in source)
            if ((uint)index < (uint)result.Length) result[index] = value;
        return result;
    }

    /// <summary>
    /// Fast paged integer bank covering addresses <c>[0, PageCapacity)</c> with 4096-entry (16 KB) pages and exact
    /// per-slot presence bitmaps, plus a lazy overflow dictionary for negative or out-of-range addresses.
    /// Unwritten slots are invariant zero, so hot-path <see cref="GetOrZero"/> reads need no presence check.
    /// </summary>
    internal sealed class PagedIntegerBank : IReadOnlyDictionary<int, long>
    {
        public const int PageShift = 12;
        public const int PageSize = 1 << PageShift;            // 4,096 slots per page
        public const int PageMask = PageSize - 1;              // 0xFFF
        public const int PageCount = 4096;                     // 4,096 pages (32 KB pointer table on SOH)
        public const int PageCapacity = PageCount * PageSize;  // 16,777,216 slots (0x1000000; covers fukan 9.45M, sankai 8.0M, ladea 16.0M without LOH overflow)

        private sealed class IntegerPage
        {
            public const int WordCount = PageSize >> 6;        // 64 ulongs = 512 bytes
            public readonly int[] Values = new int[PageSize];  // 16 KB (SOH)
            public readonly ulong[] Present = new ulong[WordCount];
            public int Count;
        }

        private readonly IntegerPage?[] _pages = new IntegerPage?[PageCount];
        private int _pagedCount;
        private int _allocatedPageCount;
        private int _minAllocatedPage = PageCount;
        private int _maxAllocatedPage = -1;
        private Dictionary<int, long>? _overflow;

        public int Count => _pagedCount + (_overflow?.Count ?? 0);
        public int AllocatedPageCount => _allocatedPageCount;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public long GetOrZero(int address)
        {
            if ((uint)address < PageCapacity)
            {
                IntegerPage? page = _pages[address >> PageShift];
                return page != null ? page.Values[address & PageMask] : 0L;
            }
            return _overflow != null && _overflow.TryGetValue(address, out long value) ? value : 0L;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int address, int value)
        {
            if ((uint)address < PageCapacity)
            {
                int pageIndex = address >> PageShift;
                IntegerPage page = _pages[pageIndex] ?? AllocatePage(pageIndex);
                int slot = address & PageMask;
                page.Values[slot] = value;
                int wordIndex = slot >> 6;
                ulong bit = 1UL << (slot & 63);
                ulong prev = page.Present[wordIndex];
                if ((prev & bit) == 0)
                {
                    page.Present[wordIndex] = prev | bit;
                    page.Count++;
                    _pagedCount++;
                }
                return;
            }
            SetOverflow(address, value);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private IntegerPage AllocatePage(int pageIndex)
        {
            var page = new IntegerPage();
            _pages[pageIndex] = page;
            _allocatedPageCount++;
            if (pageIndex < _minAllocatedPage) _minAllocatedPage = pageIndex;
            if (pageIndex > _maxAllocatedPage) _maxAllocatedPage = pageIndex;
            return page;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void SetOverflow(int address, int value)
            => (_overflow ??= new Dictionary<int, long>())[address] = value;

        /// <summary>
        /// Zeroes all existing values in the inclusive range <c>[start, last]</c> without allocating untouched pages
        /// and without clearing <c>Present</c> bits on previously written slots.
        /// </summary>
        public void ZeroRange(int start, int last)
        {
            // 1. Paged region [max(start, 0), min(last, PageCapacity - 1)]
            int pagedStart = start > 0 ? start : 0;
            int pagedEnd = last < PageCapacity - 1 ? last : PageCapacity - 1;
            if (pagedStart <= pagedEnd && _pagedCount > 0 && _minAllocatedPage <= _maxAllocatedPage)
            {
                int firstPage = pagedStart >> PageShift;
                int lastPage = pagedEnd >> PageShift;
                if (firstPage < _minAllocatedPage) firstPage = _minAllocatedPage;
                if (lastPage > _maxAllocatedPage) lastPage = _maxAllocatedPage;
                for (int p = firstPage; p <= lastPage; p++)
                {
                    IntegerPage? page = _pages[p];
                    if (page == null || page.Count == 0) continue;
                    int pageBase = p << PageShift;
                    int slotStart = pagedStart > pageBase ? pagedStart - pageBase : 0;
                    int slotEnd = pagedEnd < pageBase + PageMask ? pagedEnd - pageBase : PageMask;
                    Array.Clear(page.Values, slotStart, slotEnd - slotStart + 1);
                }
            }

            // 2. Overflow region (negative addresses or addresses >= PageCapacity)
            if (_overflow != null && _overflow.Count > 0 && (start < 0 || last >= PageCapacity))
            {
                List<int>? toZero = null;
                foreach (int key in _overflow.Keys)
                {
                    if (key >= start && key <= last)
                        (toZero ??= new List<int>()).Add(key);
                }
                if (toZero != null)
                {
                    for (int i = 0; i < toZero.Count; i++)
                        _overflow[toZero[i]] = 0;
                }
            }
        }

        public bool Remove(int address)
        {
            if ((uint)address < PageCapacity)
            {
                IntegerPage? page = _pages[address >> PageShift];
                if (page == null) return false;
                int slot = address & PageMask;
                int wordIndex = slot >> 6;
                ulong bit = 1UL << (slot & 63);
                ulong prev = page.Present[wordIndex];
                if ((prev & bit) == 0) return false;
                page.Present[wordIndex] = prev & ~bit;
                page.Values[slot] = 0; // preserve unwritten == 0 invariant for GetOrZero and ToDenseArray
                page.Count--;
                _pagedCount--;
                return true;
            }
            return _overflow != null && _overflow.Remove(address);
        }

        public void Clear()
        {
            if (_minAllocatedPage <= _maxAllocatedPage)
            {
                Array.Clear(_pages, _minAllocatedPage, _maxAllocatedPage - _minAllocatedPage + 1);
                _minAllocatedPage = PageCount;
                _maxAllocatedPage = -1;
            }
            _allocatedPageCount = 0;
            _pagedCount = 0;
            _overflow?.Clear();
        }

        public bool ContainsKey(int key)
        {
            if ((uint)key < PageCapacity)
            {
                IntegerPage? page = _pages[key >> PageShift];
                if (page == null) return false;
                int slot = key & PageMask;
                return (page.Present[slot >> 6] & (1UL << (slot & 63))) != 0;
            }
            return _overflow != null && _overflow.ContainsKey(key);
        }

        public bool TryGetValue(int key, out long value)
        {
            if ((uint)key < PageCapacity)
            {
                IntegerPage? page = _pages[key >> PageShift];
                if (page != null)
                {
                    int slot = key & PageMask;
                    if ((page.Present[slot >> 6] & (1UL << (slot & 63))) != 0)
                    {
                        value = page.Values[slot];
                        return true;
                    }
                }
                value = 0;
                return false;
            }
            if (_overflow != null) return _overflow.TryGetValue(key, out value);
            value = 0;
            return false;
        }

        public long this[int key]
            => TryGetValue(key, out long value)
                ? value
                : throw new KeyNotFoundException($"The given key '{key}' was not present in the dictionary.");

        public int ScanExact(int targetValue, int limit, int maxMatches, List<int> results)
        {
            if (limit <= 0 || maxMatches <= 0)
                return 0;
            if (limit > PageCapacity)
                limit = PageCapacity;

            int lastPage = (limit - 1) >> PageShift;
            int found = 0;

            if (targetValue == 0)
            {
                for (int p = 0; p <= lastPage && found < maxMatches; p++)
                {
                    int baseAddr = p << PageShift;
                    int endSlot = Math.Min(PageSize, limit - baseAddr);
                    IntegerPage? page = _pages[p];
                    if (page == null || page.Count == 0)
                    {
                        int take = Math.Min(endSlot, maxMatches - found);
                        results.EnsureCapacity(results.Count + take);
                        for (int slot = 0; slot < take; slot++)
                            results.Add(baseAddr + slot);
                        found += take;
                        continue;
                    }

                    int[] values = page.Values;
                    for (int slot = 0; slot < endSlot; slot++)
                    {
                        if (values[slot] == 0)
                        {
                            results.Add(baseAddr + slot);
                            if (++found >= maxMatches)
                                break;
                        }
                    }
                }
                return found;
            }

            if (_pagedCount == 0 || _minAllocatedPage > _maxAllocatedPage)
                return 0;

            int firstPage = _minAllocatedPage;
            int endPage = Math.Min(lastPage, _maxAllocatedPage);
            for (int p = firstPage; p <= endPage && found < maxMatches; p++)
            {
                IntegerPage? page = _pages[p];
                if (page == null || page.Count == 0)
                    continue;

                int baseAddr = p << PageShift;
                int endSlot = Math.Min(PageSize, limit - baseAddr);
                int[] values = page.Values;
                for (int slot = 0; slot < endSlot; slot++)
                {
                    if (values[slot] == targetValue)
                    {
                        results.Add(baseAddr + slot);
                        if (++found >= maxMatches)
                            break;
                    }
                }
            }

            return found;
        }

        public void ReadRange(int start, Span<int> destination)
        {
            int count = destination.Length;
            if (count <= 0) return;
            int last = checked(start + (count - 1));
            int pos = 0;
            int addr = start;
            if (addr < 0)
            {
                long negEnd = last < 0 ? (long)last : -1L;
                int negCount = (int)(negEnd - (long)addr + 1L);
                if (_overflow != null)
                {
                    for (int i = 0; i < negCount; i++)
                        destination[pos + i] = _overflow.TryGetValue(addr + i, out long v) ? unchecked((int)v) : 0;
                }
                else
                {
                    destination.Slice(pos, negCount).Clear();
                }
                pos += negCount;
                addr += negCount;
            }
            while (pos < count && (uint)addr < PageCapacity)
            {
                int pageIdx = addr >> PageShift;
                int slot = addr & PageMask;
                int chunk = Math.Min(PageSize - slot, count - pos);
                IntegerPage? page = _pages[pageIdx];
                if (page == null || page.Count == 0)
                    destination.Slice(pos, chunk).Clear();
                else
                    page.Values.AsSpan(slot, chunk).CopyTo(destination.Slice(pos, chunk));
                pos += chunk;
                addr += chunk;
            }
            if (pos < count)
            {
                if (_overflow != null)
                {
                    for (; pos < count; pos++, addr++)
                        destination[pos] = _overflow.TryGetValue(addr, out long v) ? unchecked((int)v) : 0;
                }
                else
                {
                    destination.Slice(pos).Clear();
                }
            }
        }

        public int[] ToDenseArray(int fixedCount)
        {
            var result = new int[fixedCount];
            if (fixedCount <= 0 || Count == 0) return result;
            if (_pagedCount > 0 && _minAllocatedPage <= _maxAllocatedPage)
            {
                int lastPage = Math.Min((fixedCount - 1) >> PageShift, _maxAllocatedPage);
                for (int p = _minAllocatedPage; p <= lastPage; p++)
                {
                    IntegerPage? page = _pages[p];
                    if (page == null || page.Count == 0) continue;
                    int baseAddr = p << PageShift;
                    int copyLen = Math.Min(PageSize, fixedCount - baseAddr);
                    Array.Copy(page.Values, 0, result, baseAddr, copyLen);
                }
            }
            if (_overflow != null && fixedCount > PageCapacity)
            {
                foreach ((int index, long value) in _overflow)
                    if ((uint)index < (uint)fixedCount) result[index] = unchecked((int)value);
            }
            return result;
        }

        public void LoadDenseNonZero(IReadOnlyList<int> values)
        {
            Clear();
            int total = values.Count;
            if (total == 0) return;

            if (values is int[] arr)
            {
                int pagedLimit = Math.Min(arr.Length, PageCapacity);
                for (int baseAddr = 0; baseAddr < pagedLimit; baseAddr += PageSize)
                {
                    int chunkEnd = Math.Min(baseAddr + PageSize, pagedLimit);
                    int firstNonZero = -1;
                    for (int i = baseAddr; i < chunkEnd; i++)
                    {
                        if (arr[i] != 0) { firstNonZero = i; break; }
                    }
                    if (firstNonZero < 0) continue;

                    IntegerPage page = AllocatePage(baseAddr >> PageShift);
                    int[] dstValues = page.Values;
                    ulong[] dstPresent = page.Present;
                    int added = 0;
                    for (int i = firstNonZero; i < chunkEnd; i++)
                    {
                        int v = arr[i];
                        if (v == 0) continue;
                        int slot = i - baseAddr;
                        dstValues[slot] = v;
                        dstPresent[slot >> 6] |= 1UL << (slot & 63);
                        added++;
                    }
                    page.Count = added;
                    _pagedCount += added;
                }
                for (int i = pagedLimit; i < arr.Length; i++)
                {
                    int v = arr[i];
                    if (v != 0) SetOverflow(i, v);
                }
                return;
            }

            for (int i = 0; i < total; i++)
            {
                int v = values[i];
                if (v != 0) Set(i, v);
            }
        }

        public IEnumerable<int> Keys
        {
            get
            {
                if (_pagedCount > 0 && _minAllocatedPage <= _maxAllocatedPage)
                {
                    for (int p = _minAllocatedPage; p <= _maxAllocatedPage; p++)
                    {
                        IntegerPage? page = _pages[p];
                        if (page == null || page.Count == 0) continue;
                        int baseAddr = p << PageShift;
                        ulong[] present = page.Present;
                        for (int w = 0; w < IntegerPage.WordCount; w++)
                        {
                            ulong bits = present[w];
                            while (bits != 0)
                            {
                                int bit = BitOperations.TrailingZeroCount(bits);
                                yield return baseAddr + ((w << 6) | bit);
                                bits &= bits - 1;
                            }
                        }
                    }
                }
                if (_overflow != null)
                {
                    foreach (int key in _overflow.Keys) yield return key;
                }
            }
        }

        public IEnumerable<long> Values
        {
            get
            {
                if (_pagedCount > 0 && _minAllocatedPage <= _maxAllocatedPage)
                {
                    for (int p = _minAllocatedPage; p <= _maxAllocatedPage; p++)
                    {
                        IntegerPage? page = _pages[p];
                        if (page == null || page.Count == 0) continue;
                        ulong[] present = page.Present;
                        int[] values = page.Values;
                        for (int w = 0; w < IntegerPage.WordCount; w++)
                        {
                            ulong bits = present[w];
                            while (bits != 0)
                            {
                                int bit = BitOperations.TrailingZeroCount(bits);
                                yield return values[(w << 6) | bit];
                                bits &= bits - 1;
                            }
                        }
                    }
                }
                if (_overflow != null)
                {
                    foreach (long value in _overflow.Values) yield return value;
                }
            }
        }

        public IEnumerator<KeyValuePair<int, long>> GetEnumerator()
        {
            if (_pagedCount > 0 && _minAllocatedPage <= _maxAllocatedPage)
            {
                for (int p = _minAllocatedPage; p <= _maxAllocatedPage; p++)
                {
                    IntegerPage? page = _pages[p];
                    if (page == null || page.Count == 0) continue;
                    int baseAddr = p << PageShift;
                    ulong[] present = page.Present;
                    int[] values = page.Values;
                    for (int w = 0; w < IntegerPage.WordCount; w++)
                    {
                        ulong bits = present[w];
                        while (bits != 0)
                        {
                            int bit = BitOperations.TrailingZeroCount(bits);
                            int slot = (w << 6) | bit;
                            yield return new KeyValuePair<int, long>(baseAddr + slot, values[slot]);
                            bits &= bits - 1;
                        }
                    }
                }
            }
            if (_overflow != null)
            {
                foreach (KeyValuePair<int, long> kv in _overflow) yield return kv;
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
