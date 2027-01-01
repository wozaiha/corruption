using System.Globalization;

namespace Corruption.Core;

// G1 carries only the current percentage of a standard full-term belly.
// B1 is read-only compatibility for earlier Chinese clients.
public readonly record struct BellyTag(float Progress, BellyTuning Tuning, int? Percent = null)
{
    public const string Key = "CorruptionBelly";
    public const string LegacyKey = "Corruption.Belly";

    private static float ProgressOf(PregnancyState state, DateTime now)
        => (float)(PregnancyBook.DaysPregnant(state, now) / PregnancyBook.DaysLong);

    private static float Amount(float progress, bool twins)
        => Math.Min(1f, BellyCurve.AmountAt(progress) * (twins ? 1.25f : 1f));

    public static float GrowthProgress(float progress, bool twins)
        => twins ? BellyCurve.ProgressAt(Amount(progress, true)) : progress;

    public static float GrowthProgress(PregnancyState state, DateTime now)
        => GrowthProgress(ProgressOf(state, now), PregnancyBook.ExpectsTwins(state));

    public static BellyTag? From(PregnancyState state, DateTime now, BellyTuning tuning)
    {
        if (!PregnancyBook.IsConfirmed(state) || (state.DueUtc <= now && !Labour.IsOn(state))) return null;
        // Quantize the amount directly. Inverting and reapplying the curve loses half-percent ties.
        var amount = Amount(ProgressOf(state, now), PregnancyBook.ExpectsTwins(state)) * tuning.Clamped().Size;
        return amount > .005f ? FromPercent((int)MathF.Round(amount * 100)) : null;
    }

    private static BellyTag FromPercent(int percent)
    {
        var amount = percent / 100f;
        return new(BellyCurve.ProgressAt(amount), new(Math.Clamp(amount, 1, 1.5f), 0, 0), percent);
    }

    public string? Format() => Percent is { } value ? FormattableString.Invariant($"G1|{value}") : null;

    public static BellyTag? Parse(string? text)
        => text is { Length: >= 4 and <= 6 } && text.StartsWith("G1|", StringComparison.Ordinal)
           && int.TryParse(text.AsSpan(3), NumberStyles.None, CultureInfo.InvariantCulture, out var percent)
           && percent is >= 1 and <= 300 ? FromPercent(percent) : null;

    public static BellyTag? ParseLegacy(string? text)
    {
        if (text is not { Length: <= 24 }) return null;
        var p = text.Split('|');
        static bool Read(string s, out int value) => int.TryParse(s, NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out value);
        if (p.Length != 5 || p[0] != "B1" || !Read(p[1], out var progress) || progress is < 1 or > 1000
            || !Read(p[2], out var size) || size is < 1 or > 150
            || !Read(p[3], out var pitch) || pitch is < -45 or > 45
            || !Read(p[4], out var yaw) || yaw is < -45 or > 45) return null;
        return new(progress / 1000f, new(size / 100f, pitch, yaw));
    }
}
