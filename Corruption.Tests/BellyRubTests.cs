using Corruption.Core;

namespace Corruption.Tests;

public class BumpTagTests
{
    [Fact]
    public void RoundTrip()
    {
        var tag = new BumpTag(3, 1, true);
        Assert.Equal("U1|3|1|1", tag.Format());
        Assert.Equal(tag, BumpTag.Parse(tag.Format()));
        Assert.Equal(new BumpTag(9999, 0, false), BumpTag.Of(12000, -4, false));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("U1|1|0")]
    [InlineData("U1|1|0|2")]
    [InlineData("U2|1|0|0")]
    [InlineData("U1|-1|0|0")]
    [InlineData("U1|10000|0|0")]
    [InlineData("U1|1|x|0")]
    [InlineData("U1|1|0|0|0")]
    public void MalformedReadsAsAbsent(string? text) => Assert.Null(BumpTag.Parse(text));

    [Fact]
    public void RubTagRoundTrip()
    {
        var tag = new RubTag(BondHashes.Of("Bob B@W"), 4);
        Assert.Equal($"R1|{BondHashes.Of("Bob B@W")}|4", tag.Format());
        Assert.Equal(tag, RubTag.Parse(tag.Format()));
        Assert.Null(RubTag.Parse("R1|nothash|1"));
        Assert.Null(RubTag.Parse($"R1|{BondHashes.Of("Bob B@W")}|0"));
        Assert.Null(RubTag.Parse($"R1|{BondHashes.Of("Bob B@W")}|10000"));
        Assert.Null(RubTag.Parse($"R2|{BondHashes.Of("Bob B@W")}|1"));
        Assert.Null(RubTag.Parse(null));
    }

    [Fact]
    public void AConfirmedCarrierPublishesItAndHidingClearsIt()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        r.Run(3);
        Assert.Equal(["U1|0|0|0"], r.Host.BumpTags);
        r.Engine.SetHidden(true);
        r.Run(2);
        Assert.Null(r.Host.BumpTags[^1]);
        r.Engine.SetHidden(false);
        r.Run(2);
        Assert.Equal("U1|0|0|0", r.Host.BumpTags[^1]);
        r.Engine.DisablePregnancy();
        r.Run(2);
        Assert.Null(r.Host.BumpTags[^1]);
    }

    [Fact]
    public void ASecretPregnancyPublishesNone()
    {
        var r = Expecting.Rig(2, confirmed: false);
        r.Playing = false;
        r.Run(3);
        Assert.Empty(r.Host.BumpTags);
    }
}

public class BellyRubTests
{
    [Fact]
    public void RubbingYourOwnBellyOnceADay()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        Assert.Null(r.Engine.RubOwnBelly(r.Now));
        Assert.Equal(2, r.Save.Pregnancy.Nurture);
        Assert.Equal("今天已抚摸过自己的孕腹。", r.Engine.RubOwnBelly(r.Now));
        Assert.Equal(2, r.Save.Pregnancy.Nurture);
        Assert.Equal(1, r.Host.BellyRubs);
        Assert.Null(r.Engine.RubOwnBelly(r.Now.AddDays(1)));
        Assert.Equal(2, r.Host.BellyRubs);
        Assert.Equal(4, r.Save.Pregnancy.Nurture);
        Assert.Equal(PregnancyBook.NeedsConfirmed, Expecting.Rig(2, confirmed: false).Engine.RubOwnBelly(EngineRig.T0));
    }

    [Fact]
    public void BothLimitsResetAtBeijingTwentyThree()
    {
        var r = Carrier(MilkConsent.Anyone, distance: 5);
        r.Now = EngineRig.T0.AddHours(15).AddSeconds(-1);
        Assert.Null(r.Engine.RubOwnBelly(r.Now));
        BobAsks(r);
        Assert.Equal(5, r.Save.Pregnancy.Nurture);
        Assert.Null(r.Engine.RubOwnBelly(r.Now));
        BobAsks(r, 2);
        Assert.Equal(10, r.Save.Pregnancy.Nurture);
        Assert.Equal(1, r.Save.Pregnancy.RubsToday);
    }

    [Theory]
    [InlineData(MilkConsent.FatherOnly, true, false, true)]
    [InlineData(MilkConsent.FatherOnly, false, true, false)]
    [InlineData(MilkConsent.FatherOnly, false, false, false)]
    [InlineData(MilkConsent.FatherAndBonds, true, false, true)]
    [InlineData(MilkConsent.FatherAndBonds, false, true, true)]
    [InlineData(MilkConsent.FatherAndBonds, false, false, false)]
    [InlineData(MilkConsent.Partners, false, false, true)]
    public void ScenePartnerStillNeedsTheSelectedRelationship(MilkConsent permission, bool father, bool bonded, bool allowed)
    {
        var r = Expecting.Rig(6, father: father ? "Bob B@W" : "Carl C@W");
        if (bonded) r.Save.Bonds.Add(new BondEntry { Key = r.Bob.Key, Formed = true });
        r.Engine.SetRubbedBy(permission);
        r.Run(12);
        Assert.Equal(r.Bob.Key, r.Engine.Status.Partner!.Key);
        BobAsks(r);
        Assert.Equal(allowed ? 1 : 0, r.Save.Pregnancy.RubsReceived);
    }

    [Theory]
    [InlineData(0, MilkConsent.Nobody)]
    [InlineData(1, MilkConsent.Partners)]
    [InlineData(2, MilkConsent.Anyone)]
    public void PreviousPermissionValuesKeepTheirMeaning(int value, MilkConsent expected)
    {
        var state = System.Text.Json.JsonSerializer.Deserialize<PregnancyState>($"{{\"RubbedBy\":{value}}}");
        Assert.Equal(expected, state!.RubbedBy);
    }

    [Fact]
    public void BondIsEnoughOutsideAScene()
    {
        var r = Carrier(MilkConsent.Partners);
        r.Save.Bonds.Add(new BondEntry { Key = r.Bob.Key, Formed = true });
        BobAsks(r);
        Assert.Equal(3, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void AnExtraParticipantIsNotThePartner()
    {
        var r = Expecting.Rig(6);
        var other = Crowd.Player("Carol C", 2);
        r.Others = [other];
        r.Run(12);
        r.Others = [other with { Rub = new RubTag(BondHashes.Of(r.SelfKey!), 1) }];
        r.Run(1);
        Assert.True(r.Engine.IsGroupScene);
        Assert.Equal(0, r.Save.Pregnancy.RubsReceived);
    }

    /// A carrier with Bob standing by, not in a scene, and seen once so his asks count.
    private static EngineRig Carrier(MilkConsent who, string father = "Carl C@W", double distance = 2)
    {
        var r = Expecting.Rig(6, father: father);
        r.Playing = false;
        r.Distance = distance;
        r.Save.Pregnancy.RubbedBy = who;
        r.Run(2);
        return r;
    }

    private static void BobAsks(EngineRig r, int count = 1)
    {
        r.BobRub = new RubTag(BondHashes.Of(r.SelfKey!), count);
        r.Run(1);
    }

    [Fact]
    public void AnyoneCloseWhenAllowed()
    {
        var r = Carrier(MilkConsent.Anyone);
        BobAsks(r);
        var p = r.Save.Pregnancy;
        Assert.Equal(3, p.Nurture);
        Assert.Equal(1, p.RubsReceived);
        Assert.Contains("Bob B 抚摸了你的孕腹。", r.Host.Notes);
        Assert.Equal("U1|0|1|0", r.Host.BumpTags[^1]);
        // The same player again that day changes nothing.
        BobAsks(r, 2);
        Assert.Equal(3, p.Nurture);
        Assert.Equal(1, p.RubsReceived);
        // The next day he counts again.
        r.Now = EngineRig.T0.AddDays(1);
        r.Run(1);
        BobAsks(r, 3);
        Assert.Equal(6, p.Nurture);
    }

    [Fact]
    public void NobodyMeansNobody()
    {
        var r = Carrier(MilkConsent.Nobody, father: "Bob B@W");
        var notes = r.Host.Notes.Count;
        BobAsks(r);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
        Assert.Equal(notes, r.Host.Notes.Count);
    }

    [Fact]
    public void AStrangerIsNotAPartner()
    {
        var r = Carrier(MilkConsent.Partners);
        BobAsks(r);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void TheFatherIsAllowedUnderPartners()
    {
        var r = Carrier(MilkConsent.Partners, father: "Bob B@W");
        BobAsks(r);
        Assert.Equal(3, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void DefaultRequiresFatherOrBondEvenInAScene()
    {
        var r = Expecting.Rig(6, father: "Carl C@W");
        Assert.Equal(MilkConsent.FatherAndBonds, r.Save.Pregnancy.RubbedBy);
        Assert.Equal(MilkConsent.FatherAndBonds, System.Text.Json.JsonSerializer.Deserialize<PregnancyState>("{}")!.RubbedBy);
        r.Run(15);
        BobAsks(r);
        Assert.Equal(0, r.Save.Pregnancy.RubsReceived);
    }

    [Fact]
    public void TheScenePartnerIsAllowedUnderPartners()
    {
        var r = Expecting.Rig(6, father: "Carl C@W");
        r.Engine.SetRubbedBy(MilkConsent.Partners);
        r.Run(15);
        BobAsks(r);
        Assert.Equal(3, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void TooFarAway()
    {
        var r = Carrier(MilkConsent.Anyone, distance: 5.01);
        BobAsks(r);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void AnAskAlreadyUpAtFirstSightIsNoAsk()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        r.Save.Pregnancy.RubbedBy = MilkConsent.Anyone;
        r.BobRub = new RubTag(BondHashes.Of(r.SelfKey!), 3);
        r.Run(3);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void AnAskForSomeoneElseIsNotMine()
    {
        var r = Carrier(MilkConsent.Anyone);
        r.BobRub = new RubTag(BondHashes.Of("Carl C@W"), 1);
        r.Run(1);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void PausedOrHiddenNothingHappens()
    {
        var r = Carrier(MilkConsent.Anyone);
        r.Engine.Pause();
        BobAsks(r);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
        r.Engine.Resume();
        r.Engine.SetHidden(true);
        BobAsks(r, 2);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void ThreeCountADay()
    {
        var r = Carrier(MilkConsent.Anyone);
        r.BobVisible = false;
        var peers = Enumerable.Range(1, 4).Select(i => new PeerRecord { Name = $"Peer {i}", World = "W" }).ToList();
        r.Others = peers.Select(p => new VisiblePlayer(p, 2, null, r.BobTag)).ToList();
        r.Run(2);
        r.Others = peers.Select(p => new VisiblePlayer(p, 2, null, r.BobTag, Rub: new RubTag(BondHashes.Of(r.SelfKey!), 1))).ToList();
        r.Run(1);
        Assert.Equal(3, r.Save.Pregnancy.RubsToday);
        Assert.Equal(9, r.Save.Pregnancy.Nurture);
    }

    /// Bob is the confirmed carrier here, and the character asks to rub his belly.
    [Fact]
    public void SomeoneCloseIsToldOfTheLabourAndTheBirth()
    {
        var r = Asker();
        r.BobKin = KinTag.Of(0, 0, 0, 1, 0);
        r.Run(1);
        r.BobBump = new BumpTag(0, 0, true);
        r.Run(3);
        Assert.Single(r.Host.Notes, n => n == "Bob B 正在分娩，靠近可以陪伴对方。");
        r.BobBump = null;
        r.Run(2);
        r.BobKin = KinTag.Of(1, 0, 0, 0, 1);
        r.Run(1);
        Assert.Single(r.Host.Notes, n => n == "Bob B 已分娩。");
    }

    private static EngineRig Asker(double distance = 2, bool bump = true)
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Playing = false;
        r.Distance = distance;
        if (bump) r.BobBump = new BumpTag(0, 0, false);
        r.Run(2);
        return r;
    }

    [Fact]
    public void AKickIsFeltStandingClose()
    {
        var r = Asker(distance: 5);
        r.BobBump = new BumpTag(1, 0, false);
        r.Run(3);
        Assert.Equal(1, r.Save.Pregnancy.KicksFelt);
        Assert.Contains("你感受到了 Bob B 的胎动。", r.Host.Notes);
    }

    [Fact]
    public void AKickCountAlreadyThereOrTooFarIsNotFelt()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon()) { Playing = false, Distance = 3, BobBump = new BumpTag(3, 0, false) };
        r.Run(3);
        Assert.Equal(0, r.Save.Pregnancy.KicksFelt);

        var far = Asker(distance: 5.01);
        far.BobBump = new BumpTag(1, 0, false);
        far.Run(1);
        Assert.Equal(0, far.Save.Pregnancy.KicksFelt);
    }

    [Fact]
    public void AskingPutsTheTagUpForHalfAMinute()
    {
        var r = Asker();
        Assert.True(r.Engine.CanRub(r.Bob));
        Assert.Null(r.Engine.RubOther(r.Now, r.Bob));
        r.Run(1);
        Assert.Equal($"R1|{BondHashes.Of(r.Bob.Key)}|1", r.Host.RubTags[^1]);
        Assert.Equal("请稍后再试。", r.Engine.RubOther(r.Now, r.Bob));
        r.Run(31);
        Assert.Null(r.Host.RubTags[^1]);
        Assert.Null(r.Engine.RubOther(r.Now, r.Bob));
        r.Run(1);
        Assert.Equal($"R1|{BondHashes.Of(r.Bob.Key)}|2", r.Host.RubTags[^1]);
    }

    [Fact]
    public void ARubGivenIsCountedWhenTheirCountRises()
    {
        var r = Asker();
        Assert.Null(r.Engine.RubOther(r.Now, r.Bob));
        r.Run(2);
        r.BobBump = new BumpTag(0, 1, false);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.RubsGiven);
        Assert.Contains("你抚摸了 Bob B 的孕腹。", r.Host.Notes);
        // Someone else's rub a moment later isn't this character's.
        r.BobBump = new BumpTag(0, 2, false);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.RubsGiven);
    }

    [Fact]
    public void ARiseWithNoAskOrTooLateIsNotCounted()
    {
        var r = Asker();
        r.BobBump = new BumpTag(0, 1, false);
        r.Run(1);
        Assert.Equal(0, r.Save.Pregnancy.RubsGiven);
        Assert.Null(r.Engine.RubOther(r.Now, r.Bob));
        r.Run(20);
        r.BobBump = new BumpTag(0, 2, false);
        r.Run(1);
        Assert.Equal(0, r.Save.Pregnancy.RubsGiven);
    }

    [Fact]
    public void AskingIsRefusedWithTheReason()
    {
        var far = Asker(distance: 9);
        Assert.False(far.Engine.CanRub(far.Bob));
        Assert.Equal("Bob B 距离太远。", far.Engine.RubOther(far.Now, far.Bob));
        var none = Asker(bump: false);
        Assert.Equal("Bob B 尚未确认怀孕。", none.Engine.RubOther(none.Now, none.Bob));
        var paused = Asker();
        paused.Engine.Pause();
        Assert.Equal("当前已暂停。", paused.Engine.RubOther(paused.Now, paused.Bob));
        paused.Engine.Resume();
        paused.Engine.SetHidden(true);
        Assert.Equal("当前已隐藏。", paused.Engine.RubOther(paused.Now, paused.Bob));
        Assert.Empty(paused.Host.RubTags);
    }
}
