namespace Corruption.Core;

public sealed partial class SceneEngine
{
    /// On stage this session: people watching can earn as the audience. Never saved.
    public bool OnStage { get; private set; }

    private bool stagePublished;
    private readonly HashSet<string> onStage = new(StringComparer.OrdinalIgnoreCase);
    private double audienceTick;

    /// Who the local character is watching from the audience, null when they aren't.
    public AudienceStatus? Audience { get; private set; }

    /// `/corr stage` and the HUD button. Says what happened.
    public string ToggleStage()
    {
        if (OnStage)
        {
            OnStage = false;
            return "已离开舞台。";
        }
        if (IsExcluded) return SceneCheck.Describe(SceneFailure.Lalafell) + ".";
        if (save.Setup is null) return "请先完成个人资料设置。";
        if (save.Paused) return "你已暂停，请先输入 /corr resume 恢复。";
        if (save.Hidden) return "隐藏状态下无法登台。";
        OnStage = true;
        return "已登台。使用 Corruption 的玩家观看你的动作可获得收益。再次输入 /corr stage 离开。";
    }

    private void PublishStage()
    {
        if (OnStage && (save.Paused || save.Hidden || save.Setup is null)) OnStage = false;
        if (OnStage == stagePublished) return;
        if (host.PublishStageTag(OnStage ? StageTag.Value : null)) stagePublished = OnStage;
    }

    /// Once a second. In the audience means watching a performer with no scene of one's own.
    private void UpdateAudience(DateTime now, in SceneSample sample, bool holding)
    {
        var key = sample.Performer?.Key;
        var performing = key is not null && !holding && !verified && save.Setup is not null && !save.Paused && !save.Hidden
            && sample.Visible.Any(v => string.Equals(v.Player.Key, key, StringComparison.OrdinalIgnoreCase) && AudienceCheck.IsPerforming(v.OnStage, v.Tag));
        if (!performing)
        {
            Audience = null;
            audienceTick = 0;
            return;
        }
        var left = AudienceBook.SecondsLeft(save, now, balance);
        Audience = new AudienceStatus(sample.Performer!, left);
        if (left <= 0)
        {
            audienceTick = 0;
            return;
        }
        AudienceBook.Spend(save, now);
        Audience = new AudienceStatus(sample.Performer!, Math.Max(0, left - 1));
        if (save.Performers.Count < AudienceBook.MaxPerformers) save.Performers.Add(BondHashes.Of(key!));
        dirty = true;
        if (++audienceTick < balance.TickSeconds) return;
        audienceTick = 0;

        // A quarter of a plain tick: the character's own tier and the difficulty, and nothing about who's around.
        var tier = Progression.TierOf(save.Level);
        GiveXp(balance.TickXp * (1 + balance.XpPerOwnTier * (int)tier) * balance.AudienceTickShare);
        if (save.Arousal < balance.AudienceArousalCap)
        {
            var gain = Arousal.Gain(tier, 0, Arousal.InRefractory(save, now), balance) * (save.Setup?.ArousalGain ?? 1) * balance.AudienceArousalShare;
            save.Arousal = Math.Min(balance.AudienceArousalCap, save.Arousal + gain);
        }
        save.ArousalAnchorUtc = now;
    }
}
