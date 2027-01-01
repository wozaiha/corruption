namespace Corruption.Core;

/// The title and description of the two Cummy statuses Corruption shows through Moodles: layers worn, and creampies.
/// They get lewder as the character gets messier, and never name a partner, since Moodles show to everyone synced.
public static class CumStatusText
{
    /// By the number of layer stages worn: Marked (1), Glazed (2-4), Cum-Painted (5-9), Cum-Soaked (10 or more).
    public static (string Title, string Description) Layers(int stages) => Math.Max(1, stages) switch
    {
        // 1 => ("Marked", "A fresh, sticky load clings to their skin."),
        1 => ("留下印记", "肌肤上还留着一层新鲜的体液。"),
        // var n and <= 4 => ("Glazed", $"Glazed with {n} warm, sticky loads, still glistening."),
        var n and <= 4 => ("湿润覆体", $"肌肤上覆着 {n} 层温热的体液，微微泛着光。"),
        // var n and <= 9 => ("Cum-Painted", $"Painted in {n} thick loads. They've clearly been used."),
        var n and <= 9 => ("体液涂身", $"身上已覆了 {n} 层体液，黏腻的痕迹随处可见。"),
        // var n => ("Cum-Soaked", $"Soaked in {n} loads head to toe, a dripping, well-used mess."),
        var n => ("浑身湿透", $"全身覆着 {n} 层体液，正顺着肌肤往下滴。"),
    };

    public static (string Title, string Description) Coverage(int tier, SkinRegion regions)
    {
        if (tier <= 0) return ("留下印记", "肌肤上还留着新鲜的体液。");
        var parts = new List<string>();
        if (regions.HasFlag(SkinRegion.Face)) parts.Add("面部");
        if (regions.HasFlag(SkinRegion.Torso)) parts.Add("躯干");
        Pair(SkinRegion.LeftArm, SkinRegion.RightArm, "臂");
        Pair(SkinRegion.LeftLeg, SkinRegion.RightLeg, "腿");
        var where = parts.Count == 0 ? "肌肤" : string.Join("、", parts);
        var text = tier switch
        {
            1 => "上还沾着几滴体液。",
            2 => "上依稀可见几道湿润的痕迹。",
            3 => "上覆着薄薄一层体液，微微泛着光。",
            4 => "上沾满了黏稠的体液，湿痕连成了一片。",
            _ => "已经湿透，体液正顺着肌肤往下滴。",
        };
        return (SkinCoverage.TierLabel(tier), where + text);

        void Pair(SkinRegion left, SkinRegion right, string limb)
        {
            if (regions.HasFlag(left | right)) parts.Add("双" + limb);
            else if (regions.HasFlag(left)) parts.Add("左" + limb);
            else if (regions.HasFlag(right)) parts.Add("右" + limb);
        }
    }

    /// By the dripping holes, as MoodlesPlan's mask: pussy, ass, or both.
    public static (string Title, string Description) Creampie(int holes) => holes switch
    {
        // MoodlesPlan.DrippingPussy => ("Creampied", "Their pussy was just filled, and a thick, warm load keeps seeping out."),
        MoodlesPlan.DrippingPussy => ("阴道内射", "仍有体液从阴道缓缓流出。"),
        // MoodlesPlan.DrippingAss => ("Ass Creampied", "Their ass was just filled, and cum keeps trickling out of it."),
        MoodlesPlan.DrippingAss => ("肛内射精", "仍有体液从肛门缓缓流出。"),
        // _ => ("Double Creampied", "Stuffed in both holes, with cum leaking from their pussy and their ass."),
        _ => ("双穴内射", "两个部位都还有体液缓缓流出。"),
    };
}
