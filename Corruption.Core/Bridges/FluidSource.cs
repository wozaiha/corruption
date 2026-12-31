namespace Corruption.Core;

public enum FluidSource { Basic, Slappy, Cummy }

public sealed class SlappyPriority
{
    private DateTime? missingSince;
    public bool Selected { get; private set; }
    public bool Waiting => missingSince.HasValue;

    // False is an explicit opt-out. Only a missing IPC answer gets a grace period.
    public bool Observe(DateTime now, bool? enabled)
    {
        if (enabled == null && Selected)
        {
            missingSince ??= now;
            if (now - missingSince.Value < TimeSpan.FromSeconds(3)) return true;
        }
        missingSince = null;
        return Selected = enabled == true;
    }
}

// Counts in Slappy's own skin snapshot, not volume. A default shot has 34 points across eight strands.
public readonly record struct SkinCoverage(int Blobs, int Strands)
{
    public int Score => Blobs + 4 * Strands;
    public int Tier => Score switch { <= 0 => 0, < 10 => 1, < 25 => 2, < 50 => 3, < 100 => 4, _ => 5 };
    public string Label => Tier switch
    {
        0 => "干净", 1 => "零星沾染", 2 => "轻度沾染", 3 => "体液覆盖", 4 => "大量覆盖", _ => "浑身湿透",
    };
}
