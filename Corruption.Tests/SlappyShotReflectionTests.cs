using System.Diagnostics;
using Corruption.Bridges;

namespace GrabbySlappy;

internal static class FrameTime
{
    internal static readonly Stopwatch clock = Stopwatch.StartNew();
}

internal sealed class Climaxes
{
    private sealed class OtherClimax(nint actor, bool inside)
    {
        public nint Actor = actor;
        public bool Inside = inside;
        public double At = FrameTime.clock.Elapsed.TotalSeconds;
    }

    private readonly List<OtherClimax> otherClimaxes = [];
    internal void Add(nint actor, bool inside) => otherClimaxes.Add(new(actor, inside));
}

internal sealed class KeptFluid
{
    internal event Action<double>? BeforeDraw;
    internal event Action<uint, KeptPiece>? Landed;
    internal void Fire(uint owner, KeptPiece piece) => Landed?.Invoke(owner, piece);
    internal bool Listening => Landed != null;
    internal void Frame() => BeforeDraw?.Invoke(0);
}

internal sealed class KeptFluidSync
{
    public uint Territory = 1;
    public int Blobs = 2;
    public int Strands = 3;
    private bool keptSyncStale;
    private object? keptSyncMine;
    internal void Attach(KeptFluid fluid) => fluid.BeforeDraw += Frame;
    internal void Invalidate() => keptSyncStale = true;
    private void Frame(double _)
    {
        if (!keptSyncStale && keptSyncMine == null) keptSyncMine = this;
    }
}

internal sealed class ClimaxHearts(Climaxes climaxes, KeptFluid? fluid = null)
{
    internal void Touch() { GC.KeepAlive(climaxes); GC.KeepAlive(fluid); }
}

public class SlappyShotReflectionTests
{
    [Fact]
    public void CoverageRequiresCurrentLocalSnapshot()
    {
        var fluid = new KeptFluid();
        var target = new SlashCommands(new(new()), new(new(), fluid)).Handler.Target;
        Assert.Null(SlappyShotReflection.ReadCoverage(target, 1));
        var sync = new KeptFluidSync();
        sync.Attach(fluid);
        Assert.Null(SlappyShotReflection.ReadCoverage(target, 1));
        fluid.Frame();
        Assert.Equal(14, SlappyShotReflection.ReadCoverage(target, 1)?.Score);
        Assert.Null(SlappyShotReflection.ReadCoverage(target, 2));
        sync.Strands = 61;
        Assert.Null(SlappyShotReflection.ReadCoverage(target, 1));
        sync.Strands = 0;
        sync.Blobs = -1;
        Assert.Null(SlappyShotReflection.ReadCoverage(target, 1));
        sync.Blobs = 0;
        Assert.Equal(0, SlappyShotReflection.ReadCoverage(target, 1)?.Score);
        sync.Invalidate();
        Assert.Null(SlappyShotReflection.ReadCoverage(target, 1));
    }

    [Fact]
    public void FirstReadAndReloadBaselineThenOnlyNewRecordsAreReported()
    {
        var reader = new SlappyShotReflection();
        Assert.Null(reader.Sample(new object()));
        var events = new Climaxes();
        var handler = new SlashCommands(new(new()), new(events)).Handler;
        events.Add(1, true);
        Assert.Null(reader.Sample(handler.Target));
        events.Add(2, true);
        events.Add(3, false);
        var result = reader.Sample(handler.Target)!;
        Assert.Equal(2, result.Count);
        Assert.True(result[2]);
        Assert.False(result[3]);
        Assert.Null(reader.Sample(handler.Target));
        var reloaded = new Climaxes();
        reloaded.Add(4, true);
        Assert.Null(reader.Sample(new SlashCommands(new(new()), new(reloaded)).Handler.Target));
    }
}
