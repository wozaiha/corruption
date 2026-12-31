using Corruption.Core;

namespace Corruption.Tests;

public sealed class LevelWatchTests
{
    private static readonly DateTime T0 = new(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc);
    private static readonly Balance B = new();
    private const string Who = "Some One@World";

    private static bool Seen(SeenFile file, int level, int stars, DateTime at) => LevelWatch.Believe(file, Who, level, stars, at, B);

    [Fact]
    public void AStrangerIsBelievedWhateverTheyShow()
    {
        var file = new SeenFile();
        Assert.True(Seen(file, 100, 10, T0));
        Assert.Equal(100, file.Players[Who].Level);
    }

    [Fact]
    public void TheNextLevelASecondLaterIsBelieved()
    {
        var file = new SeenFile();
        Seen(file, 40, 0, T0);
        Assert.True(Seen(file, 41, 0, T0.AddSeconds(1)));
    }

    [Fact]
    public void FortyLevelsInAnHourAreDoubtedAndStayDoubtedHoweverOftenSeen()
    {
        var file = new SeenFile();
        Seen(file, 20, 0, T0);

        Assert.False(Seen(file, 60, 0, T0.AddHours(1)));
        Assert.False(Seen(file, 60, 0, T0.AddHours(1).AddSeconds(1)));
        Assert.Equal(20, file.Players[Who].Level);
        Assert.Equal(T0, file.Players[Who].AtUtc);
    }

    [Fact]
    public void ADoubtedLevelIsBelievedOnceThereWasTimeToEarnIt()
    {
        var file = new SeenFile();
        Seen(file, 20, 0, T0);
        var needed = (LevelWatch.TotalXp(60, 0, B) - LevelWatch.TotalXp(21, 0, B)) / LevelWatch.FastestXpPerSecond(B);

        Assert.False(Seen(file, 60, 0, T0.AddSeconds(needed - 60)));
        Assert.True(Seen(file, 60, 0, T0.AddSeconds(needed + 60)));
        Assert.Equal(60, file.Players[Who].Level);
    }

    [Fact]
    public void ALevelEarnedAtAnOrdinaryPaceIsNeverDoubted()
    {
        // Three times the plain tick, around the clock, seen once an hour.
        var file = new SeenFile();
        var save = new CharacterSave();
        for (var hour = 0; hour < 200; hour++)
        {
            Assert.True(Seen(file, save.Level, save.Prestige, T0.AddHours(hour)));
            Progression.AddXp(save, 3 * B.TickXp / B.TickSeconds * 3600, B);
        }
        Assert.True(save.Level > 50);
    }

    [Fact]
    public void ALowerLevelIsBelieved()
    {
        var file = new SeenFile();
        Seen(file, 60, 0, T0);
        Assert.True(Seen(file, 1, 0, T0.AddSeconds(5)));
        Assert.Equal(1, file.Players[Who].Level);
    }

    [Fact]
    public void APrestigeIsNotAJump()
    {
        var file = new SeenFile();
        Seen(file, B.LevelCap, 0, T0);
        Assert.True(Seen(file, 1, 1, T0.AddSeconds(5)));
    }

    [Fact]
    public void StarsOutOfNowhereAreDoubted()
    {
        var file = new SeenFile();
        Seen(file, 30, 0, T0);
        Assert.False(Seen(file, 30, 5, T0.AddDays(1)));
    }

    [Fact]
    public void OnlyTheMostRecentlySeenAreKept()
    {
        var file = new SeenFile();
        for (var i = 0; i < LevelWatch.Kept + 10; i++)
            LevelWatch.Believe(file, $"P{i}@W", 5, 0, T0.AddSeconds(i), B);

        LevelWatch.Prune(file);
        Assert.Equal(LevelWatch.Kept, file.Players.Count);
        Assert.False(file.Players.ContainsKey("P0@W"));
        Assert.True(file.Players.ContainsKey($"P{LevelWatch.Kept + 9}@W"));
    }

    [Fact]
    public void ADoubtedLevelAndItsStarsCarryAMark()
    {
        var doubted = new PlateValues(40, 0, 2, Doubted: true);
        Assert.Equal("40?★2?", PlateComposer.Compose("{level}{prestige}", doubted).Text);
        Assert.Equal("40?", PlateComposer.Compose("{level}{prestige}", doubted with { Prestige = 0 }).Text);
        Assert.Equal("40★2", PlateComposer.Compose("{level}{prestige}", doubted with { Doubted = false }).Text);
    }
}
