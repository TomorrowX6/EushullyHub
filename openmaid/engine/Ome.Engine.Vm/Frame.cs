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
    private readonly Dictionary<int, long> _integers = new();
    /// <summary>local-int, each cell in its one form (<see cref="ScriptMemory.IntegerCell"/>); written only through
    /// <see cref="SetInteger"/>.</summary>
    public IReadOnlyDictionary<int, long> I => _integers;
    public Dictionary<int, long> F = new();   // local-float (raw)
    public Dictionary<int, string> S = new(); // local-string
    public Dictionary<int, VmAddress> P = new();  // local-ptr (retains local/global address domain)
    public Dictionary<int, VmAddress> SP = new(); // local-string-ptr (same, for the string banks)
    public Dictionary<int, VmAddress> FP = new(); // local-float-ptr (AGE 4.38D; a float cell of a frame or of the globals)

    public void SetInteger(int index, long value) => _integers[index] = ScriptMemory.IntegerCell(value);

    // AGE 4.48I's local int vectors (operand type 0x8009). Native's local cell holds an encoded pointer to a heap
    // std::vector<int>, which vm_operand_resolve_address@0x429d50 makes empty on the cell's first use as a vector; the
    // port keeps the vectors beside the cells, numbered in the order they are made, and they end with the frame.
    private readonly Dictionary<int, int> _vectorOfCell = new();
    private readonly List<List<long>> _vectors = new();

    /// <summary>The elements one vector's addresses can reach: an element address is the vector's number times this,
    /// plus the index.</summary>
    public const int VectorStride = 1 << 20;

    /// <summary>The int vector local cell <paramref name="cell"/> names, made empty on its first use, and its number.
    /// </summary>
    public List<long> IntegerVector(int cell, out int vector)
    {
        if (!_vectorOfCell.TryGetValue(cell, out vector))
        {
            vector = _vectors.Count;
            _vectorOfCell[cell] = vector;
            _vectors.Add([]);
        }
        return _vectors[vector];
    }

    /// <summary>An element through its address. Native's pointer past the vector's end reads the heap; the port reads
    /// 0.</summary>
    public long VectorElement(int address)
    {
        (int vector, int index) = Math.DivRem(address, VectorStride);
        List<long> elements = _vectors[vector];
        return index < elements.Count ? elements[index] : 0;
    }

    /// <summary>Write an element through its address. Native's pointer past the vector's end writes the heap; the port
    /// grows the vector to it.</summary>
    public void SetVectorElement(int address, long value)
    {
        (int vector, int index) = Math.DivRem(address, VectorStride);
        List<long> elements = _vectors[vector];
        while (elements.Count <= index) elements.Add(0);
        elements[index] = ScriptMemory.IntegerCell(value);
    }
}
