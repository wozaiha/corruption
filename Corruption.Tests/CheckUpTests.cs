using Corruption.Core;

namespace Corruption.Tests;

public class CheckUpTests
{
    [Fact]
    public void ACheckUpRevealsOneTraitOfEachChildOnceATrimester()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        var p = r.Save.Pregnancy;
        p.Expecting = [new ChildRecord { Traits = ["安静", "有主见"] }, new ChildRecord { Traits = ["温柔", "勇敢"] }];
        r.Save.Inventory[ItemIds.CheckUp] = 4;
        Assert.Null(r.Engine.UseItem(ItemIds.CheckUp, r.Now));
        Assert.Equal([1, 1], p.Expecting.Select(c => c.Known));
        Assert.Equal(5, p.Nurture);
        Assert.Contains("产检顺利，双胞胎分别表现出「安静」和「温柔」的特征。", r.Host.Notes);

        Assert.Equal("本阶段已完成产检。", r.Engine.UseItem(ItemIds.CheckUp, r.Now));
        Assert.Equal(3, r.Save.Inventory[ItemIds.CheckUp]);
        Assert.Equal(5, p.Nurture);

        // The third trimester: the father's side.
        var later = r.Now.AddDays(5);
        Assert.Null(r.Engine.UseItem(ItemIds.CheckUp, later));
        Assert.Equal([2, 2], p.Expecting.Select(c => c.Known));
        Assert.Contains("产检顺利，双胞胎分别表现出「有主见」和「勇敢」的特征。", r.Host.Notes);
        Assert.Equal(10, p.Nurture);
    }

    [Fact]
    public void WithEverythingKnownACheckUpStillCounts()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        var p = r.Save.Pregnancy;
        p.Expecting![0].Known = 2;
        r.Save.Inventory[ItemIds.CheckUp] = 1;
        Assert.Null(r.Engine.UseItem(ItemIds.CheckUp, r.Now));
        Assert.Contains("产检顺利，一切正常。", r.Host.Notes);
        Assert.Equal(5, p.Nurture);
    }

    [Fact]
    public void ACheckUpWithNothingToCheckIsKept()
    {
        var r = Expecting.Rig(2, confirmed: false);
        r.Playing = false;
        r.Save.Inventory[ItemIds.CheckUp] = 1;
        Assert.Contains("需要先确认怀孕", r.Engine.UseItem(ItemIds.CheckUp, r.Now));
        Assert.Equal(1, r.Save.Inventory[ItemIds.CheckUp]);
    }

    [Fact]
    public void BuyingAndUsingAcrossAllThreeStages()
    {
        var r = Expecting.Rig(2);
        var p = r.Save.Pregnancy;
        r.Save.Wallet.Sins = 120;
        for (var i = 0; i < 3; i++) Assert.Null(r.Engine.BuyItem(ItemIds.CheckUp));
        Assert.Equal(0, r.Save.Wallet.Sins);
        r.Engine.Pause();
        Assert.NotNull(r.Engine.UseItem(ItemIds.CheckUp, r.Now));
        Assert.Equal(3, ItemBook.Owned(r.Save, ItemIds.CheckUp));
        Assert.Empty(p.CheckUps);
        r.Engine.Resume();
        foreach (var offset in new[] { 0, 3, 8 })
            Assert.Null(r.Engine.UseItem(ItemIds.CheckUp, r.Now.AddDays(offset)));
        Assert.Equal(0, ItemBook.Owned(r.Save, ItemIds.CheckUp));
        Assert.Equal(15, p.Nurture);
        Assert.Equal(2, p.Expecting![0].Known);
        Assert.Equal(3, p.CheckUps.Count);
        PregnancyBook.Update(p, p.DueUtc!.Value);
        Assert.Empty(p.CheckUps);
    }
}
