#if DEBUG
using Corruption.Core;

namespace Corruption.Tests;

public class DebugProgressTests
{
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
