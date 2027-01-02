namespace Corruption.Core;

public enum MoodleType { Positive = 0, Negative = 1, Special = 2 }

public sealed record MoodleDefinition(int[] Icons, string Vfx, MoodleType Type, string Title = "",
    string Description = "", string? ItemId = null);

public static class MoodleCatalog
{
    // Basenames under vfx/common/eff. Empty would let Moodles derive an unrelated hit effect from the icon.
    private const string Heart = "mji_mark03h";
    private const string Sparkle = "dk05ht_glnt0t";
    private const string Blossom = "itm_skhana0f";
    private const string Plum = "itm_umhana0f";
    private const string AbdominalRing = "comp_popf";
    private const string Buff = "dk05th_stup0t";
    private const string Debuff = "dk05th_stdn0t";

    public static readonly IReadOnlyDictionary<MoodleKind, MoodleDefinition> All =
        new Dictionary<MoodleKind, MoodleDefinition>
        {
            [MoodleKind.Aroused] = new([214889, 214139, 215977], Heart, MoodleType.Special),
            [MoodleKind.Marked] = new([215007, 214138, 215569], "dk07ht_wat0c", MoodleType.Special),
            [MoodleKind.Watched] = new([215986, 215657, 215026], Sparkle, MoodleType.Positive,
                "被人注视", "隐约感受到来自旁人的目光。"),
            [MoodleKind.Bonded] = new([215827, 215113, 213713], Heart, MoodleType.Positive,
                "伴侣羁绊", "正与结下羁绊的伴侣共度亲密时光。"),
            [MoodleKind.Refractory] = new([215044, 214888, 215013], "dk05ht_slet0t", MoodleType.Negative,
                "不应期", "高潮的余韵尚未散去，身体还需要一点时间恢复。"),
            [MoodleKind.Fading] = new([214735, 215108, 215466], Debuff, MoodleType.Negative,
                "堕落消退", "许久未曾放纵，堕落的印记正渐渐淡去。"),
            [MoodleKind.Fertile] = new([212586, 215125, 215071], "ev_cure_hit0f", MoodleType.Special,
                "易孕期", "正值易孕期，比平时更容易受孕。"),
            [MoodleKind.Pregnant] = new([215861, 215101, 212632], Plum, MoodleType.Positive),
            [MoodleKind.Craving] = new([215153, 214147, 215459], Heart, MoodleType.Special,
                "渴求", "今天格外渴望亲近，盼着这份心愿能得到满足。"),
            [MoodleKind.Unsatisfied] = new([215576, 215862, 215235], Debuff, MoodleType.Negative,
                "欲求不满", "昨天的渴求未能满足，心里仍有些空落落的。"),
            [MoodleKind.Recovering] = new([212626, 214345, 229930], AbdominalRing, MoodleType.Positive,
                "产后恢复", "分娩过后，身体正在慢慢恢复。"),
            [MoodleKind.Lactating] = new([215828, 215696], "dk05ht_tel0h", MoodleType.Positive,
                "泌乳中", "产后开始泌乳，胸前渐渐有了些许胀意。\n比平时更容易兴奋。"),
            [MoodleKind.InLabour] = new([215101, 212632], AbdominalRing, MoodleType.Special,
                "即将分娩", "阵痛一阵紧过一阵，腹中的孩子就要出生了。"),
            [MoodleKind.Queasy] = new([215603, 215004], "dk05ht_sles0t", MoodleType.Negative,
                "孕吐", "平日里喜欢的气味，如今也会惹得胃里一阵翻腾。"),
            [MoodleKind.Settled] = new([214763, 213912, 212626], "ev_cure_hit0f", MoodleType.Positive,
                "孕吐缓解", "胸口的闷意渐渐散去，终于又有了些亲近的兴致。\n今日余下的时间里，兴奋速度略有加快。"),
            [MoodleKind.Aching] = new([216404, 215190], "mon_dpop001f", MoodleType.Negative,
                "胀痛", "积得太久的乳汁让双乳隐隐作痛，连衣料的摩擦也令人难受。\n排乳前，兴奋速度有所减缓。"),
            [MoodleKind.Charging] = new([214278, 215507], Buff, MoodleType.Special,
                "蓄力中", "越是克制，心底的渴望便越是强烈。\n高潮时依照蓄力程度获得额外经验和罪币。"),
            [MoodleKind.Charged] = new([215864, 214845, 219901], "classchng_sp1t", MoodleType.Special,
                "满蓄力", "一再压抑的渴望已到了极限，几乎再也按捺不住。\n此时达到高潮，经验翻倍并额外获得罪币。"),
            [MoodleKind.OnStage] = new([214284, 216413, 213716], "cbbm_idle_sp_1c0m", MoodleType.Special,
                "表演中", "迎着众人的目光，尽情展示着自己的身姿。\n驻足观看的人也能获得旁观收益。"),
            [MoodleKind.Dripping] = new([215927, 215828, 215696], AbdominalRing, MoodleType.Special),

            [MoodleKind.Aphrodisiac] = new([215268], Heart, MoodleType.Positive, "燥热难耐",
                "一股燥热在体内蔓延，连轻微的触碰都变得格外鲜明。\n兴奋速度明显加快。", ItemIds.Aphrodisiac),
            [MoodleKind.NumbingBalm] = new([215307], "dk07ht_ice0c", MoodleType.Positive, "感官迟钝",
                "肌肤泛起微凉的酥麻感，身体对刺激的反应逐渐迟缓。\n兴奋速度减缓了许多。", ItemIds.NumbingBalm),
            [MoodleKind.LustIncense] = new([215147], Blossom, MoodleType.Positive, "情迷意乱",
                "甜腻的香气萦绕不散，令人不知不觉地沉醉其中。\n互动时获得的经验有所增加。", ItemIds.LustIncense),
            [MoodleKind.Perfume] = new([215193], Sparkle, MoodleType.Positive, "引人注目",
                "身上散发着难以抗拒的芬芳，吸引着周围的目光。\n结算时计入的旁观人数变成原来的两倍。", ItemIds.Perfume),
            [MoodleKind.FatigueSalve] = new([214989], "mon_pop001f", MoodleType.Positive, "身心舒畅",
                "清凉的药效渗入肌肤，积攒的疲惫随之消散。\n即使长时间重复同一动作也不会产生疲劳。", ItemIds.FatigueSalve),
            [MoodleKind.AfterglowWine] = new([216203], Buff, MoodleType.Positive, "微醺余韵",
                "酒意未散，心底的渴望便又悄悄燃了起来。\n下次高潮后，身体会比平时恢复得快许多。", ItemIds.AfterglowWine),
            [MoodleKind.HairTrigger] = new([215229], "dk07ht_ele0c", MoodleType.Positive, "一触即发",
                "紧绷的神经已接近极限，只需稍加刺激便可能到达高潮。\n主动高潮所需的兴奋度明显降低。", ItemIds.HairTrigger),
            [MoodleKind.CumMagnet] = new([215663], Heart, MoodleType.Positive, "奇妙引力",
                "仿佛有股奇妙的引力，让伴侣不由得想要靠近。\n伴侣高潮时，自己身上往往会多留下一处痕迹。", ItemIds.CumMagnet),
            [MoodleKind.StreakCharm] = new([216517], Buff, MoodleType.Positive, "余势未消",
                "护符仍在散发微光，短暂的懈怠尚可被原谅。\n即使中断一天，也能保住连续记录。", ItemIds.StreakCharm),
            [MoodleKind.FertilityCharm] = new([215716], Plum, MoodleType.Positive, "孕育之愿",
                "小腹传来阵阵暖意，身体正期待着新生命的降临。\n自身受孕的概率大幅提高。", ItemIds.FertilityCharm),
            [MoodleKind.VirilityTonic] = new([215713], Buff, MoodleType.Positive, "精力旺盛",
                "充沛的活力在体内涌动，浑身仿佛有着用不完的精力。\n使伴侣受孕的概率明显提高。", ItemIds.VirilityTonic),
            [MoodleKind.Contraceptive] = new([215316], "itm_antdbf0f", MoodleType.Positive, "安心时刻",
                "药效已在体内发挥作用，暂时可以将顾虑抛诸脑后。\n药效持续期间不会受孕。", ItemIds.Contraceptive),
            [MoodleKind.Toy] = new([215891], Heart, MoodleType.Positive, "隐秘的悸动",
                "隐秘而持续的刺激，让独处的时光多了几分躁动。\n独处时兴奋速度有所加快。", ItemIds.Toy),
            [MoodleKind.VanityMirror] = new([216504], Sparkle, MoodleType.Positive, "镜中迷情",
                "镜中的身影令人着迷，恍惚间仿佛正被谁注视着。\n独处时也会额外计入一位旁观者。", ItemIds.VanityMirror),
            [MoodleKind.StudsDraught] = new([215125], Buff, MoodleType.Positive, "雄风正盛",
                "咽下药剂，一股热流直往小腹沉去。\n主动内射获得的经验翻倍。", ItemIds.StudsDraught),
            [MoodleKind.SecondWind] = new([214345], "ev_cure_hit0f", MoodleType.Positive, "重振旗鼓",
                "余韵尚未散尽，身体又有了回应。\n主动内射时若处于不应期，消耗一次效果，立即结束不应期。", ItemIds.SecondWind),
            [MoodleKind.DoubleDose] = new([214845], "crabi_dbfr0c", MoodleType.Positive, "双倍剂量",
                "小腹沉甸甸的，仿佛积攒了双份的渴望。\n每次主动内射计作两次，所得经验翻倍。", ItemIds.DoubleDose),
            [MoodleKind.RutTonic] = new([215977], Heart, MoodleType.Positive, "余火未熄",
                "每次释放过后，体内的火反而烧得更旺。\n每次主动内射增加 15 点兴奋度。", ItemIds.RutTonic),
            [MoodleKind.AfterglowCandle] = new([215145], "fate_expb0f", MoodleType.Positive, "烛光摇曳",
                "柔和的烛光轻轻摇曳，独自一人也能尽享其中的欢愉。\n独自高潮时也能获得全额经验。", ItemIds.AfterglowCandle),
            [MoodleKind.Absolution] = new([215942], "itm_hane01f", MoodleType.Positive, "得以赦免",
                "过往的放纵得到了宽恕，时间也无法抹去堕落的印记。\n堕落程度暂时不会衰减，赦免结束后重新计算宽限期。"),
            [MoodleKind.Fatigue] = new([215649], "dk05ht_sles0t", MoodleType.Negative, "身心俱疲"),
        };

    public static readonly IReadOnlyDictionary<string, MoodleKind> Items = All
        .Where(p => p.Value.ItemId != null).ToDictionary(p => p.Value.ItemId!, p => p.Key);

    private static readonly Dictionary<MoodleKind, Guid> Ids = All.Keys.ToDictionary(
        kind => kind, kind => new Guid($"c0aa7105-0000-4c0e-9a11-{(int)kind + 1:x12}"));

    public static string VfxFor(MoodleKind kind, int level)
        => kind == MoodleKind.Lactating && level >= MoodlesPlan.MilkFull ? "cft_mseed1f" : All[kind].Vfx;

    public static Guid Id(MoodleKind kind) => Ids[kind];

#if DEBUG
    public static MoodleState Sample(MoodleKind kind, int level = 1)
    {
        if (All[kind].ItemId is { } id && ItemCatalog.Find(id) is { Kind: ItemKind.Counted } item)
            return new(item.Uses);
        return new(level);
    }
#endif

    public static (string Title, string Description) Text(MoodleKind kind, MoodleState state)
    {
        var def = All[kind];
        return kind switch
        {
            MoodleKind.Aroused => ($"性欲高涨 {Roman(state.Level)}", ArousalText(state.Level)),
            MoodleKind.Marked when state.Slappy => CumStatusText.Coverage(state.Level, state.Regions),
            MoodleKind.CumMagnet when state.Slappy => (def.Title,
                $"仿佛有股奇妙的引力，让伴侣不由得想要靠近。\n体表覆盖经验翻倍，任务额外计入一次。冷却期间不消耗。（剩余 {state.Level} 次）"),
            MoodleKind.Marked => CumStatusText.Layers(state.Level),
            MoodleKind.Lactating when state.Level >= MoodlesPlan.MilkFull => ("乳汁充盈", "双乳已被乳汁胀得沉甸甸的，稍一碰触便有些发紧。\n此时排乳可获得全额罪币奖励。"),
            MoodleKind.Dripping => CumStatusText.Creampie(state.Level),
            MoodleKind.Pregnant => ($"孕{(state.Level == 1 ? "早" : state.Level == 2 ? "中" : "晚")}期",
                MoodlesPlan.PregnantDescription(state.Father) + (state.Level switch
                {
                    1 => "身体刚开始有了细微的变化。",
                    2 => "腹部渐渐隆起。",
                    _ => "离分娩的日子越来越近了。",
                })),
            MoodleKind.Fatigue => (def.Title, FatigueText(state.Level)),
            _ when def.ItemId != null && ItemCatalog.Find(def.ItemId)?.Kind == ItemKind.Counted =>
                (def.Title, $"{def.Description}（剩余 {state.Level} 次）"),
            _ => (def.Title, def.Description),
        };
    }

    private static string Roman(int step) => step switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", _ => "V" };

    private static string ArousalText(int level) => level switch
    {
        1 => "心底泛起一丝悸动。",
        2 => "身上渐渐有了热意。",
        3 => "心跳加快，呼吸也渐渐急促。",
        4 => "浑身发烫，愈发难以平静。",
        _ => "每一次触碰都格外鲜明，几乎到了极限。",
    };

    private static string FatigueText(int level) => level switch
    {
        1 => "重复的动作逐渐失去了最初的新鲜感。\n互动时获得的经验略有减少。",
        2 => "熟悉的刺激已难以激起同样的兴致，身体渐渐感到疲惫。\n互动时获得的经验有所减少。",
        3 => "身体愈发沉重，原本令人愉悦的动作也开始变得乏味。\n互动时获得的经验减少了许多。",
        _ => "身心已近极限，重复的刺激只剩下难以忽视的疲惫。\n互动时获得的经验大幅减少。",
    };
}
