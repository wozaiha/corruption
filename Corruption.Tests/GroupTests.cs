using System.Numerics;
using Corruption.Core;

namespace Corruption.Tests;

public class GroupCheckTests
{
    private static readonly Balance B = new();
    private static readonly PresenceTag InAct = new(Crowd.Pose, 1, 0, 0, false);

    [Fact]
    public void BesideTheLocalCharacterOrThePartner()
    {
        Assert.True(GroupCheck.IsParticipant(InAct, 2, null, B));
        Assert.True(GroupCheck.IsParticipant(InAct, 5, 2, B));
        Assert.False(GroupCheck.IsParticipant(InAct, 5, 5, B));
        Assert.False(GroupCheck.IsParticipant(InAct, 5, null, B));
    }

    [Fact]
    public void OnlyInAnActAndNotPaused()
    {
        Assert.False(GroupCheck.IsParticipant(InAct with { Pose = null }, 1, 1, B));
        Assert.False(GroupCheck.IsParticipant(InAct with { Paused = true }, 1, 1, B));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 1.15)]
    [InlineData(4, 1.3)]
    [InlineData(5, 1.45)]
    [InlineData(7, 1.45)]
    public void EachBeyondThePairAddsUpToTheCap(int participants, double factor)
        => Assert.Equal(factor, GroupCheck.Factor(participants, B), 9);
}

public class GroupSceneTests
{
    [Fact]
    public void ParticipantPausingOnTheSameSampleDoesNotEarn()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2)];
        r.Run(11);
        r.Others = [Crowd.Player("Carol C", 2, climaxes: 1, paused: true)];
        r.Run(1);
        Assert.Equal(0, r.Save.GroupClimaxes);
    }

    [Fact]
    public void BecomingThePartnerDoesNotResetTheCooldown()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2)];
        r.Run(11);
        r.Others = [r.Others[0].Climaxed()];
        r.Run(1);
        r.BobVisible = false;
        r.Run(12);
        Assert.Equal("Carol C", r.Engine.Status.Partner!.Name);
        r.Others = [r.Others[0].Climaxed()];
        r.Run(1);
        Assert.Equal(1, r.Save.GroupClimaxes);
        Assert.Equal(0, Crowd.Stat(r, GoalKind.PartnerClimaxes));
    }

    [Fact]
    public void AParticipantsClimaxPaysHalfAndNothingLands()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2)];
        r.Run(11);
        var before = Crowd.Total(r);
        r.Others = [r.Others[0].Climaxed()];
        r.Run(1);
        Assert.Equal(15, Crowd.Total(r) - before - r.Engine.LastRewardXp, 6);
        Assert.Contains("Carol C 在你身边高潮了。", r.Host.Notes);
        Assert.DoesNotContain("Carol C 高潮了。", r.Host.Notes);
        Assert.Empty(r.Host.Layers);
        Assert.Equal(0, Crowd.Stat(r, GoalKind.PartnerClimaxes));
        Assert.Equal(1, r.Save.GroupClimaxes);
        Assert.Equal(0, r.Save.Pregnancy.Conceptions);
    }

    [Fact]
    public void ThePartnersClimaxIsStillAPartners()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2)];
        r.Run(11);
        var before = Crowd.Total(r);
        r.BobTag = r.BobTag with { ClimaxCount = 1 };
        r.Run(1);
        Assert.Equal(30, Crowd.Total(r) - before - r.Engine.LastRewardXp, 6);
        Assert.Contains("Bob B 高潮了。", r.Host.Notes);
        Assert.Equal(1, Crowd.Stat(r, GoalKind.PartnerClimaxes));
        Assert.Equal(0, r.Save.GroupClimaxes);
    }

    [Fact]
    public void SomeoneJustSeenIsNotCredited()
    {
        var r = Crowd.Rig();
        r.Run(11);
        r.Others = [Crowd.Player("Carol C", 2, climaxes: 7)];
        r.Run(3);
        Assert.Equal(0, r.Save.GroupClimaxes);
    }

    [Fact]
    public void OnePerParticipantAMinute()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2)];
        r.Run(11);
        r.Others = [r.Others[0].Climaxed()];
        r.Run(5);
        r.Others = [r.Others[0].Climaxed()];
        r.Run(5);
        Assert.Equal(1, r.Save.GroupClimaxes);
        r.Run(60);
        r.Others = [r.Others[0].Climaxed()];
        r.Run(1);
        Assert.Equal(2, r.Save.GroupClimaxes);
    }

    [Fact]
    public void FourAtMostInAMinute()
    {
        var r = Crowd.Rig();
        r.Others = Enumerable.Range(0, 6).Select(i => Crowd.Player($"Extra {i}", 2 + i * 0.1)).ToList();
        r.Run(11);
        Assert.Equal(8, r.Engine.GroupSize);
        Assert.Equal(1.45, r.Engine.Status.Factors.Group, 9);
        r.Others = r.Others.Select(p => p.Climaxed()).ToList();
        r.Run(1);
        Assert.Equal(4, r.Save.GroupClimaxes);
    }

    [Fact]
    public void PausedCreditsNothing()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2)];
        r.Run(11);
        r.Engine.Pause();
        r.Others = [r.Others[0].Climaxed()];
        r.Run(1);
        Assert.Equal(0, r.Save.GroupClimaxes);
    }

    [Fact]
    public void AThirdInAnActMakesAGroupAndThePartnerStays()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2)];
        r.Run(11);
        Assert.Equal(3, r.Engine.GroupSize);
        Assert.True(r.Engine.IsGroupScene);
        Assert.Equal(r.Bob.Key, r.Engine.Status.Partner!.Key);
        Assert.True(r.Engine.IsParticipant("Carol C", "W"));
        Assert.False(r.Engine.IsParticipant("Bob B", "W"));
        Assert.Equal(1.15, r.Engine.Status.Factors.Group, 9);
    }

    [Fact]
    public void BesideThePartnerCountsToo()
    {
        var r = Crowd.Rig();
        r.BobVisible = false;
        var bob = new VisiblePlayer(r.Bob, 1, EngineRig.BobPose, r.BobTag, Body: BodyTag.Empty, Position: new Vector3(1, 0, 0));
        r.Others = [bob, Crowd.Player("Carol C", 3.5, position: new Vector3(3.5f, 0, 0))];
        r.Run(3);
        Assert.Equal(3, r.Engine.GroupSize);
    }

    [Theory]
    [InlineData(false, false, 2.0)]
    [InlineData(true, true, 2.0)]
    [InlineData(true, false, 6.0)]
    public void StandingByPausedOrFarIsNoParticipant(bool inAct, bool paused, double distance)
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", distance, inAct, paused: paused)];
        r.Run(11);
        Assert.Equal(2, r.Engine.GroupSize);
        Assert.False(r.Engine.IsGroupScene);
        Assert.Equal(1, r.Engine.Status.Factors.Group);
    }

    [Fact]
    public void LiveDpsCountsDistinctPartnersWithoutTagsAndExcludesThemFromWatchers()
    {
        var r = Crowd.Rig();
        var bob = new VisiblePlayer(r.Bob, 1, null, default);
        var carol = Crowd.Player("Carol C", 2).Player;
        var dps = new SlappyScene(bob, 1, Untagged: true, LinkedPlayers: [r.Bob, carol, carol]);
        var sample = new SceneSample(null, null, default, [], Slappy: dps);
        for (var i = 0; i < 12; i++)
            r.Engine.Sample(r.Now.AddSeconds(i), sample, partner =>
            {
                Assert.Equal(r.Bob.Key, partner?.Key);
                return r.Engine.IsParticipant(carol.Name, carol.World) ? 0 : 1;
            });
        Assert.Equal(3, r.Engine.GroupSize);
        Assert.Equal(0, r.Engine.Status.Watchers);
        Assert.Equal(1.15, r.Engine.Status.Factors.Group, 9);
        r.Engine.Sample(r.Now.AddSeconds(12), sample with { Slappy = dps with { LinkedPlayers = [r.Bob] } });
        Assert.Equal(2, r.Engine.GroupSize);
        Assert.False(r.Engine.IsParticipant(carol.Name, carol.World));
        r.Engine.Sample(r.Now.AddSeconds(13), sample with { Slappy = null });
        Assert.Equal(0, r.Engine.GroupSize);
    }

    [Fact]
    public void SoloDpsDoesNotFormAGroupWithNearbyActors()
    {
        var r = Crowd.Rig();
        var sample = new SceneSample(null, null, default, [Crowd.Player("Carol C", 2)], Slappy: new SlappyScene(null, 1));
        for (var i = 0; i < 12; i++) r.Engine.Sample(r.Now.AddSeconds(i), sample);
        Assert.True(r.Engine.IsSolo);
        Assert.Equal(0, r.Engine.GroupSize);
        Assert.Equal(1, r.Engine.Status.Factors.Group);
    }

    [Fact]
    public void SamePlayerInBothSourcesOnlyBoostsTickXpOnce()
    {
        var r = Crowd.Rig();
        var bob = new VisiblePlayer(r.Bob, 1, EngineRig.BobPose, r.BobTag);
        var carol = Crowd.Player("Carol C", 2);
        var dps = new SlappyScene(bob, 1, LinkedPlayers: [bob.Player, carol.Player]);
        var sample = new SceneSample(null, null, default, [bob, carol], Slappy: dps);
        for (var i = 0; i < 12; i++) r.Engine.Sample(r.Now.AddSeconds(i), sample);
        var factors = r.Engine.Status.Factors;
        Assert.Equal(3, r.Engine.GroupSize);
        Assert.Equal((factors with { Group = 1 }).Total * 1.15, factors.Total, 9);
    }
}

public class SharedMomentTests
{
    private static readonly DateTime T = EngineRig.T0;

    [Fact]
    public void BothWindowEdgesCountAndResetClearsPendingEvents()
    {
        var moment = new SharedMoment();
        moment.NoteRise("A", T.AddSeconds(-20));
        moment.OwnClimax(T);
        moment.NoteRise("B", T.AddSeconds(20));
        Assert.Equal(2, moment.Settle(T.AddSeconds(20), 20));
        moment.OwnClimax(T.AddSeconds(21));
        moment.Reset();
        Assert.Null(moment.Settle(T.AddSeconds(41), 20));
    }

    [Fact]
    public void ParticipantAndPartnerCreditsDoNotConsumeTheSharedReward()
    {
        var r = Rig(1);
        r.Others = [Crowd.Player("Near 0", 2)];
        Together(r);
        Assert.Equal(1, r.Save.SharedMoments);
        Assert.Equal(1, r.Save.GroupClimaxes);
        Assert.Equal(1, Crowd.Stat(r, GoalKind.PartnerClimaxes));
    }

    [Fact]
    public void ThreeTogether()
    {
        var moment = new SharedMoment();
        moment.NoteRise("Bob B@W", T.AddSeconds(-5));
        moment.OwnClimax(T);
        moment.NoteRise("Carol C@W", T.AddSeconds(12));
        Assert.Null(moment.Settle(T.AddSeconds(19), 20));
        Assert.Equal(2, moment.Settle(T.AddSeconds(20), 20));
        Assert.Null(moment.Settle(T.AddSeconds(21), 20));
    }

    [Fact]
    public void TooEarlyOrTooLateDoesNotCount()
    {
        var moment = new SharedMoment();
        moment.NoteRise("Early E@W", T.AddSeconds(-30));
        moment.NoteRise("Bob B@W", T);
        moment.OwnClimax(T);
        moment.NoteRise("Late L@W", T.AddSeconds(40));
        Assert.Equal(1, moment.Settle(T.AddSeconds(41), 20));
    }

    [Fact]
    public void OnePlayerCountsOnce()
    {
        var moment = new SharedMoment();
        moment.OwnClimax(T);
        moment.NoteRise("Bob B@W", T.AddSeconds(1));
        moment.NoteRise("Bob B@W", T.AddSeconds(15));
        Assert.Equal(1, moment.Settle(T.AddSeconds(20), 20));
    }

    /// By hand, at the top, with people around who aren't in the scene.
    private static EngineRig Rig(int around)
    {
        var r = Crowd.Rig();
        r.Save.Setup!.AutoClimax = false;
        r.Save.Arousal = 100;
        r.Others = Enumerable.Range(0, around).Select(i => Crowd.Player($"Near {i}", 10, inAct: false)).ToList();
        r.Run(11);
        return r;
    }

    /// The local climax, with Bob and everyone around climaxing a few seconds later.
    private static void Together(EngineRig r, bool bob = true)
    {
        r.Save.Arousal = 100;
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        r.Run(3);
        if (bob) r.BobTag = r.BobTag with { ClimaxCount = r.BobTag.ClimaxCount + 1 };
        r.Others = r.Others.Select(p => p.Climaxed()).ToList();
        r.Run(25);
    }

    [Fact]
    public void ThePartnerAndOneMoreMakeAMoment()
    {
        var r = Rig(1);
        var sins = r.Save.Wallet.Sins;
        Together(r);
        Assert.Equal(1, r.Save.SharedMoments);
        Assert.Equal(2, r.Save.PeakShared);
        Assert.Contains("你与另外 2 人共同高潮。+10 罪币。", r.Host.Notes);
        Assert.True(r.Save.Wallet.Sins - sins >= 10);
    }

    [Theory]
    [InlineData(1, 30)]
    [InlineData(3, 60)]
    [InlineData(5, 60)]
    public void ItPaysForEachOtherUpToFour(int around, double xp)
    {
        var paid = Rig(around);
        Together(paid);
        var unpaid = Rig(around);
        unpaid.Balance.SharedMomentXp = 0;
        Together(unpaid);
        Assert.Equal(xp, Crowd.Total(paid) - Crowd.Total(unpaid), 6);
        Assert.Equal(around + 1, paid.Save.PeakShared);
    }

    [Fact]
    public void OnlyThePartnerIsNoMoment()
    {
        var r = Rig(0);
        Together(r);
        Assert.Equal(0, r.Save.SharedMoments);
        Assert.DoesNotContain(r.Host.Notes, n => n.StartsWith("你与另外"));
    }

    [Fact]
    public void SomeoneJustSeenIsNotARise()
    {
        var r = Rig(0);
        r.Save.Arousal = 100;
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        r.BobTag = r.BobTag with { ClimaxCount = 1 };
        r.Others = [Crowd.Player("New N", 10, inAct: false, climaxes: 9)];
        r.Run(25);
        Assert.Equal(0, r.Save.SharedMoments);
    }

    [Fact]
    public void FartherThanFifteenYalmsDoesNotCount()
    {
        var r = Crowd.Rig();
        r.Save.Setup!.AutoClimax = false;
        r.Others = [Crowd.Player("Far F", 20, inAct: false)];
        r.Run(11);
        Together(r);
        Assert.Equal(0, r.Save.SharedMoments);
    }

    [Fact]
    public void ASoloClimaxStartsNone()
    {
        var r = Crowd.Rig();
        r.Save.Setup!.AutoClimax = false;
        r.BobVisible = false;
        r.Act.Solo = true;
        r.Others = [Crowd.Player("Near 0", 10, inAct: false), Crowd.Player("Near 1", 11, inAct: false)];
        r.Run(11);
        Together(r, bob: false);
        Assert.Equal(0, r.Save.SharedMoments);
    }

    [Fact]
    public void AgainWithinFifteenMinutesIsCountedAndPaysNothing()
    {
        var r = Rig(1);
        Together(r);
        r.Run(120);
        var before = r.Host.Notes.Count;
        Together(r);
        Assert.Equal(2, r.Save.SharedMoments);
        Assert.Contains("你与另外 2 人共同高潮。", r.Host.Notes.Skip(before));
        Assert.Single(r.Host.Notes, n => n.StartsWith("你与另外") && n.Contains("罪币"));

        r.Run(15 * 60);
        Together(r);
        Assert.Equal(3, r.Save.SharedMoments);
        Assert.Equal(2, r.Host.Notes.Count(n => n.StartsWith("你与另外") && n.Contains("罪币")));
    }

    [Fact]
    public void PausedItIsCountedAndPaysNothing()
    {
        var r = Rig(1);
        r.Save.Arousal = 100;
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        r.Run(3);
        r.BobTag = r.BobTag with { ClimaxCount = 1 };
        r.Others = r.Others.Select(p => p.Climaxed()).ToList();
        r.Run(2);
        r.Engine.Pause();
        r.Run(25);
        Assert.Equal(1, r.Save.SharedMoments);
        Assert.Contains("你与另外 2 人共同高潮。", r.Host.Notes);
    }

    [Fact]
    public void TheSummaryListsIt()
    {
        var r = Rig(1);
        Together(r);
        r.Playing = false;
        r.Run(40);
        Assert.Equal(1, r.Save.LastScene!.SharedMoments);
        Assert.Contains(SceneSummaries.Lines(r.Save.LastScene), l => l.Contains("共同高潮 1 次"));
    }
}

public class GroupAchievementTests
{
    private static bool Earned(string id, CharacterSave save)
    {
        var def = GoalCatalog.FindAchievement(id)!;
        return def.Progress(save) >= def.Target;
    }

    [Fact]
    public void EachIsEarnedAtItsMark()
    {
        var save = new CharacterSave();
        string[] ids = ["threes_company", "pile", "regular", "front_row", "patron", "in_chorus", "crescendo", "encore"];
        Assert.All(ids, id => Assert.False(Earned(id, save), id));

        save.PeakGroup = 3;
        Assert.True(Earned("threes_company", save));
        Assert.False(Earned("pile", save));
        save.PeakGroup = 5;
        Assert.True(Earned("pile", save));
        save.Goals.Stats[GoalKind.GroupSeconds.ToString()] = 2 * 3600;
        Assert.True(Earned("regular", save));
        save.AudienceSeconds = 30 * 60;
        Assert.True(Earned("front_row", save));
        for (var i = 0; i < 10; i++) save.Performers.Add($"p{i}");
        Assert.True(Earned("patron", save));
        save.SharedMoments = 1;
        Assert.True(Earned("in_chorus", save));
        Assert.False(Earned("encore", save));
        save.PeakShared = 4;
        Assert.True(Earned("crescendo", save));
        save.SharedMoments = 25;
        Assert.True(Earned("encore", save));
    }

    [Fact]
    public void AMomentThatPaidNothingStillEarnsInChorus()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Save.Setup!.AutoClimax = false;
        r.Save.LastSharedPaidUtc = r.Now;
        r.Others = [Crowd.Player("Near 0", 10, inAct: false)];
        r.Run(11);
        r.Save.Arousal = 100;
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        r.Run(2);
        r.BobTag = r.BobTag with { ClimaxCount = 1 };
        r.Others = [r.Others[0].Climaxed()];
        r.Run(25);
        Assert.Contains("你与另外 2 人共同高潮。", r.Host.Notes);
        Assert.Contains("in_chorus", r.Save.Goals.Achievements);
    }

    [Fact]
    public void TheGroupGoalIsOnlyForThoseWhoHaveBeenInOne()
    {
        var goal = GoalCatalog.Weekly.Single(g => g.Id == "w_group20");
        var save = new CharacterSave();
        Assert.False(goal.Eligible!(save));
        save.Goals.Stats[GoalKind.GroupSeconds.ToString()] = 10;
        Assert.True(goal.Eligible!(save));
    }

    [Fact]
    public void WeeklyProgressResetsOnTuesdayButLifetimeTimeAndRewardsPersist()
    {
        var save = new CharacterSave();
        var book = new GoalBook(save);
        var reset = ResetClock.NextWeekly(EngineRig.T0);
        book.Roll(reset.AddSeconds(-1));
        save.Goals.Weekly = [new GoalState { Id = "w_group20" }];
        book.Record(GoalKind.GroupSeconds, 1190);
        Assert.Empty(book.TakeRewards());
        book.Record(GoalKind.GroupSeconds, 10);
        var reward = Assert.Single(book.TakeRewards());
        Assert.Equal(RewardKind.Weekly, reward.Kind);
        Assert.Equal(450, reward.Xp);
        book.Record(GoalKind.GroupSeconds, 10);
        Assert.Empty(book.TakeRewards());
        book.Roll(reset);
        Assert.All(save.Goals.Weekly, goal => Assert.Equal(0, goal.Progress));
        Assert.Equal(1210, save.Goals.Stats[nameof(GoalKind.GroupSeconds)]);
    }

    [Fact]
    public void GroupThresholdsUseDistinctPeopleAndOnlyUnlockOnce()
    {
        var r = new EngineRig();
        var carol = Crowd.Player("Carol C", 2);
        r.Others = [carol, carol];
        r.Run(1);
        Assert.Equal(3, r.Save.PeakGroup);
        Assert.Contains("threes_company", r.Save.Goals.Achievements);
        Assert.DoesNotContain("pile", r.Save.Goals.Achievements);
        r.Others = [carol, Crowd.Player("Dave D", 2), Crowd.Player("Elle E", 2)];
        r.Run(2);
        Assert.Equal(5, r.Save.PeakGroup);
        Assert.Contains("pile", r.Save.Goals.Achievements);
        Assert.Single(r.Host.Notes, n => n.Contains("已解锁成就：三人成行"));
        Assert.Single(r.Host.Notes, n => n.Contains("已解锁成就：人满为患"));
    }

    [Fact]
    public void OldSaveKeepsSharedMomentsWithoutInventingGroupHistory()
    {
        var save = System.Text.Json.JsonSerializer.Deserialize<CharacterSave>("""{"SharedMoments":1,"PeakShared":2}""")!;
        Assert.Equal(0, save.PeakGroup);
        Assert.False(Earned("regular", save));
        Assert.True(Earned("in_chorus", save));
        foreach (var id in new[] { "threes_company", "pile", "regular", "in_chorus", "crescendo", "encore" })
        {
            var title = TitleCatalog.Find(id)!;
            Assert.Equal(id, title.Achievement);
            Assert.Equal(GoalCatalog.FindAchievement(id)!.Name, title.Name);
            Assert.Equal(Modifiers.None, title.Bonus);
            Assert.True(title.IsCosmetic);
        }
    }

    [Fact]
    public void TheRecordsAndTheSummary()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2), Crowd.Player("Dave D", 2.5)];
        r.Run(60);
        r.Others = [r.Others[0].Climaxed(), r.Others[1]];
        r.Run(60);
        Assert.Equal(4, r.Save.PeakGroup);
        // Goals count by the tick, and the twelfth lands a second later.
        Assert.Equal(110, Crowd.Stat(r, GoalKind.GroupSeconds));
        r.Playing = false;
        r.Run(40);
        var summary = r.Save.LastScene!;
        Assert.Equal(4, summary.PeakGroup);
        Assert.Equal(120, summary.GroupSeconds);
        Assert.Equal(1, summary.GroupClimaxes);
        var lines = SceneSummaries.Lines(summary);
        Assert.Contains("多人场景 2:00 · 最多 4 人", lines);
        Assert.Contains(lines, l => l.Contains("其他参与者高潮 1 次"));
    }
}
