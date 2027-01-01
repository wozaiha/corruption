#if DEBUG
using Corruption.Core;

namespace Corruption.Tests;

public class DebugProgressTests
{
    [Fact]
    public void SandboxReopensFromCurrentRealNestedProgress()
    {
        var r = new EngineRig();
        r.Save.Goals.DailyKey = "";
        r.Run(15);
        r.Save.Pregnancy.BirthLog.Add(new BirthRecord { FatherKey = "Original@W" });
        r.Save.Effects["test"] = new ActiveEffect { UsesLeft = 5 };
        var test = SceneEngine.DebugCopy(r.Save);
        test.Pregnancy.BirthLog[0].FatherKey = "Edited@W";
        test.Goals.Daily.Clear();
        test.Effects["test"].UsesLeft = 0;
        test.Setup!.Traits.Add("test");
        r.Save.Level = 17;
        var again = SceneEngine.DebugCopy(r.Save);
        Assert.Equal(17, again.Level);
        Assert.Equal("Original@W", again.Pregnancy.BirthLog[0].FatherKey);
        Assert.Equal(5, again.Effects["test"].UsesLeft);
        Assert.Equal(GoalCatalog.DailyCount, again.Goals.Daily.Count);
        Assert.Empty(again.Setup!.Traits);
    }

    [Fact]
    public void MoonOverridesAndOfflineProjectionAreTemporary()
    {
        var r = new EngineRig();
        r.Save.Setup!.Decay = DecayMode.Harsh;
        r.Save.LastVerifiedUtc = r.Now;
        r.Save.Level = 15;
        r.Save.Xp = 100;
        foreach (var phase in Enum.GetValues<MoonPhase>())
        {
            r.Engine.DebugMoon = phase;
            Assert.Equal(phase, r.Engine.MoonAt(r.Now).Phase);
        }
        r.Engine.DebugMoon = null;
        Assert.Equal(EorzeaMoon.At(r.Now, r.Balance), r.Engine.MoonAt(r.Now));
        var before = JsonStore.Serialize(r.Save);
        var later = r.Engine.DebugOffline(30, r.Now);
        Assert.True(later.Level < r.Save.Level || later.Xp < r.Save.Xp);
        Assert.Equal(before, JsonStore.Serialize(r.Save));
    }

    [Fact]
    public void DebugRerollLeavesOtherPeriodAndCurrencyAlone()
    {
        var r = new EngineRig();
        r.Run(1);
        var daily = r.Save.Goals.Daily;
        var weekly = r.Save.Goals.Weekly;
        var seed = r.Save.Goals.Seed;
        var money = r.Save.Wallet.Sins;
        r.Engine.DebugReroll(true, r.Now);
        Assert.True(daily == r.Save.Goals.Daily && weekly != r.Save.Goals.Weekly);
        weekly = r.Save.Goals.Weekly;
        r.Engine.DebugReroll(false, r.Now);
        Assert.True(daily != r.Save.Goals.Daily && weekly == r.Save.Goals.Weekly);
        Assert.Equal(seed, r.Save.Goals.Seed);
        Assert.Equal(money, r.Save.Wallet.Sins);
    }

    [Fact]
    public void RateExcludesInitialBonusesAndNormalizesFirstPayment()
    {
        var r = new EngineRig();
        r.Run(10);
        Assert.Equal("尚未结算", r.Engine.DebugRate);
        r.Run(1);
        var first = r.Engine.DebugRate;
        Assert.StartsWith($"{0.6:0.###} XP/秒", first);
        Assert.Equal(6, r.Engine.LastRewardXp, 6);
        r.Run(1);
        Assert.Equal(0.6, r.Engine.LastRewardXp, 6);
        Assert.Equal(first, r.Engine.DebugRate);
    }

    [Fact]
    public void TimelineTracksRewardsAndLossAndRemainsBounded()
    {
        var r = new EngineRig();
        r.Run(220);
        Assert.Equal(180, r.Engine.DebugTimeline.Count);
        Assert.Contains("资料", r.Engine.DebugXp);
        r.Playing = false;
        r.Run(60);
        Assert.Contains(r.Engine.DebugTimeline, line => line.Contains("中断"));
        Assert.Contains(r.Engine.DebugTimeline, line => line.Contains("场景结束"));
    }

    [Fact]
    public void SimulatedSceneEffectsCanBeClearedWithoutReplacingRealSamples()
    {
        var r = new EngineRig { Watchers = 1, LayersWorn = 2 };
        r.Engine.DebugLayers = 11;
        r.Engine.DebugWatchers = 4;
        r.Engine.DebugDripping = 3;
        r.Run(12);
        Assert.Equal(11, r.Engine.LayersWorn);
        Assert.Equal(4, r.Engine.Status.Watchers);
        Assert.Equal(2, r.Engine.DrippingHoles.Count);
        r.Engine.DebugLayers = r.Engine.DebugWatchers = r.Engine.DebugDripping = null;
        r.Run(1);
        Assert.Equal(2, r.Engine.LayersWorn);
        Assert.Equal(1, r.Engine.Status.Watchers);
        Assert.Empty(r.Engine.DrippingHoles);
    }

    [Fact]
    public void EditingLevelAndXpKeepsProgressValidWithoutPayingLevelRewards()
    {
        var r = new EngineRig();
        r.Engine.DebugSetLevel(0);
        Assert.Equal(1, r.Save.Level);
        var required = Progression.XpToNext(1, r.Balance);
        r.Engine.DebugSetXp(required - 0.25);
        r.Engine.DebugSetLevel(1);
        Assert.Equal(required - 0.25, r.Save.Xp);
        r.Engine.DebugSetXp(required);
        Assert.Equal(2, r.Save.Level);
        Assert.Equal(0, r.Save.Xp);
        Assert.Equal(0, r.Save.Wallet.Sins);
        r.Engine.DebugSetXp(5);
        r.Engine.DebugSetLevel(r.Balance.LevelCap + 1);
        r.Engine.DebugSetXp(100);
        Assert.Equal(r.Balance.LevelCap, r.Save.Level);
        Assert.Equal(0, r.Save.Xp);
    }

    [Fact]
    public void ArousalAndStreakEditsUpdateTheirTimeAnchors()
    {
        var r = new EngineRig();
        var now = r.Now.AddDays(3);
        r.Engine.DebugSetArousal(110, now);
        Arousal.ApplyDecay(r.Save, now, r.Balance);
        Assert.Equal(100, r.Save.Arousal);
        r.Engine.DebugSetStreak(7, now);
        Progression.UpdateStreak(r.Save, now);
        Assert.Equal(7, r.Save.StreakDays);
        Progression.UpdateStreak(r.Save, now.AddDays(1));
        Assert.Equal(8, r.Save.StreakDays);
        r.Engine.DebugSetStreak(0, now);
        Progression.UpdateStreak(r.Save, now);
        Assert.Equal(1, r.Save.StreakDays);
        Assert.Equal(3, r.Host.Saves);
    }

    [Fact]
    public void ResetSoloKeepsOnlyTodaysExtraTime()
    {
        var r = new EngineRig();
        SoloBook.Spend(r.Save, r.Now, 60);
        r.Save.SoloBonusSecondsToday = SoloBook.SignSeconds;
        r.Engine.DebugResetSolo(r.Now);
        Assert.Equal(0, r.Save.SoloSecondsToday);
        Assert.Equal(SoloBook.SignSeconds, r.Save.SoloBonusSecondsToday);
        r.Engine.DebugResetSolo(r.Now.AddDays(1));
        Assert.Equal(0, r.Save.SoloBonusSecondsToday);
    }

    [Fact]
    public void ResetFatigueAppliesToTheRunningAct()
    {
        var r = new EngineRig();
        r.Balance.FatigueGraceMinutes = 0;
        r.Run(65);
        Assert.True(r.Engine.Status.Fatigue < 1);
        r.Engine.DebugClearFatigue();
        r.Run(1);
        Assert.Equal(1, r.Engine.Status.Fatigue);
    }
}
#endif
