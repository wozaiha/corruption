namespace Corruption.Core;

/// Only transient reads may suspend a reward window. Never substitute a cached link or tag.
public enum SignalLoss { None, EmptyPairs, SlappyError, PartnerTag }

public sealed partial class SceneEngine
{
    public static readonly TimeSpan RetryWindow = TimeSpan.FromSeconds(3);
    private readonly record struct RewardSource(string? Partner, bool Dps, string? Act, PoseKey? Pose, PoseKey? Declaration);
    private RewardSource? source;
    private DateTime? interrupted;
    public string? TrackedPartner => source?.Partner;
    public bool TrackingDps => source?.Dps == true;
    public SignalLoss Retrying { get; private set; }
    public int RetrySamples { get; private set; }
    public string LastRetry { get; private set; } = "无";
    public double RetrySecondsLeft(DateTime now) => interrupted is { } since
        ? Math.Max(0, (RetryWindow - (now - since)).TotalSeconds) : 0;

    private bool HoldWindow(DateTime now, in SceneSample sample, VisiblePlayer? nearest, SceneFailure failure, bool isSolo)
    {
        var loss = sample.Loss;
        var current = new RewardSource(isSolo ? null : nearest?.Player.Key, CountingSlappyDps,
            sample.OwnAct?.Key, sample.OwnPose, CountingSlappyDps || isSolo ? null : nearest?.Tag.Pose);
        var passed = failure == SceneFailure.None;
        // A real replacement duo takes priority. A missing tag must not silently charge the solo budget.
        if (source is { } old && loss != SignalLoss.None && sample.Slappy is null
            && (!passed || (isSolo && old.Partner != null))
            && !save.Paused && !save.Hidden && save.Setup != null && sample.Excluded is null
            && old.Act == current.Act && old.Pose == current.Pose
            && (loss == SignalLoss.PartnerTag ? old.Partner != null : old.Dps))
        {
            interrupted ??= now;
            if (now - interrupted.Value < RetryWindow)
            {
                Retrying = loss;
                RetrySamples++;
                LastRewardXp = 0;
                return true;
            }
            EndRetry("已超时，重新验证");
            ResetTick();
            return false;
        }

        if (interrupted is { } since)
        {
            if (passed && current == source && now - since <= RetryWindow)
            {
                ticker.Skip(now - since);
                EndRetry("已恢复原计时");
            }
            else
            {
                EndRetry(now - since > RetryWindow ? "已超时，重新验证" : "条件变化，重新验证");
                ResetTick();
            }
        }
        source = passed ? current : null;
        return false;
    }

    private void EndRetry(string outcome)
    {
        if (interrupted is not { } since) return;
        LastRetry = $"{since.ToLocalTime():HH:mm:ss}　{RetrySamples} 次断读　{outcome}";
        interrupted = null;
        Retrying = SignalLoss.None;
        RetrySamples = 0;
    }
}
