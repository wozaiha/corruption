using System.Numerics;
using Corruption.Core;

namespace Corruption.Tests;

public class ContactAimTests
{
    // A receiver standing upright, facing +Z.
    private static readonly Vector3 PussyAt = new(0, 0.85f, 0.02f);
    private static readonly Vector3 AssAt = new(0, 0.88f, -0.06f);
    private static readonly Vector3 HipsAt = new(0, 1.0f, 0);
    private static readonly Vector3 LipsAt = new(0, 1.5f, 0.1f);
    private static readonly Vector3 HeadAt = new(0, 1.5f, 0);

    private static ShotAim.BoneLookup Lookup(Dictionary<string, Vector3> bones) => names =>
    {
        var found = names.Where(bones.ContainsKey).Select(n => bones[n]).ToList();
        return found.Count == 0 ? null : found.Aggregate(Vector3.Zero, (a, b) => a + b) / found.Count;
    };

    private static readonly ShotAim.BoneLookup Receiver = Lookup(new()
    {
        ["iv_omanko"] = PussyAt, ["iv_koumon"] = AssAt, ["j_kosi"] = HipsAt, ["j_f_ulip_01_l"] = LipsAt, ["j_kao"] = HeadAt,
    });

    private static readonly ShotAim.BoneLookup Vanilla = Lookup(new() { ["j_kosi"] = HipsAt, ["j_f_ulip_01_l"] = LipsAt, ["j_kao"] = HeadAt });

    /// A 20 cm shaft that has gone <paramref name="depth"/> of itself through <paramref name="at"/> toward <paramref name="inward"/>.
    private static ShotAim.BoneLookup Into(Vector3 at, Vector3 inward, float depth, float length = 0.2f)
    {
        var way = Vector3.Normalize(inward - at);
        return Lookup(new() { ["iv_ochinko_f"] = at + way * length * depth, ["iv_ochinko_a"] = at - way * length * (1 - depth) });
    }

    private static readonly IReadOnlyList<string> All = [CreampieAim.Pussy, CreampieAim.Ass, ContactAim.Mouth];

    [Theory]
    [InlineData(0.2f)]
    [InlineData(0.5f)]
    [InlineData(1f)]
    public void DepthIsTheShaftPastTheOpening(float depth)
    {
        var entry = ContactAim.Find(Into(PussyAt, HipsAt, depth), Receiver, All);
        Assert.Equal(CreampieAim.Pussy, entry?.Opening);
        Assert.Equal(depth, entry!.Value.Depth, 3);
    }

    [Fact]
    public void SlappyChoosesTheLinkedOpeningButMeasuresItsOwnDepth()
    {
        var direction = Vector3.Normalize(HipsAt - PussyAt);
        var receiver = Lookup(new()
        {
            ["iv_omanko"] = PussyAt, ["iv_koumon"] = PussyAt + direction * 0.04f + new Vector3(0.01f, 0, 0),
            ["j_kosi"] = HipsAt,
        });
        var giver = Into(PussyAt, HipsAt, 0.7f);
        Contact? Measure(SlappyTargets? targets) =>
            ContactAim.Between(receiver, Anatomy.Vagina, giver, Anatomy.Penis, targets).Contact;
        Assert.Equal(CreampieAim.Pussy, Measure(null)?.Opening);
        var links = SlappyDps.Read([(5, 0, 1, true), (0, 6, 0, false), (7, 0, 4, false)], 0);
        var hit = Measure(links.ForPartner(5));
        Assert.Equal(CreampieAim.Ass, hit?.Opening);
        Assert.False(hit!.Value.Entering);
        Assert.Equal(0.5, hit.Value.Depth, 4);
        Assert.Null(hit.Value.BorrowedFrom);
        Assert.Null(Measure(links.ForPartner(6)));
        Assert.Equal(Measure(null), Measure(links.ForPartner(7)));
        Assert.Equal(Measure(null), Measure(links.ForPartner(8)));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    [InlineData(false, 1)]
    public void SlappyBorrowsOnlyTheOtherHoleInTheSameDirection(bool entering, int spot)
    {
        var at = spot == 0 ? AssAt : PussyAt;
        var receiver = Lookup(new() { [spot == 0 ? "iv_koumon" : "iv_omanko"] = at, ["j_kosi"] = HipsAt });
        var targets = SlappyDps.Read([(entering ? 0 : 1, entering ? 1 : 0, spot, false)], 0).ForPartner(1);
        var tracker = new ContactTracker();
        for (var i = 0; i < 200; i++)
        {
            var depth = 0.5f + 0.3f * MathF.Sin(i * MathF.PI / 10);
            var giver = Into(at, HipsAt, depth);
            var result = entering
                ? ContactAim.Between(giver, Anatomy.Penis, receiver, Anatomy.Vagina, targets)
                : ContactAim.Between(receiver, Anatomy.Vagina, giver, Anatomy.Penis, targets);
            var hit = Assert.IsType<Contact>(result.Contact);
            Assert.Equal(entering, hit.Entering);
            Assert.Equal(spot == 0 ? CreampieAim.Pussy : CreampieAim.Ass, hit.Opening);
            Assert.Equal(spot == 0 ? CreampieAim.Ass : CreampieAim.Pussy, hit.BorrowedFrom);
            Assert.Equal(depth, hit.Depth, 4);
            tracker.Update(DateTime.UnixEpoch.AddMilliseconds(i * 50), hit);
        }
        Assert.InRange(tracker.State.Strokes, 59, 61);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void MissingBonesCanOnlyBeEstimatedForALink(bool soft, bool hips)
    {
        var target = SlappyDps.Read([(0, 1, 0, false)], 0).ForPartner(1);
        var at = LinkSpot.Of(HipsAt, Quaternion.Identity, Quaternion.Identity).Single(x => x.Name == LinkSpot.Pussy).At;
        var point = hips ? at : PussyAt;
        var receiver = hips ? Lookup(new() { [LinkSpot.Pussy] = at, ["j_kosi"] = HipsAt }) : Receiver;
        var giver = soft ? Lookup(new()
        {
            ["iv_funyachin_phy_a"] = point - .1f * Vector3.UnitZ,
            ["iv_funyachin_phy_d"] = point + .1f * Vector3.UnitZ,
        }) : Into(point, HipsAt, .5f);
        Assert.Null(ContactAim.Between(giver, Anatomy.Penis, receiver, Anatomy.Vagina).Contact);
        Assert.Null(ContactAim.Between(giver, Anatomy.Penis, receiver, Anatomy.Penis, target).Contact);
        var hit = Assert.IsType<Contact>(ContactAim.Between(giver, Anatomy.Penis, receiver, Anatomy.Vagina, target).Contact);
        Assert.True(hit.Estimated);
        Assert.True(hit.Entering);
        Assert.Equal(.5, hit.Depth, 4);
    }

    [Fact]
    public void SlappyFallbackStillRequiresValidBonesAndCompatibleAnatomy()
    {
        var targets = SlappyDps.Read([(0, 1, 0, true)], 0).ForPartner(1);
        var rearOnly = Lookup(new() { ["iv_koumon"] = AssAt, ["j_kosi"] = HipsAt });
        var giver = Into(AssAt, HipsAt, 0.6f);
        Assert.Null(ContactAim.Between(giver, Anatomy.Penis, rearOnly, Anatomy.Penis, targets).Contact);
        Assert.Null(ContactAim.Between(rearOnly, Anatomy.Vagina, giver, Anatomy.Penis, targets).Contact);
        Assert.Null(ContactAim.Between(Into(AssAt, HipsAt, 0.01f), Anatomy.Penis, rearOnly, Anatomy.Vagina, targets).Contact);
        Assert.Null(ContactAim.Between(Into(LipsAt, HeadAt, 0.6f), Anatomy.Penis, Receiver, Anatomy.Vagina, targets).Contact);
    }

    [Fact]
    public void SlappyDoesNotManufactureDepth()
    {
        var targets = SlappyDps.Read([(0, 5, 2, false)], 0).ForPartner(5);
        var mouth = Into(LipsAt, HeadAt, 0.6f);
        var hit = ContactAim.Between(mouth, Anatomy.Penis, Receiver, Anatomy.Vagina, targets).Contact;
        Assert.True(hit!.Value.Entering);
        Assert.Equal(ContactAim.Mouth, hit.Value.Opening);
        Assert.Null(ContactAim.Between(Into(PussyAt, HipsAt, 0.7f), Anatomy.Penis, Receiver, Anatomy.Vagina, targets).Contact);
        Assert.Null(ContactAim.Between(Vanilla, Anatomy.Penis, Receiver, Anatomy.Vagina, targets).Contact);
    }

    [Fact] public void Ass() => Assert.Equal(CreampieAim.Ass, ContactAim.Find(Into(AssAt, HipsAt, 0.5f), Receiver, All)?.Opening);

    [Fact] public void Mouth() => Assert.Equal(ContactAim.Mouth, ContactAim.Find(Into(LipsAt, HeadAt, 0.5f), Receiver, All)?.Opening);

    [Fact] public void TipOnlyTouchingIsNotIn() => Assert.Null(ContactAim.Find(Into(PussyAt, HipsAt, 0), Receiver, All));

    [Fact]
    public void AcrossTheOutsideIsNotIn()
    {
        // Lying along the crotch, right against both openings.
        var grinding = Lookup(new() { ["iv_ochinko_f"] = PussyAt + new Vector3(0, -0.02f, 0.1f), ["iv_ochinko_a"] = PussyAt + new Vector3(0, -0.02f, -0.1f) });
        Assert.Null(ContactAim.Find(grinding, Receiver, All));
    }

    [Fact]
    public void NoBaseOrACollapsedShaftIsNoContact()
    {
        Assert.Null(ContactAim.Find(Lookup(new() { ["iv_ochinko_f"] = PussyAt }), Receiver, All));
        Assert.Null(ContactAim.Find(Into(PussyAt, HipsAt, 0.5f, length: 0.01f), Receiver, All));
    }

    [Fact]
    public void BothWaysRound()
    {
        var shaft = Into(PussyAt, HipsAt, 0.5f);
        var (entered, _) = ContactAim.Between(Receiver, Anatomy.Vagina, shaft, Anatomy.Penis);
        Assert.Equal(new Contact(false, CreampieAim.Pussy, entered!.Value.Depth), entered);
        var (entering, _) = ContactAim.Between(shaft, Anatomy.Penis, Receiver, Anatomy.Vagina);
        Assert.True(entering!.Value.Entering);
    }

    [Fact]
    public void AnatomyDecidesWhatCanBeEntered()
    {
        Assert.Equal([CreampieAim.Ass, ContactAim.Mouth], ContactAim.Openings(Anatomy.Penis, Anatomy.Penis, Into(PussyAt, HipsAt, 0.5f)));
        Assert.Empty(ContactAim.Openings(Anatomy.Vagina, Anatomy.Vagina, Into(PussyAt, HipsAt, 0.5f)));
        // Not set with a collapsed penis is a body that hides it.
        Assert.Empty(ContactAim.Openings(Anatomy.Vagina, Anatomy.NotSet, Into(PussyAt, HipsAt, 0.5f, length: 0.01f)));
        Assert.NotEmpty(ContactAim.Openings(Anatomy.Vagina, Anatomy.NotSet, Into(PussyAt, HipsAt, 0.5f)));
    }

    [Fact]
    public void BodiesWithoutHoleBonesCantBeRead()
    {
        Assert.Equal((null, false), ContactAim.Between(Vanilla, Anatomy.Vagina, Into(PussyAt, HipsAt, 0.5f), Anatomy.Penis));
        Assert.Equal((null, false), ContactAim.Between(Receiver, Anatomy.Vagina, Vanilla, Anatomy.Penis));
        // Apart, but readable.
        Assert.Equal((null, true), ContactAim.Between(Receiver, Anatomy.Vagina, Into(new(5, 1, 5), new(5, 2, 5), 0.5f), Anatomy.Penis));
    }

    [Fact]
    public void EveryBoneReadIsListed()
    {
        var asked = new HashSet<string>();
        ShotAim.BoneLookup Spy(ShotAim.BoneLookup inner) => names => { asked.UnionWith(names); return inner(names); };
        ContactAim.Between(Spy(Receiver), Anatomy.Both, Spy(Into(PussyAt, HipsAt, 0.5f)), Anatomy.NotSet);
        Assert.Subset(ContactAim.Bones.ToHashSet(), asked);
    }

    [Fact]
    public void ADeepThrustIsACreampie()
    {
        // The tip is 12 cm past the hole, out of the tip's own reach.
        var deep = Into(PussyAt, HipsAt, 0.6f);
        Assert.True(Vector3.Distance(ShotAim.PenisTipPoint(deep)!.Value, PussyAt) > ShotAim.InsideRadius);
        Assert.Equal(CreampieAim.Pussy, CreampieAim.Inside(deep, Receiver, Anatomy.Penis, Anatomy.Vagina));
    }
}

public class ContactTextTests
{
    [Fact] public void Entering() => Assert.Equal("你正在插入Bob的肛门", ContactText.Describe(new(true, "ass", 1), "Bob B"));
    [Fact] public void Entered() => Assert.Equal("Bob正在插入你的口腔", ContactText.Describe(new(false, "mouth", 1), "Bob B"));
    [Fact] public void Unnamed() => Assert.Equal("伴侣正在插入你的阴道", ContactText.Describe(new(false, "pussy", 1), null));
}

public class ContactTrackerTests
{
    private static readonly DateTime T0 = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// Feeds 20 readings a second of <paramref name="depth"/> by time.
    private static ContactState Feed(ContactTracker t, double from, double to, Func<double, double?> depth, string opening = "pussy")
    {
        for (var i = (int)Math.Round(from * 20); i < (int)Math.Round(to * 20); i++)
            t.Update(T0.AddSeconds(i / 20.0), depth(i / 20.0) is { } d ? new Contact(false, opening, d) : null);
        return t.State;
    }

    private static Func<double, double?> Swing(double perMinute, double low = 0.2, double high = 0.8)
        => s => low + (high - low) * (1 - Math.Cos(s * perMinute / 60 * 2 * Math.PI)) / 2;

    [Theory]
    [InlineData(10)]
    [InlineData(60)]
    [InlineData(120)]
    [InlineData(180)]
    public void SteadyPace(double perMinute) => Assert.InRange(Feed(new(), 0, 15, Swing(perMinute)).Strokes, perMinute * 0.9, perMinute * 1.1);

    [Fact]
    public void HoldingStillIsZero()
    {
        var t = new ContactTracker();
        Feed(t, 0, 10, Swing(60));
        var state = Feed(t, 10, 16, _ => 0.2);
        Assert.Equal(0, state.Strokes);
        Assert.NotNull(state.Contact);
        Assert.True(state.Speed < 0.01);
    }

    [Fact]
    public void ChangingDepthSourceKeepsRhythmWithoutAddingFalseMotion()
    {
        var tracker = new ContactTracker();
        var before = Feed(tracker, 0, 10, Swing(60));
        var borrowed = new Contact(false, CreampieAim.Pussy, 0.9) { BorrowedFrom = CreampieAim.Ass };
        var direct = new Contact(false, CreampieAim.Pussy, 0.2);
        var after = tracker.Update(T0.AddSeconds(10), borrowed);
        Assert.Equal(before.Strokes, after.Strokes);
        Assert.Equal(before.Speed, after.Speed);
        tracker.Reset();
        for (var i = 0; i < 120; i++)
            tracker.Update(T0.AddMilliseconds(50 * i), i % 2 == 0 ? borrowed : direct);
        Assert.Equal(0, tracker.State.Speed);
        Assert.Equal(0, tracker.State.Strokes);
    }

    [Fact] public void IdleSwayIsZero() => Assert.Equal(0, Feed(new(), 0, 10, Swing(30, 0.5, 0.6)).Strokes);

    [Fact] public void SpeedFollowsTheMovement() => Assert.InRange(Feed(new(), 0, 3.25, Swing(60)).Speed, 1, 2);

    [Fact]
    public void AShortGapChangesNothing()
    {
        var t = new ContactTracker();
        Feed(t, 0, 10, Swing(60));
        Assert.NotNull(Feed(t, 10, 10.4, _ => null).Contact);
        Assert.InRange(Feed(t, 10.4, 12, Swing(60)).Strokes, 50, 70);
    }

    [Fact]
    public void ALongGapEndsIt()
    {
        var t = new ContactTracker();
        Feed(t, 0, 10, Swing(60));
        Assert.Equal(ContactState.None, Feed(t, 10, 11, _ => null));
        Assert.Equal(0, Feed(t, 11, 11.1, Swing(60)).Strokes);
    }

    [Fact]
    public void AnotherOpeningStartsOver()
    {
        var t = new ContactTracker();
        Feed(t, 0, 10, Swing(60));
        var state = Feed(t, 10, 10.1, Swing(60), "ass");
        Assert.Equal("ass", state.Contact?.Opening);
        Assert.Equal(0, state.Strokes);
    }

    [Fact]
    public void UnreadableIsNotTheSameAsNone()
    {
        var t = new ContactTracker();
        Assert.False(t.Update(T0, null, readable: false).Readable);
        Assert.True(t.Update(T0.AddSeconds(1), null).Readable);
    }
}
