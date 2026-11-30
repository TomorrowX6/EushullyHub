using System.Runtime.CompilerServices;
using System.Threading;

namespace Ome.Engine.Model;

public sealed class Script
{
    private IReadOnlyList<Instruction> _instructions = Array.Empty<Instruction>();
    private Instruction[] _instructionArray = Array.Empty<Instruction>();
    private IReadOnlyList<uint> _bodyDwords = Array.Empty<uint>();
    private uint[] _bodyDwordArray = Array.Empty<uint>();
    // Lazy per-PC resolved jump/call target index caches (thread-safe via Interlocked.CompareExchange):
    // 0 = unresolved, -1 = offset not in IndexByOffset, > 0 = resolved instruction index + 1.
    private int[]? _jumpTargetPrimary;
    private int[]? _jumpTargetSecondary;

    public string Name { get; init; } = "";
    /// <summary>Fixed eight-byte SYS4 script/compiler revision, trimmed of trailing NULs and spaces.</summary>
    public string EngineRevision { get; init; } = "";
    /// <summary>Raw packed SYS4/AAI resource id used as this script's native ReadTextDB key.</summary>
    public uint PackedId { get; init; }
    public required ScriptHeader Header { get; init; }
    public required IReadOnlyList<Instruction> Instructions
    {
        get => _instructions;
        init
        {
            _instructions = value;
            _instructionArray = value as Instruction[] ?? ToInstructionArray(value);
        }
    }
    /// <summary>Concrete instruction array for zero-interface-dispatch VM execution.</summary>
    public Instruction[] InstructionArray => _instructionArray;
    public required IReadOnlyDictionary<int, int> IndexByOffset { get; init; }
    public required IReadOnlyDictionary<int, string> Strings { get; init; }
    /// <summary>Unmodified SYS4 body dwords, retained for inline data operands such as opcode 0x64.</summary>
    public IReadOnlyList<uint> BodyDwords
    {
        get => _bodyDwords;
        init
        {
            _bodyDwords = value;
            _bodyDwordArray = value as uint[] ?? ToUIntArray(value);
        }
    }
    /// <summary>Concrete body dword array for zero-interface-dispatch inline data reads.</summary>
    public uint[] BodyDwordArray => _bodyDwordArray;
    /// <summary>T1 entries: code DWORD offsets of op-0x71 message boundaries.</summary>
    public IReadOnlyList<int> ReadMessageOffsets { get; init; } = Array.Empty<int>();
    /// <summary>T2 entries: code DWORD offsets of resumable call-script sites.</summary>
    public IReadOnlyList<int> ScriptCallOffsets { get; init; } = Array.Empty<int>();
    /// <summary>T3 entries: code DWORD offsets used to reconstruct the intra-script call stack.</summary>
    public IReadOnlyList<int> LocalCallOffsets { get; init; } = Array.Empty<int>();
    public string GetString(int offset) => Strings.TryGetValue(offset, out var s) ? s : "";

    /// <summary>Resolve and cache a constant jump/call target offset for instruction <paramref name="pc"/> (primary target slot: jmp, direct call, jcc true branch).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryResolveTargetPrimary(int pc, int byteOffset, out int targetIndex)
    {
        int[] cache = _jumpTargetPrimary ?? EnsureJumpCache(ref _jumpTargetPrimary);
        if ((uint)pc < (uint)cache.Length)
        {
            int cached = cache[pc];
            if (cached > 0)
            {
                targetIndex = cached - 1;
                return true;
            }
            if (cached < 0)
            {
                targetIndex = -1;
                return false;
            }
            return ResolveAndCacheSlow(cache, pc, byteOffset, out targetIndex);
        }
        return IndexByOffset.TryGetValue(byteOffset, out targetIndex);
    }

    /// <summary>Resolve and cache a constant jump target offset for instruction <paramref name="pc"/> (secondary target slot: jcc false branch).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryResolveTargetSecondary(int pc, int byteOffset, out int targetIndex)
    {
        int[] cache = _jumpTargetSecondary ?? EnsureJumpCache(ref _jumpTargetSecondary);
        if ((uint)pc < (uint)cache.Length)
        {
            int cached = cache[pc];
            if (cached > 0)
            {
                targetIndex = cached - 1;
                return true;
            }
            if (cached < 0)
            {
                targetIndex = -1;
                return false;
            }
            return ResolveAndCacheSlow(cache, pc, byteOffset, out targetIndex);
        }
        return IndexByOffset.TryGetValue(byteOffset, out targetIndex);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ResolveTargetPrimary(int pc, int byteOffset, int fallback)
        => TryResolveTargetPrimary(pc, byteOffset, out int target) ? target : fallback;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ResolveTargetSecondary(int pc, int byteOffset, int fallback)
        => TryResolveTargetSecondary(pc, byteOffset, out int target) ? target : fallback;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private int[] EnsureJumpCache(ref int[]? slot)
    {
        var allocated = new int[_instructionArray.Length];
        return Interlocked.CompareExchange(ref slot, allocated, null) ?? allocated;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool ResolveAndCacheSlow(int[] cache, int pc, int byteOffset, out int targetIndex)
    {
        if (IndexByOffset.TryGetValue(byteOffset, out int resolved))
        {
            if (resolved >= 0) cache[pc] = resolved + 1;
            targetIndex = resolved;
            return true;
        }
        cache[pc] = -1;
        targetIndex = -1;
        return false;
    }

    private static Instruction[] ToInstructionArray(IReadOnlyList<Instruction> source)
    {
        if (source is null || source.Count == 0) return Array.Empty<Instruction>();
        var copy = new Instruction[source.Count];
        for (int i = 0; i < copy.Length; i++) copy[i] = source[i];
        return copy;
    }

    private static uint[] ToUIntArray(IReadOnlyList<uint> source)
    {
        if (source is null || source.Count == 0) return Array.Empty<uint>();
        var copy = new uint[source.Count];
        for (int i = 0; i < copy.Length; i++) copy[i] = source[i];
        return copy;
    }
}
