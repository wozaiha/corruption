using System.Text.Json;
using Corruption.Core;

namespace Corruption.Tests;

public class ChildTraitTests
{
    [Fact]
    public void EveryPersonalityAndTraitHasWords()
    {
        foreach (var def in PersonaCatalog.Personalities.Concat(PersonaCatalog.Traits))
            Assert.True(ChildTraits.Of(def.Id).Count >= 3, def.Id);
        Assert.Empty(ChildTraits.Of("from_a_later_version"));
        Assert.Empty(ChildTraits.Of(null));
    }

    [Fact]
    public void AParentNobodyCanReadGivesTheGeneralWords()
    {
        Assert.Same(ChildTraits.General, ChildTraits.Pool(null, null));
        Assert.Same(ChildTraits.General, ChildTraits.Pool("from_a_later_version", []));
        var pool = ChildTraits.Pool(PersonaIds.Shy, [PersonaIds.Messy]);
        Assert.Contains("腼腆", pool);
        Assert.Contains("不拘小节", pool);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(0, 1)]
    public void EachChildTakesAfterBothSides(double twinChance, int count)
    {
        var mother = ChildTraits.Pool(PersonaIds.Shy, null);
        var father = ChildTraits.Pool(PersonaIds.Dominant, null);
        for (var seed = 0; seed < 50; seed++)
        {
            var children = ChildTraits.Roll(new Random(seed), twinChance, mother, father);
            Assert.Equal(count, children.Count);
            Assert.All(children, child =>
            {
                Assert.Equal(2, child.Traits.Count);
                Assert.Contains(child.Traits[0], mother);
                Assert.Contains(child.Traits[1], father);
                Assert.Equal("", child.Name);
            });
        }
    }

    [Fact]
    public void TwoParentsAlikeStillGiveTwoWords()
    {
        var pool = ChildTraits.Pool(PersonaIds.Shy, null);
        for (var seed = 0; seed < 50; seed++)
            Assert.All(ChildTraits.Roll(new Random(seed), 0, pool, pool), c => Assert.Equal(2, c.Traits.Distinct().Count()));
    }
}

public class TwinTests
{
    private static readonly DateTime T0 = EngineRig.T0;

    private static CharacterSave Pregnant(int children)
    {
        var save = new CharacterSave { Setup = new ProfileSetup(), Level = 30 };
        PregnancyBook.Enable(save.Pregnancy, true, false, 5, T0);
        PregnancyBook.Conceive(save.Pregnancy, T0, "Bob B@W");
        save.Pregnancy.Expecting = Enumerable.Range(0, children).Select(_ => new ChildRecord { Traits = ["Quiet", "Bossy"] }).ToList();
        return save;
    }

    [Fact]
    public void AnOlderSaveReadsEachBirthAsOneChild()
    {
        var p = JsonSerializer.Deserialize<PregnancyState>(
            """{"Enabled":true,"Births":2,"BirthLog":[{"BornUtc":"2026-01-01T00:00:00Z","ConceivedUtc":"2025-12-18T00:00:00Z","FatherKey":"Bob B@W"},{"BornUtc":"2026-02-01T00:00:00Z","ConceivedUtc":"2026-01-18T00:00:00Z","FatherKey":""}]}""")!;
        Assert.Equal(2, p.BirthLog.Count);
        Assert.All(p.BirthLog, b => { Assert.Equal(1, b.ChildCount); Assert.Empty(b.Children); });
        Assert.Equal(2, p.ChildrenBorn);
        Assert.Null(p.Expecting);
    }

    [Fact]
    public void APregnancyFromBeforeChildrenIsOneChild()
    {
        var save = Pregnant(1);
        save.Pregnancy.Expecting = null;
        Assert.Equal(1, PregnancyBook.ChildrenExpected(save.Pregnancy));
        Assert.False(PregnancyBook.ExpectsTwins(save.Pregnancy));
        Assert.Equal(PregnancyEvent.Birth, PregnancyBook.Update(save.Pregnancy, T0.AddDays(14)));
        var birth = Assert.Single(save.Pregnancy.BirthLog);
        Assert.Single(birth.Children);
        Assert.Empty(birth.Children[0].Traits);
    }

    [Fact]
    public void TwinsAreOneBirthWithTwoChildren()
    {
        var save = Pregnant(2);
        var p = save.Pregnancy;
        Assert.True(PregnancyBook.ExpectsTwins(p));
        Assert.Equal(T0.AddDays(PregnancyBook.DaysLong), p.DueUtc);
        Assert.Equal(PregnancyEvent.Birth, PregnancyBook.Update(p, T0.AddDays(14)));
        Assert.Equal(1, p.Births);
        Assert.Equal(2, p.ChildrenBorn);
        var birth = Assert.Single(p.BirthLog);
        Assert.Equal(2, birth.ChildCount);
        Assert.All(birth.Children, c => Assert.Equal(["Quiet", "Bossy"], c.Traits));
        Assert.Null(p.Expecting);
        Assert.Equal(T0.AddDays(14 + PregnancyBook.RecoveryDays), p.RecoveryUntilUtc);
    }

    [Fact]
    public void EndingThePregnancyDiscardsTheChildren()
    {
        var off = Pregnant(2);
        PregnancyBook.Disable(off.Pregnancy);
        Assert.Null(off.Pregnancy.Expecting);
        Assert.Empty(off.Pregnancy.BirthLog);

        var pill = Pregnant(2);
        Assert.Null(PregnancyBook.MorningAfter(pill.Pregnancy, T0.AddHours(2)));
        Assert.Null(pill.Pregnancy.Expecting);
    }

    private static EngineRig Carrier(double roll)
    {
        var r = new EngineRig(new FixedRandom(roll), new Balance().WithoutMoon());
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        r.Save.Setup!.Personality = PersonaIds.Shy;
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 5, r.Now);
        r.Save.PluginConsent.Allowed = true;
        r.BobBody = new BodyTag(BodyFlags.CanBreed, PregnancyStage.None, null);
        r.BobPersona = new PersonaTag(PersonaIds.Dominant, []);
        r.Playing = false;
        r.Run(2);
        return r;
    }

    [Theory]
    [InlineData(0.05, 2)]
    [InlineData(0.1, 1)]
    public void ConceptionRollsTwinsOneTimeInTen(double roll, int children)
    {
        var r = Carrier(roll);
        var notes = r.Host.Notes.Count;
        Assert.Equal(ApiOutcomes.Bred, r.Engine.BreedFromPlugin(r.Now, r.Bob, "Milkers", 5));
        var expecting = r.Save.Pregnancy.Expecting!;
        Assert.Equal(children, expecting.Count);
        Assert.All(expecting, c =>
        {
            Assert.Contains(c.Traits[0], ChildTraits.Of(PersonaIds.Shy));
            Assert.Contains(c.Traits[1], ChildTraits.Of(PersonaIds.Dominant));
        });
        // The carrier is told nothing, and nothing goes out about it.
        Assert.Equal(notes, r.Host.Notes.Count);
        Assert.True(PregnancyBook.IsSecret(r.Save.Pregnancy));
    }

    [Fact]
    public void AFatherNobodyCanReadGivesGeneralWords()
    {
        var r = Carrier(0.1);
        r.BobPersona = null;
        r.Run(1);
        Assert.Equal(ApiOutcomes.Bred, r.Engine.BreedFromPlugin(r.Now, r.Bob, "Milkers", 5));
        Assert.Contains(r.Save.Pregnancy.Expecting![0].Traits[1], ChildTraits.General);
    }

    [Fact]
    public void TheDebugSwitchForcesTwinsOnce()
    {
        var r = Carrier(0.9);
        r.Save.Pregnancy.ChanceFactor = 5;
        r.Engine.ForceTwins = true;
        // A roll this high only conceives at a certain chance, which day 5 with the factor is.
        Assert.Equal(ApiOutcomes.Bred, r.Engine.BreedFromPlugin(r.Now, r.Bob, "Milkers", 5));
        Assert.Equal(2, r.Save.Pregnancy.Expecting!.Count);
        Assert.False(r.Engine.ForceTwins);
    }

    [Fact]
    public void NamedTwinsSurviveSavingAndBirth()
    {
        var r = Carrier(0.05);
        r.Engine.DebugConceive(r.Now, r.Bob);
        var children = r.Save.Pregnancy.Expecting!;
        r.Engine.NameChild(children[0], "  小雨  ");
        r.Engine.NameChild(children[1], new string('星', 30));
        var p = JsonSerializer.Deserialize<PregnancyState>(JsonSerializer.Serialize(r.Save.Pregnancy))!;
        Assert.Equal(PregnancyEvent.Birth, PregnancyBook.Update(p, r.Now.AddDays(14)));
        var born = Assert.Single(p.BirthLog).Children;
        Assert.Equal("小雨", born[0].Name);
        Assert.Equal(new string('星', 20), born[1].Name);
        Assert.Equal(children[1].Traits, born[1].Traits);
    }
}
