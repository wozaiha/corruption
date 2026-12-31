using System.Text.Json;
using Corruption.Core;

namespace Corruption.Tests;

/// A confirmed carrier, <c>days</c> into a pregnancy by Bob, with the shipped balance.
public static class Expecting
{
    public static EngineRig Rig(double days, double roll = 0.99, bool confirmed = true, string father = "Bob B@W", bool started = true)
    {
        var r = new EngineRig(new FixedRandom(roll), new Balance().WithoutMoon());
        r.Save.SeenActs.Add(r.Act.Key);
        r.Save.SeenPartners.Add(r.Bob.Key);
        var p = r.Save.Pregnancy;
        PregnancyBook.Enable(p, true, false, 1, r.Now);
        PregnancyBook.Conceive(p, r.Now.AddDays(-days), father);
        if (confirmed) PregnancyBook.Confirm(p, r.Now.AddDays(-days));
        // Today's craving already rolled and none picked, so it can't be met by chance.
        p.CravingDay = ResetClock.DayKey(r.Now);
        p.Expecting = [new ChildRecord { Traits = ["Quiet", "Bossy"] }];
        if (started && days >= PregnancyBook.DaysLong) Labour.Start(p, r.Balance.LabourSeconds);
        return r;
    }

    public static PregnancyState State(double days, DateTime now, bool confirmed = true)
    {
        var p = new PregnancyState();
        PregnancyBook.Enable(p, true, false, 1, now);
        PregnancyBook.Conceive(p, now.AddDays(-days), "Bob B@W");
        if (confirmed) PregnancyBook.Confirm(p, now.AddDays(-days));
        return p;
    }
}

public class NurtureTests
{
    private static readonly DateTime T0 = EngineRig.T0;

    [Theory]
    [InlineData(0, BirthOutcome.None, 1, 0)]
    [InlineData(39, BirthOutcome.None, 1, 0)]
    [InlineData(40, BirthOutcome.CaredFor, 1.25, 0)]
    [InlineData(69, BirthOutcome.CaredFor, 1.25, 0)]
    [InlineData(70, BirthOutcome.Cherished, 1.5, 1)]
    [InlineData(99, BirthOutcome.Cherished, 1.5, 1)]
    [InlineData(100, BirthOutcome.DotedOn, 2, 2)]
    public void TheOutcomeGoesByNurture(double nurture, BirthOutcome outcome, double sins, double days)
    {
        Assert.Equal(outcome, Nurture.Outcome(nurture));
        Assert.Equal(sins, Nurture.SinsFactor(outcome));
        Assert.Equal(days, Nurture.LactationDays(outcome));
    }

    [Fact]
    public void ASaveFromBeforeLoadsWithNone()
    {
        var p = JsonSerializer.Deserialize<PregnancyState>("""{"Enabled":true,"CanCarry":true}""")!;
        Assert.Equal(0, p.Nurture);
        Assert.Equal(BirthOutcome.None, JsonSerializer.Deserialize<BirthRecord>("{}")!.Outcome);
    }

    [Fact]
    public void ItStopsAtAHundredAndNeverDrops()
    {
        var p = Expecting.State(6, T0);
        Assert.Equal(8, Nurture.Add(p, 8));
        p.Nurture = 97;
        Assert.Equal(3, Nurture.Add(p, 8));
        Assert.Equal(100, p.Nurture);
        Assert.Equal(0, Nurture.Add(p, 8));
        Nurture.Rollover(p, T0.AddDays(3));
        Assert.Equal(100, p.Nurture);
        Assert.Equal(0, Nurture.Add(p, -5));
    }

    [Fact]
    public void ASecretPregnancyGainsNone()
    {
        var p = Expecting.State(2, T0, confirmed: false);
        Assert.Equal(0, Nurture.Add(p, 8));
        Assert.Equal(0, Nurture.SceneTime(p, T0, 3000, true));
        Assert.Equal(0, p.Nurture);
    }

    [Fact]
    public void SceneTimeCountsInStepsUpToSixADay()
    {
        var p = Expecting.State(6, T0);
        Assert.Equal(0, Nurture.SceneTime(p, T0, 290, true));
        Assert.Equal(1, Nurture.SceneTime(p, T0, 10, true));
        Assert.Equal(0, Nurture.SceneTime(p, T0, 590, false));
        Assert.Equal(1, Nurture.SceneTime(p, T0, 10, false));
        Assert.Equal(4, Nurture.SceneTime(p, T0, 6000, true));
        Assert.Equal(0, Nurture.SceneTime(p, T0, 6000, true));
        Assert.Equal(6, p.Nurture);
        // The next game day starts the count again.
        Assert.Equal(1, Nurture.SceneTime(p, T0.AddDays(1), 300, true));
        Assert.Equal(7, p.Nurture);
    }

    [Fact]
    public void EndingThePregnancyClearsIt()
    {
        var p = Expecting.State(6, T0);
        p.Nurture = 55;
        PregnancyBook.Disable(p);
        Assert.Equal(0, p.Nurture);
        Assert.Equal(0, p.SceneNurtureToday);
    }

    [Fact]
    public void ResetAtBeijingTwentyThreeClearsBothTimersButKeepsCare()
    {
        var p = Expecting.State(6, T0);
        var reset = T0.AddHours(15);
        Nurture.SceneTime(p, reset.AddSeconds(-2), 599, false);
        Nurture.SceneTime(p, reset.AddSeconds(-1), 2099, true);
        Assert.Equal(6, p.SceneNurtureToday);
        Assert.Equal(0, Nurture.SceneTime(p, reset, 1, false));
        Assert.Equal(0, p.CloseSceneSecondsToday);
        Assert.Equal(1, p.OtherSceneSecondsToday);
        Assert.Equal(0, p.SceneNurtureToday);
        Assert.Equal(6, p.Nurture);
        Assert.Equal(1, Nurture.SceneTime(p, reset.AddSeconds(300), 300, true));
    }

    [Theory]
    [InlineData(0, 150)]
    [InlineData(40, 188)]
    [InlineData(70, 225)]
    [InlineData(100, 300)]
    public void OneBirthRewardAndSeparateTraitsForTwins(int care, int sins)
    {
        var r = Expecting.Rig(13);
        r.Playing = false;
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        r.Run(1);
        var p = r.Save.Pregnancy;
        p.Expecting!.Add(new ChildRecord { Traits = ["随和", "聪慧"] });
        p.Nurture = care;
        r.Save.Pregnancy.LabourEnabled = false;
        p.DueUtc = r.Now;
        var before = r.Save.Wallet.Sins;
        r.Run(2);
        Assert.Equal(sins, r.Save.Wallet.Sins - before);
        var birth = Assert.Single(p.BirthLog);
        Assert.Equal(care, birth.Nurture);
        Assert.Equal(Nurture.Outcome(care), birth.Outcome);
        Assert.Equal(0, p.Nurture);
        Assert.Equal(2, birth.Children.Count);
        Assert.All(birth.Children, c => Assert.Equal(care == 100 ? 3 : 2, c.Traits.Distinct().Count()));
    }

    [Fact]
    public void RegularCravingOnlyPaysOnce()
    {
        var r = Expecting.Rig(6);
        r.Watchers = 1;
        r.Save.Pregnancy.Craving = CravingKind.Watched;
        r.Run(31);
        Assert.Equal(8, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void HalfAnHourWithTheFatherGivesSix()
    {
        var r = Expecting.Rig(6);
        r.Run(1811);
        Assert.Equal(6, r.Save.Pregnancy.Nurture);
        r.Run(1800);
        Assert.Equal(6, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void TwentyMinutesWithAStrangerGivesTwo()
    {
        var r = Expecting.Rig(6, father: "Carl C@W");
        r.Run(1211);
        Assert.Equal(2, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void TimeAloneCountsAsWithAnyoneElse()
    {
        var r = Expecting.Rig(6);
        r.BobVisible = false;
        r.Act.Solo = true;
        r.Run(1211);
        Assert.InRange(r.Save.Pregnancy.OtherSceneSecondsToday, 1200, 1210);
        Assert.Equal(0, r.Save.Pregnancy.CloseSceneSecondsToday);
        Assert.Equal(2, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void PausedGivesNone()
    {
        var r = Expecting.Rig(6);
        r.Engine.Pause();
        r.Run(1811);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
        r.Save.Pregnancy.Craving = CravingKind.Watched;
        r.Save.Inventory[ItemIds.CravingTreat] = 1;
        r.Engine.UseItem(ItemIds.CravingTreat, r.Now);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void ACravingMetGivesEight()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        r.Save.Pregnancy.Craving = CravingKind.Watched;
        r.Save.Inventory[ItemIds.CravingTreat] = 2;
        Assert.Null(r.Engine.UseItem(ItemIds.CravingTreat, r.Now));
        Assert.Equal(8, r.Save.Pregnancy.Nurture);
        // Once a day: there's no craving left to treat.
        Assert.NotNull(r.Engine.UseItem(ItemIds.CravingTreat, r.Now));
        Assert.Equal(8, r.Save.Pregnancy.Nurture);
    }
}

public class TrimesterStateTests
{
    [Fact]
    public void FiveMinutesSettleAQueasyMorning()
    {
        var r = Expecting.Rig(3);
        var p = r.Save.Pregnancy;
        Assert.True(Nurture.IsQueasy(p, r.Now));
        Assert.Equal(0.9, PregnancyBook.ArousalFactor(p, r.Now), 9);
        r.Run(311);
        Assert.False(Nurture.IsQueasy(p, r.Now));
        Assert.Single(r.Host.Notes, n => n.StartsWith("孕吐已缓解"));
        // Two for settling, and one for five minutes with the father.
        Assert.Equal(3, p.Nurture);
        Assert.Equal(0.99, PregnancyBook.ArousalFactor(p, r.Now), 9);
        Assert.Equal(0.9, PregnancyBook.ArousalFactor(p, EngineRig.T0.AddDays(1)), 9);
        Assert.True(Nurture.IsQueasy(p, EngineRig.T0.AddDays(1)));
    }

    [Fact]
    public void TheCravingSettlesItToo()
    {
        var r = Expecting.Rig(3);
        r.Playing = false;
        var p = r.Save.Pregnancy;
        p.Craving = CravingKind.Watched;
        r.Save.Inventory[ItemIds.CravingTreat] = 1;
        Assert.Null(r.Engine.UseItem(ItemIds.CravingTreat, r.Now));
        Assert.True(Nurture.IsSettled(p, r.Now));
        Assert.Equal(10, p.Nurture);
    }

    [Fact]
    public void NothingIsQueasyAfterTheFirstTrimesterOrInSecret()
    {
        Assert.False(Nurture.IsQueasy(Expecting.State(6, EngineRig.T0), EngineRig.T0));
        var secret = Expecting.Rig(3, confirmed: false);
        secret.Run(400);
        Assert.DoesNotContain(secret.Host.Notes, n => n.Contains("孕吐已缓解"));
        Assert.Equal(0.9, PregnancyBook.ArousalFactor(secret.Save.Pregnancy, secret.Now), 9);
    }

    [Theory]
    // The glow: the second trimester, watched.
    [InlineData(7, 1, "Bob B@W", 1.1)]
    [InlineData(7, 0, "Bob B@W", 1)]
    [InlineData(3, 1, "Bob B@W", 1)]
    // Closeness: the third, with the father.
    [InlineData(12, 0, "Bob B@W", 1.15)]
    [InlineData(12, 1, "Carl C@W", 1)]
    [InlineData(12, 0, "Carl C@W", 1)]
    public void TheGlowAndCloseness(double days, int watchers, string father, double factor)
    {
        var r = Expecting.Rig(days, father: father);
        r.Watchers = watchers;
        r.Run(11);
        Assert.Equal(factor, r.Engine.Status.Factors.Trimester, 9);
        Assert.Equal(PregnancyBook.PregnantTickXp, r.Engine.Status.Factors.Pregnancy, 9);
    }

    [Fact]
    public void ASecretPregnancyHasNeither()
    {
        var r = Expecting.Rig(4.5, confirmed: false);
        r.Watchers = 2;
        r.Run(11);
        Assert.Equal(1, r.Engine.Status.Factors.Trimester, 9);
    }

    [Fact]
    public void SettlementEndsAtBeijingTwentyThreeAndDoesNotPayTwice()
    {
        var r = Expecting.Rig(2);
        var p = r.Save.Pregnancy;
        p.Craving = CravingKind.Watched;
        r.Run(300);
        Assert.Equal(290, p.CloseSceneSecondsToday);
        r.Watchers = 1;
        r.Run(11);
        Assert.Equal(11, p.Nurture);
        var reset = EngineRig.T0.AddHours(15);
        Assert.True(Nurture.IsSettled(p, reset.AddSeconds(-1)));
        Assert.True(Nurture.IsQueasy(p, reset));
        Assert.Equal(0.9, PregnancyBook.ArousalFactor(p, reset), 9);
    }

    [Fact]
    public void GroupWithoutWatchersGetsOneGlowOnTopOfPregnancy()
    {
        var r = Expecting.Rig(7);
        r.Others = [Crowd.Player("Carol C", 2)];
        r.Run(11);
        var f = r.Engine.Status.Factors;
        Assert.Equal(1, f.Watchers);
        Assert.Equal(1.15, f.Group, 9);
        Assert.Equal(1.1, f.Trimester, 9);
        Assert.Equal((f with { Trimester = 1, Pregnancy = 1 }).Total * 1.21, f.Total, 9);
    }

    [Fact]
    public void BondedNonFatherGetsCloseness()
    {
        var r = Expecting.Rig(12, father: "Carl C@W");
        r.Save.Bonds.Add(new BondEntry { Key = r.Bob.Key, Formed = true });
        r.Run(11);
        Assert.Equal(1.15, r.Engine.Status.Factors.Trimester, 9);
    }
}
