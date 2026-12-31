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
