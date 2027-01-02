using Corruption.Core;

namespace Corruption.Tests;

/// Slappy & Grabby 0.2.83 reports each time somebody comes inside: who, in whom and where.
public class SlappyCameTests
{
    private static readonly PeerRecord Carol = new() { Name = "Carol C", World = "W" };
    private static readonly PeerRecord Dan = new() { Name = "Dan D", World = "W" };

    private static EngineRig Giving(params string[] notEarned)
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Engine.SlappyOnly = true;
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id).Except(notEarned));
        Run(r, 15);
        return r;
    }

    private static void Run(EngineRig r, int seconds, SlappyCame? report = null)
    {
        var partner = new VisiblePlayer(Carol, 1, null, default);
        for (int i = 0; i < seconds; i++)
        {
            r.Engine.Sample(r.Now, new SceneSample(null, null, default, [],
                Slappy: new(partner, 1, Untagged: true), Cames: report.HasValue ? [report.Value] : null));
            r.Now = r.Now.AddSeconds(1);
        }
    }

    private static void Came(EngineRig r, PeerRecord receiver, int spot = 0) =>
        Run(r, 1, new(receiver, true, spot));

    private static long Creampies(EngineRig r) => r.Save.Goals.Stats.GetValueOrDefault("Creampies");
    private static long Given(EngineRig r) => r.Save.Goals.Stats.GetValueOrDefault("CreampiesGiven");

    [Fact]
    public void ComingInsideAPartnerWithoutCorruptionIsACreampieGiven()
    {
        var r = Giving();
        Came(r, Carol);
        Assert.Equal(1, Given(r));
        Assert.Equal(0, Creampies(r));
    }

    /// XP earned in all, whatever the level it was earned at.
    private static double GivenXp(EngineRig r)
    {
        var total = r.Save.Xp;
        for (var level = 1; level < r.Save.Level; level++) total += Progression.XpToNext(level, r.Balance);
        return total;
    }

    [Fact]
    public void ACreampieGivenPaysHalfACreampieAndNoClimax()
    {
        var r = Giving();
        var quiet = Giving();
        Came(r, Carol);
        Run(quiet, 1);
        Assert.Equal(CreampieRules.Xp * CreampieRules.GivenShare, GivenXp(r) - GivenXp(quiet), 3);
        Assert.Equal(quiet.Save.Arousal, r.Save.Arousal);
    }

    [Theory]
    [InlineData("deep_deposit", "balls_deep")]
    [InlineData("two_for_two", "both_ways")]
    public void GiverTitlesAreDistinctFromExistingTitles(string giver, string existing)
        => Assert.NotEqual(TitleCatalog.Find(existing)!.Name, TitleCatalog.Find(giver)!.Name);

    [Fact]
    public void GiverBonusesStackOncePerReport()
    {
        var r = Giving();
        var quiet = Giving();
        r.Save.Titles.Unlocked.Add("deep_deposit_3");
        r.Save.Titles.Equipped = "deep_deposit_3";
        r.Save.Effects[ItemIds.StudsDraught] = new ActiveEffect { UntilUtc = r.Now.AddHours(1) };
        r.Save.Effects[ItemIds.DoubleDose] = new ActiveEffect { UsesLeft = 2 };
        Came(r, Carol);
        Came(r, Carol);
        Run(quiet, 2);
        Assert.Equal(175, GivenXp(r) - GivenXp(quiet), 3);
        Assert.Equal(2, Given(r));
        Assert.Equal(1, r.Save.Effects[ItemIds.DoubleDose].UsesLeft);
    }

    [Fact]
    public void StudsDraughtDoublesIt()
    {
        var r = Giving();
        var quiet = Giving();
        r.Save.Effects[ItemIds.StudsDraught] = new ActiveEffect { UntilUtc = r.Now.AddHours(1) };
        Came(r, Carol);
        Run(quiet, 1);
        Assert.Equal(CreampieRules.Xp * CreampieRules.GivenShare * 2, GivenXp(r) - GivenXp(quiet), 3);
    }

    [Fact]
    public void DoubleDoseCountsAndPaysTwiceAndIsSpent()
    {
        var r = Giving();
        var quiet = Giving();
        r.Save.Effects[ItemIds.DoubleDose] = new ActiveEffect { UsesLeft = 2 };
        Came(r, Carol);
        Run(quiet, 1);
        Assert.Equal(2, Given(r));
        Assert.Equal(CreampieRules.Xp * CreampieRules.GivenShare * 2, GivenXp(r) - GivenXp(quiet), 3);
        Assert.Equal(1, r.Save.Effects[ItemIds.DoubleDose].UsesLeft);
    }

    [Fact]
    public void RutTonicGivesArousal()
    {
        var r = Giving();
        var quiet = Giving();
        r.Save.Effects[ItemIds.RutTonic] = new ActiveEffect { UntilUtc = r.Now.AddMinutes(30) };
        Came(r, Carol);
        Run(quiet, 1);
        Assert.Equal(quiet.Save.Arousal + CreampieRules.RutArousal, r.Save.Arousal, 3);
    }

    [Fact]
    public void TheDeepDepositTitlePaysMore()
    {
        Assert.Equal(1.25, TitleCatalog.Find("deep_deposit")!.Bonus.CreampieGivenXp);
        Assert.Equal(1.75, TitleCatalog.Find("deep_deposit_3")!.Bonus.CreampieGivenXp);
    }

    [Fact]
    public void SecondWindEndsTheRefractoryPeriodAndIsSpent()
    {
        var r = Giving();
        r.Save.Effects[ItemIds.SecondWind] = new ActiveEffect { UsesLeft = 2 };
        Came(r, Carol);
        Assert.Equal(2, r.Save.Effects[ItemIds.SecondWind].UsesLeft);
        r.Save.RefractoryUntilUtc = r.Now.AddMinutes(5);
        Run(r, (int)r.Balance.SlappyCameRepeatSeconds);
        Came(r, Carol);
        Assert.False(Arousal.InRefractory(r.Save, r.Now));
        Assert.Equal(1, r.Save.Effects[ItemIds.SecondWind].UsesLeft);
    }

    [Fact]
    public void SowerCountsDifferentPartnersOnce()
    {
        var r = Giving();
        Came(r, Carol);
        Run(r, (int)r.Balance.SlappyCameRepeatSeconds);
        Came(r, Carol);
        Assert.Single(r.Save.CreampieGivenPartners);
    }

    [Fact]
    public void BothHolesOfOnePartnerIsTwoForTwo()
    {
        var r = Giving();
        Came(r, Carol);
        Assert.Equal(0, r.Save.GivenBothWays);
        Run(r, (int)r.Balance.SlappyCameRepeatSeconds);
        Came(r, Carol, 1);
        Assert.Equal(1, r.Save.GivenBothWays);
    }

    [Fact]
    public void TheSameHoleAgainSoonFindsThemStillFull()
    {
        var r = Giving();
        Came(r, Carol);
        Assert.Equal(0, r.Save.GivenRefreshes);
        Run(r, 60);
        Came(r, Carol);
        Assert.Equal(1, r.Save.GivenRefreshes);
    }

    [Fact]
    public void NotTheScenePartnerIsNoCreampieGiven()
    {
        var r = Giving();
        Came(r, Dan);
        Assert.Equal(0, Given(r));
    }

    [Fact]
    public void InAPartnersMouthIsNoCreampieGiven()
    {
        var r = Giving();
        Came(r, Carol, 2);
        Assert.Equal(0, Given(r));
    }

    [Fact]
    public void GivenCountsOnceInFifteenSeconds()
    {
        var r = Giving();
        Came(r, Carol);
        Run(r, 5);
        Came(r, Carol);
        Assert.Equal(1, Given(r));
        Run(r, (int)r.Balance.SlappyCameRepeatSeconds);
        Came(r, Carol);
        Assert.Equal(2, Given(r));
    }

    [Fact]
    public void PausedGivesNothing()
    {
        var r = Giving();
        r.Engine.Pause();
        Came(r, Carol);
        Assert.Equal(0, Given(r));
    }

    [Fact]
    public void TheGivingGoalsWaitForTheFirstOne()
    {
        var save = new CharacterSave { Goals = { Seed = 1 } };
        var book = new GoalBook(save);
        for (var day = 0; day < 300; day++)
        {
            book.Roll(EngineRig.T0.AddDays(day));
            Assert.DoesNotContain(save.Goals.Daily.Concat(save.Goals.Weekly), g => g.Id is "d_give_creampie" or "w_give_creampie");
        }
        save.Goals.Stats[GoalKind.CreampiesGiven.ToString()] = 1;
        var seen = new HashSet<string>();
        for (var day = 300; day < 1200; day++)
        {
            book.Roll(EngineRig.T0.AddDays(day));
            foreach (var goal in save.Goals.Daily.Concat(save.Goals.Weekly)) seen.Add(goal.Id);
        }
        Assert.Contains("d_give_creampie", seen);
        Assert.Contains("w_give_creampie", seen);
    }

    [Fact]
    public void TheDailyGoalCompletes()
    {
        var r = Giving();
        r.Save.Goals.Daily.Add(new GoalState { Id = "d_give_creampie" });
        Came(r, Carol);
        Assert.True(r.Save.Goals.Daily.Single(g => g.Id == "d_give_creampie").Done);
    }

    [Fact]
    public void TheTwentyFifthUnlocksDeepDeposit()
    {
        var r = Giving("deep_deposit");
        r.Save.Goals.Stats[GoalKind.CreampiesGiven.ToString()] = 24;
        Assert.DoesNotContain("deep_deposit", r.Save.Goals.Achievements);
        Came(r, Carol);
        Run(r, 1);
        Assert.Contains("deep_deposit", r.Save.Goals.Achievements);
        Assert.False(TitleCatalog.Find("deep_deposit")!.IsCosmetic);
    }
}
