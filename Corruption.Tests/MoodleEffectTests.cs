using Corruption.Core;

namespace Corruption.Tests;

public class MoodleEffectTests
{
    private static readonly DateTime Now = EngineRig.T0;
    private static readonly MoodlesInput Visible = new(true, 0, 0, true, 0, false, false, false);

    private static void Use(CharacterSave save, string id, DateTime now)
    {
        save.Inventory[id] = 1;
        Assert.Null(ItemBook.Use(save, id, now));
    }

    [Theory]
    [InlineData(MoodleKind.Lactating, MoodlesPlan.MilkLactating, "dk05ht_tel0h")]
    [InlineData(MoodleKind.Lactating, MoodlesPlan.MilkFull, "cft_mseed1f")]
    [InlineData(MoodleKind.DoubleDose, 1, "crabi_dbfr0c")]
    [InlineData(MoodleKind.OnStage, 1, "cbbm_idle_sp_1c0m")]
    [InlineData(MoodleKind.Settled, 1, "ev_cure_hit0f")]
    [InlineData(MoodleKind.Charged, 1, "classchng_sp1t")]
    [InlineData(MoodleKind.Fertile, 1, "ev_cure_hit0f")]
    public void SelectedEffectsFollowStatusAndMilkLevel(MoodleKind kind, int level, string expected)
        => Assert.Equal(expected, MoodleCatalog.VfxFor(kind, level));

    [Fact]
    public void EveryStatusHasItsOwnIdentityAndExplicitHitEffect()
    {
        var kinds = Enum.GetValues<MoodleKind>();
        Assert.Equal(41, kinds.Length);
        Assert.Equal(kinds.Length, MoodleCatalog.All.Count);
        Assert.Distinct(kinds.Select(MoodleCatalog.Id));
        Assert.Distinct(kinds.Select(k => MoodleCatalog.All[k].Icons[0]));
        Assert.Equal(Guid.Parse("c0aa7105-0000-4c0e-9a11-000000000001"), MoodleCatalog.Id(MoodleKind.Aroused));
        Assert.Equal(Guid.Parse("c0aa7105-0000-4c0e-9a11-00000000000c"), MoodleCatalog.Id(MoodleKind.Dripping));
        Assert.Equal(Guid.Parse("c0aa7105-0000-4c0e-9a11-00000000000d"), MoodleCatalog.Id(MoodleKind.Aphrodisiac));
        Assert.Equal(Guid.Parse("c0aa7105-0000-4c0e-9a11-00000000000e"), MoodleCatalog.Id(MoodleKind.NumbingBalm));
        foreach (var kind in kinds)
        {
            var def = MoodleCatalog.All[kind];
            Assert.Matches("^[a-z0-9_]+$", def.Vfx);
            Assert.DoesNotContain("loop", def.Vfx);
            Assert.DoesNotContain("stlp", def.Vfx);
            var (name, text) = MoodleCatalog.Text(kind, new(1));
            Assert.NotEmpty(name);
            Assert.NotEmpty(text);
        }
        Assert.Equal("dk07ht_wat0c", MoodleCatalog.All[MoodleKind.Marked].Vfx);
        Assert.Equal("dk05ht_slet0t", MoodleCatalog.All[MoodleKind.Refractory].Vfx);
        Assert.Equal("comp_popf", MoodleCatalog.All[MoodleKind.Dripping].Vfx);
        Assert.Equal("comp_popf", MoodleCatalog.All[MoodleKind.Recovering].Vfx);
        Assert.Equal("mon_pop001f", MoodleCatalog.All[MoodleKind.FatigueSalve].Vfx);
        Assert.Equal("mji_mark03h", MoodleCatalog.All[MoodleKind.Aphrodisiac].Vfx);
        Assert.Equal("dk07ht_ice0c", MoodleCatalog.All[MoodleKind.NumbingBalm].Vfx);
        Assert.Equal("dk07ht_ele0c", MoodleCatalog.All[MoodleKind.HairTrigger].Vfx);
        Assert.Equal("dk05ht_sles0t", MoodleCatalog.All[MoodleKind.Fatigue].Vfx);
        Assert.Equal(MoodleType.Negative, MoodleCatalog.All[MoodleKind.Fatigue].Type);
    }

    [Fact]
    public void AllAndOnlyPersistentShopItemsAreMapped()
    {
        Assert.Equal(19, MoodleCatalog.Items.Count);
        foreach (var item in ItemCatalog.All)
        {
            if (item.Kind == ItemKind.Instant)
            {
                Assert.False(MoodleCatalog.Items.ContainsKey(item.Id));
                continue;
            }
            var save = new CharacterSave { Pregnancy = { Enabled = true, CanCarry = true, CanBreed = true } };
            Use(save, item.Id, Now);
            var kind = MoodleCatalog.Items[item.Id];
            var state = Assert.Single(MoodlesPlan.Build(Visible, save, Now, true, 1)).Value;
            Assert.Equal(MoodleType.Positive, MoodleCatalog.All[kind].Type);
            var text = MoodleCatalog.Text(kind, state).Description;
            Assert.Equal(2, text.Split('\n').Length);
            if (item.Kind == ItemKind.Counted)
            {
                Assert.EndsWith($"（剩余 {item.Uses} 次）", text);
                Assert.Equal(-1L, state.DurationMs(Now));
            }
            else
            {
                Assert.DoesNotContain("剩余", text);
                Assert.Equal((long)item.Duration!.Value.TotalMilliseconds, state.DurationMs(Now));
                Assert.Empty(MoodlesPlan.Build(Visible, save, Now + item.Duration.Value, true, 1));
            }
        }
    }

    [Theory]
    [InlineData(ItemIds.FertilityCharm, true)]
    [InlineData(ItemIds.Contraceptive, true)]
    [InlineData(ItemIds.VirilityTonic, false)]
    public void RoleChangesOnlyAffectVisibility(string id, bool carry)
    {
        var save = new CharacterSave { Pregnancy = { Enabled = true, CanCarry = true, CanBreed = true } };
        Use(save, id, Now);
        var kind = MoodleCatalog.Items[id];
        var end = save.Effects[id].UntilUtc;
        save.Pregnancy.CanCarry = !carry;
        save.Pregnancy.CanBreed = carry;
        Assert.Empty(MoodlesPlan.Build(Visible, save, Now, true, 1));
        save.Pregnancy.CanCarry = save.Pregnancy.CanBreed = true;
        PregnancyBook.Disable(save.Pregnancy);
        Assert.Empty(MoodlesPlan.Build(Visible, save, Now, true, 1));
        save.Pregnancy.Enabled = true;
        Assert.Equal(end, MoodlesPlan.Build(Visible, save, Now.AddHours(1), true, 1)[kind].UntilUtc);
        Assert.Equal(end, save.Effects[id].UntilUtc);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ContraceptionSuppressesFertileEvenWithItemSharingOff(bool share)
    {
        var save = new CharacterSave { Pregnancy = { Enabled = true, CanCarry = true } };
        var input = Visible with { Fertile = true };
        Use(save, ItemIds.Contraceptive, Now);
        var plan = MoodlesPlan.Build(input, save, Now, share, 1);
        Assert.False(plan.ContainsKey(MoodleKind.Fertile));
        Assert.Equal(share, plan.ContainsKey(MoodleKind.Contraceptive));
        Assert.True(MoodlesPlan.Build(input, save, Now.AddDays(1), share, 1).ContainsKey(MoodleKind.Fertile));
        Use(save, ItemIds.FertilityCharm, Now);
        Assert.True(MoodlesPlan.Build(input, save, Now, share, 1).ContainsKey(MoodleKind.Fertile));
    }

    [Fact]
    public void MirrorDoesNotCreateARealWatcher()
    {
        var save = new CharacterSave();
        Use(save, ItemIds.VanityMirror, Now);
        Assert.False(MoodlesPlan.Build(Visible, save, Now, true, 1).ContainsKey(MoodleKind.Watched));
        Assert.True(MoodlesPlan.Build(Visible with { Watchers = 1 }, save, Now, true, 1).ContainsKey(MoodleKind.Watched));
    }

    [Theory]
    [InlineData(10, 0, false)]
    [InlineData(10, 1, true)]
    [InlineData(11, 0, true)]
    public void FadingRequiresProgressToLose(int level, double xp, bool expected)
    {
        var save = new CharacterSave { Level = level, Xp = xp };
        var plan = MoodlesPlan.Build(Visible with { Fading = true }, save, Now, false, 1);
        Assert.Equal(expected, plan.ContainsKey(MoodleKind.Fading));
    }

    [Fact]
    public void OnlyActualChangesRequireResending()
    {
        var save = new CharacterSave();
        Use(save, ItemIds.Aphrodisiac, Now);
        MoodleState Current(DateTime t) => MoodlesPlan.Build(Visible, save, t, true, 1)[MoodleKind.Aphrodisiac];
        var original = Current(Now);
        Assert.Equal(original, Current(Now.AddSeconds(1)));
        Assert.Equal(1000L, original.DurationMs(Now.AddMinutes(30).AddMilliseconds(-1)));
        Use(save, ItemIds.Aphrodisiac, Now.AddSeconds(1));
        Assert.NotEqual(original, Current(Now.AddSeconds(1)));
        Assert.Equal(3599000L, Current(Now.AddSeconds(1)).DurationMs(Now.AddSeconds(1)));
        Use(save, ItemIds.NumbingBalm, Now.AddSeconds(2));
        var plan = MoodlesPlan.Build(Visible, save, Now.AddSeconds(2), true, 1);
        Assert.Equal(MoodleKind.NumbingBalm, Assert.Single(plan).Key);
    }

    [Fact]
    public void EdgeAndStageChangeOnlyAtTransitions()
    {
        var input = Visible with { Edge = .2, OnStage = true };
        var plan = MoodlesPlan.Plan(input);
        Assert.Contains(MoodleKind.OnStage, plan.Keys);
        Assert.Contains(MoodleKind.Charging, plan.Keys);
        Assert.Equal(plan, MoodlesPlan.Plan(input with { Edge = .95 }));
        Assert.Equal(MoodleKind.Charged, Assert.Single(MoodlesPlan.Plan(Visible with { Edge = 1 })).Key);
        Assert.Empty(MoodlesPlan.Plan(input with { Visible = false }));
        Assert.Empty(MoodlesPlan.Plan(Visible));
    }

    [Fact]
    public void PregnancyAndMilkStatesReplaceOneAnother()
    {
        var p = new PregnancyState();
        PregnancyBook.Enable(p, true, false, 4, Now);
        KnownPregnancy.Conceive(p, Now, "Test@World");
        bool Has(MoodleKind kind) => MoodlesPlan.Plan(MoodlesPlan.WithPregnancy(Visible, p, Now)).ContainsKey(kind);
        Assert.True(Has(MoodleKind.Queasy));
        p.SettledDay = ResetClock.DayKey(Now);
        Assert.False(Has(MoodleKind.Queasy));
        Assert.True(Has(MoodleKind.Settled));
        p.ConfirmedUtc = null;
        Assert.False(Has(MoodleKind.Settled));
        Assert.False(Has(MoodleKind.Queasy));
        p = new PregnancyState();
        PregnancyBook.Enable(p, true, false, 4, Now);
        Lactation.Start(p, Now, startLevel: 100);
        p.Aching = true;
        Assert.True(Has(MoodleKind.Aching));
        Assert.False(Has(MoodleKind.Lactating));
        Lactation.Milk(p, Now);
        Assert.False(Has(MoodleKind.Aching));
        Assert.True(Has(MoodleKind.Lactating));
    }

    [Theory]
    [InlineData(1, "零星沾染")]
    [InlineData(10, "轻度沾染")]
    [InlineData(25, "体液覆盖")]
    [InlineData(50, "大量覆盖")]
    [InlineData(100, "浑身湿透")]
    public void CoverageKeepsOnlyTierAndRegions(int score, string title)
    {
        var regions = SkinRegion.Face | SkinRegion.LeftArm | SkinRegion.RightLeg | SkinRegion.LeftLeg;
        MoodleState State(SkinCoverage? skin) => MoodlesPlan.Build(Visible with
            { LayersWorn = 1, Slappy = true, Coverage = skin }, new(), Now, false, 1)[MoodleKind.Marked];
        var state = State(new(score, 0, Regions: regions));
        Assert.Equal(state, State(new(score + 1, 0, Regions: regions)));
        var text = MoodleCatalog.Text(MoodleKind.Marked, state);
        Assert.Equal(title, text.Title);
        Assert.Contains("面部、左臂、双腿", text.Description);
        Assert.DoesNotContain("层", text.Title);
        Assert.Equal("留下印记", MoodleCatalog.Text(MoodleKind.Marked, State(null)).Title);
    }

    [Fact]
    public void MagnetAndLayersFollowSource()
    {
        var save = new CharacterSave();
        Use(save, ItemIds.CumMagnet, Now);
        var input = Visible with { LayersWorn = 3 };
        var cummy = MoodlesPlan.Build(input, save, Now, true, 1);
        var slappy = MoodlesPlan.Build(input with { Slappy = true }, save, Now, true, 1);
        const MoodleKind magnet = MoodleKind.CumMagnet;
        Assert.Contains("3 层", MoodleCatalog.Text(MoodleKind.Marked, cummy[MoodleKind.Marked]).Description);
        Assert.Contains("痕迹", MoodleCatalog.Text(magnet, cummy[magnet]).Description);
        Assert.Contains("覆盖经验", MoodleCatalog.Text(magnet, slappy[magnet]).Description);
        Assert.Contains("剩余 3 次", MoodleCatalog.Text(magnet, slappy[magnet]).Description);
    }

    [Fact]
    public void RemainingUsesFollowTheInventoryAndDisappearAtZero()
    {
        var save = new CharacterSave();
        Use(save, ItemIds.CumMagnet, Now);
        Use(save, ItemIds.CumMagnet, Now);
        for (int i = 6; i > 0; i--)
        {
            var state = MoodlesPlan.Build(Visible, save, Now, true, 1)[MoodleKind.CumMagnet];
            Assert.EndsWith($"（剩余 {i} 次）", MoodleCatalog.Text(MoodleKind.CumMagnet, state).Description);
            Assert.True(ItemBook.TrySpendUse(save, ItemIds.CumMagnet));
        }
        Assert.Empty(MoodlesPlan.Build(Visible, save, Now, true, 1));
    }

    [Fact]
    public void VisibilityAndOptInAlsoApplyToAbsolutionAndFatigue()
    {
        var save = new CharacterSave { AbsolvedUntilUtc = Now.AddDays(3) };
        Use(save, ItemIds.Perfume, Now);
        var input = Visible with { Trimester = 2, Father = "Test" };
        Assert.Empty(MoodlesPlan.Build(input with { Visible = false }, save, Now, true, 0.5));
        var existing = Assert.Single(MoodlesPlan.Build(input, save, Now, false, 0.5));
        Assert.Equal(MoodleKind.Pregnant, existing.Key);
        Assert.Equal("Test", existing.Value.Father);
        var plan = MoodlesPlan.Build(input, save, Now, true, 0.5);
        Assert.Equal(4, plan.Count);
        Assert.Equal(259200000L, plan[MoodleKind.Absolution].DurationMs(Now));
        Assert.Empty(MoodlesPlan.Build(Visible, save, Now.AddDays(3), true, 1));
        Assert.Empty(MoodlesPlan.Build(Visible with { InScene = false }, save, Now.AddDays(3), true, 0.5));
    }

    [Theory]
    [InlineData(1, 1, "略有减少")]
    [InlineData(2, 2, "有所减少")]
    [InlineData(3, 2, "有所减少")]
    [InlineData(4, 3, "减少了许多")]
    [InlineData(6, 3, "减少了许多")]
    [InlineData(7, 4, "大幅减少")]
    [InlineData(8, 4, "大幅减少")]
    public void FatigueTracksActualPenaltyAndSalve(int minutes, int level, string wording)
    {
        var save = new CharacterSave();
        var balance = new Balance();
        var multiplier = Progression.Fatigue(TimeSpan.FromMinutes(balance.FatigueGraceMinutes + minutes), balance);
        var state = MoodlesPlan.Build(Visible, save, Now, true, multiplier)[MoodleKind.Fatigue];
        Assert.Equal(level, state.Level);
        Assert.Contains(wording, MoodleCatalog.Text(MoodleKind.Fatigue, state).Description);
        Use(save, ItemIds.FatigueSalve, Now);
        Assert.Equal(MoodleKind.FatigueSalve, Assert.Single(MoodlesPlan.Build(Visible, save, Now, true, multiplier)).Key);
    }
}
