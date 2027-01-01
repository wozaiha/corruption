using Corruption.Core;

namespace Corruption.Tests;

public class BellyTagTests
{
    [Fact]
    public void OnlyConfirmedActiveVisualsProduceATag()
    {
        var now = DateTime.UtcNow;
        var p = new PregnancyState { Enabled = true, ConceivedUtc = now.AddDays(-7), DueUtc = now.AddDays(7) };
        Assert.Null(BellyTag.From(p, now, BellyTuning.Default));
        p.ConfirmedUtc = now;
        Assert.Null(BellyTag.From(p, now, new(0, 0, 0)));
        Assert.Null(BellyTag.From(p, now.AddDays(7), BellyTuning.Default));
        var tag = BellyTag.From(p, now, new(1.25f, -15, 25));
        Assert.Equal("G1|38", tag?.Format());
        Assert.Equal(tag, BellyTag.Parse(tag!.Value.Format()));
        Assert.InRange(tag.Value.Progress, .54f, .55f);
        Assert.Equal(BellyTuning.Default, tag.Value.Tuning);
        p.Enabled = false;
        Assert.Null(BellyTag.From(p, now, BellyTuning.Default));
    }

    [Fact]
    public void LabourKeepsFullSizeUntilBirth()
    {
        var now = EngineRig.T0;
        var p = new PregnancyState { Enabled = true, ConfirmedUtc = now, ConceivedUtc = now.AddDays(-14), DueUtc = now };
        Labour.Start(p, 60);
        Assert.Equal("G1|100", BellyTag.From(p, now.AddSeconds(30), BellyTuning.Default)?.Format());
        Labour.Clear(p);
        p.DueUtc = null;
        Assert.Null(BellyTag.From(p, now.AddSeconds(60), BellyTuning.Default));
    }

    [Fact]
    public void TwinsGrowFasterButRespectTheSelectedMaximum()
    {
        var now = EngineRig.T0;
        var p = new PregnancyState { Enabled = true, ConfirmedUtc = now, ConceivedUtc = now.AddDays(-7),
            DueUtc = now.AddDays(7), Expecting = [new(), new()] };
        Assert.Equal("G1|38", BellyTag.From(p, now, BellyTuning.Default)?.Format());
        Assert.Equal("G1|80", BellyTag.From(p, now.AddDays(6), new(.8f, 0, 0))?.Format());
        Assert.Equal(0f, BellyTag.GrowthProgress(.1f, true));
        Assert.Equal(1f, BellyTag.GrowthProgress(1f, true));
    }

    [Fact]
    public void EveryUpstreamSizeIsMonotonicAndLocallyLimited()
    {
        float previous = 0;
        for (int i = 1; i <= 300; i++)
        {
            var tag = BellyTag.Parse($"G1|{i}")!.Value;
            Assert.Equal(i, tag.Percent);
            Assert.InRange(tag.Progress, previous, 1f);
            Assert.Equal(Math.Clamp(i / 100f, 1, 1.5f), tag.Tuning.Size);
            previous = tag.Progress;
        }
    }

    [Fact]
    public void LegacyAnglesAreReadOnly()
    {
        var tag = BellyTag.ParseLegacy("B1|500|125|-15|25")!.Value;
        Assert.Equal(.5f, tag.Progress);
        Assert.Equal(new BellyTuning(1.25f, -15, 25), tag.Tuning);
        Assert.Null(tag.Format());
    }

    [Theory]
    [InlineData("G1|0")]
    [InlineData("G1|301")]
    [InlineData("G1|+20")]
    [InlineData("G1|20|10")]
    [InlineData("G1|NaN")]
    [InlineData(null)]
    [InlineData("P1|1|2|-")]
    [InlineData("B1|1001|100|0|0")]
    [InlineData("B1|500|0|0|0")]
    [InlineData("B1|500|151|0|0")]
    [InlineData("B1|500|100|-46|0")]
    [InlineData("B1|500|100|0|46")]
    [InlineData("B1|500|100|0|NaN")]
    [InlineData("B1|500|100|0|0|0")]
    public void InvalidTagsAreIgnored(string? text)
    {
        Assert.Null(BellyTag.Parse(text));
        Assert.Null(BellyTag.ParseLegacy(text));
    }
}
