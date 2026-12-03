using Ome.Engine.Natives;

namespace Ome.Engine.Tests;

public sealed class LadeaModifierSyncTests
{
    [Fact]
    public void TownInfluenceWrite_ClampsAndDeductsOnlyExcessFromRivalFaction()
    {
        var mem = new ScriptMemory();
        mem.SeedInteger(LadeaModifierSync.GuildInfluenceAddr, 10);
        mem.SeedInteger(LadeaModifierSync.MuskInfluenceAddr, 10);

        // Within the 40-point total budget: rival faction stays untouched.
        LadeaModifierSync.WriteGlobalInt(mem, LadeaModifierSync.GuildInfluenceAddr, 20);
        Assert.Equal(20, mem.Integer(LadeaModifierSync.GuildInfluenceAddr));
        Assert.Equal(10, mem.Integer(LadeaModifierSync.MuskInfluenceAddr));

        // Setting Guild to 40 reduces Musk from 10 to 0 so SETTOWNTEX never overlaps houses 201..240.
        LadeaModifierSync.WriteGlobalInt(mem, LadeaModifierSync.GuildInfluenceAddr, 40);
        Assert.Equal(40, mem.Integer(LadeaModifierSync.GuildInfluenceAddr));
        Assert.Equal(0, mem.Integer(LadeaModifierSync.MuskInfluenceAddr));

        // Raising Musk to 25 deducts only the 25-point excess from Guild (40 -> 15).
        LadeaModifierSync.WriteGlobalInt(mem, LadeaModifierSync.MuskInfluenceAddr, 25);
        Assert.Equal(15, mem.Integer(LadeaModifierSync.GuildInfluenceAddr));
        Assert.Equal(25, mem.Integer(LadeaModifierSync.MuskInfluenceAddr));

        // Out-of-range values clamp to [0, 40].
        LadeaModifierSync.WriteGlobalInt(mem, LadeaModifierSync.MuskInfluenceAddr, 99);
        Assert.Equal(0, mem.Integer(LadeaModifierSync.GuildInfluenceAddr));
        Assert.Equal(40, mem.Integer(LadeaModifierSync.MuskInfluenceAddr));

        LadeaModifierSync.WriteGlobalInt(mem, LadeaModifierSync.MuskInfluenceAddr, -5);
        Assert.Equal(0, mem.Integer(LadeaModifierSync.GuildInfluenceAddr));
        Assert.Equal(0, mem.Integer(LadeaModifierSync.MuskInfluenceAddr));
    }

    [Fact]
    public void GoddessGaugeWrite_EnforcesGaugeBoundsAgainstMaxInBothWriteOrders()
    {
        var mem = new ScriptMemory();
        mem.SeedInteger(LadeaModifierSync.GoddessGaugeMaxAddr, 400);
        mem.SeedInteger(LadeaModifierSync.GoddessGaugeAddr, 300);

        // Current gauge clips to current maximum.
        LadeaModifierSync.WriteGlobalInt(mem, LadeaModifierSync.GoddessGaugeAddr, 1000);
        Assert.Equal(400, mem.Integer(LadeaModifierSync.GoddessGaugeAddr));

        // Raising maximum allows full 5-bar 1000 gauge, and lowering maximum clips current gauge.
        LadeaModifierSync.WriteGlobalInt(mem, LadeaModifierSync.GoddessGaugeMaxAddr, 1000);
        LadeaModifierSync.WriteGlobalInt(mem, LadeaModifierSync.GoddessGaugeAddr, 1000);
        Assert.Equal(1000, mem.Integer(LadeaModifierSync.GoddessGaugeMaxAddr));
        Assert.Equal(1000, mem.Integer(LadeaModifierSync.GoddessGaugeAddr));

        LadeaModifierSync.WriteGlobalInt(mem, LadeaModifierSync.GoddessGaugeMaxAddr, 600);
        Assert.Equal(600, mem.Integer(LadeaModifierSync.GoddessGaugeMaxAddr));
        Assert.Equal(600, mem.Integer(LadeaModifierSync.GoddessGaugeAddr));

        // Unrelated globals pass through directly.
        LadeaModifierSync.WriteGlobalInt(mem, 0x7254, 9999999);
        Assert.Equal(9999999, mem.Integer(0x7254));
    }

    [Fact]
    public void PermanentResourceBonusWrite_SyncsCachedFieldMaxAndCurForProtagonistAndPartyMembers()
    {
        var mem = new ScriptMemory();
        const int celica = 1;
        const int shuri = 3;

        // Seed Celica and Shuri cached field Max/Cur HP/MP/TP and initial bonuses.
        mem.SeedInteger(LadeaModifierSync.CharMaxHpBase + celica, 400);
        mem.SeedInteger(LadeaModifierSync.CharCurHpBase + celica, 350);
        mem.SeedInteger(LadeaModifierSync.CharMaxMpBase + shuri, 120);
        mem.SeedInteger(LadeaModifierSync.CharCurMpBase + shuri, 100);
        mem.SeedInteger(LadeaModifierSync.CharMaxTpBase + shuri, 80);
        mem.SeedInteger(LadeaModifierSync.CharCurTpBase + shuri, 80);

        // Raise Celica permanent HP bonus +500 -> cached MaxHP 900, CurHP 850.
        int celicaHpBonus = LadeaModifierSync.PermanentBonusBase + celica * LadeaModifierSync.BonusStride + 0;
        LadeaModifierSync.WriteGlobalInt(mem, celicaHpBonus, 500);
        Assert.Equal(500, mem.Integer(celicaHpBonus));
        Assert.Equal(900, mem.Integer(LadeaModifierSync.CharMaxHpBase + celica));
        Assert.Equal(850, mem.Integer(LadeaModifierSync.CharCurHpBase + celica));

        // Raise Shuri permanent MP bonus +999 -> clamped at 999 cap, CurMP rises to 999.
        int shuriMpBonus = LadeaModifierSync.PermanentBonusBase + shuri * LadeaModifierSync.BonusStride + 1;
        LadeaModifierSync.WriteGlobalInt(mem, shuriMpBonus, 999);
        Assert.Equal(999, mem.Integer(shuriMpBonus));
        Assert.Equal(999, mem.Integer(LadeaModifierSync.CharMaxMpBase + shuri));
        Assert.Equal(999, mem.Integer(LadeaModifierSync.CharCurMpBase + shuri));

        // Lower Shuri permanent TP bonus from 0 -> -30 -> cached MaxTP 50, CurTP clips to 50.
        int shuriTpBonus = LadeaModifierSync.PermanentBonusBase + shuri * LadeaModifierSync.BonusStride + 2;
        LadeaModifierSync.WriteGlobalInt(mem, shuriTpBonus, -30);
        Assert.Equal(50, mem.Integer(LadeaModifierSync.CharMaxTpBase + shuri));
        Assert.Equal(50, mem.Integer(LadeaModifierSync.CharCurTpBase + shuri));
    }
}
