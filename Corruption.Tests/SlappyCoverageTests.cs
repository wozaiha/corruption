using Corruption.Core;

namespace Corruption.Tests;

public class SlappyCoverageTests
{
    private readonly EngineRig r = new();
    private long Count(string key) => r.Save.Goals.Stats.GetValueOrDefault(key);
    private void Sample(int second, bool fire = false, int points = 0, int existing = 10)
    {
        r.Engine.SelectFluidSource(FluidSource.Slappy);
        var bob = new VisiblePlayer(r.Bob, 1, null, r.BobTag);
        r.Engine.Sample(r.Now.AddSeconds(second), new SceneSample(null, null, default, [bob],
            Slappy: new(bob, 1, Heart: 4), Coverage: new(existing, 0),
            Shots: fire ? [new(r.Bob, false)] : null, Landings: new Dictionary<string,int> { [r.Bob.Key] = points }));
    }

    [Theory]
    [InlineData(false, 30)]
    [InlineData(true, 60)]
    public void AwardUsesDefaultLayerXpOncePerPartner(bool magnet, double reward)
    {
        var control = new SlappyCoverageTests();
        r.Balance.LayerXp = control.r.Balance.LayerXp = new Balance().LayerXp;
        r.Save.Level = control.r.Save.Level = 50;
        if (magnet) r.Save.Effects[ItemIds.CumMagnet] = new() { UsesLeft = 3 };
        for (var i = 0; i <= 24; i++)
        {
            Sample(i, i is 12 or 22, i is 13 or 23 ? 5 : 0);
            control.Sample(i, i is 12 or 22);
        }
        Assert.Equal(reward, r.Save.Xp - control.r.Save.Xp, 6);
        Assert.Equal(49, r.Engine.SurfaceCooldown(r.Bob.Key, r.Now.AddSeconds(24)));
    }

    [Fact]
    public void ThreeBurstsPayOnceDuringCooldownAndMagnetDoesNotFakeABurst()
    {
        r.Save.Effects[ItemIds.CumMagnet] = new() { UsesLeft = 3 };
        for (int i = 0; i <= 34; i++)
            Sample(i, i is 12 or 22 or 32, i is 13 or 23 or 33 ? 4 : i is 14 or 24 or 34 ? 1 : 0);
        Assert.Equal(4, Count("LayersReceived"));
        Assert.Equal(1, Count("FullBodyLayers"));
        Assert.Equal(2, r.Save.Effects[ItemIds.CumMagnet].UsesLeft);
        for (int i = 35; i <= 74; i++) Sample(i, i == 74, i == 74 ? 5 : 0);
        Assert.Equal(6, Count("LayersReceived"));
        Assert.Equal(1, r.Save.Effects[ItemIds.CumMagnet].UsesLeft);
    }

    [Fact]
    public void SnapshotAloneCannotReplayAndCleanStartNeedsOnePoint()
    {
        for (int i = 0; i <= 12; i++) Sample(i, existing: 0);
        Sample(13, true, 1);
        Sample(14, false, 30);
        Assert.Equal(1, Count("LayersReceived"));
        for (int i = 15; i <= 30; i++) Sample(i, i == 20, i == 21 ? 4 : i == 26 ? 10 : 0);
        Assert.Equal(1, Count("LayersReceived"));
    }

    [Fact]
    public void ConcurrentPartnersHaveSeparateWindowsAndBystandersNeverCount()
    {
        for (var i = 0; i < 12; i++) Sample(i);
        var other = new PeerRecord { Name = "Other", World = "W" };
        var bystander = new PeerRecord { Name = "Nearby", World = "W" };
        var bob = new VisiblePlayer(r.Bob, 1, null, r.BobTag);
        var input = new SceneSample(null, null, default, [bob],
            Slappy: new(bob, 1, Heart: 4, LinkedPlayers: [r.Bob, other]), Coverage: new(10, 0),
            Shots: [new(other, false), new(bystander, false), new(r.Bob, false)],
            Landings: new Dictionary<string,int> { [other.Key] = 5, [bystander.Key] = 10, [r.Bob.Key] = 4 });
        r.Engine.Sample(r.Now.AddSeconds(12), input);
        Assert.Equal(1, Count("LayersReceived"));
        r.Engine.Sample(r.Now.AddSeconds(13), input);
        Assert.Equal(2, Count("LayersReceived"));
        Assert.Equal(2, r.Engine.RecentCoats);
    }

    [Fact]
    public void RegionalGoalsUseRawScoresAndTitleOnlyWeightsBonus()
    {
        r.Engine.SelectFluidSource(FluidSource.Slappy);
        r.Save.Titles.Unlocked.Add("glazed");
        r.Save.Titles.Equipped = "glazed";
        var input = new SceneSample(null, null, default, [], SlappyHeart: 4, Coverage: new(30, 0, 10, SkinRegion.Face));
        r.Engine.Sample(r.Now, input);
        Assert.Equal(.12, r.Engine.FluidBonus.Surface, 6);
        Assert.Equal(0, r.Save.Glazed);
        Assert.Equal(0, r.Save.HeadToToe);
        r.Engine.Sample(r.Now.AddSeconds(1), input with { Coverage = new(30, 0, 15, SkinRegion.All) });
        Assert.Equal(1, r.Save.Glazed);
        Assert.Equal(1, r.Save.HeadToToe);
    }

    [Fact]
    public void ContactGoalsHonorZeroDepthAndPartner()
    {
        var bones = new ContactState(new(false, ContactAim.Mouth, .9), 61, 1, true);
        SlappyDepth depth = new("A", new(false, 2), 0);
        Assert.Equal(bones, SlappyDepth.ForGoals(bones, [depth], "B"));
        Assert.Null(SlappyDepth.ForGoals(bones, [depth], "A").Contact);
        var tally = new ContactTally();
        tally.Add(SlappyDepth.ForGoals(ContactState.None, [depth with { Cm = 15 }], "A"));
        var tick = tally.Take();
        Assert.True(tick.IsDeep);
        Assert.Equal(ContactAim.Mouth, tick.Opening);
        Assert.False(tick.IsFast);
    }
}
