namespace Corruption.Core;

/// A child, as the family record keeps them. Traits are words only: nothing in the game reads them.
public sealed class ChildRecord
{
    /// What the player called them. Empty until they do.
    public string Name { get; set; } = "";

    /// One from each parent's side.
    public List<string> Traits { get; set; } = [];

    /// Traits revealed by check-ups, starting with the mother’s side.
    public int Known { get; set; }

    public const int MaxNameLength = 20;
}

/// What children take after their parents: a few words for each personality and trait, and some for a parent nobody
/// can read.
public static class ChildTraits
{
    public const int TwinCount = 2;

    private static readonly Dictionary<string, string[]> Words = new()
    {
        [PersonaIds.Easygoing] = ["随和", "开朗", "沉静"],
        [PersonaIds.Shy] = ["安静", "腼腆", "温柔"],
        [PersonaIds.Reserved] = ["深思熟虑", "认真", "耐心"],
        [PersonaIds.Romantic] = ["细腻", "爱幻想", "温暖"],
        [PersonaIds.Loyal] = ["忠诚", "坚定", "专一"],
        [PersonaIds.Lewd] = ["调皮", "大胆", "淘气"],
        [PersonaIds.Exhibitionist] = ["爱表现", "自信", "戏剧感十足"],
        [PersonaIds.Dominant] = ["爱指挥", "有主见", "无畏"],
        [PersonaIds.Submissive] = ["听话", "乖巧", "爱讨人喜欢"],
        [PersonaIds.Bratty] = ["固执", "调皮", "活泼"],
        [PersonaIds.Playful] = ["爱笑", "爱玩", "活跃"],
        [PersonaIds.Curious] = ["好奇", "聪慧", "天真"],
        [PersonaIds.Needy] = ["黏人", "爱撒娇", "亲昵"],

        [PersonaIds.Hypersexual] = ["好动", "精力充沛", "不知疲倦"],
        [PersonaIds.Sensitive] = ["怕痒", "敏感", "心软"],
        [PersonaIds.Enduring] = ["坚韧", "顽强", "有毅力"],
        [PersonaIds.MultiOrgasmic] = ["容易兴奋", "热情", "明快"],
        [PersonaIds.Edger] = ["耐心", "沉着", "细心"],
        [PersonaIds.Messy] = ["邋遢", "无忧无虑", "不拘小节"],
        [PersonaIds.AttentionSeeker] = ["大嗓门", "讨人喜欢", "爱出风头"],
        [PersonaIds.Clingy] = ["黏人", "有爱心", "形影不离"],
        [PersonaIds.QuickLearner] = ["机敏", "明快", "反应快"],
        [PersonaIds.Fertile] = ["健康", "红润", "强壮"],
        [PersonaIds.Virile] = ["健壮", "勇敢", "强壮"],
        [PersonaIds.Greedy] = ["贪心", "胃口好", "要求高"],
        [PersonaIds.Thrifty] = ["细心", "整洁", "懂事"],
        [PersonaIds.Lightweight] = ["贪睡", "娇小", "浅眠"],
    };

    /// For a parent whose personality can't be read.
    public static readonly IReadOnlyList<string> General = ["神秘", "野性", "眼眸深邃", "幸运", "任性", "性情温和"];

    /// The words for a personality or trait id; empty for one this version doesn't know.
    public static IReadOnlyList<string> Of(string? id) => id is not null && Words.TryGetValue(id, out var words) ? words : [];

    /// What one parent can pass on: their personality's words and each trait's, or the general ones.
    public static IReadOnlyList<string> Pool(string? personality, IEnumerable<string>? traits)
    {
        var pool = Of(personality).Concat((traits ?? []).SelectMany(Of)).Distinct().ToList();
        return pool.Count > 0 ? pool : General;
    }

    /// A third trait for a pregnancy that was doted on: one of the general ones the child doesn't have yet.
    public static void AddThird(Random random, ChildRecord child)
    {
        var free = General.Where(w => !child.Traits.Contains(w)).ToList();
        if (free.Count > 0) child.Traits.Add(free[random.Next(free.Count)]);
    }

    /// The children of one conception: one, or twins at the given chance, each with a word from each side.
    public static List<ChildRecord> Roll(Random random, double twinChance, IReadOnlyList<string> mother, IReadOnlyList<string> father)
    {
        var count = random.NextDouble() < twinChance ? TwinCount : 1;
        var children = new List<ChildRecord>();
        for (var i = 0; i < count; i++)
        {
            var hers = mother[random.Next(mother.Count)];
            // Two different words where the father's side has one to give.
            var others = father.Where(w => w != hers).ToList();
            var his = others.Count > 0 ? others[random.Next(others.Count)] : father[random.Next(father.Count)];
            children.Add(new ChildRecord { Traits = hers == his ? [hers] : [hers, his] });
        }
        return children;
    }
}
