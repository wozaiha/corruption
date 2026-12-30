using Corruption.Core;

namespace Corruption.Tests;

public class MoodleSyncTests
{
    private MoodleSync sync = new();
    private readonly Dictionary<Guid, MoodleReceipt> live = [];
    private static readonly MoodleReceipt Receipt = new(215663, "test", "test", "dk05ht_cha0h", -1, 0);
    private static readonly Dictionary<MoodleKind, MoodleState> Empty = [];
    private static readonly Dictionary<MoodleKind, MoodleState> Pair = new()
    {
        [MoodleKind.CumMagnet] = new(3),
        [MoodleKind.Watched] = new(1),
    };
    private readonly List<MoodleKind> attempts = [];
    private MoodleKind? reject;
    private bool failRead;
    private bool failRemove;
    private bool delayedRemove;

    private void Tick(int seconds, IReadOnlyDictionary<MoodleKind, MoodleState> plan, bool suspend = false)
        => sync.Update(plan, EngineRig.T0.AddSeconds(seconds), suspend,
            () => failRead ? throw new InvalidOperationException() : live,
            (kind, state) =>
            {
                attempts.Add(kind);
                var receipt = Receipt with { Description = state.Level.ToString() };
                if (kind != reject) live[MoodleCatalog.Id(kind)] = receipt;
                return receipt;
            },
            id =>
            {
                if (failRemove) throw new InvalidOperationException();
                if (!delayedRemove) live.Remove(id);
            });

    [Fact]
    public void CorruptionReloadReconcilesDelayedRemovalAgainstNewPlan()
    {
        Tick(0, Pair);
        delayedRemove = true;
        Tick(1, Empty);
        sync.Reset();
        sync = new();
        delayedRemove = false;
        var next = new Dictionary<MoodleKind, MoodleState> { [MoodleKind.CumMagnet] = new(2) };
        Tick(2, next);
        Assert.Equal("2", Assert.Single(live).Value.Description);
        Assert.Equal(1, sync.Count);
        Assert.Null(sync.Problem);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MoodlesReloadRecoversWithOrWithoutCorruptionRestart(bool restartBoth, bool retained)
    {
        Tick(0, Pair);
        failRead = failRemove = true;
        if (restartBoth)
        {
            Assert.Throws<InvalidOperationException>(() => Tick(1, Empty));
            sync.Reset();
            sync = new();
        }
        if (!retained) live.Clear();
        attempts.Clear();
        Assert.Throws<InvalidOperationException>(() => Tick(5, Pair));
        Assert.NotNull(sync.Problem);
        failRead = failRemove = false;
        Tick(10, Pair);
        Assert.Equal(2, live.Count);
        Assert.Equal(2, sync.Count);
        Assert.Equal(retained && !restartBoth ? 0 : 2, attempts.Count);
        Assert.Null(sync.Problem);
        attempts.Clear();
        Tick(15, Pair);
        Assert.Empty(attempts);
    }

    [Fact]
    public void OnlyRejectedStatusIsRetried()
    {
        reject = MoodleKind.CumMagnet;
        Tick(0, Pair);
        Assert.Equal(1, sync.Count);
        Assert.NotNull(sync.Problem);
        attempts.Clear();
        Tick(1, Pair);
        Assert.Empty(attempts);
        reject = null;
        Tick(5, Pair);
        Assert.Equal(MoodleKind.CumMagnet, Assert.Single(attempts));
        Assert.Equal(2, sync.Count);
        Assert.Null(sync.Problem);
    }

    [Fact]
    public void StaleDescriptionWithSameIdIsNotAccepted()
    {
        Tick(0, Pair);
        reject = MoodleKind.CumMagnet;
        var spent = new Dictionary<MoodleKind, MoodleState>(Pair) { [MoodleKind.CumMagnet] = new(2) };
        Tick(1, spent);
        Assert.NotNull(sync.Problem);
        Assert.Equal(1, sync.Count);
        reject = null;
        Tick(6, spent);
        Assert.Equal("2", live[MoodleCatalog.Id(MoodleKind.CumMagnet)].Description);
        Assert.Null(sync.Problem);
    }

    [Fact]
    public void FailedInitialReadStillCleansLeftoversWithoutTouchingOtherPlugins()
    {
        var other = Guid.NewGuid();
        live[other] = Receipt;
        live[MoodleCatalog.Id(MoodleKind.Fertile)] = Receipt;
        failRead = true;
        Assert.Throws<InvalidOperationException>(() => Tick(0, Empty));
        failRead = false;
        Tick(5, Empty);
        Assert.Equal(other, Assert.Single(live).Key);
        Tick(6, Empty);
        Assert.Null(sync.Problem);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DisabledPlanRetriesUntilConfirmedGone(bool throws)
    {
        Tick(0, Pair);
        failRemove = throws;
        delayedRemove = !throws;
        Tick(1, Empty);
        Assert.Equal(2, live.Count);
        failRemove = delayedRemove = false;
        Tick(2, Empty);
        Assert.Empty(live);
        Tick(3, Empty);
        Assert.Null(sync.Problem);
    }

    [Fact]
    public void HidingRemovesKnownIdsEvenIfReadingFails()
    {
        Tick(0, Pair);
        failRead = true;
        Assert.Throws<InvalidOperationException>(() => Tick(1, Empty));
        Assert.Empty(live);
    }

    [Fact]
    public void DutyDefersNewAndChangedStatusesButAllowsRemovalAndResumesImmediately()
    {
        Tick(0, Pair, true);
        Assert.Empty(attempts);
        Tick(1, Pair);
        Assert.Equal(2, sync.Count);
        attempts.Clear();
        var changed = new Dictionary<MoodleKind, MoodleState> { [MoodleKind.CumMagnet] = new(2) };
        Tick(2, changed, true);
        Assert.Empty(attempts);
        Assert.Empty(live);
        Tick(3, changed);
        Assert.Equal(MoodleKind.CumMagnet, Assert.Single(attempts));
    }

    [Fact]
    public void ResyncRestoresExternallyRemovedStatusAndSessionResetScansAgain()
    {
        Tick(0, Pair);
        live.Remove(MoodleCatalog.Id(MoodleKind.Watched));
        attempts.Clear();
        Tick(5, Pair);
        Assert.Equal(MoodleKind.Watched, Assert.Single(attempts));
        Tick(6, Empty);
        Tick(7, Empty);
        sync.Reset();
        live[MoodleCatalog.Id(MoodleKind.Pregnant)] = Receipt;
        Tick(8, Empty);
        Assert.Empty(live);
    }
}
