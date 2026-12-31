using System.Text.Json;
using Corruption.Core;

namespace Corruption.Tests;

public class EdgeChargeTests
{
    private static readonly Balance B = new();

    private static EdgeCharge Held(int seconds)
    {
        var edge = new EdgeCharge();
        for (var i = 0; i < seconds; i++) edge.Build(1, B);
        return edge;
    }

    private static void Wait(EdgeCharge edge, int seconds)
    {
        for (var i = 0; i < seconds; i++) edge.Idle(1, B);
    }

    [Fact]
    public void HalfAfterTwoAndAHalfMinutes() => Assert.Equal(0.5, Held(150).Fraction, 9);

    [Fact]
    public void StopsAtFull() => Assert.Equal(1, Held(400).Fraction);

    [Fact]
    public void AShortBreakKeepsIt()
    {
        var edge = Held(180);
        Wait(edge, 20);
        Assert.Equal(0.6, edge.Fraction, 9);
        Assert.False(edge.IsDraining);
        edge.Build(1, B);
        Wait(edge, 30);
        Assert.False(edge.IsDraining);
    }

    [Fact]
    public void ALongBreakDrainsAtTwiceTheRate()
    {
        var edge = Held(180);
        Wait(edge, 60);
        Assert.Equal(0.4, edge.Fraction, 9);
        Assert.True(edge.IsDraining);
    }

    [Fact]
    public void LeftAloneItEmpties()
    {
        var edge = Held(300);
        Wait(edge, 180);
        Assert.Equal(0, edge.Fraction);
        Assert.False(edge.IsDraining);
    }

    [Fact]
    public void BuildingAgainStopsTheDrain()
    {
        var edge = Held(180);
        Wait(edge, 45);
        edge.Build(1, B);
        Assert.False(edge.IsDraining);
        Wait(edge, 30);
        Assert.Equal((180 - 30 + 1) / 300.0, edge.Fraction, 9);
    }

    [Fact]
    public void ReleaseTakesItAll()
    {
        var edge = Held(150);
        Assert.Equal(0.5, edge.Release(), 9);
        Assert.Equal(0, edge.Fraction);
    }

    [Theory]
    [InlineData(0.4, "×1.4")]
    [InlineData(1, "×2.0")]
    [InlineData(0.25, "×1.25")]
    public void MultiplierText(double fraction, string text) => Assert.Equal(text, EdgeCharge.Multiplier(fraction));
}

public class EdgeEngineTests
{
    /// Shipped numbers, by hand, already at the top.
    private static EngineRig Holding(double arousal = 100)
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Save.Setup!.AutoClimax = false;
        r.Save.Arousal = arousal;
        // High enough that a climax never levels up, which pays Sins of its own.
        r.Save.Level = 40;
        r.Save.SeenPartners.Add(r.Bob.Key);
        r.Save.SeenActs.Add(r.Act.Key);
        foreach (var achievement in GoalCatalog.Achievements) r.Save.Goals.Achievements.Add(achievement.Id);
        return r;
    }

    [Fact]
    public void TheCumButtonIsOfferedOnlyByHandAtFullArousalInAScene()
    {
        var r = Holding();
        r.Run(15);
        Assert.True(r.Engine.CanCum(r.Now));

        r.Save.Arousal = 99;
        Assert.False(r.Engine.CanCum(r.Now));

        r.Save.Arousal = 100;
        r.Save.Paused = true;
        Assert.False(r.Engine.CanCum(r.Now));
        r.Save.Paused = false;

        Assert.Null(r.Engine.TryManualClimax(r.Now));
        Assert.False(r.Engine.CanCum(r.Now));

        var auto = new EngineRig(balance: new Balance().WithoutMoon());
        auto.Run(15);
        auto.Save.Arousal = 100;
        Assert.False(auto.Engine.CanCum(auto.Now));
    }

    private static double Total(EngineRig r)
    {
        var xp = r.Save.Xp;
        for (var level = 1; level < r.Save.Level; level++) xp += Progression.XpToNext(level, r.Balance);
        return xp;
    }

    /// What a climax now pays, in XP and Sins.
    private static (double Xp, long Sins) Climax(EngineRig r)
    {
        var xp = Total(r);
        var sins = r.Save.Wallet.Sins;
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        return (Total(r) - xp, r.Save.Wallet.Sins - sins);
    }

    [Fact]
    public void HoldingBuilds()
    {
        var r = Holding();
        r.Run(150);
        Assert.Equal(0.5, r.Engine.EdgeFraction, 9);
    }

    [Fact]
    public void NothingBelowTheLine()
    {
        var r = Holding(85);
        r.Balance.ArousalPerTick = 0;
        r.Run(120);
        Assert.Equal(0, r.Engine.EdgeFraction);
    }

    [Fact]
    public void NinetyIsNearEnough()
    {
        var r = Holding(90);
        r.Balance.ArousalPerTick = 0;
        r.Run(30);
        Assert.Equal(0.1, r.Engine.EdgeFraction, 9);
    }

    [Fact]
    public void NothingOnAutomaticClimax()
    {
        var r = Holding(95);
        r.Save.Setup!.AutoClimax = true;
        r.Balance.ArousalPerTick = 0;
        r.Run(120);
        Assert.Equal(0, r.Engine.EdgeFraction);
    }

    [Fact]
    public void NothingWithoutAScene()
    {
        var r = Holding();
        r.Playing = false;
        r.Run(120);
        Assert.Equal(0, r.Engine.EdgeFraction);
    }

    [Fact]
    public void NothingInTheRefractoryPeriod()
    {
        var r = Holding();
        r.Run(5);
        Climax(r);
        r.Save.Arousal = 100;
        r.Run(30);
        Assert.Equal(0, r.Engine.EdgeFraction);
        r.Run(60);
        Assert.True(r.Engine.EdgeFraction > 0);
    }

    [Fact]
    public void EdgerDoesNotSpeedItUp()
    {
        var r = Holding();
        r.Save.Setup!.Traits = [PersonaIds.Edger];
        r.Run(150);
        Assert.Equal(0.5, r.Engine.EdgeFraction, 9);
    }

    [Fact]
    public void AFullChargeDoublesTheClimax()
    {
        var r = Holding();
        r.Run(300);
        var (xp, sins) = Climax(r);
        Assert.Equal(120, xp, 6);
        Assert.Equal(10, sins);
        Assert.Equal(0, r.Engine.EdgeFraction);
        Assert.Contains("满蓄力，高潮经验翻倍！额外获得 60 经验、10 罪币。", r.Host.Notes);
        Assert.Equal(1, r.Save.ChargedClimaxes);
        Assert.Equal(1, r.Save.FullChargeClimaxes);
        Assert.Equal(1, r.Save.BestCharge);
    }

    [Fact]
    public void HalfAChargeAddsHalf()
    {
        var r = Holding();
        r.Run(150);
        var (xp, sins) = Climax(r);
        Assert.Equal(90, xp, 6);
        Assert.Equal(5, sins);
        Assert.Contains("蓄力 50%，额外获得 30 经验、5 罪币。", r.Host.Notes);
        Assert.Equal(1, r.Save.ChargedClimaxes);
        Assert.Equal(0, r.Save.FullChargeClimaxes);
        Assert.Equal(0.5, r.Save.BestCharge, 9);
    }

    [Fact]
    public void NoChargePaysAsBefore()
    {
        var r = Holding();
        r.Run(1);
        r.Engine.ForceEdge(0);
        var (xp, sins) = Climax(r);
        Assert.Equal(60, xp, 6);
        Assert.Equal(0, sins);
        Assert.Equal(0, r.Save.ChargedClimaxes);
        Assert.DoesNotContain(r.Host.Notes, n => n.Contains("蓄力"));
    }

    [Fact]
    public void ASoloClimaxIsDoubledFromItsHalf()
    {
        var r = Holding();
        r.BobVisible = false;
        r.Act.Solo = true;
        r.Run(300);
        Assert.Equal(1, r.Engine.EdgeFraction);
        var (xp, _) = Climax(r);
        Assert.Equal(60, xp, 6);
    }

    [Fact]
    public void DifficultyScalesWhatTheMessageSays()
    {
        var r = Holding();
        r.Save.Setup!.Difficulty = Difficulty.Relaxed;
        r.Run(300);
        var (xp, _) = Climax(r);
        Assert.Equal(180, xp, 6);
        Assert.Contains("满蓄力，高潮经验翻倍！额外获得 90 经验、10 罪币。", r.Host.Notes);
    }

    [Fact]
    public void TheTagCountsOneClimax()
    {
        var r = Holding();
        r.Run(300);
        var before = r.Host.LastTag!.Value.ClimaxCount;
        Climax(r);
        r.Run(5);
        Assert.Equal(before + 1, r.Host.LastTag!.Value.ClimaxCount);
    }

    [Fact]
    public void AShortBreakKeepsItAndALongOneDrains()
    {
        var r = Holding();
        r.Run(180);
        r.Playing = false;
        r.Run(20);
        Assert.Equal(0.6, r.Engine.EdgeFraction, 9);
        Assert.False(r.Engine.EdgeDraining);
        r.Run(40);
        Assert.Equal(0.4, r.Engine.EdgeFraction, 9);
        Assert.True(r.Engine.EdgeDraining);
    }

    [Fact]
    public void PausingClearsIt()
    {
        var r = Holding();
        r.Run(240);
        r.Engine.Pause();
        Assert.Equal(0, r.Engine.EdgeFraction);
        r.Run(5);
        Assert.Equal(0, r.Engine.EdgeFraction);
    }

    [Fact]
    public void HidingClearsIt()
    {
        var r = Holding();
        r.Run(240);
        r.Engine.SetHidden(true);
        Assert.Equal(0, r.Engine.EdgeFraction);
    }

    [Fact]
    public void SwitchingToAutomaticClearsIt()
    {
        var r = Holding();
        r.Run(240);
        r.Engine.SetAutoClimax(true);
        Assert.Equal(0, r.Engine.EdgeFraction);
    }

    [Fact]
    public void AResetClearsItAndTheRecords()
    {
        var r = Holding();
        r.Run(300);
        Climax(r);
        r.Run(120);
        r.Save.Arousal = 100;
        r.Run(60);
        Assert.True(r.Engine.EdgeFraction > 0);
        r.Engine.ResetProgress(r.Now);
        Assert.Equal(0, r.Engine.EdgeFraction);
        Assert.Equal(0, r.Save.ChargedClimaxes);
        Assert.Equal(0, r.Save.FullChargeClimaxes);
        Assert.Equal(0, r.Save.BestCharge);
    }

    [Fact]
    public void ANewSessionStartsWithNone()
    {
        var r = Holding();
        r.Run(240);
        var next = new SceneEngine(r.Save, r.Balance, r.Host);
        Assert.Equal(0, next.EdgeFraction);
    }

    [Fact]
    public void AnOlderSaveLoadsWithNoRecords()
    {
        var save = JsonSerializer.Deserialize<CharacterSave>("""{"Level":12}""")!;
        Assert.Equal(12, save.Level);
        Assert.Equal(0, save.ChargedClimaxes);
        Assert.Equal(0, save.FullChargeClimaxes);
        Assert.Equal(0, save.BestCharge);
    }

    [Fact]
    public void TheSceneSummaryKeepsTheBestEdgeAndItsXp()
    {
        var r = Holding();
        r.Run(300);
        Climax(r);
        r.Playing = false;
        r.Run(40);
        var summary = r.Save.LastScene!;
        Assert.Equal(1, summary.BestEdge);
        Assert.Equal(60, summary.EdgeXp, 6);
        Assert.Contains("最高蓄力 100% · 额外获得 60 经验", SceneSummaries.Lines(summary));
    }

    [Fact]
    public void APlainSceneHasNoEdgingLine()
    {
        var summary = new SceneSummary { VerifiedSeconds = 120, OwnClimaxes = 1 };
        Assert.DoesNotContain(SceneSummaries.Lines(summary), l => l.Contains("蓄力"));
    }
}

public class EdgeAchievementTests
{
    private static long Progress(string id, CharacterSave save) => GoalCatalog.FindAchievement(id)!.Progress(save);

    [Fact]
    public void EachIsEarnedAtItsMark()
    {
        var save = new CharacterSave { ChargedClimaxes = 1 };
        Assert.True(Progress("worth_the_wait", save) >= GoalCatalog.FindAchievement("worth_the_wait")!.Target);
        Assert.True(Progress("slow_burn", save) < GoalCatalog.FindAchievement("slow_burn")!.Target);
        save.FullChargeClimaxes = 1;
        Assert.True(Progress("slow_burn", save) >= 1);
        Assert.Equal(10, GoalCatalog.FindAchievement("patience")!.Target);
        Assert.Equal(50, GoalCatalog.FindAchievement("iron_will")!.Target);
        save.FullChargeClimaxes = 50;
        Assert.True(Progress("iron_will", save) >= 50);
    }

    [Fact]
    public void AnyChargeEarnsWorthTheWaitInTheEngine()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Save.Setup!.AutoClimax = false;
        r.Save.Arousal = 100;
        r.Run(60);
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        r.Run(2);
        Assert.Contains("worth_the_wait", r.Save.Goals.Achievements);
        Assert.DoesNotContain("slow_burn", r.Save.Goals.Achievements);
    }

    [Fact]
    public void ListedByHandOrOnceEarned()
    {
        string[] ids = ["worth_the_wait", "slow_burn", "patience", "iron_will"];
        var auto = new CharacterSave { Setup = new ProfileSetup { AutoClimax = true } };
        Assert.DoesNotContain(GoalCatalog.Shown(auto), a => ids.Contains(a.Id));

        var byHand = new CharacterSave { Setup = new ProfileSetup { AutoClimax = false } };
        var shown = GoalCatalog.Shown(byHand).Select(a => a.Id).ToList();
        Assert.Contains("worth_the_wait", shown);
        Assert.Contains("slow_burn", shown);
        Assert.DoesNotContain("patience", shown);

        auto.Goals.Achievements.Add("slow_burn");
        var earned = GoalCatalog.Shown(auto).Select(a => a.Id).ToList();
        Assert.Contains("slow_burn", earned);
        Assert.DoesNotContain("worth_the_wait", earned);
    }
}
