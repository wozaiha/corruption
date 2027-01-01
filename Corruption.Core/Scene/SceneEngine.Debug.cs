#if DEBUG
namespace Corruption.Core;

public sealed partial class SceneEngine
{
    public static CharacterSave DebugCopy(CharacterSave original)
        => JsonStore.Deserialize<CharacterSave>(JsonStore.Serialize(original)) ?? throw new InvalidOperationException();

    public int? DebugWatchers, DebugLayers, DebugDripping;
    public MoonPhase? DebugMoon { get; set; }
    public string DebugRoll { get; private set; } = "尚无受孕判定";
    private string debugFactors = "";
    public string DebugRate { get; private set; } = "尚未结算";
    public string DebugXp { get; private set; } = "尚未结算";
    public Queue<string> DebugTimeline { get; } = new();
    private string debugRetry = "无";

    private void DebugEvent(DateTime now, string text)
    {
        if (DebugTimeline.Count >= 180) DebugTimeline.Dequeue();
        DebugTimeline.Enqueue($"{now.ToLocalTime():HH:mm:ss}  {text}");
    }

    private void DebugTransition(DateTime now, SceneFailure failure, ActEntry? act, PeerRecord? peer)
    {
        if (LastRetry != debugRetry) DebugEvent(now, debugRetry = LastRetry);
        if (Retrying != SignalLoss.None) DebugEvent(now, $"重试 #{RetrySamples} · {Retrying}");
        if (failure == SceneFailure.None)
        {
            if (!verified || Status.Act?.Key != act?.Key || Status.Partner?.Key != peer?.Key ||
                sceneStarted == null)
                DebugEvent(now, $"{(sceneStarted == null ? "开始" : "恢复或切换")} · {peer?.Key ?? "单人"} · {(CountingSlappyDps ? "DPS" : act?.DisplayName)}");
        }
        else if (Status.Failure != failure) DebugEvent(now, $"中断 · {SceneCheck.Describe(failure)}");
    }

    private void DebugReward(DateTime now, double xp, bool full)
    {
        var f = lastFactors;
        var profile = save.Setup?.XpMultiplier ?? 1;
        var total = xp * profile;
        DebugXp = $"{now.ToLocalTime():HH:mm:ss}  基础 {balance.TickXp} × {ticker.RewardSeconds}/{balance.TickSeconds} 秒\n" +
            $"阶段 {f.Level} · 搭档 {f.Partner} · 多人 {f.Group} · 旁观 {f.Watchers} · 连续 {f.Streak} · 疲劳 {f.Fatigue:0.####}\n" +
            $"羁绊 {f.Bonded} · 体液 {f.Marked:0.####} · 星级 {f.Prestige} · 物品 {f.Items} · 怀孕 {f.Pregnancy} · 孕期加成 {f.Trimester}\n" +
            $"称号 {f.Title} · 性格 {f.Persona} · 单人 {f.Solo} · 放纵 {f.Indulgence} · DPS {f.SlappyDps}\n" +
            $"({balance.TickXp * ticker.RewardSeconds / (double)balance.TickSeconds:0.###} × {f.Total:0.#####} + 首次奖励 {xp - LastRewardXp:0.###}) × 资料 {profile} = {total:0.####} XP" +
            (save.Level >= balance.LevelCap ? "（满级不入账）" : "");
        DebugEvent(now, $"{(full ? "完整周期" : "每秒结算")} · {total:0.####} XP{(save.Level >= balance.LevelCap ? "（满级）" : "")}");
    }

    public string DebugChance(DateTime now)
    {
        var peer = Status.Partner ?? new PeerRecord { Name = "模拟搭档", World = "Debug" };
        var body = BodyOf(peer);
        var chance = ConceptionChanceFor(now, peer, body);
        var note = Status.Partner == null ? "无搭档，按无额外加成估算" :
            body?.CanBreed == true ? peer.Key : "搭档未声明可使人受孕，场景不会判定";
        return $"{note}\n{debugFactors}\n公式概率 {chance:P3}";
    }

    private string DebugChanceFactors(DateTime now, PeerRecord peer, BodyTag? body, double partner, double caller)
    {
        var p = save.Pregnancy;
        var day = CycleClock.DayAt(p.CycleStartUtc, now);
        var phase = CycleClock.PhaseOf(day);
        var bond = Bonds.LevelWith(peer.Key);
        var block = !PregnancyBook.HasCycle(p, now) ? "无有效周期" : save.Paused || save.Hidden ? "暂停或隐藏" :
            ItemBook.PreventsConception(save, now) ? "避孕中" : "";
        return $"第 {day} 天 {phase.Phase} · 基础 {phase.ConceptionChance:P0} · 道具 ×{ItemBook.ConceptionFactor(save, now)} · 搭档道具 ×{(body?.Virile == true ? PregnancyBook.VirileFactor : 1)}\n" +
            $"羁绊 Lv.{bond} ×{(bond >= BondLevels.FertileLevel ? PregnancyBook.FertileBondFactor : 1)} · 双方称号与特质 ×{ModifierBook.For(save).ConceptionOwn} ×{partner} · 调用 ×{caller}\n" +
            $"自然上限 {PregnancyBook.ConceptionCap:P0} · 个人 ×{Math.Clamp(p.ChanceFactor, PregnancyBook.MinChanceFactor, PregnancyBook.MaxChanceFactor)}  {block}";
    }

    public void DebugReroll(bool weekly, DateTime now)
    {
        var g = save.Goals;
        var seed = g.Seed;
        g.Seed = Random.Shared.Next(1, int.MaxValue);
        if (weekly) g.WeeklyKey = "";
        else { g.DailyKey = ""; g.RerolledAway.Clear(); }
        goals.Roll(now);
        g.Seed = seed;
        Flush();
    }

    public CharacterSave DebugOffline(int days, DateTime now)
    {
        var copy = DebugCopy(save);
        var future = now.AddDays(Math.Clamp(days, 0, 3650));
        Progression.ApplyFading(copy, future, balance);
        Arousal.ApplyDecay(copy, future, balance, ModifierBook.For(copy).ArousalDecay, idleSince ?? now);
        return copy;
    }

    // Direct edits skip the normal reward and shop paths.
    public void DebugSetLevel(int level)
    {
        save.Level = Math.Clamp(level, 1, balance.LevelCap);
        var required = Progression.XpToNext(save.Level, balance);
        if (save.Xp >= required) save.Xp = Math.Max(0, required - 1);
        Flush();
    }

    public void DebugSetXp(double xp)
    {
        if (!double.IsFinite(xp)) return;
        save.Xp = 0;
        Progression.AddXp(save, Math.Clamp(xp, 0, Progression.XpToNext(save.Level, balance)), balance);
        Flush();
    }

    public void DebugSetArousal(double value, DateTime now)
    {
        if (!double.IsFinite(value)) return;
        save.Arousal = Math.Clamp(value, 0, 100);
        save.ArousalAnchorUtc = now;
        Flush();
    }

    public void DebugSetStreak(int days, DateTime now)
    {
        save.StreakDays = Math.Max(0, days);
        save.LastSceneDayUtc = save.StreakDays == 0 ? default : ResetClock.Day(now);
        Flush();
    }

    public void DebugResetSolo(DateTime now)
    {
        SoloBook.Rollover(save, now);
        save.SoloSecondsToday = 0;
        Flush();
    }

    public void DebugClearFatigue()
    {
        fatigueAct = null;
        Status = Status with { Fatigue = 1 };
    }
}
#endif
