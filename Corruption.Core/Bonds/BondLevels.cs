namespace Corruption.Core;

/// A bond grows with verified scene time together. Each level adds a quirk, which only applies with the bonded partner.
public static class BondLevels
{
    public const int Max = 5;

    /// Seconds together each level starts at: when formed, then 1, 3, 6 and 12 hours.
    public static readonly IReadOnlyList<double> Thresholds = [0, 3600, 3 * 3600, 6 * 3600, 12 * 3600];

    public const int InTuneLevel = 2;
    public const int TogetherLevel = 3;
    public const int FertileLevel = 4;
    public const int DevotedLevel = 5;

    public static int LevelOf(double seconds)
    {
        var level = 1;
        while (level < Max && seconds >= Thresholds[level]) level++;
        return level;
    }

    /// Time until the next level, or null at the top.
    public static TimeSpan? UntilNext(double seconds)
    {
        var level = LevelOf(seconds);
        return level >= Max ? null : TimeSpan.FromSeconds(Thresholds[level] - seconds);
    }

    public static string QuirkOf(int level) => level switch
    {
        1 => "缔结：共同场景经验 ×1.25",
        2 => "默契：共同场景兴奋度增长加快 10%",
        3 => "同心：双方在 30 秒内先后高潮可获得额外经验与罪币",
        4 => "孕育：共同受孕概率 ×1.5",
        5 => "挚爱：共同场景经验 ×1.35，不应期减半",
        _ => "",
    };
}
