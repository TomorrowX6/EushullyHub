namespace Ome.Engine.Natives;

/// <summary>
/// Synchronizes live floating-modifier integer writes for 封緘のグラセスタ (<c>fukan</c>, SYS4472).
/// </summary>
/// <remarks>
/// <para>
/// In <c>fukan</c>, <c>DRAWSTATUS.BIN</c> and <c>SETCHPARAM.BIN</c> read computed effective character stats from
/// <c>G[0x0BD386 + charId * 7 + stat]</c>, while <c>CALCREVISE.BIN</c> recomputes that table from base stats
/// (<c>0x7CB55F</c>), level growth (<c>0x7CA5BF</c>, <c>0x7CD0B7</c>), title bonuses (<c>0x11E00D</c>, <c>0x7E18D8</c>),
/// persistent permanent stat bonuses (<c>0x11E459</c>), and equipment, clamping pre-equipment totals to
/// <c>G[0x8DC258 + stat]</c> (default 500) and final stats to <c>G[0x8DC25F + stat]</c> (default 999).
/// </para>
/// <para>
/// Writing only the permanent bonus cell (<c>0x11E459</c>) has no visible or combat effect until <c>CALCREVISE.BIN</c>
/// runs, whereas writing only the effective cell (<c>0x0BD386</c>) would be overwritten on the next equip change or
/// level-up and would leave Party HP (<c>0x0E504D</c>/<c>0x0E504E</c>) and active battle unit snapshots
/// (<c>0x6B643B..</c>) stale. This helper keeps all synchronized views consistent on every modifier write.
/// </para>
/// </remarks>
public static class FukanModifierSync
{
    public const int StatsPerChar = 7;
    public const int MaxCharId = 99;
    public const int TitleSlotsPerChar = 10;
    public const int TitleStatStride = 70;
    public const int BattleSlotCount = 50;
    public const long PlayerFaction = 1;
    public const long PartyActiveMask = 0x30001;
    public const long PartyActiveValue = 0x10001;

    // Saved character / party globals (< 1,594,277 = 0x1853A5).
    public const int EffectiveStatBase = 0x0BD386;
    public const int PartyCurHpAddr = 0x0E504D;
    public const int PartyMaxHpAddr = 0x0E504E;
    public const int CharFlagsBase = 0x11DE7D;
    public const int CharLevelBase = 0x11DEE1;
    public const int CharExpBase = 0x11DF45;
    public const int CharTitleFlagBase = 0x11E00D;
    public const int PermanentBonusBase = 0x11E459;
    public const int PreEquipStatBase = 0x16C9E0;

    // Active battle unit tables (0x32 = 50 slots, BTLMAIN.BIN / SETCHPARAM.BIN / DRAWUNITSTATUS.BIN).
    public const int BattleFactionBase = 0x6B643B;
    public const int BattleLevelBase = 0x6B646D;
    public const int BattleExpBase = 0x6B649F;
    public const int BattleCharIdBase = 0x6B64D1;
    public const int BattleCurHpBase = 0x6B6503;
    public const int BattleMaxHpBase = 0x6B6535;
    public const int BattleStatBase = 0x6B65CB;

    // Static EBINIT / INIT2 tables.
    public const int BaseLevelBase = 0x7CA5BF;
    public const int BaseStatBase = 0x7CB55F;
    public const int GrowthStatBase = 0x7CD0B7;
    public const int TitleStatBonusBase = 0x7E18D8;
    public const int PreEquipCapBase = 0x8DC258;
    public const int FinalCapBase = 0x8DC25F;

    /// <summary>
    /// Writes an integer global in <c>fukan</c> and synchronizes any derived character, party, or battle caches.
    /// </summary>
    public static void WriteGlobalInt(ScriptMemory mem, int addr, long value)
    {
        ArgumentNullException.ThrowIfNull(mem);

        if (TryDecodeCharStat(addr, EffectiveStatBase, out int charId, out int stat))
        {
            WriteEffectiveStat(mem, charId, stat, value);
            return;
        }

        if (TryDecodeCharStat(addr, PermanentBonusBase, out charId, out stat))
        {
            WritePermanentBonus(mem, charId, stat, value);
            return;
        }

        if (TryDecodeCharIndex(addr, CharLevelBase, out charId))
        {
            WriteCharLevel(mem, charId, value);
            return;
        }

        if (TryDecodeCharIndex(addr, CharExpBase, out charId))
        {
            WriteCharExp(mem, charId, value);
            return;
        }

        mem.SetInteger(addr, value);
    }

    private static bool TryDecodeCharStat(int addr, int baseAddr, out int charId, out int stat)
    {
        long offset = (long)addr - baseAddr;
        if (offset >= StatsPerChar && offset < (long)(MaxCharId + 1) * StatsPerChar)
        {
            charId = (int)(offset / StatsPerChar);
            stat = (int)(offset % StatsPerChar);
            return true;
        }

        charId = 0;
        stat = 0;
        return false;
    }

    private static bool TryDecodeCharIndex(int addr, int baseAddr, out int charId)
    {
        long offset = (long)addr - baseAddr;
        if (offset >= 1 && offset <= MaxCharId)
        {
            charId = (int)offset;
            return true;
        }

        charId = 0;
        return false;
    }

    private static void WriteEffectiveStat(ScriptMemory mem, int charId, int stat, long value)
    {
        int effAddr = EffectiveStatBase + charId * StatsPerChar + stat;
        long finalCap = mem.Integer(FinalCapBase + stat);
        if (finalCap <= 0)
        {
            mem.SetInteger(effAddr, value);
            return;
        }

        long targetEff = Math.Clamp(value, 0L, finalCap);
        long oldEff = mem.Integer(effAddr);
        long delta = targetEff - oldEff;

        int preEquipAddr = PreEquipStatBase + charId * StatsPerChar + stat;
        int bonusAddr = PermanentBonusBase + charId * StatsPerChar + stat;
        long oldPreEquip = mem.Integer(preEquipAddr);
        long oldBonus = mem.Integer(bonusAddr);

        long newPreEquip = Math.Clamp(oldPreEquip + delta, 0L, finalCap);
        long newBonus = mem.Integer(BaseLevelBase + charId) > 0
            ? Math.Max(0L, newPreEquip - ComputeNaturalStatWithoutBonus(mem, charId, stat, mem.Integer(CharLevelBase + charId)))
            : Math.Max(0L, oldBonus + delta);

        mem.SetInteger(effAddr, targetEff);
        mem.SetInteger(preEquipAddr, newPreEquip);
        mem.SetInteger(bonusAddr, newBonus);

        int preCapAddr = PreEquipCapBase + stat;
        long curPreCap = mem.Integer(preCapAddr);
        if (curPreCap > 0 && newPreEquip > curPreCap)
        {
            mem.SetInteger(preCapAddr, Math.Min(newPreEquip, finalCap));
        }

        SyncDerivedStat(mem, charId, stat, oldEff, targetEff);
    }

    private static void WritePermanentBonus(ScriptMemory mem, int charId, int stat, long value)
    {
        int bonusAddr = PermanentBonusBase + charId * StatsPerChar + stat;
        long finalCap = mem.Integer(FinalCapBase + stat);
        if (finalCap <= 0)
        {
            mem.SetInteger(bonusAddr, value);
            return;
        }

        long oldBonus = mem.Integer(bonusAddr);
        mem.SetInteger(bonusAddr, value);
        long storedBonus = mem.Integer(bonusAddr);

        int effAddr = EffectiveStatBase + charId * StatsPerChar + stat;
        int preEquipAddr = PreEquipStatBase + charId * StatsPerChar + stat;
        long oldEff = mem.Integer(effAddr);
        long oldPreEquip = mem.Integer(preEquipAddr);
        long equipDelta = oldEff - oldPreEquip;

        long unclampedPreEquip = mem.Integer(BaseLevelBase + charId) > 0
            ? storedBonus + ComputeNaturalStatWithoutBonus(mem, charId, stat, mem.Integer(CharLevelBase + charId))
            : oldPreEquip + (storedBonus - oldBonus);

        int preCapAddr = PreEquipCapBase + stat;
        long curPreCap = mem.Integer(preCapAddr);
        long effectivePreCap = finalCap;
        if (curPreCap > 0)
        {
            if (unclampedPreEquip > curPreCap)
            {
                effectivePreCap = Math.Min(unclampedPreEquip, finalCap);
                mem.SetInteger(preCapAddr, effectivePreCap);
            }
            else
            {
                effectivePreCap = Math.Min(curPreCap, finalCap);
            }
        }

        long newPreEquip = Math.Clamp(unclampedPreEquip, 0L, effectivePreCap);
        long newEff = Math.Clamp(newPreEquip + equipDelta, 0L, finalCap);

        mem.SetInteger(preEquipAddr, newPreEquip);
        mem.SetInteger(effAddr, newEff);
        SyncDerivedStat(mem, charId, stat, oldEff, newEff);
    }

    private static void WriteCharLevel(ScriptMemory mem, int charId, long value)
    {
        int levelAddr = CharLevelBase + charId;
        long oldLv = mem.Integer(levelAddr);
        mem.SetInteger(levelAddr, value);
        long storedLv = mem.Integer(levelAddr);

        for (int u = 0; u < BattleSlotCount; u++)
        {
            if (mem.Integer(BattleFactionBase + u) == PlayerFaction &&
                mem.Integer(BattleCharIdBase + u) == charId)
            {
                mem.SetInteger(BattleLevelBase + u, storedLv);
            }
        }

        long baseLv = mem.Integer(BaseLevelBase + charId);
        if (baseLv <= 0 || (oldLv <= 0 && !HasAnyInitializedStat(mem, charId)))
        {
            return;
        }

        for (int stat = 0; stat < StatsPerChar; stat++)
        {
            long finalCap = mem.Integer(FinalCapBase + stat);
            if (finalCap <= 0)
            {
                continue;
            }

            int effAddr = EffectiveStatBase + charId * StatsPerChar + stat;
            int preEquipAddr = PreEquipStatBase + charId * StatsPerChar + stat;
            int bonusAddr = PermanentBonusBase + charId * StatsPerChar + stat;

            long oldEff = mem.Integer(effAddr);
            long oldPreEquip = mem.Integer(preEquipAddr);
            long equipDelta = oldEff - oldPreEquip;
            long bonus = mem.Integer(bonusAddr);

            long natural = ComputeNaturalStatWithoutBonus(mem, charId, stat, storedLv);
            long unclampedPreEquip = bonus + natural;

            long preCap = mem.Integer(PreEquipCapBase + stat);
            long effectivePreCap = preCap > 0 ? Math.Min(preCap, finalCap) : finalCap;
            long newPreEquip = Math.Clamp(unclampedPreEquip, 0L, effectivePreCap);
            long newEff = Math.Clamp(newPreEquip + equipDelta, 0L, finalCap);

            mem.SetInteger(preEquipAddr, newPreEquip);
            mem.SetInteger(effAddr, newEff);
            SyncDerivedStat(mem, charId, stat, oldEff, newEff);
        }
    }

    private static void WriteCharExp(ScriptMemory mem, int charId, long value)
    {
        mem.SetInteger(CharExpBase + charId, value);

        for (int u = 0; u < BattleSlotCount; u++)
        {
            if (mem.Integer(BattleFactionBase + u) == PlayerFaction &&
                mem.Integer(BattleCharIdBase + u) == charId)
            {
                mem.SetInteger(BattleExpBase + u, value);
            }
        }
    }

    private static bool HasAnyInitializedStat(ScriptMemory mem, int charId)
    {
        int effRow = EffectiveStatBase + charId * StatsPerChar;
        int preRow = PreEquipStatBase + charId * StatsPerChar;
        for (int stat = 0; stat < StatsPerChar; stat++)
        {
            if (mem.Integer(effRow + stat) != 0 || mem.Integer(preRow + stat) != 0)
            {
                return true;
            }
        }

        return false;
    }

    private static long ComputeNaturalStatWithoutBonus(ScriptMemory mem, int charId, int stat, long level)
    {
        long baseStat = mem.Integer(BaseStatBase + charId * StatsPerChar + stat);
        long baseLv = mem.Integer(BaseLevelBase + charId);
        long effectiveLv = level > 0 ? level : baseLv;

        long growth = 0;
        if (effectiveLv > baseLv)
        {
            long growthRate = mem.Integer(GrowthStatBase + charId * StatsPerChar + stat);
            growth = (effectiveLv - baseLv) * growthRate / 100L;
        }

        long titleBonus = 0;
        int titleFlagRow = CharTitleFlagBase + charId * TitleSlotsPerChar;
        int titleStatRow = TitleStatBonusBase + charId * TitleStatStride;
        for (int t = 1; t < TitleSlotsPerChar; t++)
        {
            if (mem.Integer(titleFlagRow + t) != 0)
            {
                titleBonus += mem.Integer(titleStatRow + t * StatsPerChar + stat);
            }
        }

        return baseStat + growth + titleBonus;
    }

    private static void SyncDerivedStat(ScriptMemory mem, int charId, int stat, long oldEff, long newEff)
    {
        long effDelta = newEff - oldEff;

        if (stat == 0 && effDelta != 0 &&
            (mem.Integer(CharFlagsBase + charId) & PartyActiveMask) == PartyActiveValue)
        {
            long curPartyMax = mem.Integer(PartyMaxHpAddr);
            if (curPartyMax > 0)
            {
                long newPartyMax = Math.Max(0L, curPartyMax + effDelta);
                mem.SetInteger(PartyMaxHpAddr, newPartyMax);

                long curPartyHp = mem.Integer(PartyCurHpAddr);
                if (curPartyHp > 0)
                {
                    long newPartyHp = effDelta > 0
                        ? Math.Min(newPartyMax, curPartyHp + effDelta)
                        : Math.Min(curPartyHp, newPartyMax);
                    mem.SetInteger(PartyCurHpAddr, newPartyHp);
                }
            }
        }

        for (int u = 0; u < BattleSlotCount; u++)
        {
            if (mem.Integer(BattleFactionBase + u) != PlayerFaction ||
                mem.Integer(BattleCharIdBase + u) != charId)
            {
                continue;
            }

            mem.SetInteger(BattleStatBase + u * StatsPerChar + stat, newEff);
            if (stat == 0)
            {
                mem.SetInteger(BattleMaxHpBase + u, newEff);
                long bCurHp = mem.Integer(BattleCurHpBase + u);
                if (bCurHp > 0)
                {
                    long newBCurHp = effDelta > 0
                        ? Math.Min(newEff, bCurHp + effDelta)
                        : Math.Min(bCurHp, newEff);
                    mem.SetInteger(BattleCurHpBase + u, newBCurHp);
                }
            }
        }
    }
}
