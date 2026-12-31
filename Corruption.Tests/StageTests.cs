using System.Numerics;
using Corruption.Core;

namespace Corruption.Tests;

/// Helpers for scenes with more people than a pair.
public static class Crowd
{
    public static readonly PoseKey Pose = new(51, 0);

    public static VisiblePlayer Player(string name, double distance, bool inAct = true, int climaxes = 0, bool paused = false,
        bool onStage = false, Vector3? position = null)
        => new(new PeerRecord { Name = name, World = "W" }, distance, inAct ? Pose : null,
            new PresenceTag(inAct ? Pose : null, 1, 0, climaxes, paused), OnStage: onStage, Position: position);

    public static VisiblePlayer Climaxed(this VisiblePlayer p) => p with { Tag = p.Tag with { ClimaxCount = p.Tag.ClimaxCount + 1 } };

    /// Shipped numbers, nothing left to unlock, and a level high enough that nothing levels up mid-test.
    public static EngineRig Rig()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Save.SeenPartners.Add(r.Bob.Key);
        r.Save.SeenActs.Add(r.Act.Key);
        r.Save.Level = 40;
        foreach (var achievement in GoalCatalog.Achievements) r.Save.Goals.Achievements.Add(achievement.Id);
        return r;
    }

    public static double Total(EngineRig r)
    {
        var xp = r.Save.Xp;
        for (var level = 1; level < r.Save.Level; level++) xp += Progression.XpToNext(level, r.Balance);
        return xp;
    }

    public static long Stat(EngineRig r, GoalKind kind) => r.Save.Goals.Stats.GetValueOrDefault(kind.ToString());
}

public class StageTests
{
    [Fact]
    public void TheTagIsItsOwnWholeMessage()
    {
        Assert.True(StageTag.Parse("S1"));
        Assert.False(StageTag.Parse(null));
        Assert.False(StageTag.Parse(""));
        Assert.False(StageTag.Parse("S2"));
        Assert.False(StageTag.Parse("S1|x"));
    }

    [Fact]
    public void OnAndOff()
    {
        var r = Crowd.Rig();
        r.Run(1);
        Assert.False(r.Engine.OnStage);
        Assert.Empty(r.Host.StageTags);
        Assert.StartsWith("已登台", r.Engine.ToggleStage());
        r.Run(2);
        Assert.True(r.Engine.OnStage);
        Assert.Equal(["S1"], r.Host.StageTags);
        Assert.True(r.Engine.OwnPlate.OnStage);
        Assert.Equal("已离开舞台。", r.Engine.ToggleStage());
        r.Run(2);
        Assert.Equal(["S1", null], r.Host.StageTags);
        Assert.False(r.Engine.OwnPlate.OnStage);
    }

    [Fact]
    public void PausingLeavesTheStage()
    {
        var r = Crowd.Rig();
        r.Engine.ToggleStage();
        r.Run(2);
        r.Engine.Pause();
        Assert.False(r.Engine.OnStage);
        r.Run(1);
        Assert.Null(r.Host.StageTags[^1]);
        Assert.StartsWith("你已暂停", r.Engine.ToggleStage());
        Assert.False(r.Engine.OnStage);
    }

    [Fact]
    public void HidingLeavesTheStage()
    {
        var r = Crowd.Rig();
        r.Engine.ToggleStage();
        r.Run(2);
        r.Engine.SetHidden(true);
        Assert.False(r.Engine.OnStage);
        r.Run(1);
        Assert.Null(r.Host.StageTags[^1]);
        Assert.StartsWith("隐藏状态", r.Engine.ToggleStage());
    }

    [Fact]
    public void ANewSessionStartsOffStage()
    {
        var r = Crowd.Rig();
        r.Engine.ToggleStage();
        r.Run(2);
        Assert.False(new SceneEngine(r.Save, r.Balance, r.Host).OnStage);
    }

    [Fact]
    public void ItChangesNothingAboutThePerformersOwnScene()
    {
        var plain = Crowd.Rig();
        plain.Run(60);
        var staged = Crowd.Rig();
        staged.Engine.ToggleStage();
        staged.Run(60);
        Assert.Equal(Crowd.Total(plain), Crowd.Total(staged), 6);
        Assert.Equal(plain.Save.Arousal, staged.Save.Arousal, 9);
    }

    [Fact]
    public void ATagThatCouldNotBeWrittenIsTriedAgain()
    {
        var r = Crowd.Rig();
        r.Host.TagsWork = false;
        r.Engine.ToggleStage();
        r.Run(2);
        r.Host.TagsWork = true;
        r.Run(1);
        Assert.Equal(["S1"], r.Host.StageTags);
    }

    [Fact]
    public void ThePlateCarriesTheMarkerOnlyInItsText()
    {
        var values = new PlateValues(30, 70, OnStage: true);
        Assert.Equal("Lv 30 · 表演中", PlateComposer.Compose("Lv {level}", values).Text);
        Assert.Equal("表演中", PlateComposer.Compose("", values).Text);
        Assert.Equal("Lv 30", PlateComposer.Compose("Lv {level}", values with { OnStage = false }).Text);
        Assert.Null(PlateComposer.TitleOnly(values));
        Assert.Equal("", PlateComposer.TitleOnly(values with { TitleId = "lv_10" })!.Text);
    }

    [Fact]
    public void ANearbyPerformersPlateSaysSo()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 10, onStage: true)];
        r.Run(1);
        Assert.True(r.Engine.PlateOf(r.Others[0].Player)!.Value.OnStage);
        Assert.False(r.Engine.PlateOf(r.Bob)!.Value.OnStage);
        r.Others = [Crowd.Player("Carol C", 10)];
        r.Run(1);
        Assert.False(r.Engine.PlateOf(r.Others[0].Player)!.Value.OnStage);
    }
}

public class AudienceTests
{
    private static readonly Balance B = new();

    /// Not in a scene, watching Carol on stage.
    private static EngineRig Watching(bool onStage = true, bool inAct = true, bool paused = false)
    {
        var r = Crowd.Rig();
        r.Save.Level = 1;
        r.Playing = false;
        r.BobVisible = false;
        r.Others = [Crowd.Player("Carol C", 12, inAct, paused: paused, onStage: onStage)];
        r.Performer = r.Others[0].Player;
        // The first second pays the daily check-in, which isn't the audience's.
        r.Run(1);
        r.Save.AudienceSecondsToday = 0;
        r.Save.AudienceSeconds = 0;
        return r;
    }

    [Fact]
    public void TargetingFromFarOrFacingFromClose()
    {
        var performer = new Vector3(0, 0, 12);
        Assert.True(AudienceCheck.IsWatching(Vector3.Zero, MathF.PI, true, performer, B));
        Assert.False(AudienceCheck.IsWatching(Vector3.Zero, 0, true, new Vector3(0, 0, 16), B));
        // Six yalms away: facing it counts, back turned doesn't.
        Assert.True(AudienceCheck.IsWatching(Vector3.Zero, 0, false, new Vector3(0, 0, 6), B));
        Assert.False(AudienceCheck.IsWatching(Vector3.Zero, MathF.PI, false, new Vector3(0, 0, 6), B));
        Assert.False(AudienceCheck.IsWatching(Vector3.Zero, 0, false, performer, B));
    }

    [Fact]
    public void PerformingNeedsTheStageAndAnAct()
    {
        var tag = new PresenceTag(Crowd.Pose, 1, 0, 0, false);
        Assert.True(AudienceCheck.IsPerforming(true, tag));
        Assert.False(AudienceCheck.IsPerforming(false, tag));
        Assert.False(AudienceCheck.IsPerforming(true, tag with { Pose = null }));
        Assert.False(AudienceCheck.IsPerforming(true, tag with { Paused = true }));
    }

    [Fact]
    public void ATickPaysAQuarterAndHalfTheArousal()
    {
        var r = Watching();
        var before = Crowd.Total(r);
        r.Run(10);
        Assert.Equal("Carol C", r.Engine.Audience!.Value.Performer.Name);
        Assert.Equal(1.5, Crowd.Total(r) - before, 6);
        Assert.Equal(0.75, r.Save.Arousal, 6);
        Assert.Equal(10, r.Save.AudienceSeconds);
        Assert.Equal(30 * 60 - 10, r.Engine.Audience!.Value.SecondsLeft);
    }

    [Fact]
    public void ItIsNoSceneTimeAndPaysNoSins()
    {
        var r = Watching();
        var sins = r.Save.Wallet.Sins;
        r.Run(120);
        Assert.Equal(0, Crowd.Stat(r, GoalKind.SceneSeconds));
        Assert.Equal(sins, r.Save.Wallet.Sins);
        Assert.Equal(SceneState.Idle, r.Engine.Status.State);
        Assert.Null(r.Save.LastScene);
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void OnlyAPerformerWhoIsPerforming(bool onStage, bool inAct, bool paused)
    {
        var r = Watching(onStage, inAct, paused);
        var before = Crowd.Total(r);
        r.Run(30);
        Assert.Null(r.Engine.Audience);
        Assert.Equal(before, Crowd.Total(r));
        Assert.Equal(0, r.Save.AudienceSeconds);
    }

    [Fact]
    public void NotWatchingIsNotInTheAudience()
    {
        var r = Watching();
        r.Performer = null;
        r.Run(30);
        Assert.Null(r.Engine.Audience);
        Assert.Equal(0, r.Save.AudienceSeconds);
    }

    [Fact]
    public void BusyWithAnOwnSceneIsNotInTheAudience()
    {
        var r = Watching();
        r.Playing = true;
        r.BobVisible = true;
        r.Run(30);
        Assert.True(r.Engine.IsVerified);
        Assert.Null(r.Engine.Audience);
        Assert.Equal(0, r.Save.AudienceSeconds);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void PausedOrHiddenEarnsNothing(bool paused, bool hidden)
    {
        var r = Watching();
        if (paused) r.Engine.Pause();
        if (hidden) r.Engine.SetHidden(true);
        var before = Crowd.Total(r);
        r.Run(30);
        Assert.Null(r.Engine.Audience);
        Assert.Equal(before, Crowd.Total(r));
    }

    [Fact]
    public void ArousalStopsShortOfAClimax()
    {
        var r = Watching();
        r.Save.Setup!.AutoClimax = true;
        r.Save.Arousal = 98.5;
        r.Run(300);
        Assert.Equal(99, r.Save.Arousal);
        Assert.DoesNotContain("你高潮了。", r.Host.Notes);
        Assert.NotNull(r.Engine.ClimaxRefusal(r.Now));
    }

    [Fact]
    public void AudienceBudgetRollsOverAtFifteenUtc()
    {
        var reset = new DateTime(2027, 1, 2, 15, 0, 0, DateTimeKind.Utc);
        var save = new CharacterSave { SoloSecondsToday = 45 };
        AudienceBook.Spend(save, reset.AddSeconds(-2), 1800);
        Assert.Equal(0, AudienceBook.SecondsLeft(save, reset.AddSeconds(-1), B));
        Assert.Equal(1800, AudienceBook.SecondsLeft(save, reset, B));
        AudienceBook.Spend(save, reset);
        Assert.Equal(1799, AudienceBook.SecondsLeft(save, reset.AddHours(23), B));
        Assert.Equal(1801, save.AudienceSeconds);
        Assert.Equal(45, save.SoloSecondsToday);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DpsCannotAlsoSpendAudienceTime(bool solo)
    {
        var r = Watching();
        var performer = r.Others[0];
        var bob = new VisiblePlayer(r.Bob, 1, null, r.BobTag);
        var sample = new SceneSample(null, null, default, [bob, performer],
            Slappy: new(solo ? null : bob, 1), Performer: performer.Player);
        for (int i = 0; i < 15; i++) r.Engine.Sample(r.Now.AddSeconds(i), sample);
        Assert.True(r.Engine.CountingSlappyDps);
        Assert.Null(r.Engine.Audience);
        Assert.Equal(0, r.Save.AudienceSecondsToday);
    }

    [Fact]
    public void ThirtyMinutesADay()
    {
        var r = Watching();
        r.Run(30 * 60);
        var after = Crowd.Total(r);
        var arousal = r.Save.Arousal;
        r.Run(60);
        Assert.Equal(after, Crowd.Total(r));
        Assert.True(r.Save.Arousal <= arousal);
        Assert.Equal(0, r.Engine.Audience!.Value.SecondsLeft);
        Assert.Equal(30 * 60, r.Save.AudienceSeconds);

        r.Now = r.Now.Date.AddHours(15);
        r.Run(10);
        Assert.True(Crowd.Total(r) > after);
        Assert.True(r.Engine.Audience!.Value.SecondsLeft > 0);
    }

    [Fact]
    public void EachPerformerIsCountedOnce()
    {
        var r = Watching();
        r.Run(20);
        r.Others = [Crowd.Player("Dave D", 12, onStage: true)];
        r.Performer = r.Others[0].Player;
        r.Run(20);
        r.Others = [Crowd.Player("Carol C", 12, onStage: true)];
        r.Performer = r.Others[0].Player;
        r.Run(20);
        Assert.Equal(2, r.Save.Performers.Count);
        Assert.DoesNotContain(r.Save.Performers, p => p.Contains("Carol"));
    }
}
