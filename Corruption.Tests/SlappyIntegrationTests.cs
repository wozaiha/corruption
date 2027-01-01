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

    [Fact]
    public void MissingSlappyWaitsThreeSecondsButDisablingIsImmediate()
    {
        var mode = new SlappyPriority();
        Assert.False(mode.Observe(Start, null));
        Assert.True(mode.Observe(Start, true));
        Assert.True(mode.Observe(Start.AddSeconds(1), null));
        Assert.True(mode.Observe(Start.AddSeconds(3.99), null));
        Assert.False(mode.Observe(Start.AddSeconds(4), null));
        Assert.True(mode.Observe(Start.AddSeconds(5), true));
        Assert.True(mode.Observe(Start.AddSeconds(6), null));
        Assert.True(mode.Observe(Start.AddSeconds(7), true));
        Assert.False(mode.Waiting);
        Assert.False(mode.Observe(Start.AddSeconds(8), false));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 0, .03)]
    [InlineData(1, 2, .03)]
    [InlineData(2, 2, .06)]
    [InlineData(0, 6, .06)]
    [InlineData(1, 6, .09)]
    [InlineData(1, 12, .09)]
    [InlineData(18, 8, .12)]
    [InlineData(3, 24, .12)]
    [InlineData(0, 25, .15)]
    [InlineData(300, 60, .15)]
    public void SkinSnapshotTiersRespectTheCombinedCap(int drops, int strands, double bonus)
    {
        var r = new EngineRig();
        r.Engine.SelectFluidSource(FluidSource.Slappy);
        var sample = new SceneSample(null, null, default, [], SlappyHeart: 4,
            Levels: new((100, 300, false), (100, 500, false)), Coverage: new(drops, strands));
        r.Engine.Sample(r.Now, sample);
        Assert.Equal(bonus, r.Engine.FluidBonus.Surface, 6);
        Assert.Equal(1 + Math.Min(.30, .27 + bonus), r.Engine.FluidBonus.Factor, 6);
        r.Engine.SelectFluidSource(FluidSource.Cummy);
        r.Engine.Sample(r.Now.AddSeconds(1), sample with { LayersWorn = 5 });
        Assert.Null(r.Engine.Coverage);
        Assert.Equal(5, r.Engine.LayersWorn);
        Assert.False(r.Engine.SlappyMarked);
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

    [Theory]
    [InlineData(0, 0, 0, null, 1)]
    [InlineData(4, 0, 0, null, 1.09)]
    [InlineData(8, 0, 0, null, 1)]
    [InlineData(0, 1, 1, null, 1.0045)]
    [InlineData(0, 25, 0, null, 1.06)]
    [InlineData(0, 0, 25, null, 1.0525)]
    [InlineData(0, 25, 25, "both_ways", 1.1425)]
    [InlineData(0, 49, 49, null, 1.2205)]
    [InlineData(0, 51, 51, null, 1.2259)]
    [InlineData(0, 50, 50, null, 1.225)]
    [InlineData(0, 100, 100, null, 1.27)]
    [InlineData(0, 200, 0, null, 1.18)]
    [InlineData(0, 0, 300, null, 1.18)]
    [InlineData(4, 100, 100, null, 1.30)]
    [InlineData(4, 400, 650, "painted", 1.35)]
    [InlineData(4, 400, 650, "cum_dump", 1.40)]
    [InlineData(4, 400, 650, "drenched", 1.45)]
    [InlineData(4, 0, 100, "head_to_toe", 1.28)]
    [InlineData(0, 100, 0, "both_ways", 1.18)]
    [InlineData(4, 0, 0, "glazed", 1.09)]
    public void SlappyFluidBonusUsesLiveAmountsAndEquippedTitle(int mask, float front, float rear, string? title, double expected)
    {
        var r = new EngineRig();
        r.Engine.SlappyOnly = true;
        if (title != null)
        {
            r.Save.Titles.Unlocked.Add(title);
            r.Save.Titles.Equipped = title;
        }
        var bob = new VisiblePlayer(r.Bob, 1, null, r.BobTag);
        var sample = new SceneSample(null, null, default, [bob], Slappy: new(bob, 1, Heart: mask),
            Levels: new((front, 300, front > 0), (rear, 500, false)));
        for (int i = 0; i <= 10; i++) r.Engine.Sample(r.Now.AddSeconds(i), sample);
        Assert.Equal(expected, r.Engine.Status.Factors.Marked, 6);
    }

    [Fact]
    public void MessyAndHeadToToeUseTheHigherRateAndLegacyStaysFlat()
    {
        var r = new EngineRig();
        r.Engine.SlappyOnly = true;
        r.Save.Setup!.Traits = [PersonaIds.Messy];
        r.Save.Titles.Unlocked.Add("head_to_toe");
        r.Save.Titles.Equipped = "head_to_toe";
        var sample = new SceneSample(null, null, default, [], SlappyHeart: 4,
            Levels: new((0, 300, false), (0, 500, false)));
        r.Engine.Sample(r.Now, sample);
        Assert.Equal(1.135, r.Engine.FluidBonus.Factor, 6);
        r.Engine.Sample(r.Now.AddSeconds(1), sample with { Levels = null, SlappyHeart = 12 });
        Assert.Equal(1.09, r.Engine.FluidBonus.Factor, 6);
    }

    [Fact]
    public void FillOverridesTheGlobalBitWithoutChangingSurfaceOrStacking()
    {
        var r = new EngineRig();
        r.Engine.SlappyOnly = true;
        void Read(int i, int? heart, SlappyLevels? levels) =>
            r.Engine.Sample(r.Now.AddSeconds(i), new SceneSample(null, null, default, [], SlappyHeart: heart, Levels: levels));

        Read(0, 8, new((0, 300, false), (0, 500, false)));
        Assert.False(r.Engine.SlappyMarked);
        Read(1, 4, new((0, 300, false), (0, 500, false)));
        Assert.True(r.Engine.IsMarked);
        Assert.False(r.Engine.IsFilled);
        Read(2, null, new((350, 300, true), (0, 500, false)));
        Assert.True(r.Engine.IsFilled);
        Assert.Empty(r.Save.CreampiePartners);
        Read(3, 8, new((0, 300, false), default));
        Assert.True(r.Engine.IsFilled);
        Read(4, 0, new((float.NaN, 300, false), (1, 500, false)));
        Assert.False(r.Engine.IsFilled);
        Read(5, 8, null);
        Assert.True(r.Engine.IsFilled);
        Read(6, null, null);
        Assert.False(r.Engine.IsFilled);
    }

    [Theory]
    [InlineData(Front)]
    [InlineData(Rear)]
    public void OnlyTheLinkedOpeningCanTriggerAndClearItsReward(string hole)
    {
        var r = new EngineRig();
        r.Engine.SlappyOnly = true;
        var bob = new VisiblePlayer(r.Bob, 1, null, r.BobTag);
        for (int i = 0; i <= 17; i++)
        {
            float current = i is >= 13 and <= 16 ? 10 : 0;
            float other = i >= 11 ? 100 : 0;
            var levels = new SlappyLevels((hole == Front ? current : other, 300, false),
                (hole == Rear ? current : other, 500, i == 16));
            r.Engine.Sample(r.Now.AddSeconds(i), new SceneSample(null, null, default, [bob],
                Slappy: new(bob, 1, Heart: i < 11 ? 0 : 8, Incoming: [(r.Bob, hole)]), Levels: levels));
            if (i == 12) Assert.Empty(r.Save.CreampiePartners);
            if (i == 16) Assert.Equal(hole, Assert.Single(r.Engine.DrippingHoles));
        }
        Assert.Empty(r.Engine.DrippingHoles);
        Assert.True(r.Engine.IsFilled);
        Assert.Equal(1, r.Save.Goals.Stats["PartnerClimaxes"]);
        Assert.Equal(1, r.Save.Goals.Stats["Creampies"]);
        Assert.Equal(hole == Front ? 1.12 : 1.15, r.Engine.Status.Factors.Marked, 6);
    }

    [Theory]
    [InlineData(CleanPart.Front, 100, true)]
    [InlineData(CleanPart.Front, 50, false)]
    [InlineData(CleanPart.Rear, 100, false)]
    public void CleaningRebasesOnlyTheSampledSpot(CleanPart part, float next, bool credited)
    {
        var r = new EngineRig();
        r.Engine.SelectFluidSource(FluidSource.Slappy);
        var bob = new VisiblePlayer(r.Bob, 1, null, r.BobTag);
        for (var i = 0; i <= 18; i++)
        {
            if (i == 13) r.Engine.NoteCleanedFill(part, 50);
            r.Engine.Sample(r.Now.AddSeconds(i), new SceneSample(null, null, default, [bob],
                Slappy: new(bob, 1, Heart: 8, Incoming: [(r.Bob, Front)]),
                Levels: new((i < 13 ? 100 : next, 300, false), (0, 500, false))));
        }
        Assert.Equal(credited, r.Engine.DrippingHoles.Contains(Front));
    }

    [Fact]
    public void DrainingOneSpotOnlyRemovesItsOwnConfirmedBuff()
    {
        var fill = new SlappyFill();
        fill.Creampie(Start, Front);
        fill.Creampie(Start, Rear);
        fill.Update(Start, true, new((100, 300, false), (100, 500, false)));
        fill.Update(Start.AddSeconds(1), true, new((5, 300, true), (100, 500, false)));
        Assert.Equal(2, fill.Holes.Count);
        fill.Update(Start.AddSeconds(2), true, new((0, 300, false), (100, 500, false)));
        Assert.Equal(Rear, Assert.Single(fill.Holes));
        fill.Update(Start.AddSeconds(3), false, null);
        Assert.Empty(fill.Holes);
    }

    [Fact]
    public void ChangingFillSourceCannotTriggerAClimax()
    {
        var r = new EngineRig();
        r.Engine.SlappyOnly = true;
        var bob = new VisiblePlayer(r.Bob, 1, null, r.BobTag);
        for (int i = 0; i <= 14; i++)
            r.Engine.Sample(r.Now.AddSeconds(i), new SceneSample(null, null, default, [bob],
                Slappy: new(bob, 1, Heart: 8, Incoming: [(r.Bob, Front)]),
                Levels: i < 13 ? new SlappyLevels((0, 300, false), (100, 500, false)) : null));
        Assert.Empty(r.Save.CreampiePartners);
        Assert.Equal(0, r.Save.Goals.Stats.GetValueOrDefault("PartnerClimaxes"));
    }

    [Fact]
    public void SlappyReportsEachDistinctLandingAfterThePartnerEvent()
    {
        var r = new EngineRig();
        r.Engine.SlappyOnly = true;
        r.Host.InsideHole = Front;
        r.Balance.PartnerClimaxLimitSeconds = 1;
        var events = new List<string>();
        r.Engine.PartnerClimaxed += _ => events.Add("partner");
        r.Engine.Creampied += (giver, hole, outcome) => events.Add($"{giver.Key} {hole} {outcome}");
        for (int i = 0; i <= 19 + LandingWait.TagWithin.TotalSeconds + 1; i++)
        {
            var tag = r.BobTag with { ClimaxCount = i < 19 ? 0 : 1 };
            var bob = new VisiblePlayer(r.Bob, 1, null, tag, Body: r.BobBody);
            r.Engine.Sample(r.Now.AddSeconds(i), new SceneSample(null, null, default, [bob],
                Slappy: new(bob, 1, Heart: i < 13 ? 0 : 8, Incoming: [(r.Bob, Front)])));
        }
        Assert.Equal(["partner", $"{r.Bob.Key} pussy creampied", "partner", $"{r.Bob.Key} pussy refreshed"], events);
    }

    [Fact]
    public void BlockedOpeningStillCreditsTheClimaxOnly()
    {
        var r = new EngineRig();
        r.Engine.SlappyOnly = true;
        r.Engine.TakePussyCreampies = false;
        var told = 0;
        r.Engine.Creampied += (_, _, _) => told++;
        var bob = new VisiblePlayer(r.Bob, 1, null, r.BobTag);
        for (int i = 0; i <= 12; i++)
            r.Engine.Sample(r.Now.AddSeconds(i), new SceneSample(null, null, default, [bob],
                Slappy: new(bob, 1, Heart: i < 11 ? 0 : 8, Incoming: [(r.Bob, Front)])));
        Assert.Equal(1, r.Save.Goals.Stats["PartnerClimaxes"]);
        Assert.Empty(r.Save.CreampiePartners);
        Assert.Equal(0, told);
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
