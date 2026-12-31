using Corruption.Core;
using System.Text.Json;

namespace Corruption.Tests;

public class SlappyDpsTests
{
    [Fact]
    public void OptInAndLivePeersOnly()
    {
        Assert.False(JsonSerializer.Deserialize<ActsFile>("{}")!.CountSlappyDps);
        Assert.Empty(SlappyDps.Read([], 0).Partners);
        Assert.Equal(new[] { 2, 4 }, SlappyDps.Read(
            [(0, 2, 0, true), (2, 0, 1, false), (4, 0, 2, false), (5, 2, 1, true),
             (0, 0, 3, true), (0, -1, 0, true)], 0).Partners.Order());
    }

    [Fact]
    public void SoloRequiresAnExplicitSelfLink()
    {
        Assert.False(SlappyDps.Read([], 0).SelfLinked);
        Assert.False(SlappyDps.Read([(2, 2, 3, true), (0, 2, 3, true)], 0).SelfLinked);
        var links = SlappyDps.Read([(0, 0, 3, true), (0, 0, 4, true)], 0);
        Assert.True(links.SelfLinked);
        Assert.Equal(new[] { 3, 4 }, links.SelfSpots.Order());
        Assert.Empty(links.Partners);
    }

    [Fact]
    public void LandingUsesDirectionAndIgnoresInitiatorAndDuplicates()
    {
        var links = SlappyDps.Read([(3, 0, 0, false), (0, 3, 1, true), (0, 3, 1, false), (3, 0, 4, true)], 3);
        var targets = links.ForPartner(0)!;
        Assert.True(targets.TryInside(false, Anatomy.Penis, Anatomy.Vagina, out var incoming));
        Assert.Equal(CreampieAim.Ass, incoming);
        Assert.True(targets.TryInside(true, Anatomy.Penis, Anatomy.Vagina, out var outgoing));
        Assert.Equal(CreampieAim.Pussy, outgoing);
        Assert.True(targets.TryInside(true, Anatomy.Penis, Anatomy.Penis, out var incompatible));
        Assert.Null(incompatible);
    }

    [Fact]
    public void LandingDoesNotGuessWhenAmbiguousOrReversed()
    {
        var links = SlappyDps.Read([(1, 0, 0, true), (1, 0, 1, false), (2, 0, 2, false), (3, 0, 5, false)], 0);
        Assert.False(links.ForPartner(1)!.TryInside(false, Anatomy.Penis, Anatomy.Vagina, out _));
        Assert.True(links.ForPartner(1)!.TryInside(true, Anatomy.Penis, Anatomy.Vagina, out var reverse));
        Assert.Null(reverse);
        Assert.True(links.ForPartner(2)!.TryInside(false, Anatomy.Penis, Anatomy.Vagina, out var mouth));
        Assert.Null(mouth);
        Assert.False(links.ForPartner(3)!.TryInside(false, Anatomy.Penis, Anatomy.Vagina, out _));
    }

    [Fact]
    public void DisplayOnlyUsesDepthForTheSameDirectionAndOpening()
    {
        var incoming = new SlappyTarget(false, 0);
        Assert.Equal("搭档 → 自己的阴道", incoming.Direction("搭档"));
        Assert.Equal("自己 → 搭档的肛门", new SlappyTarget(true, 1).Direction("搭档"));
        var measured = new Contact(false, CreampieAim.Pussy, 0.5);
        Assert.True(incoming.Matches(measured));
        Assert.False(incoming.Matches(measured with { Entering = true }));
        Assert.False(incoming.Matches(measured with { Opening = CreampieAim.Ass }));
        Assert.False(new SlappyTarget(false, 4).Matches(measured));
    }

    private static SceneSample SelfDps(float speed) => new(null, null, default, [], Slappy: new(null, speed));

    [Fact]
    public void SoloDpsUsesOneHalfRateTickEvenWithABystander()
    {
        var r = new EngineRig();
        var sample = SelfDps(0.01f) with { Visible = [new VisiblePlayer(r.Bob, 1, r.BobSeenPose, r.BobTag)] };
        r.Engine.Sample(r.Now, sample);
        r.Save.SeenActs.Add(r.Engine.Status.Act!.Key);
        r.Save.Goals.Achievements.Add("first_taste");
        for (var i = 1; i <= 10; i++) r.Engine.Sample(r.Now.AddSeconds(i), sample);
        Assert.True(r.Engine.CountingSlappyDps);
        Assert.True(r.Engine.IsSolo);
        Assert.Null(r.Engine.Status.Partner);
        Assert.Equal(3, r.Engine.Status.LastTickXp, 6);
        Assert.Equal(11, r.Save.SoloSecondsToday);
    }

    [Fact]
    public void StoppingSoloDpsBreaksTheTickAndStopsSpending()
    {
        var r = new EngineRig();
        for (var i = 0; i < 20; i++) r.Engine.Sample(r.Now.AddSeconds(i), SelfDps(i < 9 ? 1 : 0));
        Assert.False(r.Engine.IsVerified);
        Assert.Equal(9, r.Save.SoloSecondsToday);
        Assert.Equal(0, r.Save.Xp);
        for (var i = 20; i < 30; i++) r.Engine.Sample(r.Now.AddSeconds(i), SelfDps(1));
        Assert.Equal(0, r.Save.Xp);
        r.Engine.Sample(r.Now.AddSeconds(30), SelfDps(1));
        Assert.True(r.Save.Xp > 0);
    }

    [Fact]
    public void SoloDpsSharesOrdinarySoloBudgetAndDoesNotStack()
    {
        var r = new EngineRig();
        r.Act.Solo = true;
        SoloBook.Spend(r.Save, r.Now, r.Engine.SoloSecondsLeft(r.Now) - 2);
        var ordinary = SelfDps(1) with { OwnAct = r.Act };
        r.Engine.Sample(r.Now, ordinary);
        Assert.False(r.Engine.CountingSlappyDps);
        Assert.Equal(1, r.Engine.SoloSecondsLeft(r.Now));
        r.Engine.Sample(r.Now.AddSeconds(1), SelfDps(1));
        Assert.True(r.Engine.CountingSlappyDps);
        Assert.Equal(0, r.Engine.SoloSecondsLeft(r.Now));
        r.Engine.Sample(r.Now.AddSeconds(2), SelfDps(1));
        Assert.Equal(SceneFailure.SoloBudgetSpent, r.Engine.Status.Failure);
        r.Engine.Sample(r.Now.AddSeconds(3), ordinary with { Slappy = null });
        Assert.Equal(SceneFailure.SoloBudgetSpent, r.Engine.Status.Failure);
    }

    private static SceneSample Dps(EngineRig r, double distance = 1)
    {
        var bob = new VisiblePlayer(r.Bob, distance, null, r.BobTag with { Pose = null });
        return new(null, null, default, [bob], Slappy: new SlappyScene(bob, 1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ManualDpsBuildsChargeAndOnlyPairsCanLock(bool solo)
    {
        var r = new EngineRig();
        r.Engine.SetAutoClimax(false);
        r.Save.Arousal = 95;
        var sample = solo ? SelfDps(1) : Dps(r);
        for (var i = 0; i < 30; i++) r.Engine.Sample(r.Now.AddSeconds(i), sample);
        Assert.True(r.Engine.CountingSlappyDps);
        Assert.Equal(0.1, r.Engine.EdgeFraction, 9);
        r.Engine.ToggleEdgeLock();
        Assert.Equal(!solo, r.Engine.EdgeLocked);
    }

    [Theory]
    [InlineData(0.01f)]
    [InlineData(1f)]
    [InlineData(4f)]
    public void ZeroSpeedHalvesTickXpAndPositiveSpeedRestoresFullXp(float speed)
    {
        var r = new EngineRig();
        var sample = Dps(r);
        var pair = sample.Slappy!.Value;
        sample = sample with { Slappy = pair with { Speed = speed } };
        var paused = sample with { Slappy = pair with { Speed = 0 } };
        r.Engine.Sample(r.Now, paused);
        r.Save.SeenActs.Add(r.Engine.Status.Act!.Key);
        r.Save.SeenPartners.Add(r.Bob.Key);
        r.Save.Goals.Achievements.Add("first_taste");
        for (var i = 1; i <= 10; i++) r.Engine.Sample(r.Now.AddSeconds(i), paused);
        Assert.Equal(3, r.Save.Xp, 6);
        Assert.Equal(0.5, r.Engine.Status.Factors.SlappyDps);
        Assert.False(r.Engine.IsSolo);
        for (var i = 11; i <= 20; i++) r.Engine.Sample(r.Now.AddSeconds(i), sample);
        Assert.Equal(9, r.Save.Xp, 6);
        Assert.Equal(1, r.Engine.Status.Factors.SlappyDps);
    }

    [Fact]
    public void ZeroSpeedHalvesOnlyPeriodicXp()
    {
        var r = new EngineRig();
        var full = new EngineRig();
        var sample = Dps(r);
        sample = sample with { Slappy = new SlappyScene(sample.Visible[0], 0) };
        var playing = Dps(full);
        for (var i = 0; i <= 10; i++)
        {
            r.Engine.Sample(r.Now.AddSeconds(i), sample);
            full.Engine.Sample(full.Now.AddSeconds(i), playing);
        }
        Assert.Equal(3, full.Engine.Status.LastTickXp - r.Engine.Status.LastTickXp, 6);
        Assert.Equal(full.Save.Arousal, r.Save.Arousal);
        Assert.Equal(full.Save.Wallet.Sins, r.Save.Wallet.Sins);
    }

    [Fact]
    public void HalfRateDpsDoesNotOverrideAnOrdinaryDuo()
    {
        var r = new EngineRig();
        var sample = Dps(r);
        var other = new PeerRecord { Name = "Other", World = "W" };
        sample = sample with { OwnAct = r.Act, Slappy = sample.Slappy!.Value with { Speed = 0 },
            Visible = [.. sample.Visible, new VisiblePlayer(other, 2, r.BobSeenPose, r.BobTag)] };
        for (var i = 0; i <= 10; i++) r.Engine.Sample(r.Now.AddSeconds(i), sample);
        Assert.True(r.Save.Xp > 0);
        Assert.Equal(other.Key, r.Engine.Status.Partner!.Key);
        Assert.Equal(1, r.Engine.Status.Factors.SlappyDps);
    }

    [Fact]
    public void SwitchingDpsPartnerRestartsTheTick()
    {
        var r = new EngineRig();
        var sample = Dps(r);
        var pair = sample.Slappy!.Value;
        var next = pair.Partner!.Value with { Player = new PeerRecord { Name = "Other", World = "W" } };
        var changed = sample with { Visible = [next], Slappy = pair with { Partner = next } };
        for (var i = 0; i < 19; i++) r.Engine.Sample(r.Now.AddSeconds(i), i < 9 ? sample : changed);
        Assert.Equal(0, r.Save.Xp);
        r.Engine.Sample(r.Now.AddSeconds(19), changed);
        Assert.True(r.Save.Xp > 0);
    }

    [Fact]
    public void TaggedDpsRequiresTheActualPartnerInVisible()
    {
        var r = new EngineRig();
        var other = new PeerRecord { Name = "Other", World = "W" };
        var sample = Dps(r) with { Visible = [new VisiblePlayer(other, 1, null, r.BobTag)] };
        for (var i = 0; i <= 10; i++) r.Engine.Sample(r.Now.AddSeconds(i), sample);
        Assert.False(r.Engine.IsVerified);
        Assert.Equal(0, r.Save.Xp);
    }

    [Fact]
    public void PositiveSpeedTaggedPartnerEarnsDuoOnlyAfterContinuousDps()
    {
        var r = new EngineRig();
        var sample = Dps(r);
        r.Engine.Sample(r.Now, sample);
        r.Save.SeenActs.Add(r.Engine.Status.Act!.Key);
        r.Save.SeenPartners.Add(r.Bob.Key);
        r.Save.Goals.Achievements.Add("first_taste");
        for (var i = 1; i <= 20; i++)
            r.Engine.Sample(r.Now.AddSeconds(i), i == 9 ? sample with { Slappy = null } : sample);
        Assert.Equal(6, r.Save.Xp, 6);
        Assert.False(r.Engine.IsSolo);
        Assert.Equal(r.Bob.Key, r.Engine.Status.Partner!.Key);
        Assert.Null(r.Host.LastTag!.Value.Pose);
        r.Engine.Sample(r.Now.AddSeconds(21), sample with { Slappy = null });
        Assert.False(r.Engine.IsVerified);
    }

    [Fact]
    public void RealActAndDpsUseOneTickWithTheActualPartner()
    {
        var r = new EngineRig();
        var other = new PeerRecord { Name = "Closer", World = "W" };
        var sample = Dps(r);
        sample = sample with { OwnAct = r.Act, Visible = [.. sample.Visible, new VisiblePlayer(other, 0.5, r.BobSeenPose, r.BobTag)] };
        r.Save.SeenActs.Add(r.Act.Key);
        r.Save.SeenPartners.Add(r.Bob.Key);
        r.Save.Goals.Achievements.UnionWith(["first_taste", "threes_company"]);
        for (var i = 0; i <= 10; i++) r.Engine.Sample(r.Now.AddSeconds(i), sample);
        Assert.Equal(3, r.Engine.GroupSize);
        Assert.Equal(10, Crowd.Stat(r, GoalKind.GroupSeconds));
        Assert.Equal(6 * 1.15, r.Save.Xp, 6);
        Assert.Same(r.Act, r.Engine.Status.Act);
        Assert.Equal(r.Bob.Key, r.Engine.Status.Partner!.Key);
        Assert.Equal(r.Act.Pose, r.Host.LastTag!.Value.Pose);
    }

    [Fact]
    public void DpsStillHonorsRangeExclusionPauseAndHidden()
    {
        var r = new EngineRig();
        var sample = Dps(r);
        r.Engine.Sample(r.Now, Dps(r, 4));
        Assert.False(r.Engine.IsVerified);
        r.Engine.Sample(r.Now.AddSeconds(1), sample with { Exclusion = Exclusion.Lalafell });
        Assert.False(r.Engine.IsVerified);
        r.Save.Paused = true;
        r.Engine.Sample(r.Now.AddSeconds(2), sample);
        Assert.Equal(SceneFailure.Paused, r.Engine.Status.Failure);
        r.Save.Paused = false;
        r.Save.Hidden = true;
        r.Engine.Sample(r.Now.AddSeconds(3), sample);
        Assert.Equal(SceneFailure.Hidden, r.Engine.Status.Failure);
    }

    [Theory]
    [InlineData(0, false, false, false)]
    [InlineData(0, true, false, true)]
    [InlineData(1, true, false, false)]
    [InlineData(1, true, true, true)]
    public void UntaggedFillRewardsOnceAndHonorsPregnancySettings(int spot, bool allow, bool anal, bool conceived)
    {
        var r = new EngineRig(new FixedRandom(0.01), new Balance().WithoutMoon());
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 5, r.Now);
        r.Save.Pregnancy.AllowUntaggedBreeders = allow;
        r.Save.Pregnancy.AnalCanConceive = anal;
        var hole = spot == 0 ? CreampieAim.Pussy : CreampieAim.Ass;
        r.Engine.SlappyOnly = true;
        var link = new SlappyScene(new VisiblePlayer(r.Bob, 1, null, default), 1, true, 8, [(r.Bob, hole)]);
        for (var i = 0; i <= 19; i++)
        {
            var heart = i is >= 11 and <= 13 or >= 15 and <= 17 ? 0 : 8;
            r.Engine.Sample(r.Now.AddSeconds(i), new SceneSample(null, null, default, [], Slappy: link with { Heart = heart }));
            if (i == 10) Assert.Empty(r.Save.CreampiePartners);
        }
        Assert.True(r.Engine.IsVerified);
        Assert.Equal(1, r.Save.Goals.Stats["PartnerClimaxes"]);
        Assert.Equal(1, r.Save.Goals.Stats["Creampies"]);
        Assert.Equal(conceived, PregnancyBook.IsPregnant(r.Save.Pregnancy));
        Assert.Empty(r.Host.Creampies);
    }

    [Fact]
    public void AmbiguousOrInterruptedLinksCannotInheritEmptySamples()
    {
        var r = new EngineRig();
        var sample = Dps(r);
        r.Engine.SlappyOnly = true;
        var pair = sample.Slappy!.Value with { Heart = 0, Incoming = [(r.Bob, CreampieAim.Pussy)] };
        for (var i = 0; i <= 18; i++)
        {
            var state = i switch
            {
                11 => pair with { Heart = 8, Incoming = [(r.Bob, CreampieAim.Pussy), (r.Bob, CreampieAim.Ass)] },
                15 => pair with { Heart = null },
                18 => pair with { Heart = 8 },
                _ => pair,
            };
            r.Engine.Sample(r.Now.AddSeconds(i), sample with { Slappy = state });
        }
        Assert.Empty(r.Save.CreampiePartners);
        Assert.Equal(0, r.Save.Goals.Stats.GetValueOrDefault("PartnerClimaxes"));
    }

    [Fact]
    public void CorrCountWinsOverSimultaneousFill()
    {
        var r = new EngineRig();
        var sample = Dps(r);
        for (var i = 0; i <= 12; i++)
        {
            var bob = sample.Visible[0] with { Tag = r.BobTag with { ClimaxCount = i >= 11 ? 1 : 0 } };
            var pair = new SlappyScene(bob, 1, Heart: i >= 11 ? 8 : 0, Incoming: [(r.Bob, CreampieAim.Pussy)]);
            r.Engine.Sample(r.Now.AddSeconds(i), sample with { Visible = [bob], Slappy = pair });
        }
        Assert.Equal(1, r.Save.Goals.Stats["PartnerClimaxes"]);
        Assert.Empty(r.Save.CreampiePartners);
    }
}
