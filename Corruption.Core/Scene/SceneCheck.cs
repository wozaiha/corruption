namespace Corruption.Core;

/// Why a scene isn't earning right now. None means it is.
public enum SceneFailure
{
    None, NeedsSetup, Paused, Hidden, NoKnownAct, NoPartner, PartnerTooFar, NoPartnerDeclaration, PartnerEmoteMismatch, ExcludedAct,
    SoloBudgetSpent, Lalafell, Reconnecting,
}

/// What the check needs, all as plain values. Declared and Observed belong to the nearest loaded partner.
public readonly record struct SceneInput(
    bool Paused,
    bool HasKnownAct,
    bool PartnerLoaded,
    double Distance,
    PoseKey? Declared,
    PoseKey? Observed,
    bool NeedsSetup = false,
    bool Hidden = false,
    bool Excluded = false,
    bool SoloAct = false,
    bool SoloBudgetLeft = true,
    bool SlappyDps = false,
    bool PartnerAnimLocked = false);

/// The whole per-client rule. It never compares the partners' acts: each only needs one known on their own plugin.
public static class SceneCheck
{
    /// When true, sit and doze variants must match too. If in-game testing shows other players' variants read
    /// unreliably, set this false to compare the emote alone.
    public const bool CompareVariant = true;

    public static SceneFailure Evaluate(in SceneInput input, double rangeYalms) => Check(input, rangeYalms).Failure;

    /// The scene's outcome: why it isn't earning, or None; and whether it earns as a solo scene. A duo scene always
    /// wins. Only when a partner condition fails does a solo act earn alone, and only with solo time left today.
    public static (SceneFailure Failure, bool Solo) Check(in SceneInput input, double rangeYalms)
    {
        var duo = Duo(input, rangeYalms);
        if (duo is not (SceneFailure.NoPartner or SceneFailure.PartnerTooFar or SceneFailure.NoPartnerDeclaration
            or SceneFailure.PartnerEmoteMismatch) || !input.SoloAct) return (duo, false);
        return input.SoloBudgetLeft ? (SceneFailure.None, true) : (SceneFailure.SoloBudgetSpent, false);
    }

    private static SceneFailure Duo(in SceneInput input, double rangeYalms)
    {
        if (input.NeedsSetup) return SceneFailure.NeedsSetup;
        if (input.Paused) return SceneFailure.Paused;
        if (input.Hidden) return SceneFailure.Hidden;
        if (!input.HasKnownAct) return input.Excluded ? SceneFailure.ExcludedAct : SceneFailure.NoKnownAct;
        if (!input.PartnerLoaded) return SceneFailure.NoPartner;
        if (input.Distance > rangeYalms) return SceneFailure.PartnerTooFar;
        if (input.SlappyDps) return SceneFailure.None;
        if (input.Declared is not { } declared) return SceneFailure.NoPartnerDeclaration;
        // Forced timelines can hide the partner's loop. Still require their own declaration.
        if (input.PartnerAnimLocked && input.Observed is null) return SceneFailure.None;
        if (input.Observed is not { } observed || !SamePose(declared, observed)) return SceneFailure.PartnerEmoteMismatch;
        return SceneFailure.None;
    }

    private static bool SamePose(PoseKey declared, PoseKey observed)
#pragma warning disable CS0162 // The other branch is the documented fallback for CompareVariant.
        => CompareVariant ? declared == observed : declared.EmoteMode == observed.EmoteMode;
#pragma warning restore CS0162

    public static string Describe(SceneFailure failure) => failure switch
    {
        SceneFailure.Reconnecting => "连接中断，正在重试，收益已暂停",
        SceneFailure.None => "收益中",
        SceneFailure.NeedsSetup => "请在 /corr 中完成资料设置",
        SceneFailure.Paused => "已暂停",
        SceneFailure.Hidden => "你已隐藏，场景无法获得收益",
        SceneFailure.NoKnownAct => "未播放可识别的动作",
        SceneFailure.NoPartner => "附近没有 Corruption 玩家",
        SceneFailure.PartnerTooFar => "伴侣距离过远",
        SceneFailure.NoPartnerDeclaration => "伴侣未播放动作",
        SceneFailure.PartnerEmoteMismatch => "伴侣实际动作与声明不符",
        SceneFailure.ExcludedAct => "此动画已排除，不计入收益",
        SceneFailure.SoloBudgetSpent => "今日单人时长已用完",
        SceneFailure.Lalafell => "拉拉菲尔族无法使用 Corruption",
        _ => failure.ToString(),
    };
}
