using Corruption.Core;

namespace Corruption.Tests;

public class MoodlePreviewTests
{
#if DEBUG
    [Fact]
    public void AllSamplesUseTheRightKindOfDescription()
    {
        foreach (var (kind, def) in MoodleCatalog.All)
        {
            var state = MoodleCatalog.Sample(kind);
            var (title, text) = MoodleCatalog.Text(kind, state);
            Assert.NotEmpty(title);
            Assert.NotEmpty(text);
            if (def.ItemId is { } id && ItemCatalog.Find(id) is { Kind: ItemKind.Counted } item)
                Assert.EndsWith($"（剩余 {item.Uses} 次）", text);
            else
                Assert.DoesNotContain("（剩余", text);
        }
    }
#endif

    [Fact]
    public void ArousalShowsOnlyTheStageDescription()
    {
        var levels = Enumerable.Range(1, 5).Select(level =>
        {
            var (title, text) = MoodleCatalog.Text(MoodleKind.Aroused, new(level));
            Assert.StartsWith("性欲高涨 ", title);
            Assert.NotEmpty(text);
            Assert.DoesNotMatch(@"[\d%％\r\n]", text);
            return text;
        });
        Assert.Distinct(levels);
    }

    [Fact]
    public void PregnancyRetainsTheFatherAndStage()
    {
        var stages = Enumerable.Range(1, 3).Select(level =>
        {
            var (_, text) = MoodleCatalog.Text(MoodleKind.Pregnant, new(level, Father: "Bob Smith"));
            Assert.StartsWith("怀着 Bob Smith 的孩子。", text);
            Assert.StartsWith("正在孕育新生命。", MoodleCatalog.Text(MoodleKind.Pregnant, new(level)).Description);
            return text;
        });
        Assert.Distinct(stages);
    }
}
