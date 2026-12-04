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
    /// <summary>Number of inline local integer slots [0..31] stored directly without Dictionary hashing.</summary>
    public const int InlineIntegerCapacity = 32;

    private readonly int[] _inlineIntegers = new int[InlineIntegerCapacity];
    private uint _inlineIntegerPresent;
    private Dictionary<int, long>? _overflowIntegers;
    private LocalIntegerDictionaryView? _integersView;
    private Dictionary<int, long>? _floats;
    private Dictionary<int, string>? _strings;
    private Dictionary<int, VmAddress>? _pointers;
    private Dictionary<int, VmAddress>? _stringPointers;
    private Dictionary<int, VmAddress>? _floatPointers;

    /// <summary>local-int, each cell in its one form (<see cref="ScriptMemory.IntegerCell"/>); written only through
    /// <see cref="SetInteger"/>.</summary>
    public IReadOnlyDictionary<int, long> I => _integersView ??= new LocalIntegerDictionaryView(this);
    public Dictionary<int, long> F => _floats ??= new();   // local-float (raw)
    public Dictionary<int, string> S => _strings ??= new(); // local-string
    public Dictionary<int, VmAddress> P => _pointers ??= new();  // local-ptr (retains local/global address domain)
    public Dictionary<int, VmAddress> SP => _stringPointers ??= new(); // local-string-ptr (same, for the string banks)
    public Dictionary<int, VmAddress> FP => _floatPointers ??= new(); // local-float-ptr (AGE 4.38D; a float cell of a frame or of the globals)

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long GetFloat(int index)
        => _floats != null && _floats.TryGetValue(index, out long value) ? value : 0L;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetFloat(int index, long bits)
        => (_floats ??= new())[index] = bits;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string GetString(int index)
        => _strings != null && _strings.TryGetValue(index, out string? value) ? value : "";

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetString(int index, string value)
        => (_strings ??= new())[index] = value;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public VmAddress GetPointer(int index)
        => _pointers != null && _pointers.TryGetValue(index, out VmAddress value) ? value : VmAddress.Global(0);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetPointer(int index, VmAddress address)
        => (_pointers ??= new())[index] = address;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public VmAddress GetStringPointer(int index)
        => _stringPointers != null && _stringPointers.TryGetValue(index, out VmAddress value) ? value : VmAddress.Global(0);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetStringPointer(int index, VmAddress address)
        => (_stringPointers ??= new())[index] = address;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetFloatPointer(int index, out VmAddress address)
    {
        if (_floatPointers != null) return _floatPointers.TryGetValue(index, out address);
        address = default;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public VmAddress GetFloatPointerOrDefault(int index)
        => _floatPointers != null && _floatPointers.TryGetValue(index, out VmAddress value) ? value : VmAddress.Global(0);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetFloatPointer(int index, VmAddress address)
        => (_floatPointers ??= new())[index] = address;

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
            _inlineIntegerPresent |= 1u << index;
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
            if ((_inlineIntegerPresent & (1u << index)) != 0)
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
        if (_inlineIntegerPresent != 0)
        {
            Array.Clear(_inlineIntegers);
            _inlineIntegerPresent = 0;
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
        public int Count => BitOperations.PopCount(frame._inlineIntegerPresent) + (frame._overflowIntegers?.Count ?? 0);

        public bool ContainsKey(int key)
        {
            if ((uint)key < InlineIntegerCapacity)
                return (frame._inlineIntegerPresent & (1u << key)) != 0;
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
                uint bits = frame._inlineIntegerPresent;
                while (bits != 0)
                {
                    int index = BitOperations.TrailingZeroCount(bits);
                    yield return index;
                    bits &= bits - 1;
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
                uint bits = frame._inlineIntegerPresent;
                int[] values = frame._inlineIntegers;
                while (bits != 0)
                {
                    int index = BitOperations.TrailingZeroCount(bits);
                    yield return values[index];
                    bits &= bits - 1;
                }
                if (frame._overflowIntegers != null)
                {
                    foreach (long value in frame._overflowIntegers.Values) yield return value;
                }
            }
        }

        public IEnumerator<KeyValuePair<int, long>> GetEnumerator()
        {
            uint bits = frame._inlineIntegerPresent;
            int[] values = frame._inlineIntegers;
            while (bits != 0)
            {
                int index = BitOperations.TrailingZeroCount(bits);
                yield return new KeyValuePair<int, long>(index, values[index]);
                bits &= bits - 1;
            }
            if (frame._overflowIntegers != null)
            {
                foreach (KeyValuePair<int, long> kv in frame._overflowIntegers) yield return kv;
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
