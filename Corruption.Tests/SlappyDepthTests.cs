using Corruption.Bridges;

namespace GrabbySlappy;

internal sealed class DpsCommands
{
    internal float? Inside;
    internal (nint, nint, int) Last;
    internal float? DpsInsideNow(nint from, nint on, int spot)
    {
        Last = (from, on, spot);
        return Inside;
    }
}

public class SlappyDepthTests
{
    [Fact]
    public void ReadsMetresByDirectionAndSpotAndPreservesZero()
    {
        var dps = new DpsCommands { Inside = .125f };
        var target = new SlashCommands(new(new()), dps: dps).Handler.Target;
        SlappyDisplayLink incoming = new(2, "", new(false, 0), 22);
        SlappyDisplayLink outgoing = new(2, "", new(true, 2), 22);
        SlappyDisplayLink[] links = [incoming, outgoing];
        Assert.Equal(12.5f, SlappyDepthReflection.Centimetres(target, 11, incoming, links));
        Assert.Equal(((nint)22, (nint)11, 0), dps.Last);
        dps.Inside = 0;
        Assert.Equal(0f, SlappyDepthReflection.Centimetres(target, 11, outgoing, links));
        Assert.Equal(((nint)11, (nint)22, 2), dps.Last);
        var reloaded = new SlashCommands(new(new()), dps: new() { Inside = .5f }).Handler.Target;
        Assert.Equal(50f, SlappyDepthReflection.Centimetres(reloaded, 11, outgoing, links));
    }

    [Fact]
    public void MissingInvalidOrAmbiguousDepthFallsBack()
    {
        var dps = new DpsCommands();
        var target = new SlashCommands(new(new()), dps: dps).Handler.Target;
        SlappyDisplayLink link = new(2, "", new(false, 1), 22);
        foreach (var value in new float?[] { null, -1, float.NaN, float.PositiveInfinity })
        {
            dps.Inside = value;
            Assert.Null(SlappyDepthReflection.Centimetres(target, 11, link, [link]));
        }
        dps.Inside = .1f;
        Assert.Null(SlappyDepthReflection.Centimetres(new object(), 11, link, [link]));
        Assert.Null(SlappyDepthReflection.Centimetres(target, 11, link, [link, link with { Partner = 33 }]));
        Assert.Null(SlappyDepthReflection.Centimetres(target, 11, link with { Target = new(false, 3) }, []));
    }
}
