using System.Globalization;

namespace Corruption.Core;

// Separate from P1 so older clients keep reading body tags. Quantize progress
// to tenths of a percent to avoid publishing a changing timer every second.
public readonly record struct BellyTag(int Permille, int Size, int Pitch, int Yaw)
{
    public const string Key = "Corruption.Belly";
    public float Progress => Permille / 1000f;
    public BellyTuning Tuning => new(Size / 100f, Pitch, Yaw);

    public static BellyTag? From(PregnancyState state, DateTime now, BellyTuning tuning)
    {
        if (!state.Enabled || !PregnancyBook.IsConfirmed(state) || state.DueUtc <= now) return null;
        var (size, pitch, yaw) = tuning.Clamped();
        int percent = (int)Math.Round(size * 100);
        if (percent == 0) return null;
        int progress = (int)Math.Round(1000 * PregnancyBook.DaysPregnant(state, now) / PregnancyBook.DaysLong);
        return new(Math.Max(1, progress), percent, (int)Math.Round(pitch), (int)Math.Round(yaw));
    }

    public string Format() => FormattableString.Invariant($"B1|{Permille}|{Size}|{Pitch}|{Yaw}");

    public static BellyTag? Parse(string? text)
    {
        if (text is not { Length: <= 24 }) return null;
        var p = text.Split('|');
        static bool Read(string s, out int value) => int.TryParse(s, NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out value);
        if (p.Length != 5 || p[0] != "B1" || !Read(p[1], out var progress) || progress is < 1 or > 1000
            || !Read(p[2], out var size) || size is < 1 or > 150
            || !Read(p[3], out var pitch) || pitch is < -45 or > 45
            || !Read(p[4], out var yaw) || yaw is < -45 or > 45) return null;
        return new(progress, size, pitch, yaw);
    }
}
