using System.Globalization;

namespace Corruption.Core;

/// The milking tag: this player has just asked to milk someone. It names them only by the hash of their name, with a
/// count that goes up with each ask, and it's gone again half a minute later. Whether anything comes of it is up to
/// the one named.
public readonly record struct MilkTag(string Target, int Count)
{
    public const string Key = "CorruptionMilk";
    private const string Version = "M1";

    public const int MaxCount = 9999;

    /// How long an ask stays up.
    public const double Seconds = 30;

    /// Like `M1|0a1b2c3d|4`.
    public string Format() => string.Create(CultureInfo.InvariantCulture, $"{Version}|{Target}|{Count}");

    /// Null for anything that isn't well formed for this version.
    public static MilkTag? Parse(string? text)
    {
        if (text?.Split('|') is not [Version, var target, var count]) return null;
        if (!BondHashes.IsHash(target)) return null;
        if (!int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n is < 1 or > MaxCount) return null;
        return new MilkTag(target, n);
    }
}
