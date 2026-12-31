using Corruption.Core;

namespace Corruption.Tests;

public class SlappyIntegrationTests
{
    private static readonly DateTime Start = new(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);
    private const string Front = CreampieAim.Pussy, Rear = CreampieAim.Ass;

    [Fact]
    public void AmbiguousPositionKeepsPreviousButCannotStart()
    {
        ContactAim.Reading[] readings = [new(Front, .00587f, .4f, 52.4f), new(Rear, .00532f, .5f, 59.5f)];
        Assert.Equal(Front, ContactAim.Choose(readings, Front)?.Opening);
        Assert.Null(ContactAim.Choose(readings, Front, requireClear: true));
        Assert.Equal(Rear, ContactAim.Choose(readings)?.Opening);
    }

    [Fact]
    public void CloseRearJustPastSixtyDegreesWinsOverDistantFront()
    {
        ContactAim.Reading[] readings = [new(Front, .02646f, .4f, 48.26f), new(Rear, .00433f, .5f, 60.05f)];
        Assert.Equal(Rear, ContactAim.Choose(readings)?.Opening);
        Assert.Equal(Front, ContactAim.Choose([readings[0], readings[1] with { Angle = 70 }])?.Opening);
        Assert.Equal(Front, ContactAim.Choose([readings[0], readings[1] with { Depth = .01f }])?.Opening);
    }

    [Fact]
    public void TwoSecondsMustBeContinuousOnTheSameOpening()
    {
        var s = new StableOpening();
        for (var i = 0; i <= 40; i++)
        {
            var t = Start.AddMilliseconds(50 * i);
            s.Observe(t, Front);
            Assert.Equal(i == 40 ? Front : null, s.Ready(t));
        }
        s.Observe(Start.AddSeconds(2.05), Rear);
        Assert.Null(s.Ready(Start.AddSeconds(2.05)));
        s.Observe(Start.AddSeconds(5), Rear);
        Assert.Null(s.Ready(Start.AddSeconds(5)));
    }

    [Fact]
    public void OnlyChangesOwnConfirmedLinkAndStopsIt()
    {
        var auto = new SlappyAutoLink();
        var calls = new List<string>();
        string Begin(int spot) { calls.Add("+" + spot); return ""; }
        bool End(int spot) { calls.Add("-" + spot); return true; }
        auto.Update(Start, Front, null, false, Begin, End);
        auto.Update(Start.AddSeconds(1), Rear, null, false, Begin, End);
        auto.Update(Start.AddSeconds(2), Rear, 0, true, Begin, End);
        Assert.Equal(["+0"], calls);
        auto.Update(Start.AddSeconds(3), Rear, 0, false, Begin, End);
        auto.Update(Start.AddSeconds(4), Rear, 1, false, Begin, End);
        auto.Stop(End);
        Assert.Equal(["+0", "-0", "+1", "-1"], calls);
    }

    [Fact]
    public void ManualLinkAndRefusalAreRespected()
    {
        var auto = new SlappyAutoLink();
        var attempts = 0;
        string Begin(int spot) { attempts++; return "refused"; }
        bool End(int spot) => throw new InvalidOperationException();
        auto.Update(Start, Front, 1, false, Begin, End);
        auto.Stop(End);
        Assert.Equal(0, attempts);
        auto.Update(Start, Front, null, false, Begin, End);
        auto.Update(Start.AddSeconds(60), Front, null, false, Begin, End);
        auto.Stop(End);
        Assert.Equal(1, attempts);
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(4, 1.09)]
    [InlineData(8, 1.09)]
    [InlineData(15, 1.09)]
    public void FluidFlagsDoNotStackOrCollectFakeActs(int mask, double expected)
    {
        var r = new EngineRig();
        r.Engine.SlappyOnly = true;
        var bob = new VisiblePlayer(r.Bob, 1, null, r.BobTag with { Pose = null });
        var sample = new SceneSample(null, null, default, [bob], Slappy: new(bob, 1, Heart: mask));
        for (int i = 0; i <= 10; i++) r.Engine.Sample(r.Now.AddSeconds(i), sample);
        Assert.Equal(expected, r.Engine.Status.Factors.Marked, 6);
        Assert.Empty(r.Save.SeenActs);
        Assert.Equal(0, r.Save.Goals.Stats.GetValueOrDefault("DistinctAnimations"));
        Assert.Null(r.Engine.AnimationPartner);
        Assert.True(r.Save.HadSlappy);
    }

    [Fact]
    public void BlockedOpeningStillCreditsTheClimaxOnly()
    {
        var r = new EngineRig();
        r.Engine.SlappyOnly = true;
        r.Engine.TakePussyCreampies = false;
        var bob = new VisiblePlayer(r.Bob, 1, null, r.BobTag);
        for (int i = 0; i <= 12; i++)
            r.Engine.Sample(r.Now.AddSeconds(i), new SceneSample(null, null, default, [bob],
                Slappy: new(bob, 1, Heart: i < 11 ? 0 : 8, Incoming: [(r.Bob, Front)])));
        Assert.Equal(1, r.Save.Goals.Stats["PartnerClimaxes"]);
        Assert.Empty(r.Save.CreampiePartners);
        Assert.Empty(r.Host.Creampies);
        Assert.Empty(r.Host.Layers);
    }

    [Fact]
    public void BoneChoiceAndModSetsReplaceOneAnother()
    {
        var bone = PregnancyVisualPlan.Bone();
        var combined = VisualSet.WithMod(bone, new TierVisual { Kind = VisualKind.Penumbra, ModDirectory = "x" });
        Assert.Equal(VisualKind.Penumbra, Assert.Single(VisualSet.Parts(combined)).Kind);
        Assert.False(bone.SameAs(combined));
    }
}
