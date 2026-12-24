using Corruption.Core;

namespace Corruption.Tests;

public class CumStatusTextTests
{
    [Theory]
    // [InlineData(1, "Marked", "A fresh, sticky load clings to their skin.")]
    [InlineData(1, "精液印记", "皮肤上留有一层新鲜的痕迹。")]
    // [InlineData(2, "Glazed", "Glazed with 2 warm, sticky loads, still glistening.")]
    [InlineData(2, "精液覆体", "身上还有 2 层湿润的痕迹。")]
    // [InlineData(4, "Glazed", "Glazed with 4 warm, sticky loads, still glistening.")]
    [InlineData(4, "精液覆体", "身上还有 4 层湿润的痕迹。")]
    // [InlineData(5, "Cum-Painted", "Painted in 5 thick loads. They've clearly been used.")]
    [InlineData(5, "精液涂身", "身上覆盖了 5 层浓稠的体液。")]
    // [InlineData(7, "Cum-Painted", "Painted in 7 thick loads. They've clearly been used.")]
    [InlineData(7, "精液涂身", "身上覆盖了 7 层浓稠的体液。")]
    // [InlineData(9, "Cum-Painted", "Painted in 9 thick loads. They've clearly been used.")]
    [InlineData(9, "精液涂身", "身上覆盖了 9 层浓稠的体液。")]
    // [InlineData(10, "Cum-Soaked", "Soaked in 10 loads head to toe, a dripping, well-used mess.")]
    [InlineData(10, "精液浸透", "全身上下覆盖了 10 层，仍在滴落。")]
    // [InlineData(32, "Cum-Soaked", "Soaked in 32 loads head to toe, a dripping, well-used mess.")]
    [InlineData(32, "精液浸透", "全身上下覆盖了 32 层，仍在滴落。")]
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
