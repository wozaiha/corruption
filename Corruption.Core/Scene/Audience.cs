using System.Numerics;

namespace Corruption.Core;

/// The fixed rules of watching a performer who's on stage.
public static class AudienceCheck
{
    /// On stage and in a known act, not paused.
    public static bool IsPerforming(bool onStage, PresenceTag tag) => onStage && tag.Pose is not null && !tag.Paused;

    /// The watcher's own view of it: the performer is their target and near, or close by and they face them. The same
    /// shape a scene uses to count its watchers, from the other side.
    public static bool IsWatching(Vector3 me, float myRotation, bool targetsPerformer, Vector3 performer, Balance b)
        => WatcherCheck.IsWatching(me, myRotation, targetsPerformer, performer, b);
}

/// One character's audience time today.
public static class AudienceBook
{
    /// The most performers remembered, as hashes.
    public const int MaxPerformers = 500;

    public static void Rollover(CharacterSave save, DateTime now)
    {
        var today = DateOnly.FromDateTime(now.ToLocalTime());
        if (save.AudienceLocalDay == today) return;
        save.AudienceLocalDay = today;
        save.AudienceSecondsToday = 0;
    }

    public static double SecondsLeft(CharacterSave save, DateTime now, Balance b)
    {
        Rollover(save, now);
        return Math.Max(0, b.AudienceDailyMinutes * 60 - save.AudienceSecondsToday);
    }

    /// Another second in the audience that earns.
    public static void Spend(CharacterSave save, DateTime now, double seconds = 1)
    {
        Rollover(save, now);
        save.AudienceSecondsToday += seconds;
        save.AudienceSeconds += seconds;
    }
}

/// Who the local character is watching from the audience, and the earning time left today.
public readonly record struct AudienceStatus(PeerRecord Performer, double SecondsLeft);
