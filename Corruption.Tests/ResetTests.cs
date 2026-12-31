using Corruption.Core;

namespace Corruption.Tests;

public class ResetTests
{
    private static readonly DateTime Reset = new(2027, 1, 1, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void DailyProgressChangesAtFifteenUtcAndNotAgainAtMidnight()
    {
        var before = Reset.AddTicks(-1);
        var save = new CharacterSave { Setup = new ProfileSetup() };
        var book = new GoalBook(save);
        book.Roll(before);
        save.Goals.Daily[0].Progress = 1;
        save.Goals.RerollDayKey = save.Goals.DailyKey;
        save.Goals.RerollsToday = 1;
        Assert.Equal(80, book.RerollPrice(before));
        Assert.Equal(20, Sins.CheckIn(save.Wallet, before));
        Progression.UpdateStreak(save, before);
        SoloBook.Spend(save, before, 60);
        save.SoloBonusSecondsToday = 1200;
        var p = save.Pregnancy;
        p.Enabled = true;
        p.ConceivedUtc = before;
        p.DueUtc = before.AddDays(14);
        Assert.True(PregnancyBook.Confirm(p, before));
        Assert.Null(CravingBook.Roll(p, before, 1, false));

        book.Roll(Reset);
        Assert.Equal(0, save.Goals.Daily[0].Progress);
        Assert.Equal(40, book.RerollPrice(Reset));
        Assert.Equal(25, Sins.CheckIn(save.Wallet, Reset));
        Progression.UpdateStreak(save, Reset);
        Assert.Equal(2, save.StreakDays);
        Assert.Equal(2700, SoloBook.SecondsLeft(save, Reset, Modifiers.None));
        Assert.NotNull(CravingBook.Roll(p, Reset, 1, false));

        var midnight = Reset.Date.AddDays(1);
        save.Goals.Daily[0].Progress = 1;
        book.Roll(midnight);
        Assert.Equal(1, save.Goals.Daily[0].Progress);
        Assert.Equal(0, Sins.CheckIn(save.Wallet, midnight));
        Assert.Null(CravingBook.Roll(p, midnight, 1, false));
    }

    [Fact]
    public void LegacyMondayProgressSurvivesUntilTuesdayReset()
    {
        var save = new CharacterSave();
        var book = new GoalBook(save);
        book.Roll(Reset);
        save.Goals.WeeklyKey = "2026-12-28";
        save.Goals.Weekly[0].Progress = 7;
        var tuesday = new DateTime(2027, 1, 5, 8, 0, 0, DateTimeKind.Utc);
        book.Roll(Reset);
        Assert.Equal(7, save.Goals.Weekly[0].Progress);
        book.Roll(tuesday.AddTicks(-1));
        Assert.Equal(7, save.Goals.Weekly[0].Progress);
        book.Roll(tuesday);
        Assert.All(save.Goals.Weekly, g => Assert.Equal(0, g.Progress));
    }

    [Fact]
    public void CountdownAndResetAgreeAcrossYearAndWeekBoundaries()
    {
        var tuesday = new DateTime(2027, 1, 5, 8, 0, 0, DateTimeKind.Utc);
        Assert.Equal(tuesday, ResetClock.NextWeekly(tuesday.AddTicks(-1)));
        Assert.Equal(tuesday.AddDays(7), ResetClock.NextWeekly(tuesday));
        Assert.Equal("7天 00:00:00", ProfileTimers.Countdown(ResetClock.NextWeekly(tuesday) - tuesday));
        var yearEnd = Reset.AddDays(-1);
        Assert.Equal("2027-01-01", ResetClock.DayKey(yearEnd));
        Assert.Equal(yearEnd, ResetClock.NextDaily(yearEnd.AddTicks(-1)));
        Assert.Equal(Reset, ResetClock.NextDaily(yearEnd));
        Assert.Equal("00:00:01", ProfileTimers.Countdown(TimeSpan.FromTicks(1)));
        Assert.Equal("00:00:00", ProfileTimers.Countdown(TimeSpan.FromSeconds(-1)));
    }
}
