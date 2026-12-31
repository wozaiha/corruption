using Corruption.Bridges;

// Stand-ins for SlappyGrabby c27d43eb. Use real primary-constructor captures like SlashCommands and GrabTits.
namespace GrabbySlappy;

internal sealed class HandSlots
{
    private readonly object?[] items = new object?[2];
    internal void Occupy() => items[0] = new object();
}

internal sealed class Holds
{
    private readonly HandSlots handsOwn = new();
    internal void Occupy() => handsOwn.Occupy();
}

internal sealed class GrabTits(Holds holds)
{
    private nint grabTitsOf;
    private double grabTitsAt;
    internal void Set(nint target, double start) => (grabTitsOf, grabTitsAt) = (target, start);
    internal void Occupy() => holds.Occupy();
}

internal sealed class SlashCommands(GrabTits grabTits, ClimaxHearts? hearts = null, DpsCommands? dps = null)
{
    internal Action Handler => () => { grabTits.Occupy(); hearts?.Touch(); GC.KeepAlive(dps); };
}

public class SlappyGrabTests
{
    [Fact]
    public void MissingOrIncompatibleStateCannotBeUsed()
    {
        Assert.Null(SlappyGrabReflection.FromHandler(null));
        Assert.Null(SlappyGrabReflection.FromHandler(new object()));
        var grab = new GrabTits(new Holds());
        grab.Set(1, double.NaN);
        Assert.Null(SlappyGrabReflection.FromHandler(new SlashCommands(grab).Handler.Target));
    }

    [Fact]
    public void OnlyTheOriginalRunCanBeToggledOff()
    {
        var grab = new GrabTits(new Holds());
        var handler = new SlashCommands(grab).Handler;
        SlappyGrabReflection Read() => SlappyGrabReflection.FromHandler(handler.Target)!.Value;
        Assert.False(Read().HandsBusy);
        Assert.False(new SlappyGrabReflection.Run(Read()).Matches(Read()));
        grab.Set(10, 42);
        var run = new SlappyGrabReflection.Run(Read());
        handler();
        Assert.True(Read().HandsBusy);
        Assert.True(run.Matches(Read()));
        Assert.False(run.Matches(null));
        grab.Set(0, 42);
        Assert.False(run.Matches(Read()));
        grab.Set(11, 42);
        Assert.False(run.Matches(Read()));
        grab.Set(10, 43);
        Assert.False(run.Matches(Read()));
        var reloaded = new GrabTits(new Holds());
        reloaded.Set(10, 42);
        Assert.False(run.Matches(SlappyGrabReflection.FromHandler(new SlashCommands(reloaded).Handler.Target)));
    }
}
