using System.Collections;
using System.Numerics;
using System.Runtime.CompilerServices;
using Ome.Engine.Natives;

namespace Ome.Engine.Vm;

/// <summary>The bank an address names a cell of. <see cref="Global"/> is the integer bank for an integer pointer and
/// the string bank for a string pointer; a float cell has its own two spaces, so that a pointer keeps what it was
/// bound to.</summary>
public enum VmAddressSpace
{
    Global,
    GlobalFloat,
    LocalInteger,
    LocalFloat,
    LocalString,
    /// <summary>An element of a frame's int vector (AGE 4.48I's operand type 0x8009): <see cref="Frame.VectorStride"/>
    /// times the vector's number, plus the element's index.</summary>
    LocalIntegerVector,
}

public readonly record struct VmAddress(VmAddressSpace Space, int Address)
{
    public static VmAddress Global(int address) => new(VmAddressSpace.Global, address);
    public static VmAddress GlobalFloat(int address) => new(VmAddressSpace.GlobalFloat, address);
    public static VmAddress LocalInteger(int address) => new(VmAddressSpace.LocalInteger, address);
    public static VmAddress LocalFloat(int address) => new(VmAddressSpace.LocalFloat, address);
    public static VmAddress LocalString(int address) => new(VmAddressSpace.LocalString, address);
    public static VmAddress LocalIntegerVector(int vector, int index)
        => new(VmAddressSpace.LocalIntegerVector, checked(vector * Frame.VectorStride + index));
    public VmAddress Offset(long offset) => new(Space, checked(Address + (int)offset));
}

public sealed class Frame
{
    /// <summary>Number of inline local integer slots [0..127] stored directly without Dictionary hashing.</summary>
    public const int InlineIntegerCapacity = 128;

    /// <summary>Number of inline local float slots [0..31] stored directly without Dictionary hashing.</summary>
    public const int InlineFloatCapacity = 32;

    /// <summary>Number of inline local pointer slots [0..31] stored directly without Dictionary hashing.</summary>
    public const int InlinePointerCapacity = 32;

    /// <summary>Number of inline local float-pointer slots [0..15] stored directly without Dictionary hashing.</summary>
    public const int InlineFloatPointerCapacity = 16;

    private readonly int[] _inlineIntegers = new int[InlineIntegerCapacity];
    private ulong _inlineIntegerPresent0;
    private ulong _inlineIntegerPresent1;
    private Dictionary<int, long>? _overflowIntegers;
    private LocalIntegerDictionaryView? _integersView;

    private long[]? _inlineFloats;
    private uint _inlineFloatPresent;
    private Dictionary<int, long>? _overflowFloats;
    private LocalFloatDictionaryView? _floatsView;

    private Dictionary<int, string>? _strings;

    private VmAddress[]? _inlinePointers;
    private uint _inlinePointerPresent;
    private Dictionary<int, VmAddress>? _overflowPointers;
    private LocalAddressDictionaryView? _pointersView;

    private Dictionary<int, VmAddress>? _stringPointers;

    private VmAddress[]? _inlineFloatPointers;
    private uint _inlineFloatPointerPresent;
    private Dictionary<int, VmAddress>? _overflowFloatPointers;
    private LocalAddressDictionaryView? _floatPointersView;

    /// <summary>local-int, each cell in its one form (<see cref="ScriptMemory.IntegerCell"/>); written only through
    /// <see cref="SetInteger"/>.</summary>
    public IReadOnlyDictionary<int, long> I => _integersView ??= new LocalIntegerDictionaryView(this);
    public IReadOnlyDictionary<int, long> F => _floatsView ??= new LocalFloatDictionaryView(this);   // local-float (raw)
    public Dictionary<int, string> S => _strings ??= new(); // local-string
    public IReadOnlyDictionary<int, VmAddress> P => _pointersView ??= new LocalAddressDictionaryView(this, isFloatPointer: false);  // local-ptr (retains local/global address domain)
    public Dictionary<int, VmAddress> SP => _stringPointers ??= new(); // local-string-ptr (same, for the string banks)
    public IReadOnlyDictionary<int, VmAddress> FP => _floatPointersView ??= new LocalAddressDictionaryView(this, isFloatPointer: true); // local-float-ptr (AGE 4.38D; a float cell of a frame or of the globals)

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long GetFloat(int index)
    {
        if ((uint)index < InlineFloatCapacity)
            return _inlineFloats != null ? _inlineFloats[index] : 0L;
        return _overflowFloats != null && _overflowFloats.TryGetValue(index, out long value) ? value : 0L;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetFloat(int index, long bits)
    {
        if ((uint)index < InlineFloatCapacity)
        {
            long[] arr = _inlineFloats ??= new long[InlineFloatCapacity];
            arr[index] = bits;
            _inlineFloatPresent |= 1u << index;
            return;
        }
        SetOverflowFloat(index, bits);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void SetOverflowFloat(int index, long bits)
        => (_overflowFloats ??= new Dictionary<int, long>())[index] = bits;

    public bool TryGetFloat(int index, out long bits)
    {
        if ((uint)index < InlineFloatCapacity)
        {
            if ((_inlineFloatPresent & (1u << index)) != 0)
            {
                bits = _inlineFloats![index];
                return true;
            }
            bits = 0L;
            return false;
        }
        if (_overflowFloats != null) return _overflowFloats.TryGetValue(index, out bits);
        bits = 0L;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string GetString(int index)
        => _strings != null && _strings.TryGetValue(index, out string? value) ? value : "";

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetString(int index, string value)
        => (_strings ??= new())[index] = value;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public VmAddress GetPointer(int index)
    {
        if ((uint)index < InlinePointerCapacity)
            return (_inlinePointerPresent & (1u << index)) != 0 ? _inlinePointers![index] : VmAddress.Global(0);
        return _overflowPointers != null && _overflowPointers.TryGetValue(index, out VmAddress value)
            ? value
            : VmAddress.Global(0);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetPointer(int index, VmAddress address)
    {
        if ((uint)index < InlinePointerCapacity)
        {
            VmAddress[] arr = _inlinePointers ??= new VmAddress[InlinePointerCapacity];
            arr[index] = address;
            _inlinePointerPresent |= 1u << index;
            return;
        }
        SetOverflowPointer(index, address);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void SetOverflowPointer(int index, VmAddress address)
        => (_overflowPointers ??= new Dictionary<int, VmAddress>())[index] = address;

    public bool TryGetPointer(int index, out VmAddress address)
    {
        if ((uint)index < InlinePointerCapacity)
        {
            if ((_inlinePointerPresent & (1u << index)) != 0)
            {
                address = _inlinePointers![index];
                return true;
            }
            address = default;
            return false;
        }
        if (_overflowPointers != null) return _overflowPointers.TryGetValue(index, out address);
        address = default;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public VmAddress GetStringPointer(int index)
        => _stringPointers != null && _stringPointers.TryGetValue(index, out VmAddress value) ? value : VmAddress.Global(0);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetStringPointer(int index, VmAddress address)
        => (_stringPointers ??= new())[index] = address;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetFloatPointer(int index, out VmAddress address)
    {
        if ((uint)index < InlineFloatPointerCapacity)
        {
            if ((_inlineFloatPointerPresent & (1u << index)) != 0)
            {
                address = _inlineFloatPointers![index];
                return true;
            }
            address = default;
            return false;
        }
        if (_overflowFloatPointers != null) return _overflowFloatPointers.TryGetValue(index, out address);
        address = default;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public VmAddress GetFloatPointerOrDefault(int index)
    {
        if ((uint)index < InlineFloatPointerCapacity)
            return (_inlineFloatPointerPresent & (1u << index)) != 0 ? _inlineFloatPointers![index] : VmAddress.Global(0);
        return _overflowFloatPointers != null && _overflowFloatPointers.TryGetValue(index, out VmAddress value)
            ? value
            : VmAddress.Global(0);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetFloatPointer(int index, VmAddress address)
    {
        if ((uint)index < InlineFloatPointerCapacity)
        {
            VmAddress[] arr = _inlineFloatPointers ??= new VmAddress[InlineFloatPointerCapacity];
            arr[index] = address;
            _inlineFloatPointerPresent |= 1u << index;
            return;
        }
        SetOverflowFloatPointer(index, address);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void SetOverflowFloatPointer(int index, VmAddress address)
        => (_overflowFloatPointers ??= new Dictionary<int, VmAddress>())[index] = address;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long GetInteger(int index)
    {
        if ((uint)index < InlineIntegerCapacity)
            return _inlineIntegers[index];
        return _overflowIntegers != null && _overflowIntegers.TryGetValue(index, out long value) ? value : 0L;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetInteger(int index, long value)
    {
        int cell = unchecked((int)value);
        if ((uint)index < InlineIntegerCapacity)
        {
            _inlineIntegers[index] = cell;
            if (index < 64) _inlineIntegerPresent0 |= 1UL << index;
            else _inlineIntegerPresent1 |= 1UL << (index - 64);
            return;
        }
        SetOverflowInteger(index, cell);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void SetOverflowInteger(int index, int cell)
        => (_overflowIntegers ??= new Dictionary<int, long>())[index] = cell;

    public bool TryGetInteger(int index, out long value)
    {
        if ((uint)index < InlineIntegerCapacity)
        {
            bool present = index < 64
                ? (_inlineIntegerPresent0 & (1UL << index)) != 0
                : (_inlineIntegerPresent1 & (1UL << (index - 64))) != 0;
            if (present)
            {
                value = _inlineIntegers[index];
                return true;
            }
            value = 0;
            return false;
        }
        if (_overflowIntegers != null) return _overflowIntegers.TryGetValue(index, out value);
        value = 0;
        return false;
    }

    public void ClearIntegers()
    {
        if ((_inlineIntegerPresent0 | _inlineIntegerPresent1) != 0)
        {
            Array.Clear(_inlineIntegers);
            _inlineIntegerPresent0 = 0;
            _inlineIntegerPresent1 = 0;
        }
        _overflowIntegers?.Clear();
    }

    // AGE 4.48I's local int vectors (operand type 0x8009). Native's local cell holds an encoded pointer to a heap
    // std::vector<int>, which vm_operand_resolve_address@0x429d50 makes empty on the cell's first use as a vector; the
    // port keeps the vectors beside the cells, numbered in the order they are made, and they end with the frame.
    private Dictionary<int, int>? _vectorOfCell;
    private List<List<long>>? _vectors;

    /// <summary>The elements one vector's addresses can reach: an element address is the vector's number times this,
    /// plus the index.</summary>
    public const int VectorStride = 1 << 20;

    /// <summary>The int vector local cell <paramref name="cell"/> names, made empty on its first use, and its number.
    /// </summary>
    public List<long> IntegerVector(int cell, out int vector)
    {
        var vectorOfCell = _vectorOfCell ??= new();
        var vectors = _vectors ??= new();
        if (!vectorOfCell.TryGetValue(cell, out vector))
        {
            vector = vectors.Count;
            vectorOfCell[cell] = vector;
            vectors.Add([]);
        }
        return vectors[vector];
    }

    /// <summary>An element through its address. Native's pointer past the vector's end reads the heap; the port reads
    /// 0.</summary>
    public long VectorElement(int address)
    {
        if (address < 0 || _vectors == null) return 0;
        (int vector, int index) = Math.DivRem(address, VectorStride);
        if ((uint)vector >= (uint)_vectors.Count || index < 0) return 0;
        List<long> elements = _vectors[vector];
        return index < elements.Count ? elements[index] : 0;
    }

    /// <summary>Write an element through its address. Native's pointer past the vector's end writes the heap; the port
    /// grows the vector to it.</summary>
    public void SetVectorElement(int address, long value)
    {
        if (address < 0 || _vectors == null) return;
        (int vector, int index) = Math.DivRem(address, VectorStride);
        if ((uint)vector >= (uint)_vectors.Count || index < 0) return;
        List<long> elements = _vectors[vector];
        while (elements.Count <= index) elements.Add(0);
        elements[index] = ScriptMemory.IntegerCell(value);
    }

    private sealed class LocalIntegerDictionaryView(Frame frame) : IReadOnlyDictionary<int, long>
    {
        public int Count => BitOperations.PopCount(frame._inlineIntegerPresent0)
                            + BitOperations.PopCount(frame._inlineIntegerPresent1)
                            + (frame._overflowIntegers?.Count ?? 0);

        public bool ContainsKey(int key)
        {
            if ((uint)key < InlineIntegerCapacity)
                return key < 64
                    ? (frame._inlineIntegerPresent0 & (1UL << key)) != 0
                    : (frame._inlineIntegerPresent1 & (1UL << (key - 64))) != 0;
            return frame._overflowIntegers != null && frame._overflowIntegers.ContainsKey(key);
        }

        public bool TryGetValue(int key, out long value) => frame.TryGetInteger(key, out value);

        public long this[int key]
            => frame.TryGetInteger(key, out long value)
                ? value
                : throw new KeyNotFoundException($"The given key '{key}' was not present in the dictionary.");

        public IEnumerable<int> Keys
        {
            get
            {
                ulong bits0 = frame._inlineIntegerPresent0;
                while (bits0 != 0)
                {
                    int index = BitOperations.TrailingZeroCount(bits0);
                    yield return index;
                    bits0 &= bits0 - 1;
                }
                ulong bits1 = frame._inlineIntegerPresent1;
                while (bits1 != 0)
                {
                    int index = 64 + BitOperations.TrailingZeroCount(bits1);
                    yield return index;
                    bits1 &= bits1 - 1;
                }
                if (frame._overflowIntegers != null)
                {
                    foreach (int key in frame._overflowIntegers.Keys) yield return key;
                }
            }
        }

        public IEnumerable<long> Values
        {
            get
            {
                int[] values = frame._inlineIntegers;
                ulong bits0 = frame._inlineIntegerPresent0;
                while (bits0 != 0)
                {
                    int index = BitOperations.TrailingZeroCount(bits0);
                    yield return values[index];
                    bits0 &= bits0 - 1;
                }
                ulong bits1 = frame._inlineIntegerPresent1;
                while (bits1 != 0)
                {
                    int index = 64 + BitOperations.TrailingZeroCount(bits1);
                    yield return values[index];
                    bits1 &= bits1 - 1;
                }
                if (frame._overflowIntegers != null)
                {
                    foreach (long value in frame._overflowIntegers.Values) yield return value;
                }
            }
        }

        public IEnumerator<KeyValuePair<int, long>> GetEnumerator()
        {
            int[] values = frame._inlineIntegers;
            ulong bits0 = frame._inlineIntegerPresent0;
            while (bits0 != 0)
            {
                int index = BitOperations.TrailingZeroCount(bits0);
                yield return new KeyValuePair<int, long>(index, values[index]);
                bits0 &= bits0 - 1;
            }
            ulong bits1 = frame._inlineIntegerPresent1;
            while (bits1 != 0)
            {
                int index = 64 + BitOperations.TrailingZeroCount(bits1);
                yield return new KeyValuePair<int, long>(index, values[index]);
                bits1 &= bits1 - 1;
            }
            if (frame._overflowIntegers != null)
            {
                foreach (KeyValuePair<int, long> kv in frame._overflowIntegers) yield return kv;
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class LocalFloatDictionaryView(Frame frame) : IReadOnlyDictionary<int, long>
    {
        public int Count => BitOperations.PopCount(frame._inlineFloatPresent) + (frame._overflowFloats?.Count ?? 0);

        public bool ContainsKey(int key)
        {
            if ((uint)key < InlineFloatCapacity)
                return (frame._inlineFloatPresent & (1u << key)) != 0;
            return frame._overflowFloats != null && frame._overflowFloats.ContainsKey(key);
        }

        public bool TryGetValue(int key, out long value) => frame.TryGetFloat(key, out value);

        public long this[int key]
            => frame.TryGetFloat(key, out long value)
                ? value
                : throw new KeyNotFoundException($"The given key '{key}' was not present in the dictionary.");

        public IEnumerable<int> Keys
        {
            get
            {
                uint bits = frame._inlineFloatPresent;
                while (bits != 0)
                {
                    int index = BitOperations.TrailingZeroCount(bits);
                    yield return index;
                    bits &= bits - 1;
                }
                if (frame._overflowFloats != null)
                {
                    foreach (int key in frame._overflowFloats.Keys) yield return key;
                }
            }
        }

        public IEnumerable<long> Values
        {
            get
            {
                uint bits = frame._inlineFloatPresent;
                long[]? values = frame._inlineFloats;
                if (values != null)
                {
                    while (bits != 0)
                    {
                        int index = BitOperations.TrailingZeroCount(bits);
                        yield return values[index];
                        bits &= bits - 1;
                    }
                }
                if (frame._overflowFloats != null)
                {
                    foreach (long value in frame._overflowFloats.Values) yield return value;
                }
            }
        }

        public IEnumerator<KeyValuePair<int, long>> GetEnumerator()
        {
            uint bits = frame._inlineFloatPresent;
            long[]? values = frame._inlineFloats;
            if (values != null)
            {
                while (bits != 0)
                {
                    int index = BitOperations.TrailingZeroCount(bits);
                    yield return new KeyValuePair<int, long>(index, values[index]);
                    bits &= bits - 1;
                }
            }
            if (frame._overflowFloats != null)
            {
                foreach (KeyValuePair<int, long> kv in frame._overflowFloats) yield return kv;
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class LocalAddressDictionaryView(Frame frame, bool isFloatPointer) : IReadOnlyDictionary<int, VmAddress>
    {
        private uint InlinePresent => isFloatPointer ? frame._inlineFloatPointerPresent : frame._inlinePointerPresent;
        private VmAddress[]? InlineValues => isFloatPointer ? frame._inlineFloatPointers : frame._inlinePointers;
        private int InlineCapacity => isFloatPointer ? InlineFloatPointerCapacity : InlinePointerCapacity;
        private Dictionary<int, VmAddress>? Overflow => isFloatPointer ? frame._overflowFloatPointers : frame._overflowPointers;

        public int Count => BitOperations.PopCount(InlinePresent) + (Overflow?.Count ?? 0);

        public bool ContainsKey(int key)
        {
            if ((uint)key < (uint)InlineCapacity)
                return (InlinePresent & (1u << key)) != 0;
            return Overflow != null && Overflow.ContainsKey(key);
        }

        public bool TryGetValue(int key, out VmAddress value)
            => isFloatPointer ? frame.TryGetFloatPointer(key, out value) : frame.TryGetPointer(key, out value);

        public VmAddress this[int key]
            => TryGetValue(key, out VmAddress value)
                ? value
                : throw new KeyNotFoundException($"The given key '{key}' was not present in the dictionary.");

        public IEnumerable<int> Keys
        {
            get
            {
                uint bits = InlinePresent;
                while (bits != 0)
                {
                    int index = BitOperations.TrailingZeroCount(bits);
                    yield return index;
                    bits &= bits - 1;
                }
                if (Overflow is { } ov)
                {
                    foreach (int key in ov.Keys) yield return key;
                }
            }
        }

        public IEnumerable<VmAddress> Values
        {
            get
            {
                uint bits = InlinePresent;
                VmAddress[]? values = InlineValues;
                if (values != null)
                {
                    while (bits != 0)
                    {
                        int index = BitOperations.TrailingZeroCount(bits);
                        yield return values[index];
                        bits &= bits - 1;
                    }
                }
                if (Overflow is { } ov)
                {
                    foreach (VmAddress value in ov.Values) yield return value;
                }
            }
        }

        public IEnumerator<KeyValuePair<int, VmAddress>> GetEnumerator()
        {
            uint bits = InlinePresent;
            VmAddress[]? values = InlineValues;
            if (values != null)
            {
                while (bits != 0)
                {
                    int index = BitOperations.TrailingZeroCount(bits);
                    yield return new KeyValuePair<int, VmAddress>(index, values[index]);
                    bits &= bits - 1;
                }
            }
            if (Overflow is { } ov)
            {
                foreach (KeyValuePair<int, VmAddress> kv in ov) yield return kv;
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
