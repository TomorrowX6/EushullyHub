namespace Ome.Engine.Model;

public sealed record Instruction
{
    private readonly IReadOnlyList<Operand> _args;
    private readonly Operand[] _argArray;

    public Instruction(int Offset, int Opcode, IReadOnlyList<Operand> Args)
    {
        this.Offset = Offset;
        this.Opcode = Opcode;
        _args = Args;
        _argArray = Args as Operand[] ?? ToArray(Args);
    }

    public int Offset { get; init; }
    public int Opcode { get; init; }

    public IReadOnlyList<Operand> Args
    {
        get => _args;
        init
        {
            _args = value;
            _argArray = value as Operand[] ?? ToArray(value);
        }
    }

    /// <summary>Concrete operand array for zero-interface-dispatch VM execution.</summary>
    public Operand[] ArgArray => _argArray;

    public void Deconstruct(out int Offset, out int Opcode, out IReadOnlyList<Operand> Args)
    {
        Offset = this.Offset;
        Opcode = this.Opcode;
        Args = _args;
    }

    public bool Equals(Instruction? other)
        => other is not null
           && Offset == other.Offset
           && Opcode == other.Opcode
           && EqualityComparer<IReadOnlyList<Operand>>.Default.Equals(_args, other._args);

    public override int GetHashCode() => HashCode.Combine(Offset, Opcode, _args);

    private static Operand[] ToArray(IReadOnlyList<Operand> args)
    {
        if (args is null || args.Count == 0) return Array.Empty<Operand>();
        var copy = new Operand[args.Count];
        for (int i = 0; i < copy.Length; i++) copy[i] = args[i];
        return copy;
    }
}
