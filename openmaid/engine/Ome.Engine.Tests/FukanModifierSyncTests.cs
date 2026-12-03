using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Persistence;
using Ome.Engine.Profiles;
using Ome.Engine.Sys4;
using Ome.Engine.Vm;

namespace Ome.Engine.Tests;

public sealed class FukanModifierSyncTests
{
    private const int JedalCharId = 1;
    private const int TestWeaponItemId = 1000;
    private const int TestArmorItemId = 10;
    private static readonly long[] JedalBaseStats = [96, 11, 4, 0, 3, 110, 10];
    private static readonly long[] JedalGrowthRates = [400, 55, 36, 0, 26, 10, 10];

    private static ScriptMemory CreateInitializedFukanMemory(
        long[]? equipBonuses = null,
        bool populateEquipTables = false,
        long partyMaxHp = 0,
        long partyCurHp = 0,
        bool jedalInParty = true,
        int battleSlot = -1,
        long battleCurHp = 0)
    {
        var mem = new ScriptMemory();
        SeedStaticFukanTables(mem, equipBonuses, populateEquipTables);

        for (int stat = 0; stat < FukanModifierSync.StatsPerChar; stat++)
        {
            long preEquip = JedalBaseStats[stat];
            long equip = equipBonuses != null ? equipBonuses[stat] : 0;
            long eff = Math.Clamp(preEquip + equip, 0L, 999L);
            mem.SeedInteger(FukanModifierSync.PreEquipStatBase + JedalCharId * FukanModifierSync.StatsPerChar + stat, preEquip);
            mem.SeedInteger(FukanModifierSync.EffectiveStatBase + JedalCharId * FukanModifierSync.StatsPerChar + stat, eff);
        }

        mem.SeedInteger(FukanModifierSync.CharLevelBase + JedalCharId, 1);
        if (populateEquipTables)
        {
            mem.SeedInteger(FukanModifierSync.ResolvedEquipItemBase + JedalCharId * FukanModifierSync.EquipSlotsPerChar, TestWeaponItemId);
            mem.SeedInteger(FukanModifierSync.ResolvedEquipItemBase + JedalCharId * FukanModifierSync.EquipSlotsPerChar + 1, TestArmorItemId);
        }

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

    private static void SeedStaticFukanTables(ScriptMemory mem, long[]? equipBonuses = null, bool populateEquipTables = false)
    {
        for (int stat = 0; stat < FukanModifierSync.StatsPerChar; stat++)
        {
            mem.SeedInteger(FukanModifierSync.PreEquipCapBase + stat, 500);
            mem.SeedInteger(FukanModifierSync.FinalCapBase + stat, 999);
            mem.SeedInteger(FukanModifierSync.BaseStatBase + JedalCharId * FukanModifierSync.StatsPerChar + stat, JedalBaseStats[stat]);
            mem.SeedInteger(FukanModifierSync.GrowthStatBase + JedalCharId * FukanModifierSync.StatsPerChar + stat, JedalGrowthRates[stat]);
            if (populateEquipTables && equipBonuses != null)
            {
                mem.SeedInteger(FukanModifierSync.EquipBaseStatBase + TestArmorItemId * FukanModifierSync.StatsPerChar + stat, equipBonuses[stat]);
            }
        }

        mem.SeedInteger(FukanModifierSync.BaseLevelBase + JedalCharId, 1);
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
        mem.SetInteger(FukanModifierSync.PreEquipStatBase + charId * FukanModifierSync.StatsPerChar + stat, preEquip);
        long finalStat = preEquip + equipBonus;
        long finalCap = mem.Integer(FukanModifierSync.FinalCapBase + stat);
        long clamped = Math.Clamp(finalStat, 0L, finalCap);
        mem.SetInteger(FukanModifierSync.EffectiveStatBase + charId * FukanModifierSync.StatsPerChar + stat, clamped);
        return clamped;
    }

    [Fact]
    public void EffectiveStatWrite_UpdatesEffectivePreEquipBonusCapPartyAndBattleUnits()
    {
        long[] equip = [50, 0, 0, 0, 0, 0, 0];
        var mem = CreateInitializedFukanMemory(
            equipBonuses: equip,
            populateEquipTables: true,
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
    public void EffectiveStatWrite_BelowNaturalOrEquipment_RetainsSignedBonusAcrossCalcRevise()
    {
        // Level 99 Jedal with no HP gear has natural HP = 96 + 98 * 4 = 488.
        var mem = CreateInitializedFukanMemory(equipBonuses: [0, 0, 0, 0, 0, 0, 0], populateEquipTables: true);
        FukanModifierSync.WriteGlobalInt(mem, 0x11DEE2, 99);
        Assert.Equal(488, mem.Integer(0x0BD38D));

        // Selecting the 300 HP preset at level 99 stores bonus = -188 and survives CALCREVISE.BIN.
        FukanModifierSync.WriteGlobalInt(mem, 0x0BD38D, 300);
        Assert.Equal(300, mem.Integer(0x0BD38D));
        Assert.Equal(300, mem.Integer(FukanModifierSync.PreEquipStatBase + JedalCharId * 7));
        Assert.Equal(-188, mem.Integer(0x11E460));
        Assert.Equal(300, SimulateCalcReviseStat(mem, JedalCharId, 0, 0));

        // Even setting HP below equipment bonus (20 HP with +50 equip at Lv 1) round-trips cleanly.
        long[] equip = [50, 0, 0, 0, 0, 0, 0];
        var equipMem = CreateInitializedFukanMemory(equipBonuses: equip, populateEquipTables: true);
        FukanModifierSync.WriteGlobalInt(equipMem, 0x0BD38D, 20);
        Assert.Equal(20, equipMem.Integer(0x0BD38D));
        Assert.Equal(-30, equipMem.Integer(FukanModifierSync.PreEquipStatBase + JedalCharId * 7));
        Assert.Equal(-126, equipMem.Integer(0x11E460));
        Assert.Equal(20, SimulateCalcReviseStat(equipMem, JedalCharId, 0, equip[0]));
    }

    [Fact]
    public void SoloPartyMaxHpZeroedByLevelDrop_RecoversOnSubsequentLevelIncreaseWithoutRevivingCurrentHp()
    {
        var mem = CreateInitializedFukanMemory(
            equipBonuses: [0, 0, 0, 0, 0, 0, 0],
            populateEquipTables: true,
            partyMaxHp: 96,
            partyCurHp: 96,
            jedalInParty: true,
            battleSlot: 0,
            battleCurHp: 96);

        // Lv 99 natural HP = 488, then set 300 HP preset -> bonus = -188, PartyMax = 300.
        FukanModifierSync.WriteGlobalInt(mem, 0x11DEE2, 99);
        FukanModifierSync.WriteGlobalInt(mem, 0x0BD38D, 300);
        Assert.Equal(300, mem.Integer(0x0BD38D));
        Assert.Equal(300, mem.Integer(FukanModifierSync.PartyMaxHpAddr));
        Assert.Equal(300, mem.Integer(FukanModifierSync.PartyCurHpAddr));

        // Drop level to 1: natural 96 + bonus (-188) clamps eff HP and solo PartyMax/Cur HP to 0.
        FukanModifierSync.WriteGlobalInt(mem, 0x11DEE2, 1);
        Assert.Equal(0, mem.Integer(0x0BD38D));
        Assert.Equal(0, mem.Integer(FukanModifierSync.PartyMaxHpAddr));
        Assert.Equal(0, mem.Integer(FukanModifierSync.PartyCurHpAddr));
        Assert.Equal(0, mem.Integer(FukanModifierSync.BattleMaxHpBase));
        Assert.Equal(0, mem.Integer(FukanModifierSync.BattleCurHpBase));

        // Raise level back to 99: individual & PartyMax recover to 300 while 0 current HP stays unrevived.
        FukanModifierSync.WriteGlobalInt(mem, 0x11DEE2, 99);
        Assert.Equal(300, mem.Integer(0x0BD38D));
        Assert.Equal(300, mem.Integer(FukanModifierSync.PartyMaxHpAddr));
        Assert.Equal(0, mem.Integer(FukanModifierSync.PartyCurHpAddr));
        Assert.Equal(300, mem.Integer(FukanModifierSync.BattleMaxHpBase));
        Assert.Equal(0, mem.Integer(FukanModifierSync.BattleCurHpBase));
    }

    [Fact]
    public void CappedEquipmentTransition_LevelAndStatEditsUseActualEquipmentBonusFromCalcArmTables()
    {
        // Level 99 Jedal starts unarmed, selects 999 HP preset -> bonus=511, preEquip=999, eff=999, preCap=999.
        var mem = CreateInitializedFukanMemory(equipBonuses: [0, 0, 0, 0, 0, 0, 0], populateEquipTables: true);
        FukanModifierSync.WriteGlobalInt(mem, 0x11DEE2, 99);
        FukanModifierSync.WriteGlobalInt(mem, 0x0BD38D, 999);
        Assert.Equal(511, mem.Integer(0x11E460));
        Assert.Equal(999, mem.Integer(FukanModifierSync.PreEquipCapBase));

        // Equip an armor adding +50 HP (35 base + 10 forged bonus + 5 mastery rank capped at 5) and run CALCREVISE.
        mem.SeedInteger(FukanModifierSync.EquipBaseStatBase + TestArmorItemId * 7, 35);
        mem.SeedInteger(FukanModifierSync.EquipInstListBase + JedalCharId * FukanModifierSync.EquipInstSlotsPerChar, 7);
        mem.SeedInteger(FukanModifierSync.EquipInstFlagsBase + 7, FukanModifierSync.EquipInstEquippedFlag);
        mem.SeedInteger(FukanModifierSync.EquipInstItemBase + 7, TestArmorItemId);
        mem.SeedInteger(FukanModifierSync.EquipInstBonusBase + 7 * 7, 10);
        mem.SeedInteger(FukanModifierSync.EquipInstRankBase + 7 * FukanModifierSync.EquipRankStride, 800);
        mem.SeedInteger(FukanModifierSync.EquipRankCapBase + TestArmorItemId * FukanModifierSync.EquipRankStride, 5);
        Assert.Equal(999, SimulateCalcReviseStat(mem, JedalCharId, 0, 50));
        // Both preEquip and eff are 999 (equipment clipped at cap).
        Assert.Equal(999, mem.Integer(FukanModifierSync.PreEquipStatBase + JedalCharId * 7));
        Assert.Equal(999, mem.Integer(0x0BD38D));

        // Lower level 99 -> 30: natural=212, preEquip=511+212=723, +50 equip = 773 (NOT 723).
        FukanModifierSync.WriteGlobalInt(mem, 0x11DEE2, 30);
        Assert.Equal(723, mem.Integer(FukanModifierSync.PreEquipStatBase + JedalCharId * 7));
        Assert.Equal(773, mem.Integer(0x0BD38D));
        Assert.Equal(773, SimulateCalcReviseStat(mem, JedalCharId, 0, 50));

        // Return to Lv 99 clipped state and select 500 HP preset: must account for the clipped +50 equip.
        FukanModifierSync.WriteGlobalInt(mem, 0x11DEE2, 99);
        Assert.Equal(999, mem.Integer(0x0BD38D));
        FukanModifierSync.WriteGlobalInt(mem, 0x0BD38D, 500);
        Assert.Equal(450, mem.Integer(FukanModifierSync.PreEquipStatBase + JedalCharId * 7));
        Assert.Equal(-38, mem.Integer(0x11E460));
        Assert.Equal(500, SimulateCalcReviseStat(mem, JedalCharId, 0, 50));
    }

    [Fact]
    public void NumberedSaveLoadRoundTrip_RestoresRaisedPreEquipCapWithoutSecondModifierWrite()
    {
        var manifest = GameProfileRegistry.BuiltIn.Find("fukan")!;
        var identity = manifest.Persistence.CreateExpectedNativeIdentity(EngineBuilds.ForProfile(manifest).Rules.Saves);
        var table = OpcodeTableJson.LoadEmbedded("SYS4472");
        string saveDir = Path.Combine(Path.GetTempPath(), "ome-fukan-mod-save-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(saveDir);
        try
        {
            long[] equip = [50, 0, 0, 0, 0, 0, 0];
            var store = new DirectoryNativeDatStore(saveDir, identity);

            // Save script (packedId = 1): marks save boundary and saves slot 1 without overwriting modified caps.
            Ome.Engine.Model.Script saveScript = WithPackedId(ScriptAssembler.Assemble(table, "SYSTEM4.BIN",
            [
                (0x1ad, Array.Empty<Operand>()),
                (0x19e, [new Operand(3, 0x20), new Operand(0, 1)]),
                (0x2, Array.Empty<Operand>()),
            ], []), 1);

            // Restored SYSTEM4.BIN (packedId = 1): prologue resets INIT2 stat caps (500 / 999) before op 0xae,
            // and resumed code after op 0xae snapshots G[0x8DC258] into G[0x21].
            Ome.Engine.Model.Script restoredRoot = WithPackedId(ScriptAssembler.Assemble(table, "SYSTEM4.BIN",
            [
                (0x55, [new Operand(3, FukanModifierSync.PreEquipCapBase), new Operand(0, 500)]),
                (0x55, [new Operand(3, FukanModifierSync.FinalCapBase), new Operand(0, 999)]),
                (0xae, Array.Empty<Operand>()),
                (0x55, [new Operand(3, 0x21), new Operand(3, FukanModifierSync.PreEquipCapBase)]),
                (0x2, Array.Empty<Operand>()),
            ], []), 1);

            // First session: initialize Jedal with +50 HP equip, apply 999 HP preset, then save slot 1.
            var saveVm = new VirtualMachine(
                saveScript, table, new RecordingWaits(),
                saves: new SavesAndSettings(store: store));
            SeedStaticFukanTables(saveVm.Memory, equip, populateEquipTables: true);
            for (int stat = 0; stat < FukanModifierSync.StatsPerChar; stat++)
            {
                saveVm.Memory.SeedInteger(FukanModifierSync.PreEquipStatBase + JedalCharId * 7 + stat, JedalBaseStats[stat]);
                saveVm.Memory.SeedInteger(FukanModifierSync.EffectiveStatBase + JedalCharId * 7 + stat, JedalBaseStats[stat] + equip[stat]);
            }

            saveVm.Memory.SeedInteger(FukanModifierSync.CharLevelBase + JedalCharId, 1);
            saveVm.Memory.SeedInteger(FukanModifierSync.ResolvedEquipItemBase + JedalCharId * 3, TestWeaponItemId);
            saveVm.Memory.SeedInteger(FukanModifierSync.ResolvedEquipItemBase + JedalCharId * 3 + 1, TestArmorItemId);

            FukanModifierSync.WriteGlobalInt(saveVm.Memory, 0x0BD38D, 999);
            Assert.Equal(853, saveVm.Memory.Integer(0x11E460));
            Assert.Equal(949, saveVm.Memory.Integer(FukanModifierSync.PreEquipStatBase + JedalCharId * 7));
            Assert.Equal(949, saveVm.Memory.Integer(FukanModifierSync.PreEquipCapBase));

            saveVm.Run();
            Assert.Equal(0, saveVm.Memory.Integer(0x20));

            // Second session: fresh VM loads slot 1 via op 0x1a1; restoredRoot's prologue resets G[0x8DC258] = 500
            // (as INIT2.BIN does), then op 0xae automatically restores G[0x8DC258] = 949 before resuming.
            Ome.Engine.Model.Script loader = ScriptAssembler.Assemble(table, "LOADER.BIN",
            [
                (0x1a1, [new Operand(9, 0), new Operand(0, 1)]),
                (0x2, Array.Empty<Operand>()),
            ], []);
            var provider = new StaticScriptProvider(restoredRoot, loader);
            var loadVm = new VirtualMachine(
                loader, table, new RecordingWaits(),
                provider: provider,
                saves: new SavesAndSettings(store: store));
            loadVm.Run();

            // Restored prologue reset cap to 500, and op 0xae lifted it back to 949 before the resumed code ran.
            Assert.Equal(949, loadVm.Memory.Integer(0x21));
            Assert.Equal(949, loadVm.Memory.Integer(FukanModifierSync.PreEquipCapBase));

            // Re-seed static EBINIT/ITEMINIT tables (outside saved prefix) and run CALCREVISE.BIN with NO second write.
            for (int stat = 0; stat < FukanModifierSync.StatsPerChar; stat++)
            {
                loadVm.Memory.SeedInteger(FukanModifierSync.BaseStatBase + JedalCharId * 7 + stat, JedalBaseStats[stat]);
                loadVm.Memory.SeedInteger(FukanModifierSync.GrowthStatBase + JedalCharId * 7 + stat, JedalGrowthRates[stat]);
                loadVm.Memory.SeedInteger(FukanModifierSync.EquipBaseStatBase + TestArmorItemId * 7 + stat, equip[stat]);
            }

            loadVm.Memory.SeedInteger(FukanModifierSync.BaseLevelBase + JedalCharId, 1);
            Assert.Equal(999, SimulateCalcReviseStat(loadVm.Memory, JedalCharId, 0, equip[0]));
        }
        finally
        {
            if (Directory.Exists(saveDir))
            {
                Directory.Delete(saveDir, recursive: true);
            }
        }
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
    public void EffectiveStatWrite_AvoidsBonusDriftAfterExternalCapClamp()
    {
        long[] equip = [50, 0, 0, 0, 0, 0, 0];
        var mem = CreateInitializedFukanMemory(equipBonuses: equip, populateEquipTables: true);

        // Simulate an external state where bonus=853 was clamped to preEquip=500, eff=550.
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
            populateEquipTables: true,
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
            populateEquipTables: true,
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

    [Fact]
    public void PartyHpWrite_ClipsCurrentHpToMaxInBothWriteOrders()
    {
        var mem = CreateInitializedFukanMemory(partyMaxHp: 1000, partyCurHp: 800);

        // Order 1: Raising current HP above existing max clips to max.
        FukanModifierSync.WriteGlobalInt(mem, FukanModifierSync.PartyCurHpAddr, 3000);
        Assert.Equal(1000, mem.Integer(FukanModifierSync.PartyCurHpAddr));
        Assert.Equal(1000, mem.Integer(FukanModifierSync.PartyMaxHpAddr));

        // Order 2: Raising max HP then current HP, then lowering max HP reduces current HP to new max.
        FukanModifierSync.WriteGlobalInt(mem, FukanModifierSync.PartyMaxHpAddr, 3000);
        FukanModifierSync.WriteGlobalInt(mem, FukanModifierSync.PartyCurHpAddr, 3000);
        Assert.Equal(3000, mem.Integer(FukanModifierSync.PartyMaxHpAddr));
        Assert.Equal(3000, mem.Integer(FukanModifierSync.PartyCurHpAddr));

        FukanModifierSync.WriteGlobalInt(mem, FukanModifierSync.PartyMaxHpAddr, 1000);
        Assert.Equal(1000, mem.Integer(FukanModifierSync.PartyMaxHpAddr));
        Assert.Equal(1000, mem.Integer(FukanModifierSync.PartyCurHpAddr));

        // Negative values clamp to 0; zero max HP keeps current HP at 0.
        FukanModifierSync.WriteGlobalInt(mem, FukanModifierSync.PartyCurHpAddr, -50);
        Assert.Equal(0, mem.Integer(FukanModifierSync.PartyCurHpAddr));

        FukanModifierSync.WriteGlobalInt(mem, FukanModifierSync.PartyMaxHpAddr, -10);
        Assert.Equal(0, mem.Integer(FukanModifierSync.PartyMaxHpAddr));
        FukanModifierSync.WriteGlobalInt(mem, FukanModifierSync.PartyCurHpAddr, 500);
        Assert.Equal(0, mem.Integer(FukanModifierSync.PartyCurHpAddr));
    }

    [Fact]
    public void PartyMemberWrites_SyncCompanionStatsLevelPartyHpAndBattleSlotAndSurviveCalcRevise()
    {
        var mem = CreateInitializedFukanMemory(partyMaxHp: 200, partyCurHp: 180, jedalInParty: true);
        const int lirika = 20;
        const int dalfia = 4;
        long[] lirikaBase = [12, 11, 8, 15, 14, 105, 20];
        long[] lirikaGrowth = [120, 30, 25, 65, 55, 10, 15];

        mem.SeedInteger(FukanModifierSync.BaseLevelBase + lirika, 10);
        mem.SeedInteger(FukanModifierSync.CharLevelBase + lirika, 10);
        mem.SeedInteger(FukanModifierSync.CharFlagsBase + lirika, FukanModifierSync.PartyActiveValue);
        for (int s = 0; s < FukanModifierSync.StatsPerChar; s++)
        {
            mem.SeedInteger(FukanModifierSync.BaseStatBase + lirika * 7 + s, lirikaBase[s]);
            mem.SeedInteger(FukanModifierSync.GrowthStatBase + lirika * 7 + s, lirikaGrowth[s]);
            mem.SeedInteger(FukanModifierSync.PreEquipStatBase + lirika * 7 + s, lirikaBase[s]);
            mem.SeedInteger(FukanModifierSync.EffectiveStatBase + lirika * 7 + s, lirikaBase[s]);
        }

        // Put Lirika in active battle slot 2.
        const int slot = 2;
        mem.SeedInteger(FukanModifierSync.BattleFactionBase + slot, FukanModifierSync.PlayerFaction);
        mem.SeedInteger(FukanModifierSync.BattleCharIdBase + slot, lirika);
        mem.SeedInteger(FukanModifierSync.BattleLevelBase + slot, 10);
        mem.SeedInteger(FukanModifierSync.BattleMaxHpBase + slot, 12);
        mem.SeedInteger(FukanModifierSync.BattleCurHpBase + slot, 10);

        // Edit Lirika Max HP (stat 0) -> 600 and Mag ATK (stat 3) -> 750.
        FukanModifierSync.WriteGlobalInt(mem, FukanModifierSync.EffectiveStatBase + lirika * 7 + 0, 600);
        FukanModifierSync.WriteGlobalInt(mem, FukanModifierSync.EffectiveStatBase + lirika * 7 + 3, 750);

        Assert.Equal(600, mem.Integer(FukanModifierSync.EffectiveStatBase + lirika * 7 + 0));
        Assert.Equal(750, mem.Integer(FukanModifierSync.EffectiveStatBase + lirika * 7 + 3));
        Assert.Equal(200 + (600 - 12), mem.Integer(FukanModifierSync.PartyMaxHpAddr));
        Assert.Equal(180 + (600 - 12), mem.Integer(FukanModifierSync.PartyCurHpAddr));
        Assert.Equal(600, mem.Integer(FukanModifierSync.BattleMaxHpBase + slot));
        Assert.Equal(10 + (600 - 12), mem.Integer(FukanModifierSync.BattleCurHpBase + slot));
        Assert.Equal(750, mem.Integer(FukanModifierSync.BattleStatBase + slot * 7 + 3));

        // Simulate CALCREVISE.BIN re-running after equip change: Lirika's modified stats must stick!
        Assert.Equal(600, SimulateCalcReviseStat(mem, lirika, 0, equipBonus: 0));
        Assert.Equal(750, SimulateCalcReviseStat(mem, lirika, 3, equipBonus: 0));

        // Reserve companion (recruited bit 0 only, not active party 0x10001) edits stats without mutating Party HP.
        mem.SeedInteger(FukanModifierSync.BaseLevelBase + dalfia, 16);
        mem.SeedInteger(FukanModifierSync.CharLevelBase + dalfia, 16);
        mem.SeedInteger(FukanModifierSync.CharFlagsBase + dalfia, 0x1);
        mem.SeedInteger(FukanModifierSync.BaseStatBase + dalfia * 7 + 0, 35);
        mem.SeedInteger(FukanModifierSync.PreEquipStatBase + dalfia * 7 + 0, 35);
        mem.SeedInteger(FukanModifierSync.EffectiveStatBase + dalfia * 7 + 0, 35);
        long partyMaxBefore = mem.Integer(FukanModifierSync.PartyMaxHpAddr);
        FukanModifierSync.WriteGlobalInt(mem, FukanModifierSync.EffectiveStatBase + dalfia * 7 + 0, 500);
        Assert.Equal(500, mem.Integer(FukanModifierSync.EffectiveStatBase + dalfia * 7 + 0));
        Assert.Equal(partyMaxBefore, mem.Integer(FukanModifierSync.PartyMaxHpAddr));
    }

    private static Ome.Engine.Model.Script WithPackedId(Ome.Engine.Model.Script source, uint packedId)
        => new()
        {
            Name = source.Name,
            PackedId = packedId,
            Header = source.Header,
            Instructions = source.Instructions,
            IndexByOffset = source.IndexByOffset,
            Strings = source.Strings,
            BodyDwords = source.BodyDwords,
            ReadMessageOffsets = source.ReadMessageOffsets,
            ScriptCallOffsets = source.ScriptCallOffsets,
            LocalCallOffsets = source.LocalCallOffsets,
        };

    private sealed class StaticScriptProvider(params Ome.Engine.Model.Script[] scripts) : IScriptProvider
    {
        public Ome.Engine.Model.Script? GetById(long packedId) => scripts.FirstOrDefault(s => s.PackedId == packedId);
        public Ome.Engine.Model.Script? GetByName(string name)
            => scripts.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }
}
