using Corruption.Core;

namespace Corruption.Tests;

public class InterestCatalogTests
{
    [Fact]
    public void IdsAreUniqueAndFound()
    {
        Assert.Equal(InterestCatalog.StatusTags.Count, InterestCatalog.StatusTags.Select(t => t.Id).Distinct().Count());
        Assert.Equal(InterestCatalog.Intents.Count, InterestCatalog.Intents.Select(t => t.Id).Distinct().Count());
        Assert.All(InterestCatalog.StatusTags, t => Assert.Same(t, InterestCatalog.FindStatusTag(t.Id)));
        Assert.All(InterestCatalog.Intents, i => Assert.Same(i, InterestCatalog.FindIntent(i.Id)));
        Assert.All(InterestCatalog.StatusTags, t => Assert.True(InterestCatalog.IsValidId(t.Id)));
        Assert.All(InterestCatalog.Intents, i => Assert.True(InterestCatalog.IsValidId(i.Id)));
        Assert.DoesNotContain(InterestCatalog.Intents, i => i.Id == InterestCatalog.Yes);
        Assert.All(InterestCatalog.Roles, r => Assert.Equal(r, InterestCatalog.RoleOf(InterestCatalog.RoleLetter(r).ToString())));
        Assert.All(InterestCatalog.BodyLabels, b => Assert.Equal(b, InterestCatalog.BodyOf(InterestCatalog.BodyLetter(b).ToString())));
    }

    [Fact]
    public void TheListsAreTheOnesAgreed()
    {
        Assert.Equal(["求欢中", "自由使用", "先询问", "仅旁观"], InterestCatalog.StatusTags.Select(t => t.Name));
        Assert.Equal(["", "女性", "扶她", "男性"], InterestCatalog.BodyLabels.Select(InterestCatalog.BodyName));
        Assert.Equal(2, InterestCatalog.MaxStatusTags);
        Assert.Equal(["一起互动", "我做攻方", "我做受方", "观看对方", "邀请对方观看", "拥抱"], InterestCatalog.Intents.Select(i => i.Name));
    }

    [Fact]
    public void APingIsDescribedInWords()
    {
        Assert.Equal("Bob B 想做你的攻方。", InterestCatalog.Describe("Bob B", "top"));
        Assert.Equal("Bob B 想请你观看表演。", InterestCatalog.Describe("Bob B", "show"));
        Assert.Equal("Bob B 对你感兴趣。", InterestCatalog.Describe("Bob B", "fromthefuture"));
        Assert.Equal("Bob B 也对你感兴趣。", InterestCatalog.Describe("Bob B", InterestCatalog.Yes));
    }

    [Theory]
    [InlineData("top", "top")]
    [InlineData("TOP", "top")]
    [InlineData(" cuddle ", "cuddle")]
    [InlineData("show", "show")]
    [InlineData("nothing", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ATypedIntentIsMatched(string? typed, string? id) => Assert.Equal(id, InterestCatalog.MatchIntent(typed)?.Id);
}

public class InterestTagTests
{
    [Fact]
    public void LooksLikeTheOtherTags()
    {
        Assert.Equal("L1|t|p|dtf,free", new InterestTag(Role.Top, BodyLabel.FemalePlus, ["dtf", "free"]).Format());
        Assert.Equal("L1|-|-|-", InterestTag.Empty.Format());
        Assert.Equal("扶她 · 攻 · 求欢中 · 自由使用", new InterestTag(Role.Top, BodyLabel.FemalePlus, ["dtf", "free"]).Line);
        Assert.Equal("", InterestTag.Empty.Line);
    }

    [Fact]
    public void ExtraLabelsKeepTheLegacyFirstLetterAndBothStatusSlots()
    {
        var save = new CharacterSave { BodyLabel = BodyLabel.Male, StatusTags = ["dtf", "free"] };
        Assert.True(InterestBook.SetBody(save, BodyLabel.FemalePlus, true));
        Assert.True(InterestBook.SetBody(save, BodyLabel.Female, true));
        Assert.False(InterestBook.SetBody(save, BodyLabel.Female, true));
        var tag = InterestBook.TagOf(save);
        Assert.Equal("L1|-|f|dtf,free,alsofplus,alsom", tag.Format());
        var read = InterestTag.Parse(tag.Format())!.Value;
        Assert.Equal(tag, read);
        Assert.Equal("女性/扶她/男性 · 求欢中 · 自由使用", read.Line);
        Assert.True(InterestBook.SetBody(save, BodyLabel.Female, false));
        Assert.Equal("L1|-|p|dtf,free,alsom", InterestBook.TagOf(save).Format());
        Assert.True(InterestBook.SetBody(save, BodyLabel.Male, false));
        Assert.True(InterestBook.SetBody(save, BodyLabel.FemalePlus, false));
        Assert.Equal("求欢中 · 自由使用", InterestBook.TagOf(save).Line);
    }

    [Theory]
    [InlineData("L1|t|p|dtf,free")]
    [InlineData("L1|-|-|-")]
    [InlineData("L1|b|f|-")]
    [InlineData("L1|s|m|fromthefuture")]
    public void RoundTrips(string text) => Assert.Equal(text, InterestTag.Parse(text)!.Value.Format());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("L2|t|f|-")]
    [InlineData("L1|t|-")]
    [InlineData("L1|x|f|-")]
    [InlineData("L1|T|f|-")]
    [InlineData("L1|t|x|-")]
    [InlineData("L1|t|F|-")]
    [InlineData("L1|t|f|DTF")]
    [InlineData("L1|t|f|a b")]
    [InlineData("L1|t|f|")]
    [InlineData("L1|t|f|a,b,c,d,e,f,g,h,i")]
    public void RejectsMalformedTags(string? text) => Assert.Null(InterestTag.Parse(text));

    [Fact]
    public void UnknownStatusTagsAreKeptButNotShown()
    {
        var tag = InterestTag.Parse("L1|b|-|newtag,dtf")!.Value;
        Assert.Equal(["newtag", "dtf"], tag.StatusTags);
        Assert.Equal(["dtf"], tag.KnownStatusTags.Select(t => t.Id));
        Assert.Equal("求欢中", tag.StatusText);
    }

    [Fact]
    public void ComparesByWhatItSays()
    {
        Assert.Equal(new InterestTag(Role.Top, BodyLabel.Male, ["dtf"]), new InterestTag(Role.Top, BodyLabel.Male, ["dtf"]));
        Assert.NotEqual(new InterestTag(Role.Top, BodyLabel.Male, ["dtf"]), new InterestTag(Role.Top, BodyLabel.Male, ["free"]));
        Assert.NotEqual(new InterestTag(Role.Top, BodyLabel.Male, ["dtf"]), new InterestTag(Role.Top, BodyLabel.Female, ["dtf"]));
    }
}

public class PingTagTests
{
    private static readonly string Hash = BondHashes.Of("Bob B@W");

    [Fact]
    public void RoundTrips()
    {
        var text = $"I1|{Hash}|4|top";
        Assert.Equal(text, new PingTag(Hash, 4, "top").Format());
        Assert.Equal(new PingTag(Hash, 4, "top"), PingTag.Parse(text));
    }

    [Fact]
    public void AnUnknownIntentStillParses()
        => Assert.Equal("Bob B 对你感兴趣。", InterestCatalog.Describe("Bob B", PingTag.Parse($"I1|{Hash}|1|somethingnew")!.Value.Intent));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("I2|0a1b2c3d|1|top")]
    [InlineData("I1|0a1b2c3d|1")]
    [InlineData("I1|nothash|1|top")]
    [InlineData("I1|0A1B2C3D|1|top")]
    [InlineData("I1|0a1b2c3d|0|top")]
    [InlineData("I1|0a1b2c3d|10000|top")]
    [InlineData("I1|0a1b2c3d|-1|top")]
    [InlineData("I1|0a1b2c3d|1|Top")]
    [InlineData("I1|0a1b2c3d|1|")]
    public void RejectsMalformedTags(string? text) => Assert.Null(PingTag.Parse(text));
}

public class InterestBookTests
{
    [Fact]
    public void ASaveFromBeforeHasNothingChosen()
    {
        var save = JsonStore.Deserialize<CharacterSave>("{\"Level\": 12}")!;
        Assert.Equal(Role.NotSet, save.Role);
        Assert.Equal(BodyLabel.NotSet, save.BodyLabel);
        Assert.Equal("", InterestBook.TagOf(save).Line);
        Assert.Empty(save.StatusTags);
        Assert.Equal(PingConsent.Anyone, save.PingsFrom);
        Assert.Empty(save.MutedPings);
    }

    [Fact]
    public void TheChoicesAreSavedAndSurviveAReset()
    {
        var save = new CharacterSave { Role = Role.Switch, BodyLabel = BodyLabel.FemalePlus, StatusTags = ["dtf", "ask"], PingsFrom = PingConsent.Bonded };
        save.MoreBodyLabels.Add(BodyLabel.Male);
        save.MutedPings.Add("Carol C@W");
        save.ResetProgress(EngineRig.T0);
        var back = JsonStore.Deserialize<CharacterSave>(JsonStore.Serialize(save))!;
        Assert.Equal(Role.Switch, back.Role);
        Assert.Equal(BodyLabel.FemalePlus, back.BodyLabel);
        Assert.Equal("扶她/男性", InterestBook.TagOf(back).BodyText);
        Assert.Equal(["dtf", "ask"], back.StatusTags);
        Assert.Equal(PingConsent.Bonded, back.PingsFrom);
        Assert.Equal(["Carol C@W"], back.MutedPings);
    }

    [Fact]
    public void UpToTwoInTheOrderChosen()
    {
        var save = new CharacterSave();
        Assert.Null(InterestBook.Add(save, "free"));
        Assert.Null(InterestBook.Add(save, "dtf"));
        Assert.Null(InterestBook.Add(save, "dtf"));
        Assert.Equal("最多选择 2 个状态标签，请先取消一个。", InterestBook.Add(save, "watch"));
        Assert.Equal(["free", "dtf"], save.StatusTags);
        Assert.True(InterestBook.Remove(save, "free"));
        Assert.Null(InterestBook.Add(save, "ask"));
        Assert.Equal(["dtf", "ask"], save.StatusTags);
        Assert.NotNull(InterestBook.Add(save, "freetext"));
    }

    [Fact]
    public void CleaningDropsWhatCannotBe()
    {
        var save = new CharacterSave { StatusTags = ["dtf", "dtf", "gone", "free", "ask", "watch"] };
        Assert.True(InterestBook.Clean(save));
        Assert.Equal(["dtf", "free"], save.StatusTags);
    }
}

public class PingInboxTests
{
    private static readonly DateTime T = EngineRig.T0;

    private static IncomingPing From(int n) => new(new PeerRecord { Name = $"Peer {n}", World = "W" }, "play", "");

    [Fact]
    public void OneShowsAndThreeWait()
    {
        var inbox = new PingInbox();
        Assert.True(inbox.Add(T, From(1)));
        Assert.True(inbox.Add(T, From(2)));
        Assert.True(inbox.Add(T, From(3)));
        Assert.True(inbox.Add(T, From(4)));
        Assert.False(inbox.Add(T, From(5)));
        Assert.Equal("Peer 1", inbox.Showing!.From.Name);
        Assert.Equal(3, inbox.Waiting);
        inbox.Close(T);
        Assert.Equal("Peer 2", inbox.Showing!.From.Name);
    }

    [Fact]
    public void OneLeftAloneCloses()
    {
        var inbox = new PingInbox();
        inbox.Add(T, From(1));
        inbox.Add(T, From(2));
        inbox.Update(T.AddSeconds(19));
        Assert.Equal("Peer 1", inbox.Showing!.From.Name);
        inbox.Update(T.AddSeconds(20));
        Assert.Equal("Peer 2", inbox.Showing!.From.Name);
        inbox.Update(T.AddSeconds(39));
        Assert.NotNull(inbox.Showing);
        inbox.Update(T.AddSeconds(40));
        Assert.Null(inbox.Showing);
    }

    [Fact]
    public void ClearingDropsEverything()
    {
        var inbox = new PingInbox();
        inbox.Add(T, From(1));
        inbox.Add(T, From(2));
        inbox.Clear();
        Assert.Null(inbox.Showing);
        Assert.Equal(0, inbox.Waiting);
    }
}

public class InterestEngineTests
{
    /// Standing near Bob, nobody playing.
    private static EngineRig Rig()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon()) { Playing = false, Distance = 5 };
        r.Run(2);
        return r;
    }

    private static string Mine(EngineRig r) => BondHashes.Of(r.SelfKey!);

    /// Bob pings this character, a second after being seen without one.
    private static void BobPings(EngineRig r, string intent = "top", int count = 1)
    {
        r.BobPing = new PingTag(Mine(r), count, intent);
        r.Run(1);
    }

    // ── The interest tag ──

    [Fact]
    public void TheTagGoesOutOnceEvenWithNothingChosen()
    {
        var r = Rig();
        r.Run(60);
        Assert.Equal(["L1|-|-|-"], r.Host.InterestTags);
        Assert.Equal("", r.Engine.OwnPlate.Interest);
    }

    [Fact]
    public void AChangeWritesItOnce()
    {
        var r = Rig();
        r.Engine.SetRole(Role.Top);
        r.Engine.SetBodyLabel(BodyLabel.Male, true);
        Assert.Null(r.Engine.SetStatusTag("dtf", true));
        r.Run(5);
        Assert.Equal(["L1|-|-|-", "L1|t|m|dtf"], r.Host.InterestTags);
        Assert.Equal(["dtf"], r.Save.StatusTags);
        Assert.Null(r.Engine.SetStatusTag("dtf", false));
        r.Run(1);
        Assert.Equal("L1|t|m|-", r.Host.InterestTags[^1]);
    }

    [Fact]
    public void AThirdStatusTagIsRefused()
    {
        var r = Rig();
        foreach (var id in new[] { "dtf", "free" }) Assert.Null(r.Engine.SetStatusTag(id, true));
        Assert.NotNull(r.Engine.SetStatusTag("watch", true));
        Assert.Equal(2, r.Save.StatusTags.Count);
    }

    [Fact]
    public void ATagThisVersionDoesNotKnowIsDropped()
    {
        var r = Rig();
        r.Save.StatusTags = ["dtf", "breed"];
        r.Run(1);
        Assert.Equal("L1|-|-|dtf", r.Host.InterestTags[^1]);
        Assert.Equal(["dtf"], r.Save.StatusTags);
    }

    [Fact]
    public void NoTagBeforeSetupHiddenOrExcluded()
    {
        var before = new EngineRig(balance: new Balance().WithoutMoon()) { Playing = false };
        before.Save.Setup = null;
        before.Run(3);
        Assert.Empty(before.Host.InterestTags);

        var hidden = Rig();
        hidden.Engine.SetRole(Role.Bottom);
        hidden.Engine.SetHidden(true);
        hidden.Run(2);
        Assert.Null(hidden.Host.InterestTags[^1]);
        hidden.Engine.SetHidden(false);
        hidden.Run(1);
        Assert.Equal("L1|b|-|-", hidden.Host.InterestTags[^1]);
        Assert.Equal(Role.Bottom, hidden.Save.Role);

        var lalafell = Rig();
        lalafell.Exclusion = Exclusion.Lalafell;
        lalafell.Run(2);
        Assert.Null(lalafell.Host.InterestTags[^1]);
    }

    [Fact]
    public void ItIsWrittenAgainWhenSimpleHeelsAppears()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon()) { Playing = false };
        r.Host.TagsWork = false;
        r.Run(3);
        Assert.Empty(r.Host.InterestTags);
        r.Host.TagsWork = true;
        r.Engine.RepublishTag();
        r.Run(1);
        Assert.Equal(["L1|-|-|-"], r.Host.InterestTags);
        r.Engine.RepublishTag();
        r.Run(1);
        Assert.Equal(["L1|-|-|-", "L1|-|-|-"], r.Host.InterestTags);
    }

    // ── Labels ──

    [Fact]
    public void OthersLabelsComeFromTheirTag()
    {
        var r = Rig();
        // Whatever their anatomy says, the label is the one they chose.
        r.BobBody = BodyTag.Empty with { Flags = Anatomies.Flags(Anatomy.Vagina) };
        r.BobInterest = new InterestTag(Role.Top, BodyLabel.FemalePlus, ["dtf", "newtag", "free"]);
        r.Run(1);
        Assert.Equal("扶她", r.Engine.BodyLabelOf(r.Bob));
        Assert.Equal("扶她 · 攻 · 求欢中 · 自由使用", r.Engine.LabelsOf(r.Bob));
        Assert.Equal("扶她 · 攻 · 求欢中 · 自由使用", r.Engine.PlateOf(r.Bob)!.Value.Interest);
    }

    [Fact]
    public void AnOlderClientShowsNothingAndCannotBePinged()
    {
        var r = Rig();
        r.BobInterest = null;
        r.Run(1);
        Assert.Equal("", r.Engine.PlateOf(r.Bob)!.Value.Interest);
        Assert.False(r.Engine.CanPing(r.Bob));
        Assert.Equal("Bob B 当前无法接收邀请。", r.Engine.Ping(r.Now, r.Bob, "play"));
        r.Run(1);
        Assert.Empty(r.Host.PingTags);
    }

    [Fact]
    public void NothingShowsUntilItIsChosen()
    {
        var r = Rig();
        r.Run(1);
        Assert.Equal("", r.Engine.BodyLabelOf(r.Bob));
        Assert.Equal("", r.Engine.PlateOf(r.Bob)!.Value.Interest);
        Assert.Equal("", r.Engine.OwnBodyLabel);
        Assert.Equal("", r.Engine.OwnPlate.Interest);
    }

    [Fact]
    public void TheOwnLabelIsTheOneChosenWhateverTheAnatomy()
    {
        var r = Rig();
        r.Save.Anatomy = Anatomy.Vagina;
        r.Host.PenisBones = true;
        r.Engine.SetBodyLabel(BodyLabel.Male, true);
        r.Engine.SetRole(Role.Switch);
        r.Run(1);
        Assert.Equal("男性", r.Engine.OwnBodyLabel);
        Assert.Equal("男性 · 双向", r.Engine.OwnPlate.Interest);
        Assert.Equal("L1|s|m|-", r.Host.InterestTags[^1]);
        r.Engine.SetBodyLabel(BodyLabel.Male, false);
        r.Run(1);
        Assert.Equal("双向", r.Engine.OwnPlate.Interest);
    }

    // ── Sending ──

    [Fact]
    public void APingGoesOutForHalfAMinute()
    {
        var r = Rig();
        Assert.True(r.Engine.CanPing(r.Bob));
        Assert.Null(r.Engine.Ping(r.Now, r.Bob, "top"));
        Assert.Contains("已告知 Bob B，你的意向为「我做攻方」。", r.Host.Notes);
        r.Run(1);
        Assert.Equal([$"I1|{BondHashes.Of(r.Bob.Key)}|1|top"], r.Host.PingTags);
        r.Run(28);
        Assert.Single(r.Host.PingTags);
        r.Run(2);
        Assert.Null(r.Host.PingTags[^1]);
    }

    [Fact]
    public void TheWaitsAreKept()
    {
        var r = Rig();
        var carol = new PeerRecord { Name = "Carol C", World = "W" };
        r.Others = [new VisiblePlayer(carol, 6, null, r.BobTag, Interest: InterestTag.Empty)];
        r.Run(1);
        Assert.Null(r.Engine.Ping(r.Now, r.Bob, "play"));
        r.Run(2);
        Assert.Equal("请稍后再试。", r.Engine.Ping(r.Now, carol, "play"));
        r.Run(8);
        Assert.Null(r.Engine.Ping(r.Now, carol, "cuddle"));
        r.Run(1);
        Assert.Equal($"I1|{BondHashes.Of(carol.Key)}|2|cuddle", r.Host.PingTags[^1]);
        r.Run(10);
        Assert.Equal("请稍后再邀请 Bob B。", r.Engine.Ping(r.Now, r.Bob, "play"));
        r.Run(40);
        Assert.Null(r.Engine.Ping(r.Now, r.Bob, "play"));
    }

    [Fact]
    public void APingIsRefusedWithTheReason()
    {
        var r = Rig();
        Assert.NotNull(r.Engine.Ping(r.Now, r.Bob, "nothing"));
        Assert.Equal("Stranger S 当前无法接收邀请。", r.Engine.Ping(r.Now, new PeerRecord { Name = "Stranger S", World = "W" }, "play"));
        r.Engine.Pause();
        Assert.Equal("当前已暂停。", r.Engine.Ping(r.Now, r.Bob, "play"));
        r.Engine.Resume();
        r.Engine.SetHidden(true);
        Assert.Equal("当前已隐藏。", r.Engine.Ping(r.Now, r.Bob, "play"));
        r.Engine.SetHidden(false);
        r.Save.Setup = null;
        Assert.Equal("请先完成个人资料设置。", r.Engine.Ping(r.Now, r.Bob, "play"));
        r.Run(2);
        Assert.Empty(r.Host.PingTags);

        var lalafell = Rig();
        lalafell.Exclusion = Exclusion.Lalafell;
        lalafell.Run(1);
        Assert.NotNull(lalafell.Engine.Ping(lalafell.Now, lalafell.Bob, "play"));
    }

    [Fact]
    public void PausingTakesThePingDownForGood()
    {
        var r = Rig();
        Assert.Null(r.Engine.Ping(r.Now, r.Bob, "play"));
        r.Run(1);
        r.Engine.Pause();
        r.Run(1);
        Assert.Null(r.Host.PingTags[^1]);
        r.Engine.Resume();
        r.Run(3);
        Assert.Null(r.Host.PingTags[^1]);
        Assert.Equal(2, r.Host.PingTags.Count);
    }

    // ── Receiving ──

    [Fact]
    public void APingNamingThisCharacterShows()
    {
        var r = Rig();
        r.BobInterest = InterestTag.Parse("L1|t|f|dtf,alsofplus");
        r.Run(1);
        BobPings(r);
        var ping = r.Engine.Inbox.Showing!;
        Assert.Equal("Bob B 想做你的攻方。", ping.Text);
        Assert.Equal("女性/扶她 · 攻 · 求欢中", ping.Labels);
        Assert.False(ping.IsYes);
    }

    [Fact]
    public void AnUnknownIntentShowsThePlainWording()
    {
        var r = Rig();
        BobPings(r, "somethingnew");
        Assert.Equal("Bob B 对你感兴趣。", r.Engine.Inbox.Showing!.Text);
    }

    [Fact]
    public void APingForSomeoneElseOrAlreadyUpShowsNothing()
    {
        var third = Rig();
        third.BobPing = new PingTag(BondHashes.Of("Carol C@W"), 1, "top");
        third.Run(2);
        Assert.Null(third.Engine.Inbox.Showing);

        // Bob walks into view with a ping already up.
        var late = new EngineRig(balance: new Balance().WithoutMoon()) { Playing = false, BobVisible = false };
        late.Run(2);
        late.BobPing = new PingTag(Mine(late), 3, "top");
        late.BobVisible = true;
        late.Run(3);
        Assert.Null(late.Engine.Inbox.Showing);
    }

    [Fact]
    public void WhoCanPingIsKept()
    {
        var nobody = Rig();
        nobody.Engine.SetPingsFrom(PingConsent.Nobody);
        BobPings(nobody);
        Assert.Null(nobody.Engine.Inbox.Showing);

        var bonded = Rig();
        bonded.Engine.SetPingsFrom(PingConsent.Bonded);
        BobPings(bonded);
        Assert.Null(bonded.Engine.Inbox.Showing);
        bonded.Save.Bonds.Add(new BondEntry { Key = bonded.Bob.Key, Formed = true });
        bonded.BobPing = null;
        bonded.Run(1);
        BobPings(bonded, count: 2);
        Assert.NotNull(bonded.Engine.Inbox.Showing);
    }

    [Fact]
    public void MutedHiddenAndPausedShowNothing()
    {
        var muted = Rig();
        muted.Save.MutedPings.Add("bob b@w");
        BobPings(muted);
        Assert.Null(muted.Engine.Inbox.Showing);
        muted.Engine.Unmute(muted.Bob.Key);
        muted.BobPing = null;
        muted.Run(1);
        BobPings(muted, count: 2);
        Assert.NotNull(muted.Engine.Inbox.Showing);

        var hidden = Rig();
        hidden.Engine.SetHidden(true);
        BobPings(hidden);
        Assert.Null(hidden.Engine.Inbox.Showing);

        var paused = Rig();
        paused.Engine.Pause();
        BobPings(paused);
        Assert.Null(paused.Engine.Inbox.Showing);

        var lalafell = Rig();
        lalafell.Exclusion = Exclusion.Lalafell;
        BobPings(lalafell);
        Assert.Null(lalafell.Engine.Inbox.Showing);
    }

    [Fact]
    public void OneSenderShowsOnceAMinute()
    {
        var r = Rig();
        BobPings(r);
        r.Engine.DismissPing(r.Now);
        for (var count = 2; count <= 10; count++)
        {
            r.Run(4);
            BobPings(r, count: count);
            Assert.Null(r.Engine.Inbox.Showing);
        }
        r.Run(15);
        BobPings(r, count: 11);
        Assert.NotNull(r.Engine.Inbox.Showing);
    }

    [Fact]
    public void LeftAloneItClosesAndNothingIsSent()
    {
        var r = Rig();
        BobPings(r);
        r.Run(19);
        Assert.NotNull(r.Engine.Inbox.Showing);
        r.Run(2);
        Assert.Null(r.Engine.Inbox.Showing);
        Assert.Empty(r.Host.PingTags);
    }

    // ── Answering ──

    [Fact]
    public void InterestedTooSendsAYesWhateverTheWaits()
    {
        var r = Rig();
        Assert.Null(r.Engine.Ping(r.Now, r.Bob, "play"));
        r.Run(1);
        BobPings(r, "top");
        r.Engine.AnswerPing(r.Now);
        Assert.Null(r.Engine.Inbox.Showing);
        r.Run(1);
        Assert.Equal($"I1|{BondHashes.Of(r.Bob.Key)}|2|yes", r.Host.PingTags[^1]);
        Assert.Contains("已告知 Bob B，你也对对方感兴趣。", r.Host.Notes);
    }

    [Fact]
    public void DismissingSendsNothing()
    {
        var r = Rig();
        BobPings(r);
        r.Engine.DismissPing(r.Now);
        r.Run(2);
        Assert.Null(r.Engine.Inbox.Showing);
        Assert.Empty(r.Host.PingTags);
        Assert.Empty(r.Save.MutedPings);
    }

    [Fact]
    public void MutingDismissesAndRemembers()
    {
        var r = Rig();
        BobPings(r);
        r.Engine.MutePing(r.Now);
        Assert.Null(r.Engine.Inbox.Showing);
        Assert.True(r.Engine.IsMuted(r.Bob.Key));
        r.Run(70);
        BobPings(r, count: 2);
        Assert.Null(r.Engine.Inbox.Showing);
        Assert.Empty(r.Host.PingTags);
    }

    [Fact]
    public void AYesShowsOnlyWhenItWasAskedFor()
    {
        var unasked = Rig();
        BobPings(unasked, InterestCatalog.Yes);
        Assert.Null(unasked.Engine.Inbox.Showing);

        var asked = Rig();
        Assert.Null(asked.Engine.Ping(asked.Now, asked.Bob, "play"));
        asked.Run(5);
        BobPings(asked, InterestCatalog.Yes);
        var yes = asked.Engine.Inbox.Showing!;
        Assert.True(yes.IsYes);
        Assert.Equal("Bob B 也对你感兴趣。", yes.Text);
        // A yes can't be answered, and a second one for the same ping shows nothing.
        asked.Engine.AnswerPing(asked.Now);
        Assert.NotNull(asked.Engine.Inbox.Showing);
        asked.Engine.DismissPing(asked.Now);
        asked.BobPing = null;
        asked.Run(1);
        BobPings(asked, InterestCatalog.Yes, 2);
        Assert.Null(asked.Engine.Inbox.Showing);

        var late = Rig();
        Assert.Null(late.Engine.Ping(late.Now, late.Bob, "play"));
        late.Run(125);
        BobPings(late, InterestCatalog.Yes);
        Assert.Null(late.Engine.Inbox.Showing);
    }

    [Fact]
    public void AYesShowsEvenWhenPingsAreTurnedOff()
    {
        var r = Rig();
        r.Engine.SetPingsFrom(PingConsent.Nobody);
        Assert.Null(r.Engine.Ping(r.Now, r.Bob, "play"));
        r.Run(2);
        BobPings(r, InterestCatalog.Yes);
        Assert.NotNull(r.Engine.Inbox.Showing);
    }

    // ── Nothing kept ──

    [Fact]
    public void AMutualYesLeavesNothingBehind()
    {
        var r = Rig();
        var events = 0;
        r.Engine.Climaxed += () => events++;
        r.Engine.SceneStarted += (_, _) => events++;
        r.Engine.SceneFinished += (_, _) => events++;
        r.Engine.LeveledUp += _ => events++;
        r.Engine.ArousalShown += _ => events++;
        r.Run(1);
        var celebrated = r.Host.Celebrated.Count;
        // The same seconds with no pings at all, since the clock alone moves a few fields.
        var quiet = Rig();
        quiet.Run(47);

        Assert.Null(r.Engine.Ping(r.Now, r.Bob, "play"));
        r.Run(3);
        BobPings(r, InterestCatalog.Yes);
        r.Engine.DismissPing(r.Now);
        r.BobPing = null;
        r.Run(1);
        BobPings(r, "top", 2);
        r.Engine.AnswerPing(r.Now);
        r.Run(40);

        Assert.Equal(quiet.Now, r.Now);
        Assert.Equal(JsonStore.Serialize(quiet.Save), JsonStore.Serialize(r.Save));
        Assert.Equal(0, events);
        Assert.Equal(celebrated, r.Host.Celebrated.Count);
        Assert.Equal(0, r.Save.Xp);
        Assert.Equal(0, r.Save.Arousal);
        Assert.Empty(r.Save.Partners);
        Assert.Empty(r.Save.Bonds);
    }
}

public class InterestPlateTests
{
    [Fact]
    public void TheLineJoinsWhatIsThere()
    {
        Assert.Equal("扶她 · 攻 · 求欢中 · 自由使用", new PlateValues(30, 0, Role: "攻", Body: "扶她", StatusTags: "求欢中 · 自由使用").Interest);
        Assert.Equal("男性", new PlateValues(30, 0, Body: "男性").Interest);
        Assert.Equal("", new PlateValues(30, 0).Interest);
        Assert.Equal("女性 · 先询问", new PlateValues(30, 0, Body: "女性", StatusTags: "先询问").Interest);
    }

    [Fact]
    public void ThePlateCarriesTheLineWhateverTheArousal()
    {
        var calm = PlateComposer.Compose(PlateComposer.DefaultTemplate, new PlateValues(30, 0, Role: "攻", Body: "男性"));
        var hot = PlateComposer.Compose(PlateComposer.DefaultTemplate, new PlateValues(30, 90, Role: "攻", Body: "男性"));
        Assert.Equal("男性 · 攻", calm.Interest);
        Assert.Equal(calm.Interest, hot.Interest);
        Assert.NotNull(hot.Glow);
        Assert.DoesNotContain("攻", calm.Text);
    }

    [Fact]
    public void TheTokensRenderAndLeaveNoStraySpace()
    {
        var values = new PlateValues(30, 0, Role: "双向", Body: "扶她", StatusTags: "求欢中 · 自由使用");
        var tier = Zh.Stage(values.Tier);
        Assert.Equal($"{tier} 双向", PlateComposer.Compose("{tier} {role}", values).Text);
        Assert.Equal("扶她 求欢中 · 自由使用", PlateComposer.Compose("{body} {tags}", values).Text);
        Assert.Equal(tier, PlateComposer.Compose("{tier} {role}", values with { Role = "" }).Text);
        Assert.Equal("", PlateComposer.Compose("{tags}", values with { StatusTags = "" }).Text);
        Assert.Empty(PlateComposer.UnknownTokens("{role} {body} {tags}"));
        Assert.DoesNotContain("{role}", PlateComposer.DefaultTemplate);
    }
}
