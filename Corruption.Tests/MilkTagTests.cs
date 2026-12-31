using Corruption.Core;

namespace Corruption.Tests;

public class MilkingGivenTests
{
    private static EngineRig InScene()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.BobKin = new KinTag(1, 0, 0, 0);
        r.Run(11);
        return r;
    }

    [Fact]
    public void ThePartnersMilkingCountsAsOneGiven()
    {
        var r = InScene();
        // The Chinese build awards scene XP every second. Compare the same tick without milking.
        var control = InScene();
        control.Run(1);
        r.BobKin = new KinTag(1, 0, 1, 0);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.MilkingsGiven);
        Assert.Equal(control.Save.Xp, r.Save.Xp);
        Assert.Equal(control.Save.Wallet.Sins, r.Save.Wallet.Sins);
    }

    [Fact]
    public void AStrangerNearbyDoesNot()
    {
        var r = new EngineRig { Playing = false, BobKin = new KinTag(1, 0, 0, 0) };
        r.Run(11);
        r.BobKin = new KinTag(1, 0, 1, 0);
        r.Run(2);
        Assert.Equal(0, r.Save.Pregnancy.MilkingsGiven);
    }

    [Fact]
    public void SomeoneJustSeenDoesNot()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Run(11);
        r.BobKin = new KinTag(1, 0, 7, 0);
        r.Run(2);
        Assert.Equal(0, r.Save.Pregnancy.MilkingsGiven);
    }

    [Fact]
    public void OnceAMinute()
    {
        var r = InScene();
        r.BobKin = new KinTag(1, 0, 1, 0);
        r.Run(5);
        r.BobKin = new KinTag(1, 0, 2, 0);
        r.Run(5);
        Assert.Equal(1, r.Save.Pregnancy.MilkingsGiven);
        r.Run(60);
        r.BobKin = new KinTag(1, 0, 3, 0);
        r.Run(1);
        Assert.Equal(2, r.Save.Pregnancy.MilkingsGiven);
    }

    [Fact]
    public void LactatingAloneIsEnoughAndAMilkingCounts()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 3, r.Now);
        Lactation.Start(r.Save.Pregnancy, r.Now.AddHours(-8));
        r.Run(11);
        Assert.Equal("K1|0|0|0|0|3", r.Host.KinTags[^1]);
        Assert.Null(r.Engine.MilkByHand(r.Now));
        r.Run(2);
        Assert.Equal("K1|0|0|1|0|1", r.Host.KinTags[^1]);
    }
}

public class MilkTagTests
{
    [Fact]
    public void RoundTrip()
    {
        var tag = new MilkTag(BondHashes.Of("Alice A@W"), 7);
        Assert.Equal($"M1|{BondHashes.Of("Alice A@W")}|7", tag.Format());
        Assert.Equal(tag, MilkTag.Parse(tag.Format()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("M1|0a1b2c3d")]
    [InlineData("M1|0a1b2c3d|0")]
    [InlineData("M1|0a1b2c3d|10000")]
    [InlineData("M1|0A1B2C3D|1")]
    [InlineData("M1|alice|1")]
    [InlineData("M2|0a1b2c3d|1")]
    [InlineData("M1|0a1b2c3d|1|2")]
    public void AnythingElseReadsAsAbsent(string? text) => Assert.Null(MilkTag.Parse(text));
}

public class MilkedByOthersTests
{
    /// Lactating and full, with Bob standing close and no scene.
    private static EngineRig Full(MilkConsent who)
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon()) { Playing = false, Distance = 2 };
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 3, r.Now);
        Lactation.Start(r.Save.Pregnancy, r.Now.AddHours(-8));
        r.Save.Pregnancy.MilkedBy = who;
        r.Run(2);
        return r;
    }

    private static MilkTag Ask(EngineRig r, int count = 1) => new(BondHashes.Of(r.SelfKey!), count);

    [Theory]
    [InlineData(MilkConsent.FatherOnly, true, false, true)]
    [InlineData(MilkConsent.FatherOnly, false, true, false)]
    [InlineData(MilkConsent.FatherAndBonds, true, false, true)]
    [InlineData(MilkConsent.FatherAndBonds, false, true, true)]
    [InlineData(MilkConsent.FatherAndBonds, false, false, false)]
    [InlineData(MilkConsent.Partners, true, false, true)]
    [InlineData(MilkConsent.Nobody, true, true, false)]
    public void PermissionUsesTheBirthEvenAfterAnotherConception(MilkConsent permission, bool father, bool bonded, bool allowed)
    {
        var r = Expecting.Rig(14, father: father ? "Bob B@W" : "Carl C@W", started: false);
        r.Playing = false;
        r.Distance = 5;
        var p = r.Save.Pregnancy;
        Assert.Equal(MilkConsent.FatherAndBonds, p.MilkedBy);
        p.LabourEnabled = false;
        r.Run(2);
        Assert.Null(p.FatherKey);
        Assert.Equal(p.BirthLog.Single().FatherKey, p.LactationFatherKey);
        r.Now = r.Now.AddDays(3);
        r.Run(1);
        PregnancyBook.Conceive(p, r.Now, father ? "Carl C@W" : "Bob B@W");
        if (bonded) r.Save.Bonds.Add(new BondEntry { Key = r.Bob.Key, Formed = true });
        r.Engine.SetMilkedBy(permission);
        r.BobMilk = Ask(r);
        r.Run(1);
        Assert.Equal(allowed ? 1 : 0, p.Milkings);
        r.Engine.SetLactation(false);
        Assert.Null(p.LactationFatherKey);
    }

    [Fact]
    public void MissingBirthFatherDoesNotGrantAccessToANewFather()
    {
        var r = Full(MilkConsent.FatherOnly);
        PregnancyBook.Conceive(r.Save.Pregnancy, r.Now, r.Bob.Key);
        r.BobMilk = Ask(r);
        r.Run(1);
        Assert.Equal(0, r.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void MovingIntoRangeNeedsAFreshRequest()
    {
        var r = Full(MilkConsent.Anyone);
        r.Distance = 5.01;
        r.BobMilk = Ask(r);
        r.Run(1);
        r.Distance = 5;
        r.Run(5);
        Assert.Equal(0, r.Save.Pregnancy.Milkings);
        r.BobMilk = Ask(r, 2);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void AssistedMilkingOnlyShowsOnAcceptedRequest()
    {
        var r = Full(MilkConsent.Nobody);
        r.Engine.SlappyOnly = true;
        r.SlappyHeart = 0;
        r.BobMilk = Ask(r);
        r.Run(1);
        Assert.Equal(0, r.Host.MilkShown);
        r.Engine.SetMilkedBy(MilkConsent.Anyone);
        r.BobMilk = Ask(r, 2);
        r.Run(3);
        Assert.Equal(1, r.Host.MilkShown);
    }

    [Fact]
    public void AnyoneCloseWhenAllowed()
    {
        var r = Full(MilkConsent.Anyone);
        var sins = r.Save.Wallet.Sins;
        r.BobMilk = Ask(r);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
        Assert.Equal(r.Bob.Key, r.Save.Pregnancy.LastMilkedBy);
        Assert.Equal(5, r.Save.Wallet.Sins - sins);
        Assert.Contains("Bob B 帮你排乳，+5 罪币。", r.Host.Notes);
        // The same ask still up changes nothing more.
        r.Save.Pregnancy.MilkEmptiedUtc = r.Now.AddHours(-8);
        r.Run(5);
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void NobodyMeansNobody()
    {
        var r = Full(MilkConsent.Nobody);
        r.BobMilk = Ask(r);
        r.Run(2);
        Assert.Equal(0, r.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void AStrangerIsNotAPartner()
    {
        var r = Full(MilkConsent.Partners);
        r.BobMilk = Ask(r);
        r.Run(2);
        Assert.Equal(0, r.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void TheScenePartnerIs()
    {
        var r = Full(MilkConsent.Partners);
        r.Playing = true;
        r.Run(11);
        Assert.True(r.Engine.IsVerified);
        r.Save.Pregnancy.MilkEmptiedUtc = r.Now.AddHours(-4);
        r.BobMilk = Ask(r);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
        Assert.Contains("Bob B 帮你排乳，+3 罪币。", r.Host.Notes);
    }

    [Fact]
    public void AnAskForSomeoneElseIsNotTheirs()
    {
        var r = Full(MilkConsent.Anyone);
        r.BobMilk = new MilkTag(BondHashes.Of("Carol C@W"), 1);
        r.Run(2);
        Assert.Equal(0, r.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void TooFarOrTooLittleOrPaused()
    {
        var far = Full(MilkConsent.Anyone);
        far.Distance = 9;
        far.Run(1);
        far.BobMilk = Ask(far);
        far.Run(2);
        Assert.Equal(0, far.Save.Pregnancy.Milkings);

        var little = Full(MilkConsent.Anyone);
        little.Save.Pregnancy.MilkEmptiedUtc = little.Now.AddHours(-1);
        little.BobMilk = Ask(little);
        little.Run(2);
        Assert.Equal(0, little.Save.Pregnancy.Milkings);

        var paused = Full(MilkConsent.Anyone);
        paused.Engine.Pause();
        paused.BobMilk = Ask(paused);
        paused.Run(2);
        Assert.Equal(0, paused.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void AnAskAlreadyUpWhenTheyWalkInIsOld()
    {
        var r = Full(MilkConsent.Anyone);
        r.BobVisible = false;
        r.Run(2);
        r.BobMilk = Ask(r, 3);
        r.BobVisible = true;
        r.Run(2);
        Assert.Equal(0, r.Save.Pregnancy.Milkings);
        r.BobMilk = Ask(r, 4);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
    }
}

public class MilkingOthersTests
{
    private static EngineRig Near(int milk)
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon()) { Playing = false, Distance = 2 };
        r.BobKin = new KinTag(1, 0, 0, 0, milk);
        r.Run(2);
        return r;
    }

    [Fact]
    public void TheAskGoesOutAndComesDownAgain()
    {
        var r = Near(KinTag.MilkReady);
        Assert.True(r.Engine.CanMilk(r.Bob));
        Assert.Null(r.Engine.MilkOther(r.Now, r.Bob));
        r.Run(1);
        Assert.Equal([$"M1|{BondHashes.Of(r.Bob.Key)}|1"], r.Host.MilkTags);
        r.Run(31);
        Assert.Null(r.Host.MilkTags[^1]);
        Assert.Equal(2, r.Host.MilkTags.Count);
        Assert.Null(r.Engine.MilkOther(r.Now, r.Bob));
        r.Run(1);
        Assert.Equal($"M1|{BondHashes.Of(r.Bob.Key)}|2", r.Host.MilkTags[^1]);
    }

    [Fact]
    public void RefusedWithItsReason()
    {
        var none = Near(KinTag.MilkNone);
        Assert.Equal("Bob B 不在泌乳期。", none.Engine.MilkOther(none.Now, none.Bob));
        var low = Near(KinTag.MilkLow);
        Assert.Equal("Bob B 的乳汁不足。", low.Engine.MilkOther(low.Now, low.Bob));

        var far = Near(KinTag.MilkFull);
        far.Distance = 9;
        far.Run(1);
        Assert.False(far.Engine.CanMilk(far.Bob));
        Assert.Equal("Bob B 距离过远。", far.Engine.MilkOther(far.Now, far.Bob));

        var twice = Near(KinTag.MilkFull);
        Assert.Null(twice.Engine.MilkOther(twice.Now, twice.Bob));
        Assert.Equal("请等待 5 秒再请求。", twice.Engine.MilkOther(twice.Now, twice.Bob));

        var paused = Near(KinTag.MilkFull);
        paused.Engine.Pause();
        Assert.Equal("已暂停。", paused.Engine.MilkOther(paused.Now, paused.Bob));
        Assert.Empty(paused.Host.MilkTags);
    }

    [Fact]
    public void TheirMilkingAfterTheAskCountsAsGiven()
    {
        var r = Near(KinTag.MilkFull);
        Assert.Null(r.Engine.MilkOther(r.Now, r.Bob));
        r.Run(2);
        r.BobKin = new KinTag(1, 0, 1, 0, KinTag.MilkLow);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.MilkingsGiven);
    }

    [Theory]
    [InlineData(2, 2, true)]
    [InlineData(16, 2, false)]
    [InlineData(2, 6, false)]
    public void HandAnimationRequiresARecentRequestAndANearbyResponse(int delay, int distance, bool plays)
    {
        var r = Near(KinTag.MilkFull);
        r.Engine.SlappyOnly = true;
        Assert.Null(r.Engine.MilkOther(r.Now, r.Bob));
        r.Run(delay);
        Assert.Empty(r.Host.SlappyGrabs);
        r.Distance = distance;
        r.BobKin = new KinTag(1, 0, 1, 0, KinTag.MilkLow);
        r.Run(2);
        if (plays) Assert.Equal(r.Bob.Key, Assert.Single(r.Host.SlappyGrabs)?.Key);
        else Assert.Empty(r.Host.SlappyGrabs);
    }

    [Fact]
    public void WithoutAnAskItDoesNot()
    {
        var r = Near(KinTag.MilkFull);
        r.BobKin = new KinTag(1, 0, 1, 0, KinTag.MilkLow);
        r.Run(2);
        Assert.Equal(0, r.Save.Pregnancy.MilkingsGiven);
    }
}
