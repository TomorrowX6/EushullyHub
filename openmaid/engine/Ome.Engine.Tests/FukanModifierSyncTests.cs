using Ome.Engine.Natives;

namespace Ome.Engine.Tests;

public sealed class FukanModifierSyncTests
{
    private const int JedalCharId = 1;
    private static readonly long[] JedalBaseStats = [96, 11, 4, 0, 3, 110, 10];
    private static readonly long[] JedalGrowthRates = [400, 55, 36, 0, 26, 10, 10];

    private static ScriptMemory CreateInitializedFukanMemory(
        long[]? equipBonuses = null,
        long partyMaxHp = 0,
        long partyCurHp = 0,
        bool jedalInParty = true,
        int battleSlot = -1,
        long battleCurHp = 0)
    {
        var mem = new ScriptMemory();
        for (int stat = 0; stat < FukanModifierSync.StatsPerChar; stat++)
        {
            mem.SeedInteger(FukanModifierSync.PreEquipCapBase + stat, 500);
            mem.SeedInteger(FukanModifierSync.FinalCapBase + stat, 999);
            mem.SeedInteger(FukanModifierSync.BaseStatBase + JedalCharId * FukanModifierSync.StatsPerChar + stat, JedalBaseStats[stat]);
            mem.SeedInteger(FukanModifierSync.GrowthStatBase + JedalCharId * FukanModifierSync.StatsPerChar + stat, JedalGrowthRates[stat]);

            long preEquip = JedalBaseStats[stat];
            long equip = equipBonuses != null ? equipBonuses[stat] : 0;
            long eff = preEquip + equip;
            mem.SeedInteger(FukanModifierSync.PreEquipStatBase + JedalCharId * FukanModifierSync.StatsPerChar + stat, preEquip);
            mem.SeedInteger(FukanModifierSync.EffectiveStatBase + JedalCharId * FukanModifierSync.StatsPerChar + stat, eff);
        }

        mem.SeedInteger(FukanModifierSync.BaseLevelBase + JedalCharId, 1);
        mem.SeedInteger(FukanModifierSync.CharLevelBase + JedalCharId, 1);
        if (jedalInParty)
        {
            mem.SeedInteger(FukanModifierSync.CharFlagsBase + JedalCharId, FukanModifierSync.PartyActiveValue);
        }

        if (partyMaxHp > 0)
        {
            mem.SeedInteger(FukanModifierSync.PartyMaxHpAddr, partyMaxHp);
            mem.SeedInteger(FukanModifierSync.PartyCurHpAddr, partyCurHp);
        }

        if (battleSlot >= 0)
        {
            mem.SeedInteger(FukanModifierSync.BattleFactionBase + battleSlot, FukanModifierSync.PlayerFaction);
            mem.SeedInteger(FukanModifierSync.BattleCharIdBase + battleSlot, JedalCharId);
            mem.SeedInteger(FukanModifierSync.BattleLevelBase + battleSlot, 1);
            mem.SeedInteger(FukanModifierSync.BattleExpBase + battleSlot, 0);
            for (int stat = 0; stat < FukanModifierSync.StatsPerChar; stat++)
            {
                long eff = mem.Integer(FukanModifierSync.EffectiveStatBase + JedalCharId * FukanModifierSync.StatsPerChar + stat);
                mem.SeedInteger(FukanModifierSync.BattleStatBase + battleSlot * FukanModifierSync.StatsPerChar + stat, eff);
            }

            long maxHp = mem.Integer(FukanModifierSync.EffectiveStatBase + JedalCharId * FukanModifierSync.StatsPerChar);
            mem.SeedInteger(FukanModifierSync.BattleMaxHpBase + battleSlot, maxHp);
            mem.SeedInteger(FukanModifierSync.BattleCurHpBase + battleSlot, battleCurHp);
        }

        return mem;
    }

    private static long SimulateCalcReviseStat(ScriptMemory mem, int charId, int stat, long equipBonus)
    {
        long bonus = mem.Integer(FukanModifierSync.PermanentBonusBase + charId * FukanModifierSync.StatsPerChar + stat);
        long baseStat = mem.Integer(FukanModifierSync.BaseStatBase + charId * FukanModifierSync.StatsPerChar + stat);
        long baseLv = mem.Integer(FukanModifierSync.BaseLevelBase + charId);
        long curLv = mem.Integer(FukanModifierSync.CharLevelBase + charId);
        long lv = curLv > 0 ? curLv : baseLv;
        long growth = lv > baseLv
            ? (lv - baseLv) * mem.Integer(FukanModifierSync.GrowthStatBase + charId * FukanModifierSync.StatsPerChar + stat) / 100L
            : 0;
        long preEquip = bonus + baseStat + growth;
        long preCap = mem.Integer(FukanModifierSync.PreEquipCapBase + stat);
        if (preEquip > preCap) preEquip = preCap;
        long finalStat = preEquip + equipBonus;
        long finalCap = mem.Integer(FukanModifierSync.FinalCapBase + stat);
        return Math.Clamp(finalStat, 0L, finalCap);
    }

    [Fact]
    public void EffectiveStatWrite_UpdatesEffectivePreEquipBonusCapPartyAndBattleUnits()
    {
        long[] equip = [50, 0, 0, 0, 0, 0, 0];
        var mem = CreateInitializedFukanMemory(
            equipBonuses: equip,
            partyMaxHp: 300,
            partyCurHp: 250,
            jedalInParty: true,
            battleSlot: 2,
            battleCurHp: 120);

        // Enemy unit sharing charId=1 must never be mutated.
        mem.SeedInteger(FukanModifierSync.BattleFactionBase + 3, 2);
        mem.SeedInteger(FukanModifierSync.BattleCharIdBase + 3, JedalCharId);
        mem.SeedInteger(FukanModifierSync.BattleMaxHpBase + 3, 400);
        mem.SeedInteger(FukanModifierSync.BattleCurHpBase + 3, 400);
        mem.SeedInteger(FukanModifierSync.BattleStatBase + 3 * FukanModifierSync.StatsPerChar, 400);

        // Set Jedal HP (0xBD38D) to 999 (delta = 999 - 146 = +853).
        FukanModifierSync.WriteGlobalInt(mem, 0x0BD38D, 999);

        Assert.Equal(999, mem.Integer(0x0BD38D));
        Assert.Equal(949, mem.Integer(FukanModifierSync.PreEquipStatBase + JedalCharId * 7));
        Assert.Equal(853, mem.Integer(0x11E460));
        Assert.Equal(949, mem.Integer(FukanModifierSync.PreEquipCapBase));
        Assert.Equal(500, mem.Integer(FukanModifierSync.PreEquipCapBase + 1));

        // Party HP & player battle unit synced.
        Assert.Equal(1153, mem.Integer(FukanModifierSync.PartyMaxHpAddr));
        Assert.Equal(1103, mem.Integer(FukanModifierSync.PartyCurHpAddr));
        Assert.Equal(999, mem.Integer(FukanModifierSync.BattleStatBase + 2 * 7));
        Assert.Equal(999, mem.Integer(FukanModifierSync.BattleMaxHpBase + 2));
        Assert.Equal(973, mem.Integer(FukanModifierSync.BattleCurHpBase + 2));

        // Enemy untouched.
        Assert.Equal(400, mem.Integer(FukanModifierSync.BattleMaxHpBase + 3));
        Assert.Equal(400, mem.Integer(FukanModifierSync.BattleCurHpBase + 3));
        Assert.Equal(400, mem.Integer(FukanModifierSync.BattleStatBase + 3 * 7));

        // Subsequent CALCREVISE.BIN pass preserves 999 exactly.
        Assert.Equal(999, SimulateCalcReviseStat(mem, JedalCharId, 0, equip[0]));

        // Set Jedal Phys ATK (0xBD38E) to 500; Party HP stays unchanged.
        FukanModifierSync.WriteGlobalInt(mem, 0x0BD38E, 500);
        Assert.Equal(500, mem.Integer(0x0BD38E));
        Assert.Equal(500, mem.Integer(FukanModifierSync.PreEquipStatBase + JedalCharId * 7 + 1));
        Assert.Equal(489, mem.Integer(0x11E461));
        Assert.Equal(500, mem.Integer(FukanModifierSync.PreEquipCapBase + 1));
        Assert.Equal(500, mem.Integer(FukanModifierSync.BattleStatBase + 2 * 7 + 1));
        Assert.Equal(1153, mem.Integer(FukanModifierSync.PartyMaxHpAddr));

        // Out-of-bounds custom values are clamped to [0, finalCap].
        FukanModifierSync.WriteGlobalInt(mem, 0x0BD38D, 9999);
        Assert.Equal(999, mem.Integer(0x0BD38D));

        FukanModifierSync.WriteGlobalInt(mem, 0x0BD38D, -50);
        Assert.Equal(0, mem.Integer(0x0BD38D));
        Assert.Equal(0, mem.Integer(FukanModifierSync.BattleMaxHpBase + 2));
        Assert.Equal(0, mem.Integer(FukanModifierSync.BattleCurHpBase + 2));
    }

    [Fact]
    public void EffectiveStatWrite_DoesNotReviveZeroHpBattleUnitOrParty()
    {
        var mem = CreateInitializedFukanMemory(
            partyMaxHp: 96,
            partyCurHp: 0,
            jedalInParty: true,
            battleSlot: 0,
            battleCurHp: 0);

        FukanModifierSync.WriteGlobalInt(mem, 0x0BD38D, 999);

        Assert.Equal(999, mem.Integer(FukanModifierSync.PartyMaxHpAddr));
        Assert.Equal(0, mem.Integer(FukanModifierSync.PartyCurHpAddr));
        Assert.Equal(999, mem.Integer(FukanModifierSync.BattleMaxHpBase));
        Assert.Equal(0, mem.Integer(FukanModifierSync.BattleCurHpBase));
    }

    [Fact]
    public void EffectiveStatWrite_LoweringHpClampsOnlyWhenCurrentExceedsNewMax()
    {
        var mem = CreateInitializedFukanMemory(
            partyMaxHp: 96,
            partyCurHp: 96,
            jedalInParty: true,
            battleSlot: 1,
            battleCurHp: 96);

        FukanModifierSync.WriteGlobalInt(mem, 0x0BD38D, 999);
        mem.SeedInteger(FukanModifierSync.PartyCurHpAddr, 100);
        mem.SeedInteger(FukanModifierSync.BattleCurHpBase + 1, 100);

        // Lowering Max HP to 300 keeps damaged Cur HP at 100.
        FukanModifierSync.WriteGlobalInt(mem, 0x0BD38D, 300);
        Assert.Equal(300, mem.Integer(FukanModifierSync.PartyMaxHpAddr));
        Assert.Equal(100, mem.Integer(FukanModifierSync.PartyCurHpAddr));
        Assert.Equal(300, mem.Integer(FukanModifierSync.BattleMaxHpBase + 1));
        Assert.Equal(100, mem.Integer(FukanModifierSync.BattleCurHpBase + 1));

        // Lowering Max HP below Cur HP clamps Cur HP to 80.
        FukanModifierSync.WriteGlobalInt(mem, 0x0BD38D, 80);
        Assert.Equal(80, mem.Integer(FukanModifierSync.PartyMaxHpAddr));
        Assert.Equal(80, mem.Integer(FukanModifierSync.PartyCurHpAddr));
        Assert.Equal(80, mem.Integer(FukanModifierSync.BattleMaxHpBase + 1));
        Assert.Equal(80, mem.Integer(FukanModifierSync.BattleCurHpBase + 1));
    }

    [Fact]
    public void EffectiveStatWrite_AvoidsBonusDriftAfterReloadCapClamp()
    {
        long[] equip = [50, 0, 0, 0, 0, 0, 0];
        var mem = CreateInitializedFukanMemory(equipBonuses: equip);

        // Simulate reload where saved bonus=853 was clamped by CALCREVISE to preEquip=500, eff=550.
        mem.SeedInteger(0x11E460, 853);
        mem.SeedInteger(FukanModifierSync.PreEquipStatBase + JedalCharId * 7, 500);
        mem.SeedInteger(0x0BD38D, 550);

        FukanModifierSync.WriteGlobalInt(mem, 0x0BD38D, 300);

        Assert.Equal(300, mem.Integer(0x0BD38D));
        Assert.Equal(250, mem.Integer(FukanModifierSync.PreEquipStatBase + JedalCharId * 7));
        Assert.Equal(154, mem.Integer(0x11E460));
        Assert.Equal(300, SimulateCalcReviseStat(mem, JedalCharId, 0, equip[0]));
    }

    [Fact]
    public void PermanentBonusWrite_SyncsEffectivePreEquipCapPartyAndBattleUnits()
    {
        long[] equip = [50, 0, 0, 0, 0, 0, 0];
        var mem = CreateInitializedFukanMemory(
            equipBonuses: equip,
            partyMaxHp: 146,
            partyCurHp: 146,
            jedalInParty: true,
            battleSlot: 0,
            battleCurHp: 146);

        // Legacy bonus address 0x11E460 = 200 -> preEquip=296, eff=346.
        FukanModifierSync.WriteGlobalInt(mem, 0x11E460, 200);
        Assert.Equal(200, mem.Integer(0x11E460));
        Assert.Equal(296, mem.Integer(FukanModifierSync.PreEquipStatBase + JedalCharId * 7));
        Assert.Equal(346, mem.Integer(0x0BD38D));
        Assert.Equal(346, mem.Integer(FukanModifierSync.PartyMaxHpAddr));
        Assert.Equal(346, mem.Integer(FukanModifierSync.PartyCurHpAddr));
        Assert.Equal(346, mem.Integer(FukanModifierSync.BattleMaxHpBase));
        Assert.Equal(346, mem.Integer(FukanModifierSync.BattleCurHpBase));

        // Large bonus 800 raises preCap from 500 to 896 and updates eff to 946.
        FukanModifierSync.WriteGlobalInt(mem, 0x11E460, 800);
        Assert.Equal(800, mem.Integer(0x11E460));
        Assert.Equal(896, mem.Integer(FukanModifierSync.PreEquipCapBase));
        Assert.Equal(896, mem.Integer(FukanModifierSync.PreEquipStatBase + JedalCharId * 7));
        Assert.Equal(946, mem.Integer(0x0BD38D));
        Assert.Equal(946, SimulateCalcReviseStat(mem, JedalCharId, 0, equip[0]));
    }

    [Fact]
    public void LevelWrite_RecomputesStatsPreservingEquipmentTitlesAndSyncsBattleLevel()
    {
        long[] equip = [50, 10, 0, 15, 0, 0, 0];
        var mem = CreateInitializedFukanMemory(
            equipBonuses: equip,
            partyMaxHp: 151,
            partyCurHp: 151,
            jedalInParty: true,
            battleSlot: 4,
            battleCurHp: 151);

        // Activate title slot 1 granting +5 HP (mirroring CALCREVISE.BIN:107-112).
        mem.SeedInteger(FukanModifierSync.CharTitleFlagBase + JedalCharId * FukanModifierSync.TitleSlotsPerChar + 1, 1);
        mem.SeedInteger(FukanModifierSync.TitleStatBonusBase + JedalCharId * FukanModifierSync.TitleStatStride + 1 * 7, 5);
        mem.SeedInteger(FukanModifierSync.PreEquipStatBase + JedalCharId * 7, 101);
        mem.SeedInteger(0x0BD38D, 151);
        mem.SeedInteger(FukanModifierSync.BattleMaxHpBase + 4, 151);
        mem.SeedInteger(FukanModifierSync.BattleStatBase + 4 * 7, 151);

        // Raise Jedal Level 1 -> 50.
        FukanModifierSync.WriteGlobalInt(mem, 0x11DEE2, 50);

        Assert.Equal(50, mem.Integer(0x11DEE2));
        Assert.Equal(50, mem.Integer(FukanModifierSync.BattleLevelBase + 4));
        // HP: 96 + (49*400/100=196) + 5 title = 297 preEquip, +50 equip = 347 eff.
        Assert.Equal(297, mem.Integer(FukanModifierSync.PreEquipStatBase + JedalCharId * 7));
        Assert.Equal(347, mem.Integer(0x0BD38D));
        // Phys ATK: 11 + (49*55/100=26) = 37 preEquip, +10 equip = 47 eff.
        Assert.Equal(47, mem.Integer(0x0BD38E));
        // Phys DEF: 4 + (49*36/100=17) = 21.
        Assert.Equal(21, mem.Integer(0x0BD38F));
        // Mag ATK: 0 + 0 + 15 equip = 15.
        Assert.Equal(15, mem.Integer(0x0BD390));
        // Party & battle synced.
        Assert.Equal(347, mem.Integer(FukanModifierSync.PartyMaxHpAddr));
        Assert.Equal(347, mem.Integer(FukanModifierSync.PartyCurHpAddr));
        Assert.Equal(347, mem.Integer(FukanModifierSync.BattleMaxHpBase + 4));
        Assert.Equal(347, mem.Integer(FukanModifierSync.BattleCurHpBase + 4));
        Assert.Equal(47, mem.Integer(FukanModifierSync.BattleStatBase + 4 * 7 + 1));

        // Lower Jedal Level 50 -> 30.
        FukanModifierSync.WriteGlobalInt(mem, 0x11DEE2, 30);
        Assert.Equal(30, mem.Integer(0x11DEE2));
        Assert.Equal(30, mem.Integer(FukanModifierSync.BattleLevelBase + 4));
        // HP: 96 + (29*400/100=116) + 5 = 217 preEquip, +50 equip = 267 eff.
        Assert.Equal(267, mem.Integer(0x0BD38D));
        Assert.Equal(267, mem.Integer(FukanModifierSync.BattleMaxHpBase + 4));
        Assert.Equal(267, mem.Integer(FukanModifierSync.BattleCurHpBase + 4));
    }

    [Fact]
    public void ExpWrite_SyncsActivePlayerBattleUnitsOnly()
    {
        var mem = CreateInitializedFukanMemory(battleSlot: 1, battleCurHp: 96);
        mem.SeedInteger(FukanModifierSync.BattleFactionBase + 2, 2);
        mem.SeedInteger(FukanModifierSync.BattleCharIdBase + 2, JedalCharId);
        mem.SeedInteger(FukanModifierSync.BattleExpBase + 2, 77);

        FukanModifierSync.WriteGlobalInt(mem, 0x11DF46, 123456);

        Assert.Equal(123456, mem.Integer(0x11DF46));
        Assert.Equal(123456, mem.Integer(FukanModifierSync.BattleExpBase + 1));
        Assert.Equal(77, mem.Integer(FukanModifierSync.BattleExpBase + 2));
    }

    [Fact]
    public void NonCharacterGlobalsPreInitAndBoundaryIndices_BehaveSafely()
    {
        var mem = new ScriptMemory();

        // Pre-INIT2 (caps == 0): direct writes without fabricating party/cap/stat state.
        FukanModifierSync.WriteGlobalInt(mem, 0x0E5049, 9999999);
        FukanModifierSync.WriteGlobalInt(mem, 0x0E5C0A, 9999);
        FukanModifierSync.WriteGlobalInt(mem, 0x0BD38D, 500);
        FukanModifierSync.WriteGlobalInt(mem, 0x11E460, 200);
        FukanModifierSync.WriteGlobalInt(mem, 0x11DEE2, 50);

        Assert.Equal(9999999, mem.Integer(0x0E5049));
        Assert.Equal(9999, mem.Integer(0x0E5C0A));
        Assert.Equal(500, mem.Integer(0x0BD38D));
        Assert.Equal(200, mem.Integer(0x11E460));
        Assert.Equal(50, mem.Integer(0x11DEE2));
        Assert.Equal(0, mem.Integer(FukanModifierSync.PartyMaxHpAddr));
        Assert.Equal(0, mem.Integer(FukanModifierSync.PreEquipCapBase));

        // Boundary indices charId=0 and charId=100 are outside [1..99] and write directly.
        var initMem = CreateInitializedFukanMemory();
        FukanModifierSync.WriteGlobalInt(initMem, FukanModifierSync.EffectiveStatBase, 123);
        FukanModifierSync.WriteGlobalInt(initMem, FukanModifierSync.EffectiveStatBase + 100 * 7, 456);
        FukanModifierSync.WriteGlobalInt(initMem, FukanModifierSync.CharLevelBase, 7);
        FukanModifierSync.WriteGlobalInt(initMem, FukanModifierSync.CharLevelBase + 100, 8);

        Assert.Equal(123, initMem.Integer(FukanModifierSync.EffectiveStatBase));
        Assert.Equal(456, initMem.Integer(FukanModifierSync.EffectiveStatBase + 100 * 7));
        Assert.Equal(7, initMem.Integer(FukanModifierSync.CharLevelBase));
        Assert.Equal(8, initMem.Integer(FukanModifierSync.CharLevelBase + 100));
        Assert.Equal(96, initMem.Integer(0x0BD38D));
    }
}
