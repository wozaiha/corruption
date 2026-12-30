using Corruption.Core;

namespace Corruption.Tests;

public class CumStatusTextTests
{
    [Theory]
    // [InlineData(1, "Marked", "A fresh, sticky load clings to their skin.")]
    [InlineData(1, "留下印记", "一层新鲜黏稠的体液附着在肌肤上。")]
    // [InlineData(2, "Glazed", "Glazed with 2 warm, sticky loads, still glistening.")]
    [InlineData(2, "湿润覆体", "肌肤上覆着 2 层温热黏滑的体液，仍泛着光。")]
    // [InlineData(4, "Glazed", "Glazed with 4 warm, sticky loads, still glistening.")]
    [InlineData(4, "湿润覆体", "肌肤上覆着 4 层温热黏滑的体液，仍泛着光。")]
    // [InlineData(5, "Cum-Painted", "Painted in 5 thick loads. They've clearly been used.")]
    [InlineData(5, "体液涂身", "身上涂满了 5 层浓稠的体液，一看就知道被人玩过了。")]
    // [InlineData(7, "Cum-Painted", "Painted in 7 thick loads. They've clearly been used.")]
    [InlineData(7, "体液涂身", "身上涂满了 7 层浓稠的体液，一看就知道被人玩过了。")]
    // [InlineData(9, "Cum-Painted", "Painted in 9 thick loads. They've clearly been used.")]
    [InlineData(9, "体液涂身", "身上涂满了 9 层浓稠的体液，一看就知道被人玩过了。")]
    // [InlineData(10, "Cum-Soaked", "Soaked in 10 loads head to toe, a dripping, well-used mess.")]
    [InlineData(10, "浑身湿透", "从头到脚都被 10 层体液浸透了，浑身还在滴，显然被玩得一塌糊涂。")]
    // [InlineData(32, "Cum-Soaked", "Soaked in 32 loads head to toe, a dripping, well-used mess.")]
    [InlineData(32, "浑身湿透", "从头到脚都被 32 层体液浸透了，浑身还在滴，显然被玩得一塌糊涂。")]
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
