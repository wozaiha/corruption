namespace Corruption.Core;

/// Slappy queues a press and offers no cancellation or completion event.
/// Remember an accepted press through the expected climax and short signal interruptions.
public sealed class SlappyWarmup
{
    public const double SoloSeconds = 9;
    private DateTime? submittedUntil;

    // Heart.Press(0) starts the sequence. Never substitute an immediate release during prediction.
    public static int Button(bool warmup, bool plain, bool linked, int state) =>
        warmup || (!plain && linked && (state & 1) != 0) ? 0 : 1;

    public bool Submitted(DateTime now) => submittedUntil is { } until && now <= until;

    public bool Consume(DateTime now)
    {
        var sent = Submitted(now);
        submittedUntil = null;
        return sent;
    }

    public bool TryStart(DateTime now, double? remaining, bool solo, Func<bool> press)
    {
        if (Submitted(now) || remaining is not > 0 || remaining > (solo ? SoloSeconds : FinishPlan.RepeatSeconds))
            return false;
        if (!press()) return false;
        submittedUntil = now.AddSeconds(remaining.Value + 15);
        return true;
    }
}
