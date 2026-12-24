#if DEBUG
namespace Corruption.Core;

public sealed partial class SceneEngine
{
    // Direct edits skip the normal reward and shop paths.
    public void DebugSetLevel(int level)
    {
        save.Level = Math.Clamp(level, 1, balance.LevelCap);
        var required = Progression.XpToNext(save.Level, balance);
        if (save.Xp >= required) save.Xp = Math.Max(0, required - 1);
        Flush();
    }

    public void DebugSetXp(double xp)
    {
        if (!double.IsFinite(xp)) return;
        save.Xp = 0;
        Progression.AddXp(save, Math.Clamp(xp, 0, Progression.XpToNext(save.Level, balance)), balance);
        Flush();
    }

    public void DebugSetArousal(double value, DateTime now)
    {
        if (!double.IsFinite(value)) return;
        save.Arousal = Math.Clamp(value, 0, 100);
        save.ArousalAnchorUtc = now;
        Flush();
    }

    public void DebugSetStreak(int days, DateTime now)
    {
        save.StreakDays = Math.Max(0, days);
        save.LastSceneDayUtc = save.StreakDays == 0 ? default : now.Date;
        Flush();
    }

    public void DebugResetSolo(DateTime now)
    {
        SoloBook.Rollover(save, now);
        save.SoloSecondsToday = 0;
        Flush();
    }

    public void DebugClearFatigue()
    {
        fatigueAct = null;
        Status = Status with { Fatigue = 1 };
    }
}
#endif
