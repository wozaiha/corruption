namespace Corruption.Core;

/// The title and description of the two Cummy statuses Corruption shows through Moodles: layers worn, and creampies.
/// They get lewder as the character gets messier, and never name a partner, since Moodles show to everyone synced.
public static class CumStatusText
{
    /// By the number of layer stages worn: Marked (1), Glazed (2-4), Cum-Painted (5-9), Cum-Soaked (10 or more).
    public static (string Title, string Description) Layers(int stages) => Math.Max(1, stages) switch
    {
        // 1 => ("Marked", "A fresh, sticky load clings to their skin."),
        1 => ("留下印记", "一层新鲜黏稠的体液附着在肌肤上。"),
        // var n and <= 4 => ("Glazed", $"Glazed with {n} warm, sticky loads, still glistening."),
        var n and <= 4 => ("湿润覆体", $"肌肤上覆着 {n} 层温热黏滑的体液，仍泛着光。"),
        // var n and <= 9 => ("Cum-Painted", $"Painted in {n} thick loads. They've clearly been used."),
        var n and <= 9 => ("体液涂身", $"身上涂满了 {n} 层浓稠的体液，一看就知道被人玩过了。"),
        // var n => ("Cum-Soaked", $"Soaked in {n} loads head to toe, a dripping, well-used mess."),
        var n => ("浑身湿透", $"从头到脚都被 {n} 层体液浸透了，浑身还在滴，显然被玩得一塌糊涂。"),
    };

    /// By the dripping holes, as MoodlesPlan's mask: pussy, ass, or both.
    public static (string Title, string Description) Creampie(int holes) => holes switch
    {
        // MoodlesPlan.DrippingPussy => ("Creampied", "Their pussy was just filled, and a thick, warm load keeps seeping out."),
        MoodlesPlan.DrippingPussy => ("阴道内射", "刚被内射，体液仍在流出。"),
        // MoodlesPlan.DrippingAss => ("Ass Creampied", "Their ass was just filled, and cum keeps trickling out of it."),
        MoodlesPlan.DrippingAss => ("肛内射精", "刚被肛内射精，体液仍在流出。"),
        // _ => ("Double Creampied", "Stuffed in both holes, with cum leaking from their pussy and their ass."),
        _ => ("双穴内射", "两个部位均在滴漏。"),
    };
}
