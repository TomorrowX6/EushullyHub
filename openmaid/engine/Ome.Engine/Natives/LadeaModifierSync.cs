namespace Ome.Engine.Natives;

/// <summary>
/// Synchronizes coupled live floating-modifier integer writes for 天秤のLa DEA。 (<c>ladea</c>, SYS4445).
/// </summary>
/// <remarks>
/// <para>
/// In <c>ladea</c>, <c>RECEIPT.BIN</c> keeps the two town faction influence counters (<c>G[0x4D2CD]</c> 商工会 and
/// <c>G[0x4D2CE]</c> 麝香商会) within <c>0..40</c> with <c>G[0x4D2CD] + G[0x4D2CE] &lt;= 40</c> by deducting any excess
/// from the rival faction, because <c>SETTOWNTEX.BIN</c> claims town houses 201..240 from opposite ends of the same
/// 40-house range. Similarly, <c>G[0x7250]</c> (Goddess Gauge) stays within <c>0..G[0x7251]</c> (max 1000 for 5 bars).
/// </para>
/// </remarks>
public static class LadeaModifierSync
{
    public const int GoddessGaugeAddr = 0x7250;
    public const int GoddessGaugeMaxAddr = 0x7251;
    public const long MaxGoddessGauge = 1000;

    public const int GuildInfluenceAddr = 0x4D2CD;
    public const int MuskInfluenceAddr = 0x4D2CE;
    public const long MaxTotalInfluence = 40;

    /// <summary>
    /// Writes an integer global in <c>ladea</c>, enforcing coupled town-influence and Goddess-Gauge bounds.
    /// </summary>
    public static void WriteGlobalInt(ScriptMemory mem, int addr, long value)
    {
        ArgumentNullException.ThrowIfNull(mem);

        if (addr == GuildInfluenceAddr || addr == MuskInfluenceAddr)
        {
            WriteFactionInfluence(mem, addr, value);
            return;
        }

        if (addr == GoddessGaugeMaxAddr)
        {
            WriteGoddessGaugeMax(mem, value);
            return;
        }

        if (addr == GoddessGaugeAddr)
        {
            WriteGoddessGauge(mem, value);
            return;
        }

        mem.SetInteger(addr, value);
    }

    private static void WriteFactionInfluence(ScriptMemory mem, int addr, long value)
    {
        int otherAddr = addr == GuildInfluenceAddr ? MuskInfluenceAddr : GuildInfluenceAddr;
        long clamped = Math.Clamp(value, 0L, MaxTotalInfluence);
        mem.SetInteger(addr, clamped);

        long maxOther = MaxTotalInfluence - clamped;
        long other = mem.Integer(otherAddr);
        if (other > maxOther)
        {
            mem.SetInteger(otherAddr, maxOther);
        }
        else if (other < 0)
        {
            mem.SetInteger(otherAddr, 0L);
        }
    }

    private static void WriteGoddessGaugeMax(ScriptMemory mem, long value)
    {
        long clampedMax = Math.Clamp(value, 0L, MaxGoddessGauge);
        mem.SetInteger(GoddessGaugeMaxAddr, clampedMax);

        long curGauge = mem.Integer(GoddessGaugeAddr);
        if (curGauge > clampedMax)
        {
            mem.SetInteger(GoddessGaugeAddr, clampedMax);
        }
        else if (curGauge < 0)
        {
            mem.SetInteger(GoddessGaugeAddr, 0L);
        }
    }

    private static void WriteGoddessGauge(ScriptMemory mem, long value)
    {
        long maxGauge = mem.Integer(GoddessGaugeMaxAddr);
        long ceiling = maxGauge > 0 || mem.Integers.ContainsKey(GoddessGaugeMaxAddr)
            ? Math.Clamp(maxGauge, 0L, MaxGoddessGauge)
            : MaxGoddessGauge;
        mem.SetInteger(GoddessGaugeAddr, Math.Clamp(value, 0L, ceiling));
    }
}
