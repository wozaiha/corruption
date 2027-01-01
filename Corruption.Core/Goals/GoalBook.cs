using System.Globalization;

namespace Corruption.Core;

/// What goals and achievements count. Stored by name, so never rename one.
public enum GoalKind
{
    SceneSeconds,
    WatchedSeconds,
    CrowdSeconds,
    EdgedSeconds,
    Climaxes,
    PartnerClimaxes,
    LayersGiven,
    LayersReceived,
    DistinctAnimations,
    DistinctPartners,
    ActiveDays,
    ItemsUsed,
    CravingsSatisfied,
    ClimaxesTogether,
    SoloSeconds,
    SoloClimaxes,
    Licks,
    FullBodyLayers,
    Creampies,
    ContactSeconds,
    MouthSeconds,
    FastSeconds,
    DeepSeconds,
    GroupSeconds,
    CreampiesGiven,
}

/// <param name="Eligible">Whether a character can meet this goal now; null for anyone. Checked only when goals are picked.</param>
public sealed record GoalDef(string Id, string Text, GoalKind Kind, long Target, double Xp, Func<CharacterSave, bool>? Eligible = null);

public sealed class GoalState
{
    public string Id { get; set; } = "";
    public long Progress { get; set; }
    public bool Done { get; set; }
}

/// Goals and achievements for one character, stored in the save.
public sealed class GoalSave
{
    /// Picks each period's goals, so they differ between characters.
    public int Seed { get; set; }

    public Dictionary<string, long> Stats { get; set; } = [];
    public HashSet<string> Achievements { get; set; } = [];
    public Dictionary<string, int> PartnerScenes { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string DailyKey { get; set; } = "";
    public string WeeklyKey { get; set; } = "";
    public List<GoalState> Daily { get; set; } = [];
    public List<GoalState> Weekly { get; set; } = [];

    /// What's already counted this period for the goals that only count something once.
    public HashSet<string> DaySeen { get; set; } = [];
    public HashSet<string> WeekSeen { get; set; } = [];

    /// The game day rerolls are counted for, how many there have been, and the goals rerolled away that day.
    public string RerollDayKey { get; set; } = "";
    public int RerollsToday { get; set; }
    public HashSet<string> RerolledAway { get; set; } = [];
}

/// <param name="Hidden">Shown as "???" until earned.</param>
/// <param name="Series">The first tier's id, for tiers after the first: only the next unearned tier is shown.</param>
public sealed record AchievementDef(string Id, string Name, string Text, double Xp, long Target, Func<CharacterSave, long> Progress,
    bool Hidden = false, string? Series = null, Func<CharacterSave, bool>? Listed = null)
{
    public string TextFor(bool slappy) => !slappy ? Text : Id switch
    {
        "painted" or "cum_dump" => $"累计获得 {Target} 次体表覆盖",
        "head_to_toe" => "面部、躯干、左右臂和左右腿同时有覆盖",
        "glazed" => "面部实际覆盖达到 15 分",
        "drenched" => "60 秒内获得 3 次有效体表覆盖",
        "balls_deep" => "深度达到 15 厘米（骨骼估算 80%）累计 30 分钟",
        "both_ways" => "前后穴同时处于内射状态",
        "seconds" => "同一部位仍有储量时再次被内射",
        _ => Text,
    };
}

/// What a popup celebrates. Stored nowhere, so new kinds can go anywhere.
public enum RewardKind { Daily, Weekly, Achievement, Tier, Title, Scene }

/// Something just completed. Title is the bare name, for a popup; Message is the sentence for the chat log. Detail is
/// more for the popup, one line each: a title's bonus, or a scene's totals.
public sealed record GoalReward(RewardKind Kind, string Title, string Message, double Xp, string? Detail = null);

public static class GoalCatalog
{
    public const int DailyCount = 3;
    public const int WeeklyCount = 3;

    /// The first reroll of a day. Each further one that day costs twice the one before.
    public const int RerollBase = 40;

    private static bool Pregnant(CharacterSave s) => s.Pregnancy.Enabled && PregnancyBook.IsConfirmed(s.Pregnancy);

    private static bool TogetherBond(CharacterSave s) => BondBook.HighestLevel(s) >= BondLevels.TogetherLevel;

    private static bool PregnancyOn(CharacterSave s) => s.Pregnancy.Enabled;

    /// Holding at 100 only works by hand: automatic climax fires the moment arousal reaches 100.
    private static bool ClimaxesByHand(CharacterSave s) => s.Setup?.AutoClimax == false;

    /// Licking needs Cummy's plugin API 5.
    private static bool CanClean(CharacterSave s) => s.HadCummyV5 || s.HadSlappy;

    private static bool CanReceiveCreampies(CharacterSave s) => s.HadCummyV6 || s.HadSlappy;

    /// Contact needs bodies with IVCS bones on both sides. Having had some shows this character can.
    private static bool HadContact(CharacterSave s) => Stat(s, GoalKind.ContactSeconds) > 0;

    private static bool HadGroup(CharacterSave s) => Stat(s, GoalKind.GroupSeconds) > 0;

    /// Solo goals only for someone who has played alone, since they need a mod marked "Counts alone".
    private static bool GaveCreampie(CharacterSave s) => Stat(s, GoalKind.CreampiesGiven) > 0;
    private static bool HadSolo(CharacterSave s) => Stat(s, GoalKind.SoloSeconds) > 0;

    /// Every goal can be met with just Corruption: layers need a Cummy pairing, so they're only achievements. Goals that
    /// need pregnancy or a bond are only picked for characters who have them.
    public static readonly IReadOnlyList<GoalDef> Daily =
    [
        new("d_scene15", "场景累计 15 分钟", GoalKind.SceneSeconds, 15 * 60, 75),
        new("d_scene30", "场景累计 30 分钟", GoalKind.SceneSeconds, 30 * 60, 150),
        new("d_climax1", "高潮一次", GoalKind.Climaxes, 1, 50),
        new("d_climax3", "高潮 3 次", GoalKind.Climaxes, 3, 125),
        new("d_partnerclimax", "陪伴伴侣高潮", GoalKind.PartnerClimaxes, 1, 50),
        new("d_watched", "被旁观 5 分钟", GoalKind.WatchedSeconds, 5 * 60, 100),
        new("d_variety", "播放 3 种不同动画", GoalKind.DistinctAnimations, 3, 75),
        new("d_edge", "兴奋度维持在 100 达 2 分钟", GoalKind.EdgedSeconds, 2 * 60, 100, ClimaxesByHand),
        new("d_item", "使用一件物品", GoalKind.ItemsUsed, 1, 50),
        new("d_crowd", "被至少 3 人同时旁观 3 分钟", GoalKind.CrowdSeconds, 3 * 60, 125),
        new("d_craving", "满足今天的渴求", GoalKind.CravingsSatisfied, 1, 75, Pregnant),
        new("d_together", "与羁绊对象同时高潮", GoalKind.ClimaxesTogether, 1, 100, TogetherBond),
        new("d_solo_climax", "单人高潮", GoalKind.SoloClimaxes, 1, 75, HadSolo),
        new("d_solo15", "单人场景累计 15 分钟", GoalKind.SoloSeconds, 15 * 60, 50, HadSolo),
        new("d_lick", "为伴侣舔净", GoalKind.Licks, 1, 75, CanClean),
        new("d_give_creampie", "内射搭档一次", GoalKind.CreampiesGiven, 1, 75, GaveCreampie),
        new("d_creampie", "被内射一次", GoalKind.Creampies, 1, 75, CanReceiveCreampies),
        new("d_contact10", "双方插入互动累计 10 分钟", GoalKind.ContactSeconds, 10 * 60, 75, HadContact),
        new("d_mouth5", "口交累计 5 分钟", GoalKind.MouthSeconds, 5 * 60, 75, HadContact),
    ];

    public static readonly IReadOnlyList<GoalDef> Weekly =
    [
        new("w_scene120", "场景累计 2 小时", GoalKind.SceneSeconds, 120 * 60, 750),
        new("w_climax15", "高潮 15 次", GoalKind.Climaxes, 15, 600),
        new("w_partnerclimax", "陪伴伴侣高潮 10 次", GoalKind.PartnerClimaxes, 10, 400),
        new("w_watched", "被旁观 30 分钟", GoalKind.WatchedSeconds, 30 * 60, 500),
        new("w_variety", "播放 10 种不同动画", GoalKind.DistinctAnimations, 10, 400),
        new("w_partners", "与 2 名不同伴侣互动", GoalKind.DistinctPartners, 2, 400),
        new("w_days", "在 4 个不同日期参与场景", GoalKind.ActiveDays, 4, 500),
        new("w_edge", "兴奋度维持在 100 达 10 分钟", GoalKind.EdgedSeconds, 10 * 60, 500, ClimaxesByHand),
        new("w_items", "使用 5 件物品", GoalKind.ItemsUsed, 5, 400),
        new("w_crowd", "被至少 3 人同时旁观 15 分钟", GoalKind.CrowdSeconds, 15 * 60, 600),
        new("w_cravings", "满足 4 次渴求", GoalKind.CravingsSatisfied, 4, 500, Pregnant),
        new("w_together", "同时高潮 3 次", GoalKind.ClimaxesTogether, 3, 600, TogetherBond),
        new("w_solo_climax", "单人高潮 5 次", GoalKind.SoloClimaxes, 5, 450, HadSolo),
        new("w_solo120", "单人场景累计 2 小时", GoalKind.SoloSeconds, 120 * 60, 500, HadSolo),
        new("w_lick", "为伴侣舔净 5 次", GoalKind.Licks, 5, 450, CanClean),
        new("w_give_creampie", "内射搭档 5 次", GoalKind.CreampiesGiven, 5, 450, GaveCreampie),
        new("w_creampie", "被内射 5 次", GoalKind.Creampies, 5, 450, CanReceiveCreampies),
        new("w_contact60", "双方插入互动累计 1 小时", GoalKind.ContactSeconds, 60 * 60, 500, HadContact),
        new("w_group20", "多人场景累计 20 分钟", GoalKind.GroupSeconds, 20 * 60, 450, HadGroup),
        new("w_fast20", "以每分钟 60 次的节奏持续 20 分钟", GoalKind.FastSeconds, 20 * 60, 450, HadContact),
    ];

    private static long Stat(CharacterSave save, GoalKind kind)
        => save.Goals.Stats.TryGetValue(kind.ToString(), out var value) ? value : 0;

    public static readonly IReadOnlyList<AchievementDef> Achievements =
    [
        new("first_taste", "初尝滋味", "首次获得场景收益", 125, 1, s => Stat(s, GoalKind.SceneSeconds) > 0 ? 1 : 0),
        new("worked_up", "兴奋不已", "高潮 10 次", 250, 10, s => Stat(s, GoalKind.Climaxes)),
        new("insatiable", "欲求不满", "高潮 100 次", 1500, 100, s => Stat(s, GoalKind.Climaxes)),
        new("well_travelled", "见多识广", "与 10 名不同伴侣互动", 750, 10, s => s.SeenPartners.Count),
        new("devoted", "一往情深", "与同一伴侣互动 50 场", 1500, 50, s => s.Goals.PartnerScenes.Count == 0 ? 0 : s.Goals.PartnerScenes.Values.Max()),
        new("collector", "收藏家", "播放 50 种不同动画", 750, 50, s => s.SeenActs.Count),
        new("shameless", "毫不羞怯", "被至少 3 人同时旁观 1 小时", 1500, 3600, s => Stat(s, GoalKind.CrowdSeconds)),
        new("painted", "着色", "因高潮获得 10 层覆盖", 250, 10, s => Stat(s, GoalKind.LayersReceived)),
        new("cum_dump", "满载而归", "因高潮获得 100 层覆盖", 1500, 100, s => Stat(s, GoalKind.LayersReceived)),
        // Was "give 50 layers": each client now layers itself, so the giver can't count layers. Same id, so anyone who
        // earned it keeps it.
        new("generous", "慷慨大方", "陪伴伴侣高潮 50 次", 750, 50, s => Stat(s, GoalKind.PartnerClimaxes)),
        new("threes_company", "三人成行", "参与至少 3 人的场景", 250, 3, s => s.PeakGroup),
        new("pile", "人满为患", "参与至少 5 人的场景", 750, 5, s => s.PeakGroup),
        new("regular", "常客", "多人场景累计 2 小时", 1000, 2 * 3600, s => Stat(s, GoalKind.GroupSeconds)),
        new("in_chorus", "异口同声", "与附近至少 2 人在前后 20 秒内共同高潮", 500, 1, s => s.SharedMoments),
        new("crescendo", "渐入高潮", "与另外至少 4 人共同高潮", 1000, 4, s => s.PeakShared),
        new("encore", "再来一次", "累计共同高潮 25 次", 1500, 25, s => s.SharedMoments, Series: "in_chorus"),
        new("front_row", "前排观众", "累计观看舞台表演 30 分钟", 500, 30 * 60, s => (long)s.AudienceSeconds),
        new("patron", "捧场常客", "观看 10 位不同玩家的舞台表演", 750, 10, s => s.Performers.Count),
        new("worth_the_wait", "不负等待", "带着蓄力高潮一次", 250, 1, s => s.ChargedClimaxes, Listed: ClimaxesByHand),
        new("slow_burn", "慢火升温", "满蓄力高潮一次", 500, 1, s => s.FullChargeClimaxes, Listed: ClimaxesByHand),
        new("patience", "耐心十足", "满蓄力高潮 10 次", 1000, 10, s => s.FullChargeClimaxes, Series: "slow_burn", Listed: ClimaxesByHand),
        new("iron_will", "钢铁意志", "满蓄力高潮 50 次", 2000, 50, s => s.FullChargeClimaxes, Series: "slow_burn", Listed: ClimaxesByHand),
        new("edged", "临界时刻", "场景中兴奋度维持在 100 达 10 分钟", 750, 600, s => Stat(s, GoalKind.EdgedSeconds)),
        new("habit", "习以为常", "连续记录达到 7 天", 500, 7, s => s.StreakDays),
        new("fallen", "堕落者", "达到堕落者阶段", 2500, 95, s => s.Level),
        new("fallen_star", "坠落之星", "转生 5 次", 5000, 5, s => s.Prestige),
        new("expecting", "身怀有孕", "首次受孕", 500, 1, s => s.Pregnancy.Conceptions),
        new("labour_of_love", "爱的结晶", "完成分娩", 1000, 1, s => s.Pregnancy.Births),
        new("brood_mother", "多子多福", "分娩 3 次", 2500, 3, s => s.Pregnancy.Births),
        new("sire", "初为人父", "成为孩子的父亲", 500, 1, s => s.Pregnancy.Fathered),
        new("first_drop", "初乳", "首次排乳", 250, 1, s => s.Pregnancy.Milkings, Listed: PregnancyOn),
        new("dairy", "乳香四溢", "累计排乳 25 次", 750, 25, s => s.Pregnancy.Milkings, Listed: PregnancyOn),
        new("wet_nurse", "乳母", "累计排乳 100 次", 1500, 100, s => s.Pregnancy.Milkings, Series: "dairy", Listed: PregnancyOn),
        new("milkmaid", "挤奶女仆", "协助他人排乳 10 次", 500, 10, s => s.Pregnancy.MilkingsGiven, Listed: PregnancyOn),
        new("double_trouble", "好事成双", "生下双胞胎", 1000, 1,
            s => s.Pregnancy.BirthLog.Any(b => b.ChildCount >= ChildTraits.TwinCount) ? 1 : 0, Listed: PregnancyOn),
        new("big_family", "儿女成群", "生育 5 名子女", 1500, 5, s => s.Pregnancy.ChildrenBorn, Listed: PregnancyOn),
        new("dynasty", "家族兴旺", "生育及作为父亲的子女合计达到 10 名", 2500, 10, s => s.Pregnancy.ChildrenBorn + s.Pregnancy.Fathered, Listed: PregnancyOn),

        // During a pregnancy: Nurture, labour, kicks and belly rubs.
        new("doting", "万般呵护", "以 100 点照护值完成分娩", 1000, 1,
            s => s.Pregnancy.BirthLog.Any(b => b.Outcome == BirthOutcome.DotedOn) ? 1 : 0, Listed: PregnancyOn),
        new("deep_breaths", "深呼吸", "通过用力完成分娩，且未错过任何一次宫缩", 500, 1,
            s => s.Pregnancy.BirthLog.Any(b => b.PushedOut && b.Missed == 0) ? 1 : 0, Listed: PregnancyOn),
        new("a_hand_to_hold", "有你相伴", "分娩期间有孩子的父亲或羁绊伴侣陪伴", 500, 1,
            s => s.Pregnancy.BirthLog.Any(b => b.Companion >= Labour.Close) ? 1 : 0, Listed: PregnancyOn),
        new("little_kicker", "活力宝宝", "感受到自己的胎动 25 次", 500, 25, s => s.Pregnancy.KicksTotal, Listed: PregnancyOn),
        new("felt_that", "感受生命", "感受到他人的胎动 10 次", 250, 10, s => s.Pregnancy.KicksFelt, Listed: PregnancyOn),
        new("good_hands", "温柔之手", "抚摸他人的孕腹 10 次", 250, 10, s => s.Pregnancy.RubsGiven, Listed: PregnancyOn),
        new("soulmates", "灵魂伴侣", "羁绊达到 5 级", 1500, 5, s => BondBook.HighestLevel(s)),
        new("big_spender", "一掷千金", "在商店消费 3,000 枚罪币", 500, 3000, s => s.Wallet.SpentTotal),
        new("devout", "虔诚", "连续签到 14 天", 750, 14, s => s.Wallet.CheckInStreak),

        // Higher tiers. Only the next one is shown until it's earned.
        new("insatiable_2", "欲求不满 II", "高潮 250 次", 2000, 250, s => Stat(s, GoalKind.Climaxes), Series: "insatiable"),
        new("insatiable_3", "欲求不满 III", "高潮 500 次", 2500, 500, s => Stat(s, GoalKind.Climaxes), Series: "insatiable"),
        new("well_travelled_2", "见多识广 II", "与 25 名不同伴侣互动", 1000, 25, s => s.SeenPartners.Count, Series: "well_travelled"),
        new("well_travelled_3", "见多识广 III", "与 50 名不同伴侣互动", 1500, 50, s => s.SeenPartners.Count, Series: "well_travelled"),
        new("shameless_2", "毫不羞怯 II", "被至少 3 人同时旁观 5 小时", 2000, 5 * 3600, s => Stat(s, GoalKind.CrowdSeconds), Series: "shameless"),
        new("shameless_3", "毫不羞怯 III", "被至少 3 人同时旁观 10 小时", 2500, 10 * 3600, s => Stat(s, GoalKind.CrowdSeconds), Series: "shameless"),

        // Hidden until earned.
        new("marathon", "马拉松", "单场持续 60 分钟", 750, 3600, s => (long)s.LongestVerifiedSceneSeconds, Hidden: true),
        new("crowd_pleaser", "万众瞩目", "同时被至少 6 人旁观", 750, 6, s => s.PeakWatchers, Hidden: true),
        new("in_sync", "心有灵犀", "同时高潮 10 次", 1000, 10, s => Stat(s, GoalKind.ClimaxesTogether), Hidden: true),
        new("glutton", "饕餮", "满足 10 次渴求", 500, 10, s => Stat(s, GoalKind.CravingsSatisfied), Hidden: true),

        new("moon_touched", "月光眷顾", "在 5 个不同的满月期间参与场景", 750, 5, s => s.FullMoonsSeen),

        // Alone.
        new("self_love", "自我关爱", "单人高潮", 250, 1, s => Stat(s, GoalKind.SoloClimaxes)),
        new("hands_on", "亲力亲为", "单人高潮 25 次", 750, 25, s => Stat(s, GoalKind.SoloClimaxes)),
        new("self_sufficient", "自给自足", "单人高潮 100 次", 1500, 100, s => Stat(s, GoalKind.SoloClimaxes), Series: "hands_on"),
        new("me_time", "独处时光", "单人场景累计 5 小时", 1000, 5 * 3600, s => Stat(s, GoalKind.SoloSeconds)),
        new("caught_in_the_act", "当场撞见", "至少 3 人旁观时单人高潮", 750, 1, s => s.CaughtInTheAct, Hidden: true),

        // Through Cummy's plugin API 5.
        new("cleanup_crew", "清洁队", "为伴侣舔净 25 次", 750, 25, s => Stat(s, GoalKind.Licks)),
        new("drenched", "湿透", "连续 3 次快速高潮触发全身覆盖", 1000, 1, s => Stat(s, GoalKind.FullBodyLayers)),
        new("head_to_toe", "从头到脚", "所有未屏蔽部位同时有覆盖效果", 750, 1, s => s.HeadToToe),
        new("glazed", "覆满", "面部覆盖达到最高阶段", 500, 1, s => s.Glazed),

        // Through Cummy's plugin API 6.
        // Through Slappy & Grabby 0.2.83, which says when this character came inside a partner.
        new("deep_deposit", "深入其中", "内射搭档 25 次", 750, 25, s => Stat(s, GoalKind.CreampiesGiven)),
        new("deep_deposit_2", "深入其中 II", "内射搭档 100 次", 1500, 100, s => Stat(s, GoalKind.CreampiesGiven), Series: "deep_deposit"),
        new("deep_deposit_3", "深入其中 III", "内射搭档 250 次", 2500, 250, s => Stat(s, GoalKind.CreampiesGiven), Series: "deep_deposit"),
        new("sower", "播种者", "内射 5 名不同搭档", 750, 5, s => s.CreampieGivenPartners.Count),
        new("two_for_two", "双管齐下", "30 分钟内分别内射同一搭档的前穴和后穴", 500, 1, s => s.GivenBothWays),
        new("topped_up", "满上", "10 分钟内再次内射同一搭档的同一部位", 300, 1, s => s.GivenRefreshes),
        new("filled", "满溢", "被内射 25 次", 750, 25, s => Stat(s, GoalKind.Creampies)),
        new("both_ways", "双管齐下", "阴道和肛门同时滴漏", 500, 1, s => s.BothWays),
        new("seconds", "再来一次", "滴漏期间再次被内射", 300, 1, s => s.CreampieRefreshes),
        new("well_bred", "受孕佳体", "被 5 名不同伴侣内射", 750, 5, s => s.CreampiePartners.Count),

        // From contact, read from both bodies' bones. Both partners count it.
        new("mouthful", "满口", "口交累计 30 分钟", 500, 30 * 60, s => Stat(s, GoalKind.MouthSeconds)),
        new("balls_deep", "深入其中", "深度至少 80% 累计 30 分钟", 500, 30 * 60, s => Stat(s, GoalKind.DeepSeconds)),
        new("jackhammer", "冲击钻", "以每分钟 60 次的节奏持续 1 小时", 750, 60 * 60, s => Stat(s, GoalKind.FastSeconds)),
        new("inseparable", "形影不离", "双方插入互动累计 10 小时", 1500, 10 * 3600, s => Stat(s, GoalKind.ContactSeconds)),
        new("full_service", "全套服务", "在同一场景中完成阴道、肛门和口腔互动", 750, 1, s => s.FullService, Hidden: true),
    ];

    public static AchievementDef? FindAchievement(string id) => Achievements.FirstOrDefault(a => a.Id == id);

    /// What the Goals page lists: everything earned, plus the next unearned tier of each series. Higher tiers stay out of
    /// sight until the one before is earned.
    public static IEnumerable<AchievementDef> Shown(CharacterSave save)
    {
        var earned = save.Goals.Achievements;
        foreach (var achievement in Achievements)
        {
            if (earned.Contains(achievement.Id)) { yield return achievement; continue; }
            if (achievement.Listed?.Invoke(save) == false) continue;
            var series = achievement.Series ?? achievement.Id;
            var tiers = Achievements.Where(a => a.Id == series || a.Series == series).ToList();
            if (tiers.First(a => !earned.Contains(a.Id)) == achievement) yield return achievement;
        }
    }

    public static GoalDef? Find(string id) => Daily.Concat(Weekly).FirstOrDefault(g => g.Id == id);
}

/// Counts what happens, keeps the current goals, and reports what's been completed. Periods follow the game reset schedule.
public sealed class GoalBook(CharacterSave save)
{
    private readonly List<GoalReward> rewards = [];

    private GoalSave Data => save.Goals;

    /// Rolls over to new goals when the day or week has changed.
    public void Roll(DateTime now)
    {
        if (Data.Seed == 0) Data.Seed = Random.Shared.Next(1, int.MaxValue);

        var day = ResetClock.DayKey(now);
        if (Data.DailyKey != day)
        {
            Data.DailyKey = day;
            Data.Daily = Pick(GoalCatalog.Daily, GoalCatalog.DailyCount, day);
            Data.DaySeen.Clear();
        }

        var start = ResetClock.WeekStart(now);
        var week = start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (Data.WeeklyKey != week)
        {
            // Carry an active legacy Monday list through the upgrade, until the next Tuesday reset.
            var legacy = DateTime.TryParseExact(Data.WeeklyKey, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var monday) && monday.DayOfWeek == DayOfWeek.Monday
                && monday >= start.Date.AddDays(-1) && monday <= now.Date;
            Data.WeeklyKey = week;
            if (legacy && Data.Weekly.Count > 0) return;
            Data.Weekly = Pick(GoalCatalog.Weekly, GoalCatalog.WeeklyCount, week);
            Data.WeekSeen.Clear();
        }
    }

    /// What rerolling a daily goal costs now: 40, doubling with each reroll today, times the title's price factor, rounded up.
    public long RerollPrice(DateTime now)
    {
        var count = Data.RerollDayKey == ResetClock.DayKey(now) ? Data.RerollsToday : 0;
        var price = GoalCatalog.RerollBase * Math.Pow(2, Math.Min(count, 40)) * ModifierBook.For(save).RerollPrice;
        return (long)Math.Min(1e15, Math.Ceiling(price - 1e-9));
    }

    /// Swaps today's daily goal at <paramref name="index"/> for another the character can meet, with no progress, for
    /// <see cref="RerollPrice"/>. Null when done, otherwise why not, with nothing taken.
    public string? Reroll(int index, DateTime now)
    {
        if (save.Setup is null) return "请先完成个人资料设置。";
        Roll(now);
        if (index < 0 || index >= Data.Daily.Count) return "该目标不存在。";
        var goal = Data.Daily[index];
        if (goal.Done) return "已完成的目标不能重抽。";

        var day = ResetClock.DayKey(now);
        if (Data.RerollDayKey != day)
        {
            Data.RerollDayKey = day;
            Data.RerollsToday = 0;
            Data.RerolledAway.Clear();
        }
        var today = Data.Daily.Select(g => g.Id).ToHashSet();
        var candidates = GoalCatalog.Daily
            .Where(g => g.Eligible?.Invoke(save) != false && !today.Contains(g.Id) && !Data.RerolledAway.Contains(g.Id) && g.Id != goal.Id)
            .ToArray();
        if (candidates.Length == 0) return "今天没有其他目标可选。";

        var price = RerollPrice(now);
        if (!Sins.TrySpend(save.Wallet, price)) return $"还差 {price - save.Wallet.Sins} 枚罪币才能重抽。";

        Data.RerolledAway.Add(goal.Id);
        Data.RerollsToday++;
        var random = new Random(Data.Seed ^ StableHash($"{day}:reroll{Data.RerollsToday}"));
        Data.Daily[index] = new GoalState { Id = candidates[random.Next(candidates.Length)].Id };
        return null;
    }

    private List<GoalState> Pick(IReadOnlyList<GoalDef> pool, int count, string period)
    {
        var random = new Random(Data.Seed ^ StableHash(period));
        var shuffled = pool.Where(g => g.Eligible?.Invoke(save) != false).ToArray();
        random.Shuffle(shuffled);
        return shuffled.Take(count).Select(g => new GoalState { Id = g.Id }).ToList();
    }

    /// string.GetHashCode differs between runs, and a period's goals have to stay the same.
    private static int StableHash(string text)
    {
        var hash = 17;
        foreach (var c in text) hash = unchecked(hash * 31 + c);
        return hash;
    }

    /// Counts toward the lifetime total and the current goals.
    public void Record(GoalKind kind, long amount = 1)
    {
        AddStat(kind, amount);
        Advance(Data.Daily, kind, amount, RewardKind.Daily);
        Advance(Data.Weekly, kind, amount, RewardKind.Weekly);
    }

    /// For goals that count something once per period, such as different animations.
    public void RecordOnce(GoalKind kind, string key)
    {
        var id = $"{kind}:{key}";
        var isNewToday = Data.DaySeen.Add(id);
        var isNewThisWeek = Data.WeekSeen.Add(id);
        if (isNewToday) Advance(Data.Daily, kind, 1, RewardKind.Daily);
        if (isNewThisWeek)
        {
            Advance(Data.Weekly, kind, 1, RewardKind.Weekly);
            AddStat(kind, 1);
        }
    }

    public void RecordPartnerScene(string partner)
    {
        Data.PartnerScenes.TryGetValue(partner, out var count);
        Data.PartnerScenes[partner] = count + 1;
    }

    private void AddStat(GoalKind kind, long amount)
    {
        Data.Stats.TryGetValue(kind.ToString(), out var total);
        Data.Stats[kind.ToString()] = total + amount;
    }

    private void Advance(List<GoalState> goals, GoalKind kind, long amount, RewardKind rewardKind)
    {
        foreach (var goal in goals)
        {
            if (goal.Done || GoalCatalog.Find(goal.Id) is not { } def || def.Kind != kind) continue;
            goal.Progress = Math.Min(def.Target, goal.Progress + amount);
            if (goal.Progress < def.Target) continue;
            goal.Done = true;
            rewards.Add(new GoalReward(rewardKind, def.Text, $"{(rewardKind == RewardKind.Daily ? "每日" : "每周")}目标已完成：{def.Text}。", def.Xp));
        }
    }

    /// Everything completed since the last call, including any achievements newly earned.
    public IReadOnlyList<GoalReward> TakeRewards()
    {
        foreach (var achievement in GoalCatalog.Achievements)
        {
            if (Data.Achievements.Contains(achievement.Id) || achievement.Progress(save) < achievement.Target) continue;
            Data.Achievements.Add(achievement.Id);
            rewards.Add(new GoalReward(RewardKind.Achievement, achievement.Name, $"已解锁成就：{achievement.Name}。", achievement.Xp));
        }

        var taken = rewards.ToList();
        rewards.Clear();
        return taken;
    }
}
