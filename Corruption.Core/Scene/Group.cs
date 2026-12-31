using System.Numerics;

namespace Corruption.Core;

/// Who takes part in a scene beyond the pair, and what a group is worth.
public static class GroupCheck
{
    /// Another player with Corruption counts once they're in a known act, not paused, and right beside the local
    /// character or their partner. <paramref name="distanceToPartner"/> is null when it can't be measured.
    public static bool IsParticipant(PresenceTag tag, double distanceToMe, double? distanceToPartner, Balance b)
        => tag.Pose is not null && !tag.Paused
           && (distanceToMe <= b.SceneRangeYalms || distanceToPartner is { } d && d <= b.SceneRangeYalms);

    /// A scene is a group scene from three.
    public const int GroupFrom = 3;

    /// Each participant beyond the pair adds to a tick, up to the cap. 1 for a pair.
    public static double Factor(int participants, Balance b)
        => Math.Min(b.GroupFactorCap, 1 + b.XpPerGroupMember * Math.Max(0, participants - 2));
}

/// Several players nearby climaxing together. Each client decides for itself from the climax counts it sees.
public sealed class SharedMoment
{
    private readonly List<(string Key, DateTime At)> rises = [];
    private DateTime? own;

    /// A nearby player's climax count went up.
    public void NoteRise(string key, DateTime now) => rises.Add((key, now));

    /// The local character climaxed in a scene with a partner. One moment at a time.
    public void OwnClimax(DateTime now) => own ??= now;

    /// Once the window after the local climax has passed: how many others climaxed within it, before or after. Null
    /// while there's nothing to settle.
    public int? Settle(DateTime now, double windowSeconds)
    {
        rises.RemoveAll(r => (now - r.At).TotalSeconds > windowSeconds * 2 + 5);
        if (own is not { } mine || (now - mine).TotalSeconds < windowSeconds) return null;
        own = null;
        return rises.Where(r => Math.Abs((r.At - mine).TotalSeconds) <= windowSeconds)
            .Select(r => r.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count();
    }

    public void Reset()
    {
        rises.Clear();
        own = null;
    }
}

public sealed partial class SceneEngine
{
    private readonly HashSet<string> groupKeys = new(StringComparer.OrdinalIgnoreCase);
    public int GroupSize => verified && !solo ? groupKeys.Count + 2 : 0;
    public bool IsGroupScene => GroupSize >= GroupCheck.GroupFrom;
    public bool IsParticipant(string name, string world) => IsGroupScene && groupKeys.Contains($"{name}@{world}");

    private void UpdateGroup(in SceneSample sample, VisiblePlayer? primary)
    {
        groupKeys.Clear();
        if (!verified || solo || primary is not { } partner) return;

        foreach (var player in sample.Visible)
        {
            double? distance = partner.Position is { } p && player.Position is { } at ? Vector3.Distance(p, at) : null;
            if (GroupCheck.IsParticipant(player.Tag, player.Distance, distance, balance))
                groupKeys.Add(player.Player.Key);
        }
        // Live links are already filtered for range, character eligibility and pause by the bridge.
        if (sample.Slappy?.LinkedPlayers is { } linked)
            foreach (var player in linked) groupKeys.Add(player.Key);
        groupKeys.Remove(partner.Player.Key);
        if (sample.SelfKey != null) groupKeys.Remove(sample.SelfKey);
    }

    // Keep these separate from the partner credits used by Slappy's layer detection.
    private readonly List<(string Key, DateTime At)> groupCredits = [];

    private bool ClimaxOnCooldown(DateTime now, string key)
    {
        groupCredits.RemoveAll(c => (now - c.At).TotalSeconds >= Math.Max(60, balance.PartnerClimaxLimitSeconds));
        return lastClimaxCredit.TryGetValue(key, out var last) && (now - last).TotalSeconds < balance.PartnerClimaxLimitSeconds
            || groupCredits.Any(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase)
                && (now - c.At).TotalSeconds < balance.PartnerClimaxLimitSeconds);
    }

    private void CreditParticipantClimax(DateTime now, PeerRecord peer)
    {
        if (lastTickPartner is null || (now - lastTickUtc).TotalSeconds > balance.PartnerClimaxRecencySeconds) return;
        if (ClimaxOnCooldown(now, peer.Key) || groupCredits.Count(c => (now - c.At).TotalSeconds < 60) >= balance.GroupClimaxesPerMinute) return;

        groupCredits.Add((peer.Key, now));
        save.GroupClimaxes++;
        if (tally is not null) tally.GroupClimaxes++;
        GiveXp(balance.ClimaxXp * (ModifierBook.For(save).PartnerClimaxShare ?? balance.PartnerClimaxShare) * balance.GroupClimaxShare);
        host.Notify($"{peer.Name} 在你身边高潮了。");
    }

    private readonly SharedMoment shared = new();

    /// Twenty seconds after the local climax: enough others climaxing around it makes a shared moment.
    private void SettleSharedMoment(DateTime now)
    {
        if (shared.Settle(now, balance.SharedMomentSeconds) is not { } others || others < balance.SharedMomentMinOthers) return;
        save.SharedMoments++;
        save.PeakShared = Math.Max(save.PeakShared, others);
        if (tally is not null) tally.SharedMoments++;
        var message = $"你与另外 {others} 人共同高潮。";
        var pays = !save.Paused && (now - save.LastSharedPaidUtc).TotalMinutes >= balance.SharedMomentGapMinutes;
        if (pays)
        {
            save.LastSharedPaidUtc = now;
            var sins = (int)balance.SharedMomentSins;
            GiveXp(balance.SharedMomentXp * Math.Min(others, balance.SharedMomentMaxOthers));
            Sins.Earn(save.Wallet, sins);
            host.Notify($"{message}+{sins} 罪币。");
        }
        else host.Notify(message);
        host.SaveProgress();
    }
}
