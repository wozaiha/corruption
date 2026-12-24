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
        Assert.Null(SlappyDps.Partners(new object(), 1));
        var slappy = new Slappy();
        Assert.Equal(new nint[] { 2, 4 }, SlappyDps.Partners(slappy, 1)!.Order());
        Assert.Null(SlappyDps.Partners(slappy, 7));
    }

    private static SceneSample Dps(EngineRig r, double distance = 1)
    {
        var bob = new VisiblePlayer(r.Bob, distance, null, r.BobTag with { Pose = null });
        return new(null, null, default, [bob], SlappyPartner: bob);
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
    public void StationaryTaggedPartnerEarnsDuoOnlyAfterContinuousDps()
    {
        var r = new EngineRig();
        var sample = Dps(r);
        r.Engine.Sample(r.Now, sample);
        r.Save.SeenActs.Add(r.Engine.Status.Act!.Key);
        r.Save.SeenPartners.Add(r.Bob.Key);
        r.Save.Goals.Achievements.Add("first_taste");
        for (var i = 1; i <= 20; i++)
            r.Engine.Sample(r.Now.AddSeconds(i), i == 9 ? sample with { SlappyPartner = null } : sample);
        Assert.Equal(6, r.Save.Xp, 6);
        Assert.False(r.Engine.IsSolo);
        Assert.Equal(r.Bob.Key, r.Engine.Status.Partner!.Key);
        Assert.Null(r.Host.LastTag!.Value.Pose);
        r.Engine.Sample(r.Now.AddSeconds(21), sample with { SlappyPartner = null });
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
