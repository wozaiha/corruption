namespace Corruption.Core;

/// What holding back builds: time spent near the top of the arousal bar without climaxing, paid out on the next climax.
/// Kept in seconds held, so whole seconds add up exactly. Lives for the session only.
public sealed class EdgeCharge
{
    private double held;
    private double idle;

    /// 0 for none, 1 for full.
    public double Fraction { get; private set; }

    /// Past the grace and losing charge.
    public bool IsDraining { get; private set; }

    /// Another held second or so.
    public void Build(double seconds, Balance balance)
    {
        idle = 0;
        IsDraining = false;
        Set(held + seconds, balance);
    }

    /// Time not held: nothing happens for the grace, then it drains.
    public void Idle(double seconds, Balance balance)
    {
        if (held <= 0) return;
        var before = idle;
        idle += seconds;
        var draining = idle - Math.Max(before, balance.EdgeGraceSeconds);
        if (draining <= 0) return;
        IsDraining = true;
        Set(held - draining * balance.EdgeDrainFactor, balance);
    }

    /// The charge a climax takes, leaving none.
    public double Release()
    {
        var fraction = Fraction;
        Clear();
        return fraction;
    }

    public void Clear()
    {
        held = 0;
        idle = 0;
        Fraction = 0;
        IsDraining = false;
    }

    /// For the Debug page.
    public void Force(double fraction, Balance balance)
    {
        idle = 0;
        IsDraining = false;
        Set(fraction * balance.EdgeFullSeconds, balance);
    }

    private void Set(double seconds, Balance balance)
    {
        held = Math.Clamp(seconds, 0, balance.EdgeFullSeconds);
        Fraction = balance.EdgeFullSeconds <= 0 ? 0 : held / balance.EdgeFullSeconds;
        if (held <= 0) IsDraining = false;
    }

    /// Like "×1.4".
    public static string Multiplier(double fraction)
        => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"×{1 + fraction:0.0#}");
}
