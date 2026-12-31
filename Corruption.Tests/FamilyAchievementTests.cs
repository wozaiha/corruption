using Corruption.Core;

namespace Corruption.Tests;

public class FamilyAchievementTests
{
    private static bool Earned(string id, CharacterSave save)
    {
        var def = GoalCatalog.FindAchievement(id)!;
        return def.Progress(save) >= def.Target;
    }

    private static readonly string[] Ids = ["first_drop", "dairy", "wet_nurse", "milkmaid", "double_trouble", "big_family", "dynasty"];

    [Fact]
    public void AllFamilyTitlesMatchTheirAchievementsAndAreCosmetic()
    {
        string[] ids = [.. Ids, "doting", "deep_breaths", "a_hand_to_hold", "little_kicker", "felt_that", "good_hands"];
        foreach (var id in ids)
        {
            var title = TitleCatalog.Find(id)!;
            Assert.Equal(id, title.Achievement);
            Assert.Equal(GoalCatalog.FindAchievement(id)!.Name, title.Name);
            Assert.True(title.IsCosmetic);
            Assert.Equal(Modifiers.None, title.Bonus);
        }
    }

    [Fact]
    public void EachIsEarnedAtItsMark()
    {
        var save = new CharacterSave();
        var p = save.Pregnancy;
        Assert.All(Ids, id => Assert.False(Earned(id, save), id));

        p.Milkings = 1;
        Assert.True(Earned("first_drop", save));
        Assert.False(Earned("dairy", save));
        p.Milkings = 25;
        Assert.True(Earned("dairy", save));
        p.Milkings = 100;
        Assert.True(Earned("wet_nurse", save));
        p.MilkingsGiven = 10;
        Assert.True(Earned("milkmaid", save));

        p.BirthLog.Add(new BirthRecord());
        Assert.False(Earned("double_trouble", save));
        p.BirthLog.Add(new BirthRecord { Children = [new ChildRecord(), new ChildRecord()] });
        Assert.True(Earned("double_trouble", save));
        Assert.False(Earned("big_family", save));
        p.BirthLog.Add(new BirthRecord { Children = [new ChildRecord(), new ChildRecord()] });
        Assert.True(Earned("big_family", save));
        Assert.False(Earned("dynasty", save));
        p.Fathered = 5;
        Assert.True(Earned("dynasty", save));
    }

    [Fact]
    public void LabourRequiresActiveCompletionAndChecksTheRecordedCompanion()
    {
        var save = new CharacterSave();
        var birth = new BirthRecord { Outcome = BirthOutcome.Cherished, Companion = Labour.Someone };
        save.Pregnancy.BirthLog.Add(birth);
        Assert.False(Earned("doting", save));
        Assert.False(Earned("deep_breaths", save));
        Assert.False(Earned("a_hand_to_hold", save));
        birth.PushedOut = true;
        birth.Missed = 1;
        Assert.False(Earned("deep_breaths", save));
        birth.Missed = 0;
        birth.Outcome = BirthOutcome.DotedOn;
        birth.Companion = Labour.Close;
        Assert.True(Earned("doting", save));
        Assert.True(Earned("deep_breaths", save));
        Assert.True(Earned("a_hand_to_hold", save));
    }

    [Fact]
    public void HiddenWhilePregnancyIsOff()
    {
        var off = new CharacterSave();
        Assert.DoesNotContain(GoalCatalog.Shown(off), a => Ids.Contains(a.Id));

        var on = new CharacterSave();
        on.Pregnancy.Enabled = true;
        var shown = GoalCatalog.Shown(on).Select(a => a.Id).ToList();
        Assert.Contains("first_drop", shown);
        Assert.Contains("dairy", shown);
        Assert.DoesNotContain("wet_nurse", shown);
        Assert.Contains("dynasty", shown);
        on.Goals.Achievements.Add("dairy");
        Assert.Contains(GoalCatalog.Shown(on), a => a.Id == "wet_nurse");
        on.Pregnancy.Enabled = false;
        Assert.Contains(GoalCatalog.Shown(on), a => a.Id == "dairy");
        Assert.DoesNotContain(GoalCatalog.Shown(on), a => a.Id == "wet_nurse");
    }

    [Fact]
    public void TheFirstMilkingEarnsFirstDrop()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 3, r.Now);
        Lactation.Start(r.Save.Pregnancy, r.Now.AddHours(-8));
        r.Run(11);
        Assert.Null(r.Engine.MilkByHand(r.Now));
        r.Run(2);
        Assert.Contains("first_drop", r.Save.Goals.Achievements);
    }
}

public class CareAchievementTests
{
    [Fact]
    public void EarnedAtTheirMarks()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        var p = r.Save.Pregnancy;
        p.KicksTotal = 24;
        p.KicksFelt = 9;
        p.RubsGiven = 9;
        r.Run(2);
        Assert.DoesNotContain("little_kicker", r.Save.Goals.Achievements);
        p.KicksTotal = 25;
        p.KicksFelt = 10;
        p.RubsGiven = 10;
        r.Run(2);
        Assert.Contains("little_kicker", r.Save.Goals.Achievements);
        Assert.Contains("felt_that", r.Save.Goals.Achievements);
        Assert.Contains("good_hands", r.Save.Goals.Achievements);
    }

    [Fact]
    public void ListedOnlyWithPregnancyOn()
    {
        string[] ids = ["doting", "deep_breaths", "a_hand_to_hold", "little_kicker", "felt_that", "good_hands"];
        var off = new CharacterSave { Setup = new ProfileSetup() };
        Assert.DoesNotContain(GoalCatalog.Shown(off), a => ids.Contains(a.Id));
        var on = new CharacterSave { Setup = new ProfileSetup() };
        on.Pregnancy.Enabled = true;
        Assert.Equal(ids.Length, GoalCatalog.Shown(on).Count(a => ids.Contains(a.Id)));
    }
}
