namespace Corruption.Core;

/// Belly rubs and the pregnancy interaction tags.
public sealed partial class SceneEngine
{
    /// Maximum distance for a belly rub.
    public const double BellyReachYalms = 5;

    /// How long between asks to rub someone's belly, and how long after one a rise in their rubs counts as this
    /// character's doing.
    public const double RubAskSeconds = 5;
    private const double RubAskCreditSeconds = 15;

    private int sessionKicks;
    private int sessionRubs;
    private BumpTag? lastBump;
    private RubTag? lastRub;
    private bool refreshBump, refreshRub;
    private int rubAsks;
    private string? rubAskTarget;
    private bool rubAskCredited;
    private DateTime lastRubAsk = DateTime.MinValue;
    private readonly Dictionary<string, (BumpTag Tag, double Distance)> bumps = new(StringComparer.OrdinalIgnoreCase);
    private readonly SeenCounts rubAsksSeen = new();
    private readonly SeenCounts kicksSeen = new();
    private readonly SeenCounts rubsSeen = new();

    public BumpTag? BumpOf(PeerRecord player) => bumps.TryGetValue(player.Key, out var bump) ? bump.Tag : null;

    private string? HaveCheckUp(DateTime now)
    {
        var p = save.Pregnancy;
        if (!PregnancyBook.IsConfirmed(p)) return PregnancyBook.NeedsConfirmed;
        if (save.Paused) return "当前已暂停。";
        if (!p.CheckUps.Add(PregnancyBook.StageOf(p, now).ToString())) return "本阶段已完成产检。";

        Nurture.Add(p, Nurture.CheckUp);
        var learned = new List<string>();
        if (p.Expecting is { } children)
            foreach (var child in children)
                if (child.Known < child.Traits.Count) learned.Add(child.Traits[child.Known++]);
        host.Notify(learned.Count switch
        {
            0 => "产检顺利，一切正常。",
            1 => $"产检顺利，孩子表现出「{learned[0]}」的特征。",
            _ => $"产检顺利，双胞胎分别表现出「{learned[0]}」和「{learned[1]}」的特征。",
        });
        return null;
    }

    private void TryKick(DateTime now)
    {
        var p = save.Pregnancy;
        if (save.Hidden || p.DueUtc <= now || PregnancyBook.DaysPregnant(p, now) < PregnancyBook.KickDay) return;
        if (p.KicksToday >= balance.KicksADay) return;
        if (p.LastKickUtc != default && (now - p.LastKickUtc).TotalSeconds < balance.KickGapSeconds) return;
        if (balance.KickChance <= 0 || random.NextDouble() >= balance.KickChance) return;
        Kick(now);
    }

    private void Kick(DateTime now)
    {
        var p = save.Pregnancy;
        Nurture.Rollover(p, now);
        p.Kicks++;
        p.KicksTotal++;
        p.KicksToday++;
        p.LastKickUtc = now;
        sessionKicks++;
        Nurture.Add(p, Nurture.Kick);
        host.Notify(PregnancyBook.ExpectsTwins(p) ? "双胞胎中有一个踢了一下。" : "宝宝踢了一下。");
        dirty = true;
    }

#if DEBUG
    public void DebugKick(DateTime now)
    {
        if (PregnancyBook.IsConfirmed(save.Pregnancy)) Kick(now);
    }
#endif

    private void SettleMorning(DateTime now)
    {
        var p = save.Pregnancy;
        if (!Nurture.IsQueasy(p, now)) return;
        p.SettledDay = ResetClock.DayKey(now);
        Nurture.Add(p, Nurture.Settled);
        host.Notify("孕吐已缓解，今日兴奋度增长加快。");
        dirty = true;
    }

    /// The glow in the second trimester while watched or in a group scene, and closeness in the third with the father
    /// or a bonded partner.
    private double TrimesterFactor(DateTime now, PeerRecord? partner)
    {
        var p = save.Pregnancy;
        if (!PregnancyBook.IsConfirmed(p)) return 1;
        return PregnancyBook.StageOf(p, now) switch
        {
            PregnancyStage.Second when watchers > 0 || IsGroupScene => PregnancyBook.GlowTickXp,
            PregnancyStage.Third when partner is not null && IsCloseTo(partner.Key) => PregnancyBook.ClosenessTickXp,
            _ => 1,
        };
    }

    public string? RubOwnBelly(DateTime now)
    {
        if (IsExcluded) return SceneCheck.Describe(SceneFailure.Lalafell) + ".";
        var p = save.Pregnancy;
        if (!PregnancyBook.IsConfirmed(p)) return PregnancyBook.NeedsConfirmed;
        if (save.Paused) return "当前已暂停。";
        var today = ResetClock.DayKey(now);
        if (p.SelfRubDay == today) return "今天已抚摸过自己的孕腹。";
        p.SelfRubDay = today;
        Nurture.Add(p, Nurture.SelfRub);
        host.Notify("你抚摸了自己的孕腹。");
        host.SaveProgress();
        return null;
    }

    public bool CanRub(PeerRecord player) => RubRefusal(player) is null;

    private string? RubRefusal(PeerRecord player)
    {
        if (save.Setup is null) return "请先完成初始设置。";
        if (IsExcluded) return SceneCheck.Describe(SceneFailure.Lalafell) + ".";
        if (save.Paused) return "当前已暂停。";
        if (save.Hidden) return "当前已隐藏。";
        if (!bumps.TryGetValue(player.Key, out var bump)) return $"{player.Name} 尚未确认怀孕。";
        return bump.Distance > BellyReachYalms ? $"{player.Name} 距离太远。" : null;
    }

    public string? RubOther(DateTime now, PeerRecord player)
    {
        if (RubRefusal(player) is { } refusal) return refusal;
        if ((now - lastRubAsk).TotalSeconds < RubAskSeconds) return "请稍后再试。";
        rubAsks = rubAsks % RubTag.MaxCount + 1;
        rubAskTarget = player.Key;
        rubAskCredited = false;
        lastRubAsk = now;
        return null;
    }

    /// Someone nearby asked to rub this character's belly. It happens when they're allowed and close. Each player
    /// counts once a day, and three rubs a day in all.
    private void BeRubbedBy(DateTime now, VisiblePlayer player)
    {
        var p = save.Pregnancy;
        if (save.Setup is null || !PregnancyBook.IsConfirmed(p) || save.Paused || save.Hidden || IsExcluded) return;
        if (player.Distance > BellyReachYalms) return;
        var key = player.Player.Key;
        var allowed = p.RubbedBy switch
        {
            MilkConsent.FatherOnly => IsFather(key),
            MilkConsent.FatherAndBonds => IsCloseTo(key),
            MilkConsent.Anyone => true,
            MilkConsent.Partners => IsCloseTo(key)
                || (verified && !solo && string.Equals(Status.Partner?.Key, key, StringComparison.OrdinalIgnoreCase)),
            _ => false,
        };
        if (!allowed) return;
        Nurture.Rollover(p, now);
        if (p.RubsToday >= Nurture.RubsADay || !p.RubbedByToday.Add(key)) return;
        p.RubsToday++;
        p.RubsReceived++;
        sessionRubs++;
        Nurture.Add(p, Nurture.Rub);
        host.Notify($"{player.Player.Name} 抚摸了你的孕腹。");
        host.SaveProgress();
    }

    public void SetRubbedBy(MilkConsent who)
    {
        if (save.Pregnancy.RubbedBy == who) return;
        save.Pregnancy.RubbedBy = who;
        host.SaveProgress();
    }

    private void PublishCare(DateTime now)
    {
        if (save.Hidden || save.Paused || IsExcluded || save.Setup is null) rubAskTarget = null;
        BumpTag? bump = PregnancyBook.IsConfirmed(save.Pregnancy) && !save.Hidden && save.Setup is not null && !IsExcluded
            ? BumpTag.Of(sessionKicks, sessionRubs, false) : null;
        if ((refreshBump || lastBump != bump) && host.PublishBumpTag(bump?.Format()))
        {
            lastBump = bump;
            refreshBump = false;
        }
        RubTag? rub = rubAskTarget is not null && (now - lastRubAsk).TotalSeconds < RubTag.Seconds
            ? new RubTag(BondHashes.Of(rubAskTarget), rubAsks) : null;
        if ((refreshRub || lastRub != rub) && host.PublishRubTag(rub?.Format()))
        {
            lastRub = rub;
            refreshRub = false;
        }
    }

    private void ReadCare(DateTime now, IReadOnlyList<VisiblePlayer> visible)
    {
        bumps.Clear();
        var mine = selfKey is null ? null : BondHashes.Of(selfKey);
        foreach (var player in visible)
        {
            var key = player.Player.Key;
            if (rubAsksSeen.Changed(key, player.Rub?.Count ?? 0) && player.Rub is { } ask && ask.Target == mine)
                BeRubbedBy(now, player);
            if (player.Bump is not { } bump) continue;
            bumps[key] = (bump, player.Distance);
            var previousKicks = kicksSeen.Before(key);
            kicksSeen.Changed(key, bump.Kicks);
            if (previousKicks is { } kicks && bump.Kicks > kicks && player.Distance <= BellyReachYalms
                && !save.Paused && save.Setup is not null)
            {
                save.Pregnancy.KicksFelt++;
                host.Notify($"你感受到了 {player.Player.Name} 的胎动。");
                dirty = true;
            }
            var before = rubsSeen.Before(key);
            rubsSeen.Changed(key, bump.Rubs);
            if (before is { } rubs && bump.Rubs > rubs && !rubAskCredited && !save.Paused && !save.Hidden
                && string.Equals(rubAskTarget, key, StringComparison.OrdinalIgnoreCase)
                && (now - lastRubAsk).TotalSeconds <= RubAskCreditSeconds)
            {
                rubAskCredited = true;
                save.Pregnancy.RubsGiven++;
                host.Notify($"你抚摸了 {player.Player.Name} 的孕腹。");
                dirty = true;
            }
        }
        rubAsksSeen.End();
        kicksSeen.End();
        rubsSeen.End();
    }
}
