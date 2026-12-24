using Corruption.Core;

namespace Corruption.Tests;

public class CumStatusTextTests
{
    [Theory]
    // [InlineData(1, "Marked", "A fresh, sticky load clings to their skin.")]
    [InlineData(1, "精液印记", "A fresh, sticky load clings to their skin.")]
    // [InlineData(2, "Glazed", "Glazed with 2 warm, sticky loads, still glistening.")]
    [InlineData(2, "精液覆体", "Glazed with 2 warm, sticky loads, still glistening.")]
    // [InlineData(4, "Glazed", "Glazed with 4 warm, sticky loads, still glistening.")]
    [InlineData(4, "精液覆体", "Glazed with 4 warm, sticky loads, still glistening.")]
    // [InlineData(5, "Cum-Painted", "Painted in 5 thick loads. They've clearly been used.")]
    [InlineData(5, "精液涂身", "Painted in 5 thick loads. They've clearly been used.")]
    // [InlineData(7, "Cum-Painted", "Painted in 7 thick loads. They've clearly been used.")]
    [InlineData(7, "精液涂身", "Painted in 7 thick loads. They've clearly been used.")]
    // [InlineData(9, "Cum-Painted", "Painted in 9 thick loads. They've clearly been used.")]
    [InlineData(9, "精液涂身", "Painted in 9 thick loads. They've clearly been used.")]
    // [InlineData(10, "Cum-Soaked", "Soaked in 10 loads head to toe, a dripping, well-used mess.")]
    [InlineData(10, "精液浸透", "Soaked in 10 loads head to toe, a dripping, well-used mess.")]
    // [InlineData(32, "Cum-Soaked", "Soaked in 32 loads head to toe, a dripping, well-used mess.")]
    [InlineData(32, "精液浸透", "Soaked in 32 loads head to toe, a dripping, well-used mess.")]
    public void LayersByTier(int stages, string title, string description)
        => Assert.Equal((title, description), CumStatusText.Layers(stages));

    [Theory]
    // [InlineData(MoodlesPlan.DrippingPussy, "Creampied")]
    [InlineData(MoodlesPlan.DrippingPussy, "阴道内射")]
    // [InlineData(MoodlesPlan.DrippingAss, "Ass Creampied")]
    [InlineData(MoodlesPlan.DrippingAss, "肛内射精")]
    // [InlineData(MoodlesPlan.DrippingPussy | MoodlesPlan.DrippingAss, "Double Creampied")]
    [InlineData(MoodlesPlan.DrippingPussy | MoodlesPlan.DrippingAss, "双穴内射")]
    public void CreampieByHoles(int holes, string title) => Assert.Equal(title, CumStatusText.Creampie(holes).Title);

    [Fact]
    public void EveryTextFitsMoodles()
    {
        var all = Enumerable.Range(1, 99).Select(CumStatusText.Layers)
            .Concat(new[] { 1, 2, 3 }.Select(CumStatusText.Creampie));
        Assert.All(all, t => Assert.InRange(t.Description.Length, 1, 80));
    }
}
