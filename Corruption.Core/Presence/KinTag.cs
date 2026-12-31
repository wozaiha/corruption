using System.Globalization;

namespace Corruption.Core;

/// The family tag: how many children this character has borne and fathered, how many times they've been milked this
/// session, how many children a confirmed pregnancy carries, and whether there's milk to take. Counts only, never names. Its own tag, because the body
/// tag's shape is fixed for older clients.
public readonly record struct KinTag(int Born, int Fathered, int Milkings, int Expecting, int Milk = 0)
{
    public const string Key = "CorruptionKin";
    private const string Version = "K1";

    public const int MaxChildren = 999;
    public const int MaxMilkings = 9999;
    public const int MaxExpecting = 9;

    /// Milk: not lactating, lactating with too little to take, enough to be milked, and full.
    public const int MilkNone = 0;
    public const int MilkLow = 1;
    public const int MilkReady = 2;
    public const int MilkFull = 3;

    public static KinTag Of(int born, int fathered, int milkings, int expecting, int milk = MilkNone)
        => new(Math.Clamp(born, 0, MaxChildren), Math.Clamp(fathered, 0, MaxChildren), Math.Clamp(milkings, 0, MaxMilkings),
            Math.Clamp(expecting, 0, MaxExpecting), Math.Clamp(milk, MilkNone, MilkFull));

    /// Like `K1|3|0|2|0|2`.
    public string Format() => string.Create(CultureInfo.InvariantCulture, $"{Version}|{Born}|{Fathered}|{Milkings}|{Expecting}|{Milk}");

    /// Null for anything that isn't well formed for this version.
    public static KinTag? Parse(string? text)
    {
        if (text?.Split('|') is not [Version, var born, var fathered, var milkings, var expecting, var milk]) return null;
        if (!Number(born, MaxChildren, out var b) || !Number(fathered, MaxChildren, out var f)
            || !Number(milkings, MaxMilkings, out var m) || !Number(expecting, MaxExpecting, out var e)
            || !Number(milk, MilkFull, out var k)) return null;
        return new KinTag(b, f, m, e, k);
    }

    private static bool Number(string s, int max, out int value)
        => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= max;

    /// "3 个孩子的母亲", "2 个孩子的父亲", both, or nothing.
    public static string Describe(int born, int fathered)
    {
        var mother = born > 0 ? $"{born} 个孩子的母亲" : "";
        var father = fathered > 0 ? $"{fathered} 个孩子的父亲" : "";
        return mother.Length > 0 && father.Length > 0 ? $"{mother} · {father}" : mother + father;
    }
}
