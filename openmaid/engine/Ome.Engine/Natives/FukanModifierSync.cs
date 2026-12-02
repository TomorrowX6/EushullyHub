namespace Ome.Engine.Natives;

/// <summary>
/// Synchronizes live floating-modifier integer writes for 封緘のグラセスタ (<c>fukan</c>, SYS4472).
/// </summary>
/// <remarks>
/// <para>
/// In <c>fukan</c>, <c>DRAWSTATUS.BIN</c> and <c>SETCHPARAM.BIN</c> read computed effective character stats from
/// <c>G[0x0BD386 + charId * 7 + stat]</c>, while <c>CALCREVISE.BIN</c> recomputes that table from base stats
/// (<c>0x7CB55F</c>), level growth (<c>0x7CA5BF</c>, <c>0x7CD0B7</c>), title bonuses (<c>0x11E00D</c>, <c>0x7E18D8</c>),
/// signed permanent stat bonuses (<c>0x11E459</c>), and equipment (<c>CALCARM.BIN</c>), clamping pre-equipment totals
/// above <c>G[0x8DC258 + stat]</c> (default 500) and final stats to <c>[0, G[0x8DC25F + stat]]</c> (default 999).
/// </para>
/// <para>
/// Writing only the permanent bonus cell (<c>0x11E459</c>) has no visible or combat effect until <c>CALCREVISE.BIN</c>
/// runs, whereas writing only the effective cell (<c>0x0BD386</c>) would be overwritten on the next equip change or
/// level-up and would leave Party HP (<c>0x0E504D</c>/<c>0x0E504E</c>) and active battle unit snapshots
/// (<c>0x6B643B..</c>) stale. This helper keeps all synchronized views consistent on every modifier write and restores
/// raised pre-equipment caps from saved <c>G[0x16C9E0]</c> values when a numbered save finishes loading.
/// </para>
/// </remarks>
public static class FukanModifierSync
{
    public const string SaveGameId = "封緘のグラセスタ";

    public const int StatsPerChar = 7;
    public const int MaxCharId = 99;
    public const int TitleSlotsPerChar = 10;
    public const int TitleStatStride = 70;
    public const int EquipSlotsPerChar = 3;
    public const int EquipInstSlotsPerChar = 60;
    public const int EquipRankStride = 9;
    public const long EquipInstEquippedFlag = 0x4;
    public const int MaxEquipItemId = 0x10000;
    public const int MaxEquipInstId = 0x10000;
    public const int BattleSlotCount = 50;
    public const long PlayerFaction = 1;
    public const long PartyActiveMask = 0x30001;
    public const long PartyActiveValue = 0x10001;

    // Saved character / party / equipment globals (< 1,594,277 = 0x1853A5).
    public const int EffectiveStatBase = 0x0BD386;
    public const int ResolvedEquipItemBase = 0x0D5D46;
    public const int PartyCurHpAddr = 0x0E504D;
    public const int PartyMaxHpAddr = 0x0E504E;
    public const int EquipInstItemBase = 0x0E63DD;
    public const int EquipInstFlagsBase = 0x0E8AED;
    public const int EquipInstBonusBase = 0x0F001D;
    public const int EquipInstRankBase = 0x10118D;
    public const int CharFlagsBase = 0x11DE7D;
    public const int CharLevelBase = 0x11DEE1;
    public const int CharExpBase = 0x11DF45;
    public const int CharTitleFlagBase = 0x11E00D;
    public const int PermanentBonusBase = 0x11E459;
    public const int EquippedItemBase = 0x136DB5;
    public const int PreEquipStatBase = 0x16C9E0;

    // Runtime character-owned equipment instance list (rebuilt outside the saved prefix).
    public const int EquipInstListBase = 0x1CB27B;

    // Active battle unit tables (0x32 = 50 slots, BTLMAIN.BIN / SETCHPARAM.BIN / DRAWUNITSTATUS.BIN).
    public const int BattleFactionBase = 0x6B643B;
    public const int BattleLevelBase = 0x6B646D;
    public const int BattleExpBase = 0x6B649F;
    public const int BattleCharIdBase = 0x6B64D1;
    public const int BattleCurHpBase = 0x6B6503;
    public const int BattleMaxHpBase = 0x6B6535;
    public const int BattleStatBase = 0x6B65CB;

    // Static EBINIT / ITEMINIT / INIT2 tables.
    public const int BaseLevelBase = 0x7CA5BF;
    public const int BaseStatBase = 0x7CB55F;
    public const int GrowthStatBase = 0x7CD0B7;
    public const int TitleStatBonusBase = 0x7E18D8;
    public const int EquipBaseStatBase = 0x876F7D;
    public const int EquipRankCapBase = 0x8859DD;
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

        if (addr == PartyMaxHpAddr)
        {
            WritePartyMaxHp(mem, value);
            return;
        }

        if (addr == PartyCurHpAddr)
        {
            WritePartyCurHp(mem, value);
            return;
        }

        mem.SetInteger(addr, value);
    }

    private static void WritePartyMaxHp(ScriptMemory mem, long value)
    {
        long clampedMax = Math.Max(0L, value);
        mem.SetInteger(PartyMaxHpAddr, clampedMax);

        long curHp = mem.Integer(PartyCurHpAddr);
        if (curHp > clampedMax)
        {
            mem.SetInteger(PartyCurHpAddr, clampedMax);
        }
        else if (curHp < 0)
        {
            mem.SetInteger(PartyCurHpAddr, 0L);
        }
    }

    private static void WritePartyCurHp(ScriptMemory mem, long value)
    {
        long clampedCur = Math.Max(0L, value);
        long maxHp = mem.Integer(PartyMaxHpAddr);
        if (maxHp > 0 || mem.Integers.ContainsKey(PartyMaxHpAddr))
        {
            clampedCur = Math.Min(clampedCur, Math.Max(0L, maxHp));
        }

        mem.SetInteger(PartyCurHpAddr, clampedCur);
    }

    /// <summary>
    /// Restores raised pre-equipment stat caps (<c>G[0x8DC258 + stat]</c>) from saved pre-equipment totals
    /// (<c>G[0x16C9E0]</c>) after a numbered save load finishes re-running <c>INIT2.BIN</c>.
    /// </summary>
    public static void RestoreCapsFromSavedStats(ScriptMemory mem)
    {
        ArgumentNullException.ThrowIfNull(mem);

        for (int stat = 0; stat < StatsPerChar; stat++)
        {
            long finalCap = mem.Integer(FinalCapBase + stat);
            long curPreCap = mem.Integer(PreEquipCapBase + stat);
            if (finalCap <= 0 || curPreCap <= 0)
            {
                continue;
            }

            long maxNeededCap = curPreCap;
            for (int charId = 1; charId <= MaxCharId; charId++)
            {
                long savedPreEquip = mem.Integer(PreEquipStatBase + charId * StatsPerChar + stat);
                if (savedPreEquip <= maxNeededCap)
                {
                    continue;
                }

                long capCeiling = finalCap;
                if (TryComputeEquipmentStatBonus(mem, charId, stat, out long equipBonus) && equipBonus < 0)
                {
                    capCeiling = Math.Min(int.MaxValue, finalCap - equipBonus);
                }

                long needed = Math.Min(savedPreEquip, capCeiling);
                if (needed > maxNeededCap)
                {
                    maxNeededCap = needed;
                }
            }

            if (maxNeededCap > curPreCap)
            {
                mem.SetInteger(PreEquipCapBase + stat, maxNeededCap);
            }
        }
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

        int preEquipAddr = PreEquipStatBase + charId * StatsPerChar + stat;
        int bonusAddr = PermanentBonusBase + charId * StatsPerChar + stat;
        long oldPreEquip = mem.Integer(preEquipAddr);
        long oldBonus = mem.Integer(bonusAddr);

        long equipBonus = GetEquipmentStatBonus(mem, charId, stat, oldEff, oldPreEquip);
        long newPreEquip = Math.Clamp(targetEff - equipBonus, int.MinValue, int.MaxValue);
        long newBonus = mem.Integer(BaseLevelBase + charId) > 0
            ? Math.Clamp(
                newPreEquip - ComputeNaturalStatWithoutBonus(mem, charId, stat, mem.Integer(CharLevelBase + charId)),
                int.MinValue,
                int.MaxValue)
            : Math.Clamp(oldBonus + (newPreEquip - oldPreEquip), int.MinValue, int.MaxValue);

        mem.SetInteger(effAddr, targetEff);
        mem.SetInteger(preEquipAddr, newPreEquip);
        mem.SetInteger(bonusAddr, newBonus);

        int preCapAddr = PreEquipCapBase + stat;
        long curPreCap = mem.Integer(preCapAddr);
        if (curPreCap > 0 && newPreEquip > curPreCap)
        {
            long capCeiling = equipBonus < 0 ? Math.Min(int.MaxValue, finalCap - equipBonus) : finalCap;
            mem.SetInteger(preCapAddr, Math.Min(newPreEquip, capCeiling));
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
        long equipBonus = GetEquipmentStatBonus(mem, charId, stat, oldEff, oldPreEquip);

        long unclampedPreEquip = mem.Integer(BaseLevelBase + charId) > 0
            ? storedBonus + ComputeNaturalStatWithoutBonus(mem, charId, stat, mem.Integer(CharLevelBase + charId))
            : oldPreEquip + (storedBonus - oldBonus);

        int preCapAddr = PreEquipCapBase + stat;
        long curPreCap = mem.Integer(preCapAddr);
        long capCeiling = equipBonus < 0 ? Math.Min(int.MaxValue, finalCap - equipBonus) : finalCap;
        long effectivePreCap = capCeiling;
        if (curPreCap > 0)
        {
            if (unclampedPreEquip > curPreCap)
            {
                effectivePreCap = Math.Min(unclampedPreEquip, Math.Max(curPreCap, capCeiling));
                mem.SetInteger(preCapAddr, effectivePreCap);
            }
            else
            {
                effectivePreCap = curPreCap;
            }
        }

        long newPreEquip = Math.Clamp(Math.Min(unclampedPreEquip, effectivePreCap), int.MinValue, int.MaxValue);
        long newEff = Math.Clamp(newPreEquip + equipBonus, 0L, finalCap);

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
            long equipBonus = GetEquipmentStatBonus(mem, charId, stat, oldEff, oldPreEquip);
            long bonus = mem.Integer(bonusAddr);

            long natural = ComputeNaturalStatWithoutBonus(mem, charId, stat, storedLv);
            long unclampedPreEquip = bonus + natural;

            long preCap = mem.Integer(PreEquipCapBase + stat);
            long effectivePreCap = preCap > 0 ? preCap : finalCap;
            long newPreEquip = Math.Clamp(Math.Min(unclampedPreEquip, effectivePreCap), int.MinValue, int.MaxValue);
            long newEff = Math.Clamp(newPreEquip + equipBonus, 0L, finalCap);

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

    private static long GetEquipmentStatBonus(ScriptMemory mem, int charId, int stat, long oldEff, long oldPreEquip)
        => TryComputeEquipmentStatBonus(mem, charId, stat, out long equipBonus)
            ? equipBonus
            : oldEff - oldPreEquip;

    /// <summary>
    /// Computes a character's exact unclipped equipment stat contribution mirroring <c>CALCREVISE.BIN</c> and
    /// <c>CALCARM.BIN</c>. Returns <c>false</c> only when neither resolved (<c>0x0D5D46</c>) nor equipped
    /// (<c>0x136DB5</c>) slot tables are populated (e.g. lightweight unit fixtures), allowing callers to fall back
    /// to <c>oldEff - oldPreEquip</c>.
    /// </summary>
    private static bool TryComputeEquipmentStatBonus(ScriptMemory mem, int charId, int stat, out long equipBonus)
    {
        int resolvedRow = ResolvedEquipItemBase + charId * EquipSlotsPerChar;
        int equippedRow = EquippedItemBase + charId * EquipSlotsPerChar;

        int sourceRow = -1;
        for (int s = 0; s < EquipSlotsPerChar; s++)
        {
            if (mem.Integer(resolvedRow + s) > 0)
            {
                sourceRow = resolvedRow;
                break;
            }
        }

        if (sourceRow < 0)
        {
            for (int s = 0; s < EquipSlotsPerChar; s++)
            {
                if (mem.Integer(equippedRow + s) > 0)
                {
                    sourceRow = equippedRow;
                    break;
                }
            }
        }

        if (sourceRow < 0)
        {
            equipBonus = 0;
            return false;
        }

        bool useInstances = mem.Integer(CharLevelBase + charId) > 0;
        int instListRow = EquipInstListBase + charId * EquipInstSlotsPerChar;
        long total = 0;

        for (int s = 0; s < EquipSlotsPerChar; s++)
        {
            long itemIdLong = mem.Integer(sourceRow + s);
            if (itemIdLong <= 0 || itemIdLong >= MaxEquipItemId)
            {
                continue;
            }

            int itemId = (int)itemIdLong;
            total += mem.Integer(EquipBaseStatBase + itemId * StatsPerChar + stat);

            if (!useInstances)
            {
                continue;
            }

            int instId = 0;
            for (int f = 0; f < EquipInstSlotsPerChar; f++)
            {
                long candidate = mem.Integer(instListRow + f);
                if (candidate <= 0 || candidate >= MaxEquipInstId)
                {
                    continue;
                }

                int c = (int)candidate;
                if ((mem.Integer(EquipInstFlagsBase + c) & EquipInstEquippedFlag) == EquipInstEquippedFlag &&
                    mem.Integer(EquipInstItemBase + c) == itemId)
                {
                    instId = c;
                }
            }

            if (instId > 0)
            {
                total += mem.Integer(EquipInstBonusBase + instId * StatsPerChar + stat);
                long rankBonus = mem.Integer(EquipInstRankBase + instId * EquipRankStride + stat) / 100L;
                long rankCap = mem.Integer(EquipRankCapBase + itemId * EquipRankStride + stat);
                if (rankBonus > rankCap)
                {
                    rankBonus = rankCap;
                }

                total += rankBonus;
            }
        }

        equipBonus = total;
        return true;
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
            bool partyMaxInitialized = curPartyMax > 0 ||
                mem.Integers.ContainsKey(PartyMaxHpAddr) ||
                (oldEff == 0 && newEff > 0);
            if (partyMaxInitialized)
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
