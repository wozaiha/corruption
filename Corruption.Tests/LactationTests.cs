using Corruption.Core;

namespace Corruption.Tests;

public class LactationTests
{
    private static readonly DateTime T0 = EngineRig.T0.AddHours(15);

    private static PregnancyState Lactating(DateTime? at = null)
    {
        var p = new PregnancyState { Enabled = true, CanCarry = true };
        Lactation.Start(p, at ?? T0);
        return p;
    }

    [Fact]
    public void DefaultStartWithoutInitialMilkLastsSevenDays()
    {
        var p = Lactating();
        Assert.True(Lactation.IsLactating(p, T0));
        Assert.Equal(0, Lactation.Level(p, T0));
        Assert.True(Lactation.IsLactating(p, T0.AddDays(7).AddSeconds(-1)));
        Assert.False(Lactation.IsLactating(p, T0.AddDays(7)));
        Assert.Equal(0, Lactation.Level(p, T0.AddDays(8)));
    }

    [Fact]
    public void NotWithTheSettingOff()
    {
        var p = new PregnancyState { Enabled = true, CanCarry = true, LactationEnabled = false };
        Lactation.Start(p, T0);
        Assert.False(Lactation.IsLactating(p, T0.AddHours(1)));
        Assert.Equal(1, Lactation.ArousalFactor(p, T0.AddHours(1)));
    }

    [Fact]
    public void MilkComingOnlyAnnouncedOnceFromDayTwelve()
    {
        var r = Expecting.Rig(11);
        r.Playing = false;
        r.Run(1);
        Assert.False(r.Save.Pregnancy.MilkComingTold);
        r.Now = r.Now.AddDays(1);
        r.Run(5);
        Assert.Single(r.Host.Notes, n => n.StartsWith("即将进入泌乳期"));
        Assert.False(r.Engine.IsLactating(r.Now));
    }

    [Theory]
    [InlineData(0, 7)]
    [InlineData(70, 8)]
    [InlineData(100, 9)]
    public void TheBirthItselfStartsIt(int nurture, int days)
    {
        var save = new CharacterSave { Setup = new ProfileSetup() };
        PregnancyBook.Enable(save.Pregnancy, true, false, 5, T0);
        PregnancyBook.Conceive(save.Pregnancy, T0, "Bob B@W");
        var r = new EngineRig();
        r.Save.Pregnancy = save.Pregnancy;
        r.Save.Pregnancy.LabourEnabled = false;
        r.Save.Pregnancy.Nurture = nurture;
        r.Playing = false;
        r.Now = T0.AddDays(14);
        r.Run(1);
        Assert.True(r.Engine.IsLactating(r.Now));
        Assert.Equal(50, r.Engine.MilkLevel(r.Now.AddSeconds(-1)));
        Assert.Equal(r.Now.AddSeconds(-1).AddDays(days), r.Save.Pregnancy.LactatingUntilUtc);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 25)]
    [InlineData(4, 50)]
    [InlineData(8, 100)]
    [InlineData(12, 100)]
    public void MilkFillsOverEightHours(double hours, double level)
        => Assert.Equal(level, Lactation.Level(Lactating(), T0.AddHours(hours)), 9);

    [Fact]
    public void AMilkingEmptiesIt()
    {
        var p = Lactating();
        Assert.Equal(80, Lactation.Milk(p, T0.AddHours(6.4)), 6);
        Assert.Equal(0, Lactation.Level(p, T0.AddHours(6.4)));
        Assert.Equal(1, p.Milkings);
        Assert.Equal(50, Lactation.Level(p, T0.AddHours(10.4)), 6);
    }

    [Fact]
    public void TooLittleIsNoMilking()
    {
        var p = Lactating();
        Assert.Equal(0, Lactation.Milk(p, T0.AddHours(1)));
        Assert.Equal(0, p.Milkings);
        Assert.Equal(12.5, Lactation.Level(p, T0.AddHours(1)), 9);
        Assert.Equal(25, Lactation.Milk(p, T0.AddHours(2)), 9);
    }

    [Theory]
    [InlineData(100, 5)]
    [InlineData(80, 4)]
    [InlineData(50, 3)]
    [InlineData(40, 2)]
    [InlineData(25, 1)]
    public void AFullMilkingPaysFiveAndLessPaysItsShare(double amount, int sins) => Assert.Equal(sins, Lactation.SinsFor(amount));

    [Fact]
    public void NeverMilkedItEndsAfterSevenDays()
        => Assert.Equal(T0.AddDays(7), Lactating().LactatingUntilUtc);

    [Fact]
    public void EachMilkedDayAddsOneUpToFourteen()
    {
        var p = Lactating();
        Assert.True(Lactation.Milk(p, T0.AddHours(8)) > 0);
        Assert.Equal(T0.AddDays(8), p.LactatingUntilUtc);
        // A second milking the same day adds nothing more.
        Assert.True(Lactation.Milk(p, T0.AddHours(16)) > 0);
        Assert.Equal(T0.AddDays(8), p.LactatingUntilUtc);
        for (var day = 1; day < 14; day++)
            if (Lactation.IsLactating(p, T0.AddDays(day).AddHours(8))) Lactation.Milk(p, T0.AddDays(day).AddHours(8));
        Assert.Equal(T0.AddDays(14), p.LactatingUntilUtc);
        Assert.False(Lactation.IsLactating(p, T0.AddDays(14)));
    }

    [Fact]
    public void ANewBirthStartsTheCountAgain()
    {
        var p = Lactating();
        Lactation.Milk(p, T0.AddHours(8));
        p.Aching = true;
        Lactation.Start(p, T0.AddDays(5));
        Assert.Equal(T0.AddDays(12), p.LactatingUntilUtc);
        Assert.Equal(0, Lactation.Level(p, T0.AddDays(5)));
        Assert.False(p.Aching);
    }

    [Fact]
    public void ArousalBuildsFasterAndSlowerWhileAching()
    {
        var p = Lactating();
        Assert.Equal(1.1, Lactation.ArousalFactor(p, T0.AddHours(1)));
        p.Aching = true;
        Assert.Equal(0.9, Lactation.ArousalFactor(p, T0.AddHours(1)));
        Assert.True(Lactation.IsAching(p, T0.AddHours(1)));
        Assert.Equal(1, Lactation.ArousalFactor(p, T0.AddDays(8)));
        Assert.False(Lactation.IsAching(p, T0.AddDays(8)));
    }

    [Fact]
    public void ADayThatEndsFullAndUnmilkedLeavesThemAching()
    {
        var p = Lactating();
        Assert.False(Lactation.Rollover(p, T0.AddHours(20)));
        Assert.True(Lactation.Rollover(p, T0.AddDays(1).AddMinutes(1)));
        Assert.True(p.Aching);
        Assert.False(Lactation.Rollover(p, T0.AddDays(1).AddMinutes(2)));
        Assert.True(Lactation.Milk(p, T0.AddDays(1).AddHours(1)) > 0);
        Assert.False(p.Aching);
        Assert.Equal(1.1, Lactation.ArousalFactor(p, T0.AddDays(1).AddHours(1)));
    }

    [Fact]
    public void MilkedThatDayOrNotFullIsNoAche()
    {
        var milked = Lactating();
        Lactation.Milk(milked, T0.AddHours(9));
        Assert.False(Lactation.Rollover(milked, T0.AddDays(1).AddMinutes(1)));

        var late = Lactating(T0.AddHours(20));
        Assert.False(Lactation.Rollover(late, T0.AddDays(1).AddMinutes(1)));
        Assert.False(late.Aching);
    }

    [Fact]
    public void ResetAtBeijing23ChecksTheLastDayEvenAfterSeveralDaysAway()
    {
        var p = Lactating();
        Assert.Equal(100, Lactation.Milk(p, T0.AddHours(10)));
        Assert.False(Lactation.Rollover(p, T0.AddDays(1).AddTicks(-1)));
        Assert.False(Lactation.Rollover(p, T0.AddDays(1)));
        Assert.True(Lactation.Rollover(p, T0.AddDays(3)));
        Assert.True(p.Aching);
    }

    [Fact]
    public void LevelAtResetMattersEvenWhenFullAtLogin()
    {
        var p = Lactating(T0.AddHours(-7));
        Assert.False(Lactation.Rollover(p, T0.AddHours(2)));
        Assert.True(Lactation.IsFull(p, T0.AddHours(2)));
    }

    [Fact]
    public void HeldTimeDoesNotFill()
    {
        var p = Lactating();
        var now = T0.AddHours(4);
        for (var i = 0; i < 3600; i++)
        {
            now = now.AddSeconds(1);
            Lactation.Hold(p, now, 1);
        }
        Assert.Equal(50, Lactation.Level(p, now), 6);
    }

    [Fact]
    public void TurningPregnancyOffEndsIt()
    {
        var p = Lactating();
        p.Aching = true;
        PregnancyBook.Disable(p);
        p.Enabled = true;
        Assert.False(Lactation.IsLactating(p, T0.AddHours(1)));
        Assert.False(p.Aching);
        Assert.Equal(default, p.MilkEmptiedUtc);
    }

}

public class MilkingTests
{
    /// In a scene with Bob, lactating, with this much milk.
    private static EngineRig Rig(double milk)
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        r.Save.SeenPartners.Add(r.Bob.Key);
        r.Save.SeenActs.Add(r.Act.Key);
        r.Save.Level = 40;
        r.Save.Setup!.AutoClimax = false;
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 3, r.Now);
        Lactation.Start(r.Save.Pregnancy, r.Now);
        Fill(r, milk);
        r.Run(11);
        Fill(r, milk);
        return r;
    }

    private static void Fill(EngineRig r, double milk)
        => r.Save.Pregnancy.MilkEmptiedUtc = r.Now.AddHours(-Lactation.HoursToFull * milk / 100);

    private static long Paid(EngineRig r, Action act)
    {
        var before = r.Save.Wallet.Sins;
        act();
        return r.Save.Wallet.Sins - before;
    }

    [Fact]
    public void AClimaxWithMilkIsAMilking()
    {
        var r = Rig(80);
        r.Save.Arousal = 100;
        Assert.Equal(4, Paid(r, () => Assert.Null(r.Engine.TryManualClimax(r.Now))));
        Assert.Equal(0, r.Engine.MilkLevel(r.Now));
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
        Assert.Equal(r.Bob.Key, r.Save.Pregnancy.LastMilkedBy);
        Assert.Contains("Bob B 帮你排乳，+4 罪币。", r.Host.Notes);
    }

    [Fact]
    public void AClimaxWithTooLittleIsNot()
    {
        var r = Rig(10);
        r.Save.Arousal = 100;
        Assert.Equal(0, Paid(r, () => Assert.Null(r.Engine.TryManualClimax(r.Now))));
        Assert.Equal(0, r.Save.Pregnancy.Milkings);
        Assert.True(r.Engine.MilkLevel(r.Now) > 9);
    }

    [Fact]
    public void ByHandInAScene()
    {
        var r = Rig(40);
        var xp = r.Save.Xp;
        double? taken = null;
        r.Engine.Milked += amount => taken = amount;
        Assert.Equal(2, Paid(r, () => Assert.Null(r.Engine.MilkByHand(r.Now))));
        Assert.Equal(40, taken!.Value, 6);
        Assert.Equal(0, r.Engine.MilkLevel(r.Now));
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
        // Sins only.
        Assert.Equal(xp, r.Save.Xp);
    }

    [Fact]
    public void AFullMilkingPaysFive()
    {
        var r = Rig(100);
        Assert.Equal(5, Paid(r, () => Assert.Null(r.Engine.MilkByHand(r.Now))));
    }

    [Fact]
    public void RefusedWithItsReason()
    {
        var little = Rig(10);
        Assert.Equal("乳汁不足，当前 10%。", little.Engine.MilkByHand(little.Now));
        Assert.Equal(0, little.Save.Pregnancy.Milkings);

        var noScene = Rig(80);
        noScene.Playing = false;
        noScene.Run(2);
        Fill(noScene, 80);
        // No scene is needed: it's nobody's milking then.
        Assert.Equal(4, Paid(noScene, () => Assert.Null(noScene.Engine.MilkByHand(noScene.Now))));
        Assert.Equal(1, noScene.Save.Pregnancy.Milkings);
        Assert.Null(noScene.Save.Pregnancy.LastMilkedBy);
        Assert.Contains("已排乳，+4 罪币。", noScene.Host.Notes);

        var paused = Rig(80);
        paused.Engine.Pause();
        Assert.Equal("已暂停。", paused.Engine.MilkByHand(paused.Now));
        Assert.Equal(0, paused.Save.Pregnancy.Milkings);

        var not = Rig(80);
        not.Engine.SetLactation(false);
        Assert.Equal("目前不在泌乳期。", not.Engine.MilkByHand(not.Now));
    }

    [Fact]
    public void AloneNobodyIsNamed()
    {
        var r = Rig(60);
        r.BobVisible = false;
        r.Act.Solo = true;
        r.Run(11);
        Fill(r, 60);
        Assert.True(r.Engine.IsSolo);
        Assert.Null(r.Engine.MilkByHand(r.Now));
        Assert.Null(r.Save.Pregnancy.LastMilkedBy);
        Assert.Contains("已排乳，+3 罪币。", r.Host.Notes);
    }

    [Theory]
    [InlineData(false, 1.1)]
    [InlineData(true, 0.9)]
    public void ArousalWhileLactating(bool aching, double factor)
    {
        var plain = new EngineRig(balance: new Balance().WithoutMoon());
        plain.Run(11);
        var r = Rig(30);
        r.Save.Arousal = 0;
        r.Save.Pregnancy.Aching = aching;
        r.Run(10);
        // The cycle's own day-3 factor is 1, so what's left is lactation's.
        var perTick = plain.Save.Arousal * (1 + r.Balance.ArousalPerCorruptionTier * (int)Progression.TierOf(r.Save.Level));
        Assert.Equal(perTick * factor, r.Save.Arousal, 6);
    }

    [Fact]
    public void SuccessfulMilkingShowsOnceAndCannotRepeatWithoutMilk()
    {
        var r = Rig(80);
        r.Engine.SlappyOnly = true;
        r.SlappyHeart = 0;
        r.Run(1);
        Assert.True(r.Save.Pregnancy.ShowMilk);
        Assert.Null(r.Engine.MilkByHand(r.Now));
        Assert.NotNull(r.Engine.MilkByHand(r.Now));
        Assert.Equal(1, r.Host.MilkShown);
        Assert.Null(Assert.Single(r.Host.SlappyGrabs));
    }

    [Theory]
    [InlineData(true, 0, true, 1)]
    [InlineData(true, 0, false, 0)]
    [InlineData(true, null, true, 0)]
    [InlineData(false, 0, true, 0)]
    public void ClimaxPaysIndependentlyOfMilkEffect(bool slappy, int? heart, bool show, int expected)
    {
        var r = Rig(80);
        r.Engine.SlappyOnly = slappy;
        r.SlappyHeart = heart;
        r.Engine.SetShowMilk(show);
        r.Run(1);
        r.Save.Arousal = 100;
        Assert.Equal(4, Paid(r, () => Assert.Null(r.Engine.TryManualClimax(r.Now))));
        Assert.Equal(expected, r.Host.MilkShown);
        Assert.Empty(r.Host.SlappyGrabs);
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void HandAnimationHasAnIndependentSwitchAndNeverAffectsPayment()
    {
        var r = Rig(80);
        r.Engine.SlappyOnly = true;
        r.SlappyHeart = 0;
        r.Engine.SetGropeOnMilk(false);
        r.Run(1);
        Assert.Equal(4, Paid(r, () => Assert.Null(r.Engine.MilkByHand(r.Now))));
        Assert.Empty(r.Host.SlappyGrabs);
        Assert.Equal(1, r.Host.MilkShown);
    }

    [Fact]
    public void PausedTheMilkDoesNotFill()
    {
        var r = Rig(50);
        r.Engine.Pause();
        var before = r.Engine.MilkLevel(r.Now);
        r.Run(3600);
        Assert.Equal(before, r.Engine.MilkLevel(r.Now), 1);
        r.Engine.Resume();
        r.Run(3600);
        Assert.Equal(before + 12.5, r.Engine.MilkLevel(r.Now), 1);
    }

    [Fact]
    public void ToldOnceWhenFullAndWhenTheDayEndsThatWay()
    {
        var r = Rig(0);
        r.Playing = false;
        r.Now = r.Now.AddHours(9);
        r.Run(5);
        Assert.Single(r.Host.Notes, n => n.StartsWith("乳汁已满。"));
        r.Now = EngineRig.T0.AddDays(1).AddSeconds(5);
        r.Run(2);
        Assert.Single(r.Host.Notes, n => n.StartsWith("乳汁满盈且当日未排乳。"));
        Assert.True(r.Save.Pregnancy.Aching);
    }

    [Fact]
    public void ResetAndTurningPregnancyOffClearIt()
    {
        var off = Rig(80);
        off.Engine.DisablePregnancy();
        off.Save.Pregnancy.Enabled = true;
        Assert.False(off.Engine.IsLactating(off.Now));

        var reset = Rig(80);
        reset.Save.Pregnancy.Aching = true;
        reset.Engine.ResetProgress(reset.Now);
        Assert.False(reset.Engine.IsLactating(reset.Now));
        Assert.False(reset.Save.Pregnancy.Aching);
        Assert.Equal(0, reset.Save.Pregnancy.Milkings);

        var setting = Rig(80);
        setting.Engine.SetLactation(false);
        Assert.False(setting.Engine.IsLactating(setting.Now));
        Assert.Equal(0, setting.Engine.MilkLevel(setting.Now));
    }
}
