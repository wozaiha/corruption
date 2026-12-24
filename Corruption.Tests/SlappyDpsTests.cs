using Corruption.Core;
using System.Text.Json;

namespace Corruption.Tests;

public class SlappyDpsTests
{
    // Match the field names and visibility of GrabbySlappy 0.1.1885 without loading its assembly.
    private sealed class Remote(nint owner, nint actor)
    {
        public nint Owner = owner;
        public nint BoundActor = actor;
    }

    private sealed class Slappy
    {
        private readonly Dictionary<string, Remote> remotes = new()
        {
            ["bob"] = new(2, 2), ["copy"] = new(3, 4), ["other"] = new(5, 5),
        };
        private readonly (nint, nint, int, object?)[] dpsNow =
            [(1, 2, 0, null), (2, 1, 1, null), (3, 1, 2, null), (5, 2, 1, null), (1, 1, 3, null), (1, 6, 0, null)];
    }

    [Fact]
    public void OptInAndLivePeersOnly()
    {
        Assert.False(JsonSerializer.Deserialize<ActsFile>("{}")!.CountSlappyDps);
        Assert.Null(SlappyDps.Partners(new object(), 1, out var readable));
        Assert.False(readable);
        var slappy = new Slappy();
        Assert.Equal(new nint[] { 2, 4 }, SlappyDps.Partners(slappy, 1, out readable)!.Order());
        Assert.True(readable);
        Assert.Null(SlappyDps.Partners(slappy, 7, out readable));
        Assert.True(readable);
        Assert.Empty(SlappyDps.Partners(slappy, 6, out readable)!);
        Assert.True(readable);
    }

    private static SlappyFrame Frame(float time) => new("emote/j_pose01_loop", "mod.pap", time, 2, true);

    private static SceneSample Dps(EngineRig r, double distance = 1)
    {
        var bob = new VisiblePlayer(r.Bob, distance, null, r.BobTag with { Pose = null });
        var playing = new SlappyPlayback(Frame(0.2f), Frame(0.5f));
        return new(null, null, default, [bob], Slappy: new SlappyScene(bob, playing, playing));
    }

    [Theory]
    [InlineData("resident/idle", false, false, false)]
    [InlineData("resident/idle", true, false, false)]
    [InlineData("resident/idle", true, true, true)]
    [InlineData("move/run", true, false, false)]
    [InlineData("emote/jmn_loop", false, false, false)]
    [InlineData("emote/s_pose01_loop", false, false, false)]
    [InlineData("emote/bed_liedown", false, false, false)]
    [InlineData("emote/j_pose01_loop", true, false, true)]
    [InlineData("emote/dance12_loop", false, false, true)]
    public void FiltersIdleAndOriginalPoses(string key, bool redirected, bool held, bool expected)
        => Assert.Equal(expected, SlappyFrame.IsAnimation(key, redirected, held));

    [Fact]
    public void PlaybackRequiresTwoReadableSamplesOfTheSameAnimation()
    {
        Assert.Null(SlappyFrame.Read(new object(), 1));
        Assert.True(new SlappyPlayback(Frame(1.9f), Frame(0.2f)).Playing);
        Assert.False(new SlappyPlayback(Frame(2), Frame(0)).Playing);
        Assert.False(new SlappyPlayback(null, Frame(1)).Playing);
        Assert.False(new SlappyPlayback(Frame(0), null).Playing);
        Assert.False(new SlappyPlayback(Frame(0), Frame(1) with { File = "other.pap" }).Playing);
        Assert.False(new SlappyPlayback(Frame(0), Frame(1) with { Eligible = false }).Playing);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void PausedTimelineHalvesTickXpAndResumingRestoresFullXp(bool freezeSelf, bool freezeOther)
    {
        var r = new EngineRig();
        var sample = Dps(r);
        var pair = sample.Slappy!.Value;
        var frozen = new SlappyPlayback(Frame(1), Frame(1));
        var paused = sample with { Slappy = pair with {
            Self = freezeSelf ? frozen : pair.Self, Other = freezeOther ? frozen : pair.Other } };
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
    public void MissingTimelinesHalveOnlyPeriodicXp()
    {
        var r = new EngineRig();
        var full = new EngineRig();
        var sample = Dps(r);
        sample = sample with { Slappy = new SlappyScene(sample.Visible[0], default, default) };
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
        sample = sample with { OwnAct = r.Act, Slappy = sample.Slappy!.Value with { Self = default },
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
        var next = pair.Partner with { Player = new PeerRecord { Name = "Other", World = "W" } };
        var changed = sample with { Visible = [next], Slappy = pair with { Partner = next } };
        for (var i = 0; i < 19; i++) r.Engine.Sample(r.Now.AddSeconds(i), i < 9 ? sample : changed);
        Assert.Equal(0, r.Save.Xp);
        r.Engine.Sample(r.Now.AddSeconds(19), changed);
        Assert.True(r.Save.Xp > 0);
    }

    [Fact]
    public void DpsRequiresTheActualPartnerToHaveACorruptionTag()
    {
        var r = new EngineRig();
        var other = new PeerRecord { Name = "Other", World = "W" };
        var sample = Dps(r) with { Visible = [new VisiblePlayer(other, 1, null, r.BobTag)] };
        for (var i = 0; i <= 10; i++) r.Engine.Sample(r.Now.AddSeconds(i), sample);
        Assert.False(r.Engine.IsVerified);
        Assert.Equal(0, r.Save.Xp);
    }

    [Fact]
    public void PlayingTaggedPartnerEarnsDuoOnlyAfterContinuousDps()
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
        r.Save.Goals.Achievements.Add("first_taste");
        for (var i = 0; i <= 10; i++) r.Engine.Sample(r.Now.AddSeconds(i), sample);
        Assert.Equal(6, r.Save.Xp, 6);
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
}
