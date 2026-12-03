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

    // Character permanent stat bonus table (100 chars x 18 cols) and cached field HP/MP/TP tables
    // (CALCREVISE.BIN copies unit max HP/MP/TP into 0x20984/0x20a4c/0x20b14; RECOVER/CHMENU read 0x20920/0x209e8/0x20ab0).
    public const int MaxCharId = 99;
    public const int BonusStride = 18;
    public const int PermanentBonusBase = 0x20C40;
    public const int CharCurHpBase = 0x20920;
    public const int CharMaxHpBase = 0x20984;
    public const int CharCurMpBase = 0x209E8;
    public const int CharMaxMpBase = 0x20A4C;
    public const int CharCurTpBase = 0x20AB0;
    public const int CharMaxTpBase = 0x20B14;
    public const long MaxCachedHp = 9999;
    public const long MaxCachedMpTp = 999;

    /// <summary>
    /// Writes an integer global in <c>ladea</c>, enforcing coupled town-influence and Goddess-Gauge bounds,
    /// and synchronizing cached field Max/Cur HP/MP/TP when any character's permanent HP/MP/TP bonus is edited.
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

        if (TryDecodePermanentResourceBonus(addr, out int charId, out int col))
        {
            WritePermanentResourceBonus(mem, addr, charId, col, value);
            return;
        }

        mem.SetInteger(addr, value);
    }

    private static bool TryDecodePermanentResourceBonus(int addr, out int charId, out int col)
    {
        long offset = (long)addr - PermanentBonusBase;
        if (offset >= BonusStride && offset < (long)(MaxCharId + 1) * BonusStride)
        {
            int c = (int)(offset % BonusStride);
            if (c is 0 or 1 or 2)
            {
                charId = (int)(offset / BonusStride);
                col = c;
                return true;
            }
        }
        charId = 0;
        col = 0;
        return false;
    }

    private static void WritePermanentResourceBonus(ScriptMemory mem, int addr, int charId, int col, long value)
    {
        long oldBonus = mem.Integer(addr);
        mem.SetInteger(addr, value);
        long delta = mem.Integer(addr) - oldBonus;
        if (delta == 0)
            return;

        (int maxAddr, int curAddr, long cap) = col switch
        {
            0 => (CharMaxHpBase + charId, CharCurHpBase + charId, MaxCachedHp),
            1 => (CharMaxMpBase + charId, CharCurMpBase + charId, MaxCachedMpTp),
            _ => (CharMaxTpBase + charId, CharCurTpBase + charId, MaxCachedMpTp),
        };

        long oldMax = mem.Integer(maxAddr);
        if (oldMax <= 0 && !mem.Integers.ContainsKey(maxAddr))
            return;

        long newMax = Math.Clamp(oldMax + delta, 0L, cap);
        mem.SetInteger(maxAddr, newMax);

        long cur = mem.Integer(curAddr);
        if (cur > 0)
        {
            long newCur = delta > 0
                ? Math.Min(newMax, cur + delta)
                : Math.Min(cur, newMax);
            mem.SetInteger(curAddr, newCur);
        }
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
