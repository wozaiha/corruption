using System.Globalization;

namespace Corruption.Core;

/// All inputs and reset instants are UTC. Beijing time is UTC+8 year-round.
public static class ResetClock
{
    private const int DailyHourUtc = 15; // 23:00 Beijing
    private const int WeeklyHourUtc = 8; // Tuesday 16:00 Beijing

    /// Use the date the daily period ends on, preserving the existing date-only save keys.
    public static DateTime Day(DateTime now) => now.Hour < DailyHourUtc ? now.Date : now.Date.AddDays(1);
    public static string DayKey(DateTime now) => Day(now).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static DateTime NextDaily(DateTime now) => Day(now).AddHours(DailyHourUtc);

    public static DateTime WeekStart(DateTime now)
    {
        var days = ((int)now.DayOfWeek - (int)DayOfWeek.Tuesday + 7) % 7;
        var tuesday = now.Date.AddDays(-days).AddHours(WeeklyHourUtc);
        return tuesday > now ? tuesday.AddDays(-7) : tuesday;
    }

    public static DateTime NextWeekly(DateTime now) => WeekStart(now).AddDays(7);
}
