using Corruption.Core;

namespace Corruption.Tests;

/// Licking a partner clean after your climax, and being licked or kissed clean.
public class AftercareTests
{
    /// A duo scene with Cummy version 5 (stages known), ending in the local character's climax.
    private static EngineRig ClimaxedWithBob(bool v5 = true, bool slappy = false)
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        r.Save.SeenActs.Add(r.Act.Key);
        r.Save.SeenPartners.Add(r.Bob.Key);
        if (v5)
        {
            r.Stages = [];
            r.Blocked = [];
        }
        if (slappy) r.Engine.SelectFluidSource(FluidSource.Slappy);
        r.Host.OntoAim = ["st", "ch"];
        r.Run(1);
        r.Save.Arousal = 99.9;
        r.Run(10);
        Assert.Contains("你高潮了。", r.Host.Notes);
        return r;
    }

    private static double TotalXp(EngineRig r)
    {
        var total = r.Save.Xp;
        for (var level = 1; level < r.Save.Level; level++) total += Progression.XpToNext(level, r.Balance);
        return total;
    }

    [Fact]
    public void SlappyCleaningRemainsAvailableButOnlyPaysOnce()
    {
        var r = ClimaxedWithBob(false, true);
        var offer = Assert.IsType<SceneEngine.CleanWindow>(r.Engine.Cleaning);
        Assert.Null(r.Engine.LickOfferAt(r.Now));
        Assert.Equal(CleanPart.Belly, offer.Suggested);
        var xp = TotalXp(r);
        Assert.False(r.Engine.CreditCleaning(offer, true, offer.Until));
        Assert.True(r.Engine.CreditCleaning(offer, false, r.Now));
        Assert.Same(offer, r.Engine.Cleaning);
        Assert.False(r.Engine.CreditCleaning(offer, true, r.Now));
        Assert.Equal(xp + AftercareRules.LickXp, TotalXp(r), 4);
        r.Engine.SelectFluidSource(FluidSource.Cummy);
        Assert.Null(r.Engine.Cleaning);
    }

    [Fact]
    public void CleanRequestExpiresBeforeItsReceipt()
    {
        var now = EngineRig.T0;
        var ask = new CleanTag(BondHashes.Of("Bob@World"), now.Ticks, CleanPart.Front, CleanResult.Ask);
        Assert.Equal(ask, CleanTag.Parse(ask.Format(), now));
        Assert.Null(CleanTag.Parse(ask.Format(), now.AddSeconds(15)));
        var done = ask with { Result = CleanResult.Done, Removed = 24.75f };
        Assert.Equal(done, CleanTag.Parse(done.Format(), now.AddSeconds(20)));
        Assert.Null(CleanTag.Parse(done.Format(), now.AddSeconds(25)));
        Assert.Null(CleanTag.Parse(ask.Format() + "|1", now));
        Assert.Null(CleanTag.Parse((ask with { Part = (CleanPart)99 }).Format(), now));
    }

    [Fact]
    public void ReceiptAllowsOnlyTheFinalWholeStrandToExceedFifty()
    {
        var now = EngineRig.T0;
        var ack = new CleanTag(BondHashes.Of("Bob@World"), now.Ticks, CleanPart.Belly, CleanResult.Done, 53, true);
        Assert.Equal(ack, CleanTag.Parse(ack.Format(), now));
        Assert.Null(CleanTag.Parse((ack with { Removed = 54 }).Format(), now));
        Assert.Null(CleanTag.Parse((ack with { Removed = 2.5f }).Format(), now));
        Assert.Null(CleanTag.Parse((ack with { Part = CleanPart.Rear }).Format(), now));
        Assert.Null(CleanTag.Parse((ack with { Removed = 0 }).Format(), now));
    }

    [Fact]
    public void AClimaxWithAPartnerOffersLickClean()
    {
        var r = ClimaxedWithBob();
        var offer = r.Engine.LickOfferAt(r.Now);
        Assert.NotNull(offer);
        Assert.Equal(r.Bob.Key, offer.Partner.Key);
        Assert.True(offer.Left(r.Now) > TimeSpan.FromMinutes(1.9));
    }

    [Fact]
    public void TheOfferEndsAfterTwoMinutes()
    {
        var r = ClimaxedWithBob();
        Assert.Null(r.Engine.LickOfferAt(r.Now.AddMinutes(2.1)));
        Assert.NotNull(r.Engine.TryLickClean(r.Now.AddMinutes(2.1)));
    }

    [Fact]
    public void OlderCummyOffersNothing() => Assert.Null(ClimaxedWithBob(v5: false).Engine.LickOfferAt(EngineRig.T0.AddSeconds(12)));

    [Fact]
    public void AClimaxAloneOffersNothing()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon()) { BobVisible = false, Stages = [], Blocked = [] };
        r.Act.Solo = true;
        r.Run(1);
        r.Save.Arousal = 99.9;
        r.Run(10);
        Assert.Null(r.Engine.LickOfferAt(r.Now));
    }

    [Fact]
    public void TheLickGoesToTheNearestUnblockedPart()
    {
        var r = ClimaxedWithBob();
        r.Host.PartnerBlockList = ["st"];
        Assert.Null(r.Engine.TryLickClean(r.Now));
        Assert.Equal([(r.Bob.Key, "ch")], r.Host.Licks);
        Assert.Equal(LickState.Waiting, r.Engine.LickOfferAt(r.Now)!.State);
    }

    [Fact]
    public void WithoutBonesItGoesToTheStomach()
    {
        var r = ClimaxedWithBob();
        r.Host.OntoAim = null;
        r.Engine.TryLickClean(r.Now);
        Assert.Equal("st", r.Host.Licks.Single().Part);
    }

    [Fact]
    public void LickedPaysOnce()
    {
        var r = ClimaxedWithBob();
        r.Engine.TryLickClean(r.Now);
        var before = TotalXp(r);
        r.Engine.LickAnswered("Bob B", "W", "licked");
        Assert.Equal(20, TotalXp(r) - before, 6);
        Assert.Equal(1, r.Save.Goals.Stats["Licks"]);
        r.Engine.LickAnswered("Bob B", "W", "licked");
        Assert.Equal(20, TotalXp(r) - before, 6);
        Assert.Null(r.Engine.LickOfferAt(r.Now));
    }

    [Fact]
    public void ABondGainsAMinute()
    {
        var r = ClimaxedWithBob();
        r.Save.BondWith = r.Bob.Key;
        r.Save.BondFormed = true;
        var before = r.Engine.Bonds.EntryFor(r.Bob.Key)!.Seconds;
        r.Engine.TryLickClean(r.Now);
        r.Engine.LickAnswered("Bob B", "W", "licked");
        Assert.Equal(before + 60, r.Engine.Bonds.EntryFor(r.Bob.Key)!.Seconds);
    }

    [Fact]
    public void NothingAllowsOneMoreTry()
    {
        var r = ClimaxedWithBob();
        r.Engine.TryLickClean(r.Now);
        r.Engine.LickAnswered("Bob B", "W", "nothing");
        Assert.Equal(LickState.Offered, r.Engine.LickOfferAt(r.Now)!.State);
        Assert.Null(r.Engine.TryLickClean(r.Now));
        r.Engine.LickAnswered("Bob B", "W", "nothing");
        Assert.Null(r.Engine.LickOfferAt(r.Now));
        Assert.False(r.Save.Goals.Stats.ContainsKey("Licks"));
    }

    [Theory]
    [InlineData("not-paired", "不是你的 Cummy 伴侣")]
    [InlineData("out-of-range", "距离太远")]
    public void ARefusalPaysNothingAndSaysWhy(string outcome, string says)
    {
        var r = ClimaxedWithBob();
        r.Host.LickOutcome = outcome;
        Assert.Contains(says, r.Engine.TryLickClean(r.Now));
        Assert.Equal(LickState.Offered, r.Engine.LickOfferAt(r.Now)!.State);
    }

    [Fact]
    public void AnAnswerFromSomeoneElseIsIgnored()
    {
        var r = ClimaxedWithBob();
        r.Engine.TryLickClean(r.Now);
        r.Engine.LickAnswered("Carol C", "W", "licked");
        Assert.Equal(LickState.Waiting, r.Engine.LickOfferAt(r.Now)!.State);
    }

    [Fact]
    public void CleanupCrewPaysDouble()
    {
        var r = ClimaxedWithBob();
        r.Save.Titles.Unlocked.Add("cleanup_crew");
        r.Save.Titles.Equipped = "cleanup_crew";
        r.Engine.TryLickClean(r.Now);
        var before = TotalXp(r);
        r.Engine.LickAnswered("Bob B", "W", "licked");
        Assert.Equal(40, TotalXp(r) - before, 6);
    }

    // ── Being licked or kissed ──────────────────────────────────────────────

    private static EngineRig AfterATick()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon()) { Playing = false };
        r.Playing = true;
        r.Run(11);
        r.Playing = false;
        r.Save.Arousal = 10;
        return r;
    }

    [Fact]
    public void ARecentPartnersLickArouses()
    {
        var r = AfterATick();
        r.Engine.CleanedBy(r.Bob, r.Now);
        Assert.Equal(15, r.Save.Arousal, 6);
    }

    [Fact]
    public void AStrangersLickDoesNothing()
    {
        var r = AfterATick();
        r.Engine.CleanedBy(new PeerRecord { Name = "Carol C", World = "W" }, r.Now);
        Assert.Equal(10, r.Save.Arousal, 6);
    }

    [Fact]
    public void AnOldPartnersLickDoesNothing()
    {
        var r = AfterATick();
        r.Engine.CleanedBy(r.Bob, r.Now.AddMinutes(3));
        Assert.Equal(10, r.Save.Arousal, 6);
    }

    [Fact]
    public void AtMostOnceEveryThirtySeconds()
    {
        var r = AfterATick();
        r.Engine.CleanedBy(r.Bob, r.Now);
        r.Engine.CleanedBy(r.Bob, r.Now.AddSeconds(10));
        Assert.Equal(15, r.Save.Arousal, 6);
        r.Engine.CleanedBy(r.Bob, r.Now.AddSeconds(31));
        Assert.Equal(20, r.Save.Arousal, 6);
    }
}
