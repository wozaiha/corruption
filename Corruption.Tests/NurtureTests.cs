using System.Text.Json;
using Corruption.Core;

namespace Corruption.Tests;

/// A confirmed carrier, <c>days</c> into a pregnancy by Bob, with the shipped balance.
public static class Expecting
{
    public static EngineRig Rig(double days, double roll = 0.99, bool confirmed = true, string father = "Bob B@W")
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
