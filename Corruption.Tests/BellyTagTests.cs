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
        Assert.Equal(new BellyTag(500, 125, -15, 25), tag);
        Assert.Equal(tag, BellyTag.Parse(tag!.Value.Format()));
        Assert.Equal(.5f, tag.Value.Progress);
        Assert.Equal(new BellyTuning(1.25f, -15, 25), tag.Value.Tuning);
        p.Enabled = false;
        Assert.Null(BellyTag.From(p, now, BellyTuning.Default));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("P1|1|2|-")]
    [InlineData("B1|1001|100|0|0")]
    [InlineData("B1|500|0|0|0")]
    [InlineData("B1|500|151|0|0")]
    [InlineData("B1|500|100|-46|0")]
    [InlineData("B1|500|100|0|46")]
    [InlineData("B1|500|100|0|NaN")]
    [InlineData("B1|500|100|0|0|0")]
    public void InvalidTagsAreIgnored(string? text) => Assert.Null(BellyTag.Parse(text));
}
