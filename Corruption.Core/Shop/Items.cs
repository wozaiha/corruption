namespace Corruption.Core;

public enum ItemKind { Timed, Counted, Instant }

/// Who can be offered an item. Carry and Breed need pregnancy on with that role.
public enum ItemRole { Anyone, Carry, Breed }

/// Where an item sits in the shop, as the spec groups them.
public enum ItemCategory { Scene, Climax, Solo, Fertility, PregnancyCare }

public sealed record ItemDef(string Id, string Name, int Price, ItemKind Kind, ItemRole Role, string Effect,
    TimeSpan? Duration = null, int Uses = 0, string? Opposite = null)
{
    public string EffectFor(bool slappy) => slappy && Id == ItemIds.CumMagnet
        ? "有效体表覆盖获得经验时额外奖励一次覆盖经验和计数，冷却期间不消耗" : Effect;
}

/// An item working now: until a time, or for a number of uses.
public sealed class ActiveEffect
{
    public DateTime? UntilUtc { get; set; }
    public int UsesLeft { get; set; }
}

public static class ItemIds
{
    public const string Aphrodisiac = "aphrodisiac";
    public const string NumbingBalm = "numbing_balm";
    public const string LustIncense = "lust_incense";
    public const string Perfume = "perfume";
    public const string FatigueSalve = "fatigue_salve";
    public const string AfterglowWine = "afterglow_wine";
    public const string HairTrigger = "hair_trigger";
    public const string CumMagnet = "cum_magnet";
    public const string StreakCharm = "streak_charm";
    public const string FertilityCharm = "fertility_charm";
    public const string VirilityTonic = "virility_tonic";
    public const string Contraceptive = "contraceptive";
    public const string PregnancyTest = "pregnancy_test";
    public const string MorningAfter = "morning_after";
    public const string HormoneTea = "hormone_tea";
    public const string SwiftLabour = "swift_labour";
    public const string CheckUp = "check_up";
    public const string CravingTreat = "craving_treat";
    public const string Toy = "toy";
    public const string DoNotDisturb = "do_not_disturb";
    public const string VanityMirror = "vanity_mirror";
    public const string AfterglowCandle = "afterglow_candle";
    public const string StudsDraught = "studs_draught";
    public const string SecondWind = "second_wind";
    public const string DoubleDose = "double_dose";
    public const string RutTonic = "rut_tonic";
}

public static class ItemCatalog
{
    /// The shop's sections, in order, with their names.
    public static readonly IReadOnlyList<(ItemCategory Category, string Name)> Categories =
    [
        (ItemCategory.Scene, "场景"),
        (ItemCategory.Climax, "高潮与状态维护"),
        (ItemCategory.Solo, "独处时间"),
        (ItemCategory.Fertility, "生育"),
        (ItemCategory.PregnancyCare, "孕期护理"),
    ];

    public static ItemCategory CategoryOf(ItemDef item) => item.Id switch
    {
        ItemIds.Aphrodisiac or ItemIds.NumbingBalm or ItemIds.LustIncense or ItemIds.Perfume or ItemIds.FatigueSalve => ItemCategory.Scene,
        ItemIds.FertilityCharm or ItemIds.VirilityTonic or ItemIds.Contraceptive => ItemCategory.Fertility,
        ItemIds.PregnancyTest or ItemIds.MorningAfter or ItemIds.HormoneTea or ItemIds.SwiftLabour or ItemIds.CravingTreat or ItemIds.CheckUp => ItemCategory.PregnancyCare,
        ItemIds.Toy or ItemIds.DoNotDisturb or ItemIds.VanityMirror or ItemIds.AfterglowCandle => ItemCategory.Solo,
        _ => ItemCategory.Climax,
    };

    private static TimeSpan Minutes(int m) => TimeSpan.FromMinutes(m);

    public static readonly IReadOnlyList<ItemDef> All =
    [
        new(ItemIds.Aphrodisiac, "催情剂", 50, ItemKind.Timed, ItemRole.Anyone, "兴奋度增长速度 ×1.5", Minutes(30), Opposite: ItemIds.NumbingBalm),
        new(ItemIds.NumbingBalm, "麻痹膏", 50, ItemKind.Timed, ItemRole.Anyone, "兴奋度增长速度 ×0.6，延长场景时间", Minutes(30), Opposite: ItemIds.Aphrodisiac),
        new(ItemIds.LustIncense, "情欲熏香", 100, ItemKind.Timed, ItemRole.Anyone, "场景经验 ×1.25", Minutes(60)),
        new(ItemIds.Perfume, "展示者的香水", 75, ItemKind.Timed, ItemRole.Anyone, "每位旁观者按两人计算", Minutes(60)),
        new(ItemIds.FatigueSalve, "舒缓药膏", 65, ItemKind.Timed, ItemRole.Anyone, "长时间重复同一动画不会疲劳", Minutes(30)),
        new(ItemIds.AfterglowWine, "余韵酒", 65, ItemKind.Timed, ItemRole.Anyone, "药效期间新触发的不应期减半，不影响当前不应期", Minutes(60)),
        new(ItemIds.HairTrigger, "一触即发", 90, ItemKind.Counted, ItemRole.Anyone, "下次兴奋度达到 40 即可使用 /corr climax", Uses: 1),
        new(ItemIds.CumMagnet, "体液磁石", 75, ItemKind.Counted, ItemRole.Anyone, "伴侣高潮时尝试额外覆盖一个部位，成功才扣次数", Uses: 3),
        new(ItemIds.StreakCharm, "连胜护符", 125, ItemKind.Counted, ItemRole.Anyone, "中断一天不会使连续记录减半", Uses: 1),
        new(ItemIds.FertilityCharm, "助孕护符", 75, ItemKind.Timed, ItemRole.Carry, "自身受孕概率 ×2", TimeSpan.FromHours(24), Opposite: ItemIds.Contraceptive),
        new(ItemIds.VirilityTonic, "活力补剂", 75, ItemKind.Timed, ItemRole.Breed, "与你互动的伴侣受孕概率 ×1.5", TimeSpan.FromHours(24)),
        new(ItemIds.Contraceptive, "避孕药", 40, ItemKind.Timed, ItemRole.Carry, "服用后无法受孕", TimeSpan.FromHours(24), Opposite: ItemIds.FertilityCharm),
        new(ItemIds.PregnancyTest, "验孕棒", 20, ItemKind.Instant, ItemRole.Carry, "检查是否怀孕"),
        new(ItemIds.MorningAfter, "事后药", 100, ItemKind.Instant, ItemRole.Carry, "终止过去 24 小时内发生的妊娠"),
        new(ItemIds.HormoneTea, "激素茶", 75, ItemKind.Instant, ItemRole.Carry, "将周期推进至易孕期第一天"),
        new(ItemIds.SwiftLabour, "催产剂", 150, ItemKind.Instant, ItemRole.Carry, "剩余孕期缩短 2 天"),
        new(ItemIds.CheckUp, "产检", 40, ItemKind.Instant, ItemRole.Carry, "孕早、中、晚期各限一次。照护 +5，揭晓每个孩子的一项未知特征"),
        new(ItemIds.CravingTreat, "解馋点心", 30, ItemKind.Instant, ItemRole.Carry, "满足今天的渴求"),
        new(ItemIds.Toy, "玩具", 65, ItemKind.Timed, ItemRole.Anyone, "单人场景中的兴奋度增长速度 ×1.3", Minutes(30)),
        new(ItemIds.DoNotDisturb, "请勿打扰门牌", 75, ItemKind.Instant, ItemRole.Anyone, "今日单人时长增加 20 分钟"),
        new(ItemIds.VanityMirror, "梳妆镜", 65, ItemKind.Timed, ItemRole.Anyone, "单人场景额外计入 1 位旁观者", Minutes(60)),
        new(ItemIds.StudsDraught, "雄风药剂", 75, ItemKind.Timed, ItemRole.Anyone, "主动内射经验 ×2", Minutes(60)),
        new(ItemIds.SecondWind, "重振旗鼓", 90, ItemKind.Counted, ItemRole.Anyone, "主动内射时结束自身不应期，仅在不应期内消耗次数", Uses: 2),
        new(ItemIds.DoubleDose, "双倍剂量", 90, ItemKind.Counted, ItemRole.Anyone, "主动内射计作两次，经验翻倍", Uses: 2),
        new(ItemIds.RutTonic, "发情补剂", 65, ItemKind.Timed, ItemRole.Anyone, "主动内射时兴奋度 +15", Minutes(30)),
        new(ItemIds.AfterglowCandle, "余韵蜡烛", 90, ItemKind.Counted, ItemRole.Anyone, "接下来单人高潮可获得全额经验", Uses: 2),
    ];

    public static ItemDef? Find(string id) => All.FirstOrDefault(i => i.Id == id);

    /// Most a timed item can be stacked to, from now: four times its duration.
    public const int MaxStack = 4;
}

/// Buying, using and the effects of items, for one character.
public static class ItemBook
{
    public static bool IsOffered(CharacterSave save, ItemDef item) => item.Role switch
    {
        ItemRole.Carry => save.Pregnancy.Enabled && save.Pregnancy.CanCarry,
        ItemRole.Breed => save.Pregnancy.Enabled && save.Pregnancy.CanBreed,
        _ => true,
    };

    public static IEnumerable<ItemDef> Offered(CharacterSave save) => ItemCatalog.All.Where(i => IsOffered(save, i));

    public static int Owned(CharacterSave save, string id) => save.Inventory.GetValueOrDefault(id);

    /// What an item costs this character: the equipped title can take a share off, rounded up.
    public static int PriceFor(CharacterSave save, ItemDef item) => (int)Math.Ceiling(item.Price * ModifierBook.For(save).PriceFactorFor(item.Id) - 1e-9);

    /// Null when bought, otherwise why not.
    public static string? Buy(CharacterSave save, string id)
    {
        if (save.Setup is null) return "请先完成个人资料设置。";
        if (ItemCatalog.Find(id) is not { } item) return "该物品不存在。";
        if (!IsOffered(save, item)) return $"使用「{item.Name}」需要开启怀孕功能并选择对应角色。";
        var price = PriceFor(save, item);
        if (!Sins.TrySpend(save.Wallet, price)) return $"还差 {price - save.Wallet.Sins} 枚罪币才能购买「{item.Name}」。";
        save.Inventory[id] = Owned(save, id) + 1;
        return null;
    }

    /// Uses one from the inventory. Instant items run <paramref name="instant"/>, which returns why it can't apply; the
    /// item is only used up when it does. Null on success, otherwise why not.
    public static string? Use(CharacterSave save, string id, DateTime now, Func<ItemDef, string?>? instant = null)
    {
        if (ItemCatalog.Find(id) is not { } item) return "该物品不存在。";
        if (Owned(save, id) < 1) return $"你没有「{item.Name}」。";
        Expire(save, now);

        switch (item.Kind)
        {
            case ItemKind.Instant:
                if (instant is null) return $"暂时无法使用「{item.Name}」。";
                if (instant(item) is { } refusal) return refusal;
                break;
            case ItemKind.Counted:
                var counted = save.Effects.TryGetValue(id, out var c) ? c : save.Effects[id] = new ActiveEffect();
                counted.UsesLeft += item.Uses;
                break;
            default:
                var duration = (item.Duration ?? TimeSpan.Zero) * ModifierBook.For(save).ItemDuration;
                if (item.Opposite is { } opposite) save.Effects.Remove(opposite);
                var until = save.Effects.TryGetValue(id, out var e) && e.UntilUtc is { } current && current > now ? current + duration : now + duration;
                var cap = now + duration * ItemCatalog.MaxStack;
                save.Effects[id] = new ActiveEffect { UntilUtc = until > cap ? cap : until };
                break;
        }

        if (--save.Inventory[id] <= 0) save.Inventory.Remove(id);
        return null;
    }

    /// Drops effects whose time or uses have run out, including while logged out.
    public static void Expire(CharacterSave save, DateTime now)
    {
        foreach (var (id, effect) in save.Effects.ToList())
        {
            var timedOut = effect.UntilUtc is { } until && until <= now;
            var usedUp = effect.UntilUtc is null && effect.UsesLeft <= 0;
            if (timedOut || usedUp) save.Effects.Remove(id);
        }
    }

    public static bool IsActive(CharacterSave save, string id, DateTime now)
        => save.Effects.TryGetValue(id, out var e) && (e.UntilUtc is { } until ? until > now : e.UsesLeft > 0);

    /// Spends one use of a counted effect. False when there's none.
    public static bool TrySpendUse(CharacterSave save, string id)
    {
        if (!save.Effects.TryGetValue(id, out var e) || e.UntilUtc is not null || e.UsesLeft <= 0) return false;
        if (--e.UsesLeft <= 0) save.Effects.Remove(id);
        return true;
    }

    // ── What effects do ───────────────────────────────────────────────────────

    public static double ArousalFactor(CharacterSave save, DateTime now)
        => (IsActive(save, ItemIds.Aphrodisiac, now) ? 1.5 : 1) * (IsActive(save, ItemIds.NumbingBalm, now) ? 0.6 : 1);

    public static double TickXpFactor(CharacterSave save, DateTime now) => IsActive(save, ItemIds.LustIncense, now) ? 1.25 : 1;

    public static int WatcherMultiplier(CharacterSave save, DateTime now) => IsActive(save, ItemIds.Perfume, now) ? 2 : 1;

    /// A Toy speeds arousal this much, alone.
    public const double ToyArousal = 1.3;

    public static bool NoFatigue(CharacterSave save, DateTime now) => IsActive(save, ItemIds.FatigueSalve, now);

    public static double RefractoryFactor(CharacterSave save, DateTime now) => IsActive(save, ItemIds.AfterglowWine, now) ? 0.5 : 1;

    public const double HairTriggerMinimum = 40;

    public static double ConceptionFactor(CharacterSave save, DateTime now) => IsActive(save, ItemIds.FertilityCharm, now) ? 2 : 1;

    public static bool PreventsConception(CharacterSave save, DateTime now) => IsActive(save, ItemIds.Contraceptive, now);

    public static bool Virile(CharacterSave save, DateTime now) => IsActive(save, ItemIds.VirilityTonic, now);
}
