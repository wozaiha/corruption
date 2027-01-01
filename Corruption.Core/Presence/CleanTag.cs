using System.Globalization;

namespace Corruption.Core;

public enum CleanPart { Face, Chest, Belly, Back, Butt, Arms, Legs, Front, Rear }
public enum CleanResult { Ask, Done, Empty, Declined, Unavailable }

/// Short-lived, addressed SimpleHeels messages. Receipts share only what was removed and whether more remains.
public readonly record struct CleanTag(string Target, long Id, CleanPart Part, CleanResult Result, float Removed = 0, bool More = false)
{
    public const string AskKey = "CorruptionClean";
    public const string ReplyKey = "CorruptionCleanReply";
    public bool Inside => Part is CleanPart.Front or CleanPart.Rear;
    public DateTime Until => new DateTime(Id, DateTimeKind.Utc).AddSeconds(Result == CleanResult.Ask ? 15 : 25);
    public string Summary => $"{Name(Part)}已清理 {Removed:0.##} {(Inside ? "单位" : "分")}，{(More ? "仍有残留" : "该部位已清空")}。";

    public string Format()
    {
        var tag = FormattableString.Invariant($"C1|{Target}|{Id}|{(int)Part}|{(int)Result}");
        return Result == CleanResult.Done
            ? tag + FormattableString.Invariant($"|{(Removed is > 0 and < .01f ? .01f : Removed):0.##}|{(More ? 1 : 0)}") : tag;
    }

    public static CleanTag? Parse(string? text, DateTime now)
    {
        if (text is not { Length: <= 44 }) return null;
        var fields = text.Split('|');
        if (fields is not ["C1", var target, var id, var part, var result, ..]
            || !BondHashes.IsHash(target) || !long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
            || ticks > now.Ticks + 5 * TimeSpan.TicksPerSecond || ticks <= now.Ticks - 25 * TimeSpan.TicksPerSecond
            || !byte.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var p) || p > (int)CleanPart.Rear
            || !byte.TryParse(result, NumberStyles.None, CultureInfo.InvariantCulture, out var r) || r > (int)CleanResult.Unavailable)
            return null;
        var tag = new CleanTag(target, ticks, (CleanPart)p, (CleanResult)r);
        if (now >= tag.Until) return null;
        if (tag.Result != CleanResult.Done) return fields.Length == 5 ? tag : null;
        if (fields.Length != 7 || fields[6] is not ("0" or "1")
            || !float.TryParse(fields[5], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var removed)
            || !float.IsFinite(removed) || removed <= 0
            || (tag.Inside ? removed > 50 : removed > 53 || removed != MathF.Truncate(removed))) return null;
        return tag with { Removed = removed, More = fields[6] == "1" };
    }

    public static string Name(CleanPart part) => part switch
    {
        CleanPart.Face => "面部", CleanPart.Chest => "胸部", CleanPart.Belly => "腹部",
        CleanPart.Back => "背部", CleanPart.Butt => "臀部", CleanPart.Arms => "手臂",
        CleanPart.Legs => "腿部", CleanPart.Front => "前穴", CleanPart.Rear => "后穴", _ => "未知"
    };
}
