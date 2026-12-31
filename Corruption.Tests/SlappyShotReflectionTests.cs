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

internal sealed class ClimaxHearts(Climaxes climaxes)
{
    internal void Touch() => GC.KeepAlive(climaxes);
}

public class SlappyShotReflectionTests
{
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
