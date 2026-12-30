namespace Corruption.Core;

/// A continuous act must complete one full tick before it earns per second.
/// The original cadence still governs goals, bonds and other scene bookkeeping.
public sealed class SceneTicker
{
    private DateTime? windowStart;
    private DateTime? lastReward;
    private string? partner;
    private string? act;

    public double RewardSeconds { get; private set; }
    public bool Started { get; private set; }
    public bool Qualified => lastReward.HasValue;

    public DateTime? NextReward(double tickSeconds)
        => lastReward?.AddSeconds(1) ?? windowStart?.AddSeconds(tickSeconds);

    // Move both clocks together so neither XP nor full-tick rewards include the missed interval.
    internal void Skip(TimeSpan gap)
    {
        windowStart += gap;
        lastReward += gap;
    }

    public void Reset()
    {
        windowStart = lastReward = null;
        partner = act = null;
        RewardSeconds = 0;
        Started = false;
    }

    /// True only when this sample completes a full tick. RewardSeconds is zero, one or the initial full tick.
    public bool Sample(DateTime now, bool passed, string? partnerKey, string? actKey, double tickSeconds)
    {
        RewardSeconds = 0;
        Started = false;
        if (!passed)
        {
            Reset();
            return false;
        }
        if (windowStart is null || partnerKey != partner || actKey != act)
        {
            Started = true;
            windowStart = now;
            lastReward = null;
            partner = partnerKey;
            act = actKey;
            return false;
        }
        var fullTick = (now - windowStart.Value).TotalSeconds >= tickSeconds;
        if (fullTick) windowStart = now;
        if (lastReward is { } last)
        {
            if ((now - last).TotalSeconds >= 1) RewardSeconds = 1;
        }
        else if (fullTick) RewardSeconds = tickSeconds;
        if (RewardSeconds > 0) lastReward = now;
        return fullTick;
    }
}
