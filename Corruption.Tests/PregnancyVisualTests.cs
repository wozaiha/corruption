using Corruption.Core;

namespace Corruption.Tests;

public class PregnancyVisualTests
{
    private static TierVisual Mod(string directory, string? size = null)
    {
        var mod = new TierVisual { Kind = VisualKind.Penumbra, ModDirectory = directory, Name = directory };
        if (size is not null) mod.Options["Size"] = size;
        return mod;
    }

    private static TierVisual Design(string name) => new() { Kind = VisualKind.Glamourer, DesignId = Guid.NewGuid(), Name = name };

    [Fact]
    public void ASetHoldsOneDesignAndSeveralMods()
    {
        var set = VisualSet.WithMod(VisualSet.WithMod(VisualSet.WithDesign(null, Design("glam")), Mod("belly", "Large")), Mod("glow"));
        Assert.Equal(["glam", "belly", "glow"], VisualSet.Parts(set).Select(p => p.Name));
        Assert.Equal("设计: glam + 模组: belly (Large) + 模组: glow", VisualSet.Describe(set));
    }

    [Fact]
    public void AnotherDesignReplacesTheFirstAndKeepsTheMods()
    {
        var set = VisualSet.WithMod(VisualSet.WithDesign(null, Design("old")), Mod("belly"));
        set = VisualSet.WithDesign(set, Design("new"));
        Assert.Equal(["new", "belly"], VisualSet.Parts(set).Select(p => p.Name));
        Assert.Equal(["belly"], VisualSet.Parts(VisualSet.WithDesign(set, null)).Select(p => p.Name));
    }

    [Fact]
    public void TheSameModAgainOnlyChangesItsOptions()
    {
        var set = VisualSet.WithMod(VisualSet.WithMod(null, Mod("belly", "Small")), Mod("glow"));
        set = VisualSet.WithMod(set, Mod("belly", "Large"));
        Assert.Equal("模组: belly (Large) + 模组: glow", VisualSet.Describe(set));
    }

    [Fact]
    public void TakingTheLastPartOffLeavesNothing()
    {
        var set = VisualSet.WithMod(null, Mod("belly"));
        Assert.Null(VisualSet.WithoutMod(set, "belly"));
        Assert.Equal("无", VisualSet.Describe(null));
    }

    [Fact]
    public void SetsAreTheSameOnlyWithTheSameParts()
    {
        var a = VisualSet.WithMod(VisualSet.WithMod(null, Mod("belly", "Large")), Mod("glow"));
        Assert.True(a!.SameAs(VisualSet.WithMod(VisualSet.WithMod(null, Mod("belly", "Large")), Mod("glow"))));
        Assert.False(a.SameAs(VisualSet.WithMod(null, Mod("belly", "Large"))));
        Assert.False(a.SameAs(VisualSet.WithMod(VisualSet.WithMod(null, Mod("belly", "Small")), Mod("glow"))));
    }

    [Fact]
    public void AChoiceSavedBeforeSetsIsASetOfOne()
    {
        var old = System.Text.Json.JsonSerializer.Deserialize<TierVisual>("{\"Kind\":1,\"ModDirectory\":\"belly\",\"Name\":\"Belly\",\"Options\":{\"Size\":\"Large\"}}")!;
        Assert.Equal("模组: Belly (Large)", VisualSet.Describe(old));
    }

    [Fact]
    public void ASetSurvivesSavingAndLoading()
    {
        var set = VisualSet.WithMod(VisualSet.WithDesign(null, Design("glam")), Mod("belly", "Large"))!;
        var back = System.Text.Json.JsonSerializer.Deserialize<TierVisual>(System.Text.Json.JsonSerializer.Serialize(set))!;
        Assert.True(set.SameAs(back));
    }

    private static readonly DateTime T0 = EngineRig.T0;

    private static CharacterSave Pregnant()
    {
        var save = new CharacterSave { Setup = new ProfileSetup(), Level = 30 };
        PregnancyBook.Enable(save.Pregnancy, true, false, 4, T0);
        KnownPregnancy.Conceive(save.Pregnancy, T0, "Bob B@W");
        save.Pregnancy.Visuals["Second"] = new TierVisual { Kind = VisualKind.Penumbra, ModDirectory = "belly", Options = { ["Size"] = "Medium" } };
        save.TierVisuals["Tempted"] = new TierVisual { Name = "tempted" };
        return save;
    }

    [Fact]
    public void CustomizeIsExclusiveAndOnlyAppliesInItsConfiguredTrimester()
    {
        var save = Pregnant();
        var p = save.Pregnancy;
        var preset = new TierVisual { Kind = VisualKind.CustomizePlus, DesignId = Guid.NewGuid() };
        p.BellyProfiles["Second"] = preset;
        p.Visuals["Belly"] = new TierVisual { Kind = VisualKind.CustomizePlus };
        Assert.Null(PregnancyVisualPlan.Wanted(save, T0, false, false));
        Assert.Same(preset, PregnancyVisualPlan.Wanted(save, T0.AddDays(7), false, false));
        Assert.Equal(VisualKind.Penumbra, PregnancyVisualPlan.Wanted(save, T0.AddDays(7), false, true)!.Kind);
        p.Visuals["Belly"] = PregnancyVisualPlan.Bone();
        Assert.True(PregnancyVisualPlan.UsesBones(save, T0.AddDays(7), false, false));
    }

    [Fact]
    public void FollowsTheTrimesterAlongsideTheTier()
    {
        var save = Pregnant();
        Assert.Null(PregnancyVisualPlan.Wanted(save, T0.AddDays(2), false, true));
        Assert.Equal("belly", PregnancyVisualPlan.Wanted(save, T0.AddDays(7), false, true)!.ModDirectory);
        Assert.Equal("tempted", TierVisualPlan.Wanted(save, false)!.Name);
    }

    [Fact]
    public void OffAtBirthAndWhenTurnedOff()
    {
        var save = Pregnant();
        PregnancyBook.Update(save.Pregnancy, T0.AddDays(15));
        Assert.Null(PregnancyVisualPlan.Wanted(save, T0.AddDays(15), false, true));

        var other = Pregnant();
        PregnancyBook.Disable(other.Pregnancy);
        Assert.Null(PregnancyVisualPlan.Wanted(other, T0.AddDays(7), false, true));
    }

    [Fact]
    public void RemovedWhilePausedWhenChosen()
    {
        var save = Pregnant();
        save.Paused = true;
        Assert.NotNull(PregnancyVisualPlan.Wanted(save, T0.AddDays(7), false, true));
        Assert.Null(PregnancyVisualPlan.Wanted(save, T0.AddDays(7), true, true));
    }
}

public class PregnancyBellyTests
{
    private static readonly DateTime T0 = EngineRig.T0;

    private static CharacterSave WithBelly(bool confirmed = true)
    {
        var save = new CharacterSave { Setup = new ProfileSetup(), Level = 30 };
        PregnancyBook.Enable(save.Pregnancy, true, false, 4, T0);
        if (confirmed) KnownPregnancy.Conceive(save.Pregnancy, T0, "Bob B@W");
        else PregnancyBook.Conceive(save.Pregnancy, T0, "Bob B@W");
        save.Pregnancy.Visuals[PregnancyVisualPlan.BellyKey] = new TierVisual { Kind = VisualKind.Penumbra, ModDirectory = "belly" };
        save.Pregnancy.Visuals["Second"] = new TierVisual { Kind = VisualKind.Penumbra, ModDirectory = "second" };
        return save;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(12)]
    public void BellyAllPregnancyWithTrimestersOff(int day)
        => Assert.Equal("belly", PregnancyVisualPlan.Wanted(WithBelly(), T0.AddDays(day), false, false)!.ModDirectory);

    [Fact]
    public void TrimesterBeatsTheBellyWhenOn()
    {
        var save = WithBelly();
        Assert.Equal("belly", PregnancyVisualPlan.Wanted(save, T0.AddDays(1), false, true)!.ModDirectory);
        Assert.Equal("second", PregnancyVisualPlan.Wanted(save, T0.AddDays(7), false, true)!.ModDirectory);
        Assert.Equal("belly", PregnancyVisualPlan.Wanted(save, T0.AddDays(12), false, true)!.ModDirectory);
    }

    [Fact]
    public void TrimestersIgnoredWhenOffWithoutABelly()
    {
        var save = WithBelly();
        save.Pregnancy.Visuals.Remove(PregnancyVisualPlan.BellyKey);
        Assert.Null(PregnancyVisualPlan.Wanted(save, T0.AddDays(7), false, false));
    }

    [Fact]
    public void NoBellyWhileSecret()
        => Assert.Null(PregnancyVisualPlan.Wanted(WithBelly(confirmed: false), T0.AddDays(7), false, false));

    [Fact]
    public void NoBellyAfterBirthOrTurningOff()
    {
        var born = WithBelly();
        PregnancyBook.Update(born.Pregnancy, T0.AddDays(15));
        Assert.Null(PregnancyVisualPlan.Wanted(born, T0.AddDays(15), false, false));

        var off = WithBelly();
        PregnancyBook.Disable(off.Pregnancy);
        Assert.Null(PregnancyVisualPlan.Wanted(off, T0.AddDays(7), false, false));
    }

    [Fact]
    public void BellyRemovedWhilePausedWhenChosen()
    {
        var save = WithBelly();
        save.Paused = true;
        Assert.NotNull(PregnancyVisualPlan.Wanted(save, T0.AddDays(7), false, false));
        Assert.Null(PregnancyVisualPlan.Wanted(save, T0.AddDays(7), true, false));
    }

    [Theory]
    [InlineData(VisualKind.Penumbra)]
    [InlineData(VisualKind.Glamourer)]
    public void LegacyBoneSwitchPreservesExistingChoice(VisualKind kind)
    {
        var save = WithBelly();
        var current = save.Pregnancy.Visuals[PregnancyVisualPlan.BellyKey];
        current.Kind = kind;
        Assert.False(PregnancyVisualPlan.MigrateBoneChoice(save.Pregnancy));
        Assert.Same(current, PregnancyVisualPlan.Wanted(save, T0.AddDays(1), false, true));
        Assert.False(PregnancyVisualPlan.UsesBones(save, T0.AddDays(1), false, true));
    }

    [Fact]
    public void BoneChoiceSharesTheBellySlotAndYieldsToTrimester()
    {
        var save = WithBelly();
        save.Pregnancy.Visuals.Remove(PregnancyVisualPlan.BellyKey);
        Assert.True(PregnancyVisualPlan.MigrateBoneChoice(save.Pregnancy));
        Assert.False(PregnancyVisualPlan.MigrateBoneChoice(save.Pregnancy));
        Assert.True(PregnancyVisualPlan.UsesBones(save, T0.AddDays(1), false, true));
        Assert.False(PregnancyVisualPlan.UsesBones(save, T0.AddDays(7), false, true));
        Assert.True(PregnancyVisualPlan.UsesBones(save, T0.AddDays(7), false, false));
        Assert.True(PregnancyVisualPlan.UsesBones(save, T0.AddDays(12), false, true));
        save.Paused = true;
        Assert.False(PregnancyVisualPlan.UsesBones(save, T0.AddDays(12), true, true));
        save.Pregnancy.Visuals[PregnancyVisualPlan.BellyKey] = new() { Kind = VisualKind.Penumbra };
        Assert.False(PregnancyVisualPlan.UsesBones(save, T0.AddDays(12), false, true));
    }
}

public class PregnancyMoodleTests
{
    private static MoodlesInput Base => new(true, 0, 0, false, 0, false, false, false);

    [Fact]
    public void PregnancyStatuses()
    {
        var plan = MoodlesPlan.Plan(Base with { Trimester = 2, Craving = true, Unsatisfied = true });
        Assert.Equal(2, plan[MoodleKind.Pregnant]);
        Assert.True(plan.ContainsKey(MoodleKind.Craving));
        Assert.True(plan.ContainsKey(MoodleKind.Unsatisfied));
    }

    [Fact]
    public void FertileAndRecovering()
    {
        Assert.True(MoodlesPlan.Plan(Base with { Fertile = true }).ContainsKey(MoodleKind.Fertile));
        Assert.True(MoodlesPlan.Plan(Base with { Recovering = true }).ContainsKey(MoodleKind.Recovering));
    }

    [Fact]
    public void HiddenShowsNoPregnancy()
        => Assert.Empty(MoodlesPlan.Plan(Base with { Visible = false, Trimester = 3, Fertile = true, Milk = 2, Labour = true }));

    [Theory]
    [InlineData("Bob Smith", "怀着 Bob Smith 的孩子。")]
    [InlineData(" Bob Smith ", "怀着 Bob Smith 的孩子。")]
    [InlineData(null, "正在孕育新生命。")]
    [InlineData("", "正在孕育新生命。")]
    [InlineData("  ", "正在孕育新生命。")]
    public void PregnantDescriptionNamesTheFather(string? father, string expected)
        => Assert.Equal(expected, MoodlesPlan.PregnantDescription(father));

    private static PregnancyState Carrier()
    {
        var p = new PregnancyState();
        PregnancyBook.Enable(p, true, false, 4, EngineRig.T0);
        return p;
    }

    [Fact]
    public void LabourReplacesPregnancyOnlyWhenConfirmed()
    {
        var p = Carrier();
        KnownPregnancy.Conceive(p, EngineRig.T0, "Bob Smith@Balmung");
        p.LabourSecondsLeft = 30;
        var plan = MoodlesPlan.Plan(MoodlesPlan.WithPregnancy(Base, p, EngineRig.T0));
        Assert.Contains(MoodleKind.InLabour, plan.Keys);
        Assert.DoesNotContain(MoodleKind.Pregnant, plan.Keys);
        p.ConfirmedUtc = null;
        Assert.DoesNotContain(MoodleKind.InLabour, MoodlesPlan.Plan(MoodlesPlan.WithPregnancy(Base, p, EngineRig.T0)).Keys);
    }

    [Fact]
    public void MilkChangesLevelAndExpires()
    {
        var p = Carrier();
        Lactation.Start(p, EngineRig.T0);
        var kind = MoodleKind.Lactating;
        var low = MoodlesPlan.Plan(MoodlesPlan.WithPregnancy(Base, p, EngineRig.T0));
        var full = MoodlesPlan.Plan(MoodlesPlan.WithPregnancy(Base, p, EngineRig.T0.AddHours(9)));
        Assert.Equal("泌乳中", MoodleCatalog.Text(kind, new(low[kind])).Title);
        Assert.Equal("乳汁充盈", MoodleCatalog.Text(kind, new(full[kind])).Title);
        Assert.DoesNotContain(kind, MoodlesPlan.Plan(MoodlesPlan.WithPregnancy(Base, p, EngineRig.T0.AddDays(7))).Keys);
    }

    [Fact]
    public void FatherIsTheNameWithoutTheWorld()
    {
        var p = Carrier();
        KnownPregnancy.Conceive(p, EngineRig.T0, "Bob Smith@Balmung");
        var input = MoodlesPlan.WithPregnancy(Base, p, EngineRig.T0.AddDays(1));
        Assert.Equal("Bob Smith", input.Father);
        Assert.DoesNotContain("Balmung", MoodlesPlan.PregnantDescription(input.Father));
    }

    [Fact]
    public void BareFatherNameFromAPlugin()
    {
        var p = Carrier();
        KnownPregnancy.Conceive(p, EngineRig.T0, "Bob Smith");
        Assert.Equal("Bob Smith", MoodlesPlan.WithPregnancy(Base, p, EngineRig.T0.AddDays(1)).Father);
    }

    [Fact]
    public void EmptyFatherKeyGivesNoName()
    {
        var p = Carrier();
        KnownPregnancy.Conceive(p, EngineRig.T0, "");
        Assert.Null(MoodlesPlan.WithPregnancy(Base, p, EngineRig.T0.AddDays(1)).Father);
    }

    [Fact]
    public void SecretPregnancyShowsNoFather()
    {
        var p = Carrier();
        PregnancyBook.Conceive(p, EngineRig.T0, "Bob Smith@Balmung");
        var input = MoodlesPlan.WithPregnancy(Base, p, EngineRig.T0.AddDays(1));
        Assert.Null(input.Father);
        Assert.False(MoodlesPlan.Plan(input).ContainsKey(MoodleKind.Pregnant));
    }
}
