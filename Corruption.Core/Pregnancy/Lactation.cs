namespace Corruption.Core;

/// What a carrier has after a birth: milk that fills over real time, and a need to be milked. Everything is derived from
/// the stored timestamps, so time offline counts.
public static class Lactation
{
    public const double Days = 7;
    public const double MaxDays = 14;
    public const double HoursToFull = 8;
    public const double Full = 100;

    /// The least milk a milking takes.
    public const double MilkFrom = 25;
    public const double ArousalWhile = 1.1;
    public const double ArousalAching = 0.9;

    /// Sins for a full milking; less milk pays its share, never under 1.
    public const int SinsWhenFull = 5;

    public static bool IsLactating(PregnancyState p, DateTime now)
        => p.Enabled && p.LactationEnabled && now < p.LactatingUntilUtc;

    /// A birth starts it. A later birth starts the count again. <paramref name="extraDays"/> is what the pregnancy's
    /// Nurture earned, and <paramref name="startLevel"/> the milk already there, from 0 to 100.
    public static void Start(PregnancyState p, DateTime now, double extraDays = 0, double startLevel = 0, string? fatherKey = null)
    {
        if (!p.Enabled || !p.LactationEnabled) return;
        p.LactationFatherKey = fatherKey;
        p.LactationStartUtc = now;
        p.LactatingUntilUtc = now.AddDays(Math.Min(MaxDays, Days + Math.Max(0, extraDays)));
        p.MilkEmptiedUtc = now.AddHours(-HoursToFull * Math.Clamp(startLevel, 0, Full) / Full);
        p.MilkDay = ResetClock.DayKey(now);
        p.LastMilkedDay = "";
        p.Aching = false;
    }

    public static void Clear(PregnancyState p)
    {
        p.LactationFatherKey = null;
        p.LactationStartUtc = default;
        p.LactatingUntilUtc = default;
        p.MilkEmptiedUtc = default;
        p.MilkDay = "";
        p.LastMilkedDay = "";
        p.Aching = false;
    }

    /// Milk from 0 to 100, full eight hours after the last milking. 0 when not lactating.
    public static double Level(PregnancyState p, DateTime now)
        => IsLactating(p, now) ? Math.Clamp((now - p.MilkEmptiedUtc).TotalHours / HoursToFull * Full, 0, Full) : 0;

    public static bool IsFull(PregnancyState p, DateTime now) => Level(p, now) >= Full;

    /// Time that doesn't fill, such as while paused: the clock the milk counts from moves on with it.
    public static void Hold(PregnancyState p, DateTime now, double seconds)
    {
        if (!IsLactating(p, now) || seconds <= 0) return;
        var moved = p.MilkEmptiedUtc.AddSeconds(seconds);
        p.MilkEmptiedUtc = moved > now ? now : moved;
    }

    /// Whether the character is aching now: only while lactating.
    public static bool IsAching(PregnancyState p, DateTime now) => p.Aching && IsLactating(p, now);

    public static double ArousalFactor(PregnancyState p, DateTime now)
        => !IsLactating(p, now) ? 1 : p.Aching ? ArousalAching : ArousalWhile;

    /// A new day: one that ended full, with no milking in it, leaves the character aching. True when it just did.
    public static bool Rollover(PregnancyState p, DateTime now)
    {
        var today = ResetClock.DayKey(now);
        if (p.MilkDay == today) return false;
        p.MilkDay = today;
        if (p.Aching || !IsLactating(p, now)) return false;
        // As it stood when the day turned.
        var reset = ResetClock.NextDaily(now).AddDays(-1);
        if (reset <= p.LactationStartUtc || Level(p, reset) < Full
            || p.LastMilkedDay == ResetClock.DayKey(reset.AddDays(-1))) return false;
        p.Aching = true;
        return true;
    }

    /// Takes the milk. Returns how much there was, or 0 when there wasn't enough or the character isn't lactating.
    /// The first milking of a day keeps lactation going a day longer, up to fourteen days from the birth.
    public static double Milk(PregnancyState p, DateTime now)
    {
        var amount = Level(p, now);
        if (amount < MilkFrom) return 0;
        p.MilkEmptiedUtc = now;
        p.Milkings++;
        p.Aching = false;
        var today = ResetClock.DayKey(now);
        p.MilkDay = today;
        if (p.LastMilkedDay != today)
        {
            p.LastMilkedDay = today;
            var longest = p.LactationStartUtc.AddDays(MaxDays);
            var longer = p.LactatingUntilUtc.AddDays(1);
            p.LactatingUntilUtc = longer > longest ? longest : longer;
        }
        return amount;
    }

    /// 5 Sins for a full milking, its share for less, halves rounded up, and at least 1.
    public static int SinsFor(double amount)
        => Math.Max(1, (int)Math.Round(SinsWhenFull * amount / Full, MidpointRounding.AwayFromZero));
}
