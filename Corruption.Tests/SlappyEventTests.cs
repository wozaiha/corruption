using Corruption.Core;

namespace Corruption.Tests;

public sealed class SlappyEventTests
{
    private readonly EngineRig r = new(new FixedRandom(.01), new Balance().WithoutMoon());
    private long Count(string key) => r.Save.Goals.Stats.GetValueOrDefault(key);

    private void Sample(int i, float amount = 100, int corr = 0, bool? inside = null, bool ambiguous = false, int? came = null, bool giving = false)
    {
        r.Engine.SlappyOnly = true;
        var bob = new VisiblePlayer(r.Bob, 1, null, r.BobTag with { ClimaxCount = corr }, Body: r.BobBody);
        var links = new List<(PeerRecord, string)> { (r.Bob, CreampieAim.Pussy) };
        if (ambiguous) links.Add((r.Bob, CreampieAim.Ass));
        r.Engine.Sample(r.Now.AddSeconds(i), new SceneSample(null, null, default, [bob],
            Slappy: new(bob, 1, Heart: 8, Incoming: links),
            Levels: new((amount, 300, false), (0, 500, false)),
            Shots: inside.HasValue ? [new(r.Bob, inside.Value)] : null,
            Cames: came.HasValue ? [new(r.Bob, giving, came.Value)] : null));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 0)]
    public void ExplicitSpotWinsAndRepeatedEventsDoNotPayAgain(int spot, int count)
    {
        for (int i = 0; i <= 11; i++) Sample(i);
        Sample(12, 150, 1, true, true, spot);
        for (int i = 13; i <= 20; i++) Sample(i, 150, 1, i == 19 ? true : null, came: i == 19 ? spot : null);
        Assert.Equal(1, Count("PartnerClimaxes"));
        Assert.Equal(count, Count("Creampies"));
        Assert.Contains("Dps.Live.Came", r.Engine.SlappyEventStatus);
    }

    [Fact]
    public void SwitchingSourcesDiscardsPendingShotAndRebasesFillAndPartnerCount()
    {
        r.Engine.SelectFluidSource(FluidSource.Slappy);
        for (int i = 0; i <= 11; i++) Sample(i);
        Sample(12, 150);
        Assert.Equal(1, Count("PartnerClimaxes"));
        Assert.Equal(0, Count("Creampies"));
        r.Engine.SelectFluidSource(FluidSource.Cummy);
        r.Engine.SelectFluidSource(FluidSource.Slappy);
        for (int i = 13; i <= 20; i++) Sample(i, 200, corr: 1);
        Assert.Equal(1, Count("PartnerClimaxes"));
        Assert.Equal(0, Count("Creampies"));
    }

    [Fact]
    public void CorrOnlyFallsBackToBonesWhenSlappyIsMissing()
    {
        r.Engine.SlappyOnly = true;
        r.Host.InsideHole = CreampieAim.Pussy;
        r.Run(12);
        r.BobClimaxes();
        r.Run(6);
        Assert.Equal(1, Count("PartnerClimaxes"));
        Assert.Equal(1, Count("Creampies"));
        Assert.Empty(r.Host.Creampies);
    }

    [Fact]
    public void CooldownSuppressesBothXpPaymentsButNotTheSecondLanding()
    {
        var control = new SlappyEventTests();
        // Isolate scene XP from the one-time 300 XP achievement for a second landing.
        r.Save.Goals.Achievements.Add("seconds");
        control.r.Save.Goals.Achievements.Add("seconds");
        for (int i = 0; i <= 25; i++)
        {
            Sample(i, inside: i is 12 or 20 ? true : null);
            control.Sample(i, inside: i == 12 ? true : null);
        }
        Assert.Equal(2, Count("Creampies"));
        Assert.Equal(1, control.Count("Creampies"));
        Assert.Equal(control.r.Save.Level, r.Save.Level);
        Assert.Equal(control.r.Save.Xp, r.Save.Xp, 6);
    }

    [Fact]
    public void PendingFillDoesNotCrossAPause()
    {
        for (int i = 0; i <= 12; i++) Sample(i, i == 12 ? 150 : 100);
        r.Save.Paused = true;
        Sample(13, 150);
        r.Save.Paused = false;
        for (int i = 14; i <= 28; i++) Sample(i, 150);
        Assert.Equal(0, Count("Creampies"));
    }

    [Fact]
    public void ExistingVolumeIsABaselineAndEachRiseCountsOnce()
    {
        for (int i = 0; i <= 12; i++) Sample(i);
        Assert.Equal(0, Count("Creampies"));
        for (int i = 13; i <= 26; i++) Sample(i, i < 20 ? 150 : 200);
        Assert.Equal(2, Count("Creampies"));
        Assert.Equal(1, Count("PartnerClimaxes"));
    }

    [Theory]
    [InlineData(12, 13, 14)]
    [InlineData(14, 12, 13)]
    [InlineData(13, 14, 12)]
    public void OneEventRegardlessOfSignalOrder(int tag, int shot, int fill)
    {
        for (int i = 0; i <= 24; i++)
            Sample(i, i >= fill ? 200 : 100, i >= tag ? 1 : 0, i == shot ? true : null);
        Assert.Equal(1, Count("Creampies"));
        Assert.Equal(1, Count("PartnerClimaxes"));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void OutsideOrAmbiguousDoesNotLand(bool inside, bool ambiguous)
    {
        r.Host.InsideHole = CreampieAim.Pussy;
        for (int i = 0; i <= 24; i++)
            Sample(i, i >= 13 ? 200 : 100, i >= 12 ? 1 : 0, i == 14 ? inside : null, ambiguous);
        Assert.Equal(0, Count("Creampies"));
        Assert.Equal(1, Count("PartnerClimaxes"));
    }

    [Fact]
    public void ASecondConfirmedShotCanConceiveDuringXpCooldown()
    {
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 5, r.Now);
        r.Engine.SlappyOnly = true;
        var link = new SlappyScene(new VisiblePlayer(r.Bob, 1, null, default), 1, true, 8, [(r.Bob, CreampieAim.Pussy)]);
        for (int i = 0; i <= 21; i++)
        {
            r.Save.Pregnancy.AllowUntaggedBreeders = i >= 19;
            r.Engine.Sample(r.Now.AddSeconds(i), new SceneSample(null, null, default, [], Slappy: link,
                Levels: new((400, 300, false), (0, 500, false)), Shots: i is 12 or 20 ? [new(r.Bob, true)] : null));
            if (i == 18) Assert.False(PregnancyBook.IsPregnant(r.Save.Pregnancy));
        }
        Assert.True(PregnancyBook.IsPregnant(r.Save.Pregnancy));
        Assert.Equal(2, Count("Creampies"));
        Assert.Equal(1, Count("PartnerClimaxes"));
    }
}
