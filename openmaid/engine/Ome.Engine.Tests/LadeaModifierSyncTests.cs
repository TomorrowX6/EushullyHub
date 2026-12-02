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
}
