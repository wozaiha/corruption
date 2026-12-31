using Corruption.Core;

namespace Corruption.Tests;

public class KinTagTests
{
    [Fact]
    public void RoundTrip()
    {
        var tag = KinTag.Of(3, 1, 12, 2, KinTag.MilkReady);
        Assert.Equal("K1|3|1|12|2|2", tag.Format());
        Assert.Equal(tag, KinTag.Parse(tag.Format()));
    }

    [Fact]
    public void Caps()
    {
        var tag = KinTag.Of(5000, 5000, 99999, 40);
        Assert.Equal(new KinTag(999, 999, 9999, 9), tag);
        Assert.Equal(KinTag.MilkFull, KinTag.Of(0, 0, 0, 0, 9).Milk);
        Assert.Equal(new KinTag(0, 0, 0, 0), KinTag.Of(-1, -1, -1, -1));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("K1|3|1|12")]
    [InlineData("K1|3|1|12|2")]
    [InlineData("K1|3|1|12|2|0|0")]
    [InlineData("K1|3|1|12|2|4")]
    [InlineData("K2|3|1|12|2")]
    [InlineData("K1|1000|1|12|2|0")]
    [InlineData("K1|3|1|10000|2|0")]
    [InlineData("K1|3|1|12|10|0")]
    [InlineData("K1|-3|1|12|2")]
    [InlineData("K1|x|1|12|2")]
    public void AnythingElseReadsAsAbsent(string? text) => Assert.Null(KinTag.Parse(text));

    [Theory]
    [InlineData(3, 0, "3 个孩子的母亲")]
    [InlineData(0, 2, "2 个孩子的父亲")]
    [InlineData(1, 2, "1 个孩子的母亲 · 2 个孩子的父亲")]
    [InlineData(0, 0, "")]
    public void TheChildrenToken(int born, int fathered, string text)
    {
        Assert.Equal(text, KinTag.Describe(born, fathered));
        Assert.Equal(text, PlateComposer.Render("{children}", new PlateValues(10, 0, Born: born, Fathered: fathered)));
        Assert.Empty(PlateComposer.UnknownTokens("{children}"));
    }

    [Fact]
    public void SecretTwinsAreHiddenEvenWithAnExistingFamilyAndRepublishAfterReconnect()
    {
        var r = Idle();
        GiveBirth(r);
        r.Engine.ForceTwins = true;
        r.Engine.DebugConceive(r.Now, r.Bob);
        r.Run(2);
        Assert.Equal(["K1|1|0|0|0|0"], r.Host.KinTags);
        PregnancyBook.Confirm(r.Save.Pregnancy, r.Now);
        r.Run(1);
        Assert.Equal("K1|1|0|0|2|0", r.Host.KinTags[^1]);
        r.Engine.RepublishTag();
        r.Run(2);
        Assert.Equal(3, r.Host.KinTags.Count);
        Assert.Equal("K1|1|0|0|2|0", r.Host.KinTags[^1]);
        r.Exclusion = Exclusion.Lalafell;
        r.Run(1);
        Assert.Null(r.Host.KinTags[^1]);
    }

    private static EngineRig Idle()
    {
        var r = new EngineRig { Playing = false };
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        return r;
    }

    private static void GiveBirth(EngineRig r, int children = 1)
    {
        var p = r.Save.Pregnancy;
        PregnancyBook.Enable(p, true, true, 3, r.Now);
        p.Births++;
        p.BirthLog.Add(new BirthRecord { BornUtc = r.Now, ConceivedUtc = r.Now.AddDays(-14), Children = Enumerable.Range(0, children).Select(_ => new ChildRecord()).ToList() });
    }

    [Fact]
    public void NothingToSayPublishesNothing()
    {
        var r = Idle();
        PregnancyBook.Enable(r.Save.Pregnancy, true, true, 3, r.Now);
        r.Run(3);
        Assert.Empty(r.Host.KinTags);
        Assert.Null(r.Engine.OwnKin());
    }

    [Fact]
    public void TheFirstChildPublishesItAndOnlyChangesWriteAgain()
    {
        var r = Idle();
        GiveBirth(r);
        r.Run(5);
        Assert.Equal(["K1|1|0|0|0|0"], r.Host.KinTags);
        r.Save.Pregnancy.Fathered = 2;
        r.Run(5);
        Assert.Equal(["K1|1|0|0|0|0", "K1|1|2|0|0|0"], r.Host.KinTags);
        Assert.Equal(1, r.Engine.OwnPlate.Born);
        Assert.Equal(2, r.Engine.OwnPlate.Fathered);
    }

    [Fact]
    public void HidingAndTurningPregnancyOffClearIt()
    {
        var r = Idle();
        GiveBirth(r, 2);
        r.Run(2);
        Assert.Equal("K1|2|0|0|0|0", r.Host.KinTags[^1]);
        r.Engine.SetHidden(true);
        r.Run(2);
        Assert.Null(r.Host.KinTags[^1]);
        r.Engine.SetHidden(false);
        r.Run(2);
        Assert.Equal("K1|2|0|0|0|0", r.Host.KinTags[^1]);
        r.Engine.DisablePregnancy();
        r.Run(2);
        Assert.Null(r.Host.KinTags[^1]);
        Assert.Equal(0, r.Engine.OwnPlate.Born);
    }

    [Fact]
    public void ATagThatCouldNotBeWrittenIsTriedAgain()
    {
        var r = Idle();
        GiveBirth(r);
        r.Host.TagsWork = false;
        r.Run(2);
        r.Host.TagsWork = true;
        r.Run(2);
        Assert.Equal(["K1|1|0|0|0|0"], r.Host.KinTags);
    }

    [Fact]
    public void ANearbyPlayersCountsShowOnTheirPlate()
    {
        var r = Idle();
        r.BobKin = new KinTag(3, 1, 0, 0);
        r.Run(1);
        var plate = r.Engine.PlateOf(r.Bob)!.Value;
        Assert.Equal("3 个孩子的母亲 · 1 个孩子的父亲", PlateComposer.Render("{children}", plate));
        r.BobKin = null;
        r.Run(1);
        Assert.Equal("", PlateComposer.Render("{children}", r.Engine.PlateOf(r.Bob)!.Value));
    }
}

public class FatherOfTwinsTests
{
    private static BodyTag Carrying(string father) => new(BodyFlags.CanCarry, PregnancyStage.Second, BondHashes.Of(father));

    private static EngineRig Near(KinTag? kin)
        => new() { Playing = false, BobBody = Carrying("Alice A@W"), BobKin = kin };

    [Fact]
    public void ExistingFatherCreditOnlyAddsTheSecondChild()
    {
        var r = Near(new KinTag(0, 0, 0, 2));
        r.Save.Pregnancy.ToldFather.Add(r.Bob.Key);
        r.Save.Pregnancy.Fathered = 1;
        r.Run(3);
        Assert.Equal(2, r.Save.Pregnancy.Fathered);
    }

    [Fact]
    public void TwinsCountTwo()
    {
        var r = Near(new KinTag(0, 0, 0, 2));
        r.Run(5);
        Assert.Equal(2, r.Save.Pregnancy.Fathered);
        Assert.Single(r.Host.Notes, n => n == "Bob B 怀着你的双胞胎。");
    }

    [Fact]
    public void WithoutAFamilyTagItIsOne()
    {
        var r = Near(null);
        r.Run(5);
        Assert.Equal(1, r.Save.Pregnancy.Fathered);
        Assert.Single(r.Host.Notes, n => n == "Bob B 怀着你的孩子。");
    }

    [Fact]
    public void ACountThatArrivesLateTopsItUpOnce()
    {
        var r = Near(null);
        r.Run(2);
        Assert.Equal(1, r.Save.Pregnancy.Fathered);
        r.BobKin = new KinTag(0, 0, 0, 2);
        r.Run(5);
        Assert.Equal(2, r.Save.Pregnancy.Fathered);
        r.BobKin = null;
        r.Run(2);
        r.BobKin = new KinTag(0, 0, 0, 2);
        r.Run(2);
        Assert.Equal(2, r.Save.Pregnancy.Fathered);
    }

    [Fact]
    public void ANewPregnancyCountsAgain()
    {
        var r = Near(new KinTag(0, 0, 0, 2));
        r.Run(2);
        r.BobBody = BodyTag.Empty;
        r.BobKin = new KinTag(2, 0, 0, 0);
        r.Run(2);
        r.BobBody = Carrying("Alice A@W");
        r.BobKin = new KinTag(2, 0, 0, 1);
        r.Run(2);
        Assert.Equal(3, r.Save.Pregnancy.Fathered);
    }
}
