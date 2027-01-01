using System;
using Corruption.Core;
using Dalamud.Interface;

namespace Corruption.Windows;

/// How each item looks in the Shop and on the HUD.
public static class ItemIcons
{
    public static FontAwesomeIcon Of(string id) => id switch
    {
        ItemIds.Aphrodisiac => FontAwesomeIcon.Fire,
        ItemIds.NumbingBalm => FontAwesomeIcon.Snowflake,
        ItemIds.LustIncense => FontAwesomeIcon.Wind,
        ItemIds.Perfume => FontAwesomeIcon.Eye,
        ItemIds.FatigueSalve => FontAwesomeIcon.Leaf,
        ItemIds.AfterglowWine => FontAwesomeIcon.GlassCheers,
        ItemIds.HairTrigger => FontAwesomeIcon.Bolt,
        ItemIds.CumMagnet => FontAwesomeIcon.Magnet,
        ItemIds.StreakCharm => FontAwesomeIcon.CalendarCheck,
        ItemIds.FertilityCharm => FontAwesomeIcon.Seedling,
        ItemIds.VirilityTonic => FontAwesomeIcon.Flask,
        ItemIds.Contraceptive => FontAwesomeIcon.Ban,
        ItemIds.MorningAfter => FontAwesomeIcon.Sun,
        ItemIds.HormoneTea => FontAwesomeIcon.MugHot,
        ItemIds.SwiftLabour => FontAwesomeIcon.Forward,
        ItemIds.CheckUp => FontAwesomeIcon.Stethoscope,
        ItemIds.CravingTreat => FontAwesomeIcon.Cookie,
        ItemIds.Toy => FontAwesomeIcon.Magic,
        ItemIds.DoNotDisturb => FontAwesomeIcon.DoorClosed,
        ItemIds.VanityMirror => FontAwesomeIcon.Eye,
        ItemIds.StudsDraught => FontAwesomeIcon.Flask,
        ItemIds.SecondWind => FontAwesomeIcon.Wind,
        ItemIds.DoubleDose => FontAwesomeIcon.Forward,
        ItemIds.RutTonic => FontAwesomeIcon.Bolt,
        ItemIds.AfterglowCandle => FontAwesomeIcon.Fire,
        _ => FontAwesomeIcon.Gem,
    };

    /// "12m left", "2 uses left".
    public static string Remaining(ActiveEffect effect, DateTime now)
        => effect.UntilUtc is { } until
            ? $"剩余 {ProfileTimers.Describe(until - now)}"
            : effect.UsesLeft == 1 ? "剩余 1 次" : $"剩余 {effect.UsesLeft} 次";

    public static string Lasts(ItemDef item) => item.Kind switch
    {
        ItemKind.Timed => item.Duration is { TotalHours: >= 1 } d ? $"{d.TotalHours:0} 小时" : $"{item.Duration?.TotalMinutes:0} 分钟",
        ItemKind.Counted => item.Uses == 1 ? "1 次" : $"{item.Uses} 次",
        _ => "立即",
    };
}
