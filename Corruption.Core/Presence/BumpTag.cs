using System.Globalization;

namespace Corruption.Core;

/// The bump tag, there while a pregnancy is confirmed: how many times the baby kicked and the belly was rubbed this
/// session, and whether the carrier is in labour. People close by count their own from the numbers going up.
public readonly record struct BumpTag(int Kicks, int Rubs, bool Labour)
{
    public const string Key = "CorruptionBump";
    private const string Version = "U1";

    public const int MaxCount = 9999;

    public static BumpTag Of(int kicks, int rubs, bool labour) => new(Math.Clamp(kicks, 0, MaxCount), Math.Clamp(rubs, 0, MaxCount), labour);

    /// Like `U1|3|1|0`.
    public string Format() => string.Create(CultureInfo.InvariantCulture, $"{Version}|{Kicks}|{Rubs}|{(Labour ? 1 : 0)}");

    /// Null for anything that isn't well formed for this version.
    public static BumpTag? Parse(string? text)
    {
        if (text?.Split('|') is not [Version, var kicks, var rubs, var labour]) return null;
        if (!Number(kicks, out var k) || !Number(rubs, out var r) || labour is not ("0" or "1")) return null;
        return new BumpTag(k, r, labour == "1");
    }

    private static bool Number(string s, out int value)
        => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= MaxCount;
}

/// The rub tag: this player has just asked to rub someone's belly. It names them only by the hash of their name, with a
/// count that goes up with each ask, and it's gone again half a minute later.
public readonly record struct RubTag(string Target, int Count)
{
    public const string Key = "CorruptionRub";
    private const string Version = "R1";

    public const int MaxCount = 9999;
    public const double Seconds = 30;

    /// Like `R1|0a1b2c3d|4`.
    public string Format() => string.Create(CultureInfo.InvariantCulture, $"{Version}|{Target}|{Count}");

    /// Null for anything that isn't well formed for this version.
    public static RubTag? Parse(string? text)
    {
        if (text?.Split('|') is not [Version, var target, var count]) return null;
        if (!BondHashes.IsHash(target)) return null;
        if (!int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n is < 1 or > MaxCount) return null;
        return new RubTag(target, n);
    }
}

/// A number each player in view carries, remembered from one look to the next. A change only counts for someone who
/// was already in view, so a number that was there when they walked in is never taken for news.
public sealed class SeenCounts
{
    private Dictionary<string, int> last = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, int> next = new(StringComparer.OrdinalIgnoreCase);

    /// Notes a player's number for this look. True when they were in view last time with a different one.
    public bool Changed(string key, int count)
    {
        next[key] = count;
        return last.TryGetValue(key, out var before) && before != count;
    }

    /// What the player's number was at the last look, or null when they weren't in view.
    public int? Before(string key) => last.TryGetValue(key, out var before) ? before : null;

    /// The look is over: players not noted in it are forgotten.
    public void End()
    {
        (last, next) = (next, last);
        next.Clear();
    }
}
