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
