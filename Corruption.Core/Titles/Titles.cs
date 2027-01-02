using System.Text.RegularExpressions;

namespace Corruption.Core;

/// Where a title comes from. Also how the picker groups it and what colour it shows in.
public enum TitleSource { Level, Prestige, Achievement, Hidden, Moon, Shop }

/// <param name="Id">Stored in saves and sent in the title tag: never rename one.</param>
/// <param name="HowTo">How to get it, for the picker.</param>
/// <param name="Effect">What it does, for the picker and popups. Empty for a cosmetic title.</param>
/// <param name="Achievement">The achievement that unlocks it, for achievement, hidden and moon titles.</param>
public sealed record TitleDef(string Id, string Name, TitleSource Source, string HowTo, string Effect, Modifiers Bonus,
    int Level = 0, int Stars = 0, string? Achievement = null, int Price = 0)
{
    public bool IsCosmetic => Effect.Length == 0;

    public string EffectFor(bool slappy) => !slappy ? Effect : Id switch
    {
        "painted" or "cum_dump" or "drenched" => $"体液经验加成上限提高至 {Bonus.MarkedCap - 1:0%}",
        "head_to_toe" => "体表每档加成提高至 4%，前后穴各按储量加成 12%～24%",
        "both_ways" => "每个部位的基础加成从 9% 提高至 12%，不足 50 单位时按比例计算",
        "glazed" => "计算体表经验加成时，面部覆盖分数按三倍计算",
        "seconds" => "同一部位仍有储量时再次被内射，获得 10 点兴奋度",
        _ => Effect,
    };
}

/// One character's titles. Stored in the save.
public sealed class TitleSave
{
#if DEBUG
    [System.Text.Json.Serialization.JsonIgnore]
    public HashSet<string> DebugRevoked { get; } = [];
#endif
    public HashSet<string> Unlocked { get; set; } = [];

    /// The equipped title's id, or null for none.
    public string? Equipped { get; set; }

    /// True once titles already earned before this version have been unlocked, which happens once and silently.
    public bool Initialized { get; set; }
}

public static partial class TitleCatalog
{
    private static TitleDef Level(string id, string name, int level, double xp)
        => new(id, name, TitleSource.Level, $"达到 {level} 级", $"场景经验 ×{xp:0.##}", new Modifiers { TickXp = xp }, Level: level);

    private static TitleDef Earned(string achievement, string name, string effect, Modifiers bonus, TitleSource source = TitleSource.Achievement)
        => new(achievement, name, source, "", effect, bonus, Achievement: achievement);

    /// <paramref name="stars"/>: stars needed before it can be bought.
    private static TitleDef Shop(string id, string name, int price, string effect, Modifiers bonus, int stars = 0)
        => new(id, name, TitleSource.Shop,
            stars > 0 ? $"拥有 {price} 枚罪币且满足 {StarText(stars)} 的条件即可在商店购买" : $"在商店花费 {price} 枚罪币购买",
            effect, bonus, Stars: stars, Price: price);

    public static string StarText(int stars) => stars == 1 ? "1 星" : $"{stars} 星";

    public static readonly IReadOnlyList<TitleDef> All =
    [
        Level("lv_10", "放浪者", 10, 1.01),
        Level("lv_25", "风流浪子", 25, 1.02),
        Level("lv_50", "享乐主义者", 50, 1.03),
        Level("lv_75", "纵欲者", 75, 1.04),
        Level("lv_100", "执迷不悟", 100, 1.05),

        new("star_1", "重生者", TitleSource.Prestige, "转生一次", "场景经验 ×1.02", new Modifiers { TickXp = 1.02 }, Stars: 1),
        new("star_10", "陨星", TitleSource.Prestige, "达到 10 星", "场景经验 ×1.06", new Modifiers { TickXp = 1.06 }, Stars: 10),
        new("star_11", "永恒者", TitleSource.Prestige, "达到 11 星", "", Modifiers.None, Stars: 11),

        Earned("first_taste", "初尝滋味", "", Modifiers.None),
        Earned("expecting", "身怀有孕", "", Modifiers.None),
        Earned("first_drop", "初乳", "", Modifiers.None),
        Earned("dairy", "乳香四溢", "", Modifiers.None),
        Earned("wet_nurse", "乳母", "", Modifiers.None),
        Earned("milkmaid", "挤奶女仆", "", Modifiers.None),
        Earned("double_trouble", "好事成双", "", Modifiers.None),
        Earned("big_family", "儿女成群", "", Modifiers.None),
        Earned("dynasty", "家族兴旺", "", Modifiers.None),
        Earned("doting", "万般呵护", "", Modifiers.None),
        Earned("deep_breaths", "深呼吸", "", Modifiers.None),
        Earned("a_hand_to_hold", "有你相伴", "", Modifiers.None),
        Earned("little_kicker", "活力宝宝", "", Modifiers.None),
        Earned("felt_that", "感受生命", "", Modifiers.None),
        Earned("good_hands", "温柔之手", "", Modifiers.None),
        Earned("worked_up", "兴奋不已", "兴奋度增长速度 ×1.05", new Modifiers { Arousal = 1.05 }),
        Earned("threes_company", "三人成行", "", Modifiers.None),
        Earned("pile", "人满为患", "", Modifiers.None),
        Earned("regular", "常客", "", Modifiers.None),
        Earned("in_chorus", "异口同声", "", Modifiers.None),
        Earned("crescendo", "渐入高潮", "", Modifiers.None),
        Earned("encore", "再来一次", "", Modifiers.None),
        Earned("front_row", "前排观众", "", Modifiers.None),
        Earned("patron", "捧场常客", "", Modifiers.None),
        Earned("worth_the_wait", "不负等待", "", Modifiers.None),
        Earned("slow_burn", "慢火升温", "", Modifiers.None),
        Earned("patience", "耐心十足", "", Modifiers.None),
        Earned("iron_will", "钢铁意志", "", Modifiers.None),
        Earned("edged", "临界时刻", "兴奋度达到 80 后增长速度 ×0.9", new Modifiers { HighArousal = 0.9 }),
        Earned("well_travelled", "见多识广", "与新伴侣首次互动经验 ×2", new Modifiers { FirstPartnerXp = 2 }),
        Earned("well_travelled_2", "见多识广 II", "与新伴侣首次互动经验 ×2.5", new Modifiers { FirstPartnerXp = 2.5 }),
        Earned("well_travelled_3", "见多识广 III", "与新伴侣首次互动经验 ×3", new Modifiers { FirstPartnerXp = 3 }),
        Earned("collector", "收藏家", "新动画经验 ×2", new Modifiers { FirstActXp = 2 }),
        Earned("shameless", "毫不羞怯", "旁观加成上限提高至 ×1.6", new Modifiers { WatcherCap = 1.6 }),
        Earned("shameless_2", "毫不羞怯 II", "旁观加成上限提高至 ×1.7", new Modifiers { WatcherCap = 1.7 }),
        Earned("shameless_3", "毫不羞怯 III", "旁观加成上限提高至 ×1.8", new Modifiers { WatcherCap = 1.8 }),
        Earned("habit", "习以为常", "连续记录加成上限提高至 ×1.35", new Modifiers { StreakCap = 1.35 }),
        Earned("fallen", "堕落者", "场景经验 ×1.03", new Modifiers { TickXp = 1.03 }),
        Earned("fallen_star", "坠落之星", "场景经验 ×1.05", new Modifiers { TickXp = 1.05 }),
        Earned("insatiable", "欲求不满", "不应期 ×0.75", new Modifiers { Refractory = 0.75 }),
        Earned("insatiable_2", "欲求不满 II", "不应期 ×0.65", new Modifiers { Refractory = 0.65 }),
        Earned("insatiable_3", "欲求不满 III", "不应期 ×0.55", new Modifiers { Refractory = 0.55 }),
        Earned("painted", "着色", "标记加成上限提高至 ×1.35", new Modifiers { MarkedCap = 1.35 }),
        Earned("cum_dump", "满载而归", "标记加成上限提高至 ×1.4", new Modifiers { MarkedCap = 1.4 }),
        Earned("generous", "慷慨大方", "伴侣高潮时，你获得对方高潮经验的 75%", new Modifiers { PartnerClimaxShare = 0.75 }),
        Earned("devoted", "一往情深", "羁绊累计时长 ×1.2", new Modifiers { BondTime = 1.2 }),
        Earned("soulmates", "灵魂伴侣", "同时高潮获得的经验及罪币 ×2", new Modifiers { TogetherPay = 2 }),
        Earned("brood_mother", "多子多福", "自身受孕概率 ×1.25", new Modifiers { ConceptionOwn = 1.25 }),
        Earned("sire", "初为人父", "与你互动的伴侣受孕概率 ×1.15", new Modifiers { ConceptionPartner = 1.15 }),
        Earned("labour_of_love", "爱的结晶", "分娩奖励罪币 ×1.5", new Modifiers { BirthSins = 1.5 }),
        Earned("big_spender", "一掷千金", "商店物品价格降低 5%", new Modifiers { ItemPrice = 0.95 }),
        Earned("devout", "虔诚", "每日签到额外获得 10 枚罪币", new Modifiers { CheckInBonus = 10 }),

        Earned("marathon", "马拉松", "疲劳推迟 5 分钟出现", new Modifiers { FatigueGraceMinutes = 5 }, TitleSource.Hidden),
        Earned("crowd_pleaser", "万众瞩目", "每位旁观者按 1.25 人计算", new Modifiers { WatcherCount = 1.25 }, TitleSource.Hidden),
        Earned("in_sync", "心有灵犀", "60 秒内均视为同时高潮", new Modifiers { TogetherSeconds = 60 }, TitleSource.Hidden),
        Earned("glutton", "饕餮", "满足渴求获得的罪币 ×2", new Modifiers { CravingSins = 2 }, TitleSource.Hidden),

        Earned("moon_touched", "月光眷顾", "满月期间场景经验 ×1.08", new Modifiers { FullMoonTickXp = 1.08 }, TitleSource.Moon),

        Earned("self_love", "自我关爱", "每日单人时长增加 5 分钟", new Modifiers { SoloBudgetMinutes = 5 }),
        Earned("hands_on", "亲力亲为", "单人高潮经验 ×1.5", new Modifiers { SoloClimaxXp = 1.5 }),
        Earned("self_sufficient", "自给自足", "单人场景经验 ×1.2", new Modifiers { SoloTickXp = 1.2 }),
        Earned("me_time", "独处时光", "每日单人时长增加 15 分钟", new Modifiers { SoloBudgetMinutes = 15 }),
        Earned("cleanup_crew", "清洁队", "为伴侣舔净的经验 ×2", new Modifiers { LickXp = 2 }),
        Earned("drenched", "湿透", "标记加成上限提高至 ×1.45", new Modifiers { MarkedCap = 1.45 }),
        Earned("head_to_toe", "从头到脚", "每层覆盖加成从 3% 提高至 4%", new Modifiers { MarkedPerLayer = 0.04 }),
        Earned("glazed", "覆满", "面部覆盖按三倍而非双倍计算", new Modifiers { FaceWeight = 3 }),
        Earned("deep_deposit", "倾囊相授", "主动内射经验 ×1.25", new Modifiers { CreampieGivenXp = 1.25 }),
        Earned("deep_deposit_2", "倾囊相授 II", "主动内射经验 ×1.5", new Modifiers { CreampieGivenXp = 1.5 }),
        Earned("deep_deposit_3", "倾囊相授 III", "主动内射经验 ×1.75", new Modifiers { CreampieGivenXp = 1.75 }),
        Earned("sower", "播种者", "搭档因你受孕的概率 ×1.1", new Modifiers { ConceptionPartner = 1.1 }),
        Earned("two_for_two", "前后兼顾", "不应期 ×0.9", new Modifiers { Refractory = 0.9 }),
        Earned("topped_up", "满上", "10 分钟内再次内射同一搭档的同一部位时，兴奋度 +10", new Modifiers { GivenRefreshArousal = 10 }),
        Earned("filled", "满溢", "内射经验 ×1.5", new Modifiers { CreampieXp = 1.5 }),
        Earned("both_ways", "双管齐下", "每个滴漏部位按 4 层而非 3 层计算", new Modifiers { HoleStages = 4 }),
        Earned("seconds", "再来一次", "滴漏期间再次被内射获得 10 点兴奋度", new Modifiers { RefreshArousal = 10 }),
        Earned("well_bred", "受孕佳体", "自身受孕概率 ×1.1", new Modifiers { ConceptionOwn = 1.1 }),
        Earned("mouthful", "满口", "为伴侣舔净的经验 ×1.5", new Modifiers { LickXp = 1.5 }),
        Earned("balls_deep", "深入其中", "内射经验 ×1.25", new Modifiers { CreampieXp = 1.25 }),
        Earned("jackhammer", "冲击钻", "不应期 ×0.9", new Modifiers { Refractory = 0.9 }),
        Earned("inseparable", "形影不离", "羁绊累计时长 ×1.1", new Modifiers { BondTime = 1.1 }),
        Earned("full_service", "全套服务", "自身高潮经验 ×1.1", new Modifiers { ClimaxXp = 1.1 }, TitleSource.Hidden),
        Earned("caught_in_the_act", "当场撞见", "单人场景旁观人数 ×1.5", new Modifiers { SoloWatcherCount = 1.5 }, TitleSource.Hidden),

        Shop("shop_tease", "撩人心弦", 400, "兴奋度达到 60 即可使用 /corr climax", new Modifiers { ManualClimaxMinimum = 60 }),
        Shop("shop_harlot", "风尘客", 1200, "场景时长获得的罪币 ×1.25", new Modifiers { SceneSins = 1.25 }),
        Shop("shop_tireless", "不知疲倦", 800, "疲劳推迟 3 分钟出现", new Modifiers { FatigueGraceMinutes = 3 }),
        Shop("shop_unholy", "不洁者", 10000, "", Modifiers.None),
        Shop("shop_lone_wolf", "独狼", 1000, "单人场景兴奋度增长速度 ×1.15", new Modifiers { SoloArousal = 1.15 }),
        Shop("shop_sinner", "罪人", 1500, "", Modifiers.None),
        Shop("shop_heretic", "异端", 2500, "重抽目标费用减半", new Modifiers { RerollPrice = 0.5 }),
        Shop("shop_courtesan", "交际花", 3000, "场景时长获得的罪币 ×1.4", new Modifiers { SceneSins = 1.4 }),
        Shop("shop_profane", "亵渎者", 4000, "限时物品持续时间 ×1.15", new Modifiers { ItemDuration = 1.15 }),
        Shop("shop_fallen_angel", "堕天使", 6000, "放纵升级费用降低 20%", new Modifiers { IndulgencePrice = 0.8 }, stars: 1),
    ];

    public const string Unholy = "shop_unholy";
    public const string Sinner = "shop_sinner";

    public static TitleDef? Find(string? id) => id is null ? null : All.FirstOrDefault(t => t.Id == id);

    [GeneratedRegex("^[a-z0-9_]{1,24}$")]
    private static partial Regex IdPattern();

    /// Ids are sent in a tag, so they're kept short and plain.
    public static bool IsValidId(string? id) => id is not null && IdPattern().IsMatch(id);

    /// How to get a title. Achievement titles take their achievement's own condition.
    public static string HowTo(TitleDef title, bool slappy = false)
        => title.Achievement is { } id && GoalCatalog.FindAchievement(id) is { } achievement ? achievement.TextFor(slappy) : title.HowTo;
}

public static class TitleRules
{
    /// Where Edged's slower arousal starts.
    public const double HighArousal = 80;
}

/// Unlocking, buying and equipping titles, and the equipped one's bonus, for one character.
public static class TitleBook
{
    public static bool IsUnlocked(CharacterSave save, string id) => save.Titles.Unlocked.Contains(id);

    public static TitleDef? Equipped(CharacterSave save)
        => save.Titles.Equipped is { } id && IsUnlocked(save, id) ? TitleCatalog.Find(id) : null;

    public static Modifiers Bonus(CharacterSave save) => Equipped(save)?.Bonus ?? Modifiers.None;

    /// Whether the character has earned a title that isn't bought. Prestige means level 100 was reached once.
    private static bool Earned(CharacterSave save, TitleDef title) => title.Source switch
    {
        TitleSource.Level => save.Level >= title.Level || save.Prestige > 0,
        TitleSource.Prestige => save.Prestige >= title.Stars,
        TitleSource.Shop => false,
        _ => title.Achievement is { } id && save.Goals.Achievements.Contains(id),
    };

    /// Unlocks everything newly earned and returns it. The first time, it unlocks what was earned before titles existed
    /// and returns nothing, so there are no popups for it.
    public static IReadOnlyList<TitleDef> Sync(CharacterSave save)
    {
        var unlocked = new List<TitleDef>();
        foreach (var title in TitleCatalog.All)
            if (
#if DEBUG
                !save.Titles.DebugRevoked.Contains(title.Id) &&
#endif
                !IsUnlocked(save, title.Id) && Earned(save, title) && save.Titles.Unlocked.Add(title.Id))
                unlocked.Add(title);

        if (save.Titles.Initialized) return unlocked;
        save.Titles.Initialized = true;
        return [];
    }

    /// Why a shop title can't be bought right now, or null when it can.
    public static string? BuyRefusal(CharacterSave save, TitleDef title)
        => title.Source != TitleSource.Shop ? "此称号不出售。"
            : IsUnlocked(save, title.Id) ? "已拥有此称号。"
            : save.Prestige < title.Stars ? $"「{title.Name}」需要 {TitleCatalog.StarText(title.Stars)}。"
            : save.Wallet.Sins < title.Price ? $"还差 {title.Price - save.Wallet.Sins} 枚罪币。"
            : null;

    /// Buys a shop title for good. False, with nothing taken, when refused.
    public static bool Buy(CharacterSave save, TitleDef title)
    {
        if (BuyRefusal(save, title) is not null || !Sins.TrySpend(save.Wallet, title.Price)) return false;
        save.Titles.Unlocked.Add(title.Id);
        return true;
    }

    /// Why this title can't be equipped, apart from the scene lock, or null when it can. Null id means none.
    public static string? EquipRefusal(CharacterSave save, string? id)
        => id is null ? null
            : TitleCatalog.Find(id) is null ? "该称号不存在。"
            : !IsUnlocked(save, id) ? "尚未解锁该称号。"
            : null;
}
