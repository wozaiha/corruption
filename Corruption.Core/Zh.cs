namespace Corruption.Core;

/// Display labels only. Keep save keys, enum values and IPC tokens independent of the UI language.
/// Adapted from the Simplified Chinese translation by Oishii Nana
/// (https://github.com/Oishii-Nana/Corruption-zh/tree/29d5fba35e02e0eb48e676cf1ddeeae15953fcc6).
public static class Zh
{
    public static string Stage(Tier value) => value switch
    {
        Tier.Pure => "纯洁", Tier.Curious => "好奇", Tier.Tempted => "动摇",
        Tier.Tainted => "染污", Tier.Corrupted => "腐化", Tier.Depraved => "沉沦",
        Tier.Fallen => "堕落者", _ => "未知",
    };
    public static Tier StageFromLabel(string label)
    {
        foreach (var stage in Enum.GetValues<Tier>())
            if (Stage(stage) == label) return stage;
        return Enum.TryParse<Tier>(label, out var original) ? original : Tier.Pure;
    }

    public static string Phase(CyclePhase value) => value switch
    {
        CyclePhase.Period => "经期", CyclePhase.Follicular => "卵泡期",
        CyclePhase.Fertile => "易孕期", CyclePhase.Ovulation => "排卵期",
        CyclePhase.Luteal => "黄体期", _ => "未知",
    };
    public static string Part(string part) => part.ToLowerInvariant() switch
    {
        "pussy" or "vagina" => "阴道", "ass" or "anus" => "肛门", "mouth" => "口腔",
        "face" => "面部", "chest" => "胸部", "stomach" => "腹部", "groin" => "下身",
        "back" => "背部", "butt" => "臀部", _ => part,
    };
}
