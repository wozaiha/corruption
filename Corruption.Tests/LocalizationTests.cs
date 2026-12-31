using Corruption.Core;

namespace Corruption.Tests;

public class LocalizationTests
{
    private static void Chinese(string label) => Assert.Matches(@"[\u4e00-\u9fff]", label);

    [Fact]
    public void CatalogDisplayStringsAreChinese()
    {
        foreach (var p in PersonaCatalog.Personalities.Concat(PersonaCatalog.Traits))
        {
            Chinese(p.Name);
            if (p.Upside.Length > 0) Chinese(p.Upside);
            if (p.Downside.Length > 0) Chinese(p.Downside);
        }
        foreach (var t in TitleCatalog.All)
        {
            Chinese(t.Name);
            if (!t.IsCosmetic) Chinese(t.Effect);
            if (TitleCatalog.HowTo(t).Length > 0) Chinese(TitleCatalog.HowTo(t));
        }
        foreach (var i in ItemCatalog.All) { Chinese(i.Name); Chinese(i.Effect); }
        foreach (var g in GoalCatalog.Daily.Concat(GoalCatalog.Weekly)) Chinese(g.Text);
        foreach (var a in GoalCatalog.Achievements) { Chinese(a.Name); Chinese(a.Text); }
        foreach (var e in Changelog.Entries) foreach (var note in e.Notes) Chinese(note);
    }

    [Fact]
    public void FluidDescriptionsFollowTheSelectedIntegration()
    {
        foreach (var title in TitleCatalog.All)
        {
            Assert.Equal(title.Effect, title.EffectFor(false));
            Assert.DoesNotContain("层", title.EffectFor(true));
            Assert.DoesNotContain("层", TitleCatalog.HowTo(title, true));
        }
        Assert.Contains("12%", TitleCatalog.Find("head_to_toe")!.EffectFor(true));
        Assert.Contains("12%", TitleCatalog.Find("both_ways")!.EffectFor(true));
        Assert.Contains("Cummy", TitleCatalog.Find("glazed")!.EffectFor(true));
        Assert.Contains("10 次", TitleCatalog.HowTo(TitleCatalog.Find("painted")!, true));
        var messy = PersonaCatalog.FindTrait(PersonaIds.Messy)!;
        Assert.Contains("13.5%", messy.UpsideFor(true));
        Assert.Equal(messy.Upside, messy.UpsideFor(false));
    }

    [Fact]
    public void PlateUsesLocalizedLabelsWithOriginalIdsAndTokens()
    {
        Assert.Equal("好奇/害羞/欲求不满/12", PlateComposer.Render("{tier}/{personality}/{title}/{level}",
            new PlateValues(12, 0, 0, "insatiable", "shy")));
        Assert.Equal(PlateComposer.DefaultTemplate, PlateComposer.UpgradeTemplate("{tier} ♥ Lv. {level}"));
        Assert.Equal("自定义 {tier}", PlateComposer.UpgradeTemplate("自定义 {tier}"));
    }

    [Fact]
    public void OnlyFactoryPlateTextIsTranslated()
    {
        Assert.Equal(PlateComposer.DefaultTemplate, PlateComposer.LocalizedDefault("{tier} ♥ Lv. {level}"));
        Assert.Equal(PlateComposer.DefaultClimaxTemplate, PlateComposer.LocalizedDefault("♥ Climaxing ♥"));
        Assert.Equal("My Lv. {level}", PlateComposer.LocalizedDefault("My Lv. {level}"));
        Assert.Equal("{tier}", PlateComposer.LocalizedDefault("{tier}"));
    }

    [Fact]
    public void SceneAndMoodleMessagesAreLocalized()
    {
        foreach (var failure in Enum.GetValues<SceneFailure>()) Chinese(SceneCheck.Describe(failure));
        foreach (var craving in Enum.GetValues<CravingKind>()) Chinese(CravingBook.Describe(craving));
        foreach (var n in new[] { 1, 2, 5, 10 }) Chinese(CumStatusText.Layers(n).Description);
        foreach (var mask in new[] { 1, 2, 3 }) Chinese(CumStatusText.Creampie(mask).Description);
        Chinese(MoodlesPlan.PregnantDescription(null));
    }

    [Fact]
    public void AllTiersAndPhasesHaveDistinctNames()
    {
        var tiers = Enum.GetValues<Tier>().Select(Zh.Stage).ToArray();
        var phases = Enum.GetValues<CyclePhase>().Select(Zh.Phase).ToArray();
        Assert.Distinct(tiers);
        foreach (var t in Enum.GetValues<Tier>()) Assert.Equal(t, Zh.StageFromLabel(Zh.Stage(t)));
        Assert.Distinct(phases);
        Assert.DoesNotContain("未知", tiers.Concat(phases));
    }
}
