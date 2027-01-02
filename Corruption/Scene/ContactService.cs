using System;
using System.Diagnostics;
using System.Linq;
using Corruption.Core;
using Corruption.Game;
using Dalamud.Game.ClientState.Objects.SubKinds;

namespace Corruption.Scene;

/// Follows contact with the scene partner from both skeletons, 20 times a second during a verified duo scene and never
/// otherwise. Only read here: nothing about it leaves this client.
public sealed class ContactService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(50);

    internal StableOpening Outgoing { get; } = new();
    private readonly ContactTracker tracker = new();
    private readonly LiveBones own = new();
    private readonly LiveBones theirs = new();
    private DateTime next = DateTime.MinValue;
    private uint partnerId;
    private SlappyTargets? lastTargets;

    /// The scene partner's entity id, from the last sample, or 0 when there's no verified scene with one.
    public uint PartnerId
    {
        get => partnerId;
        set
        {
            if (partnerId == value) return;
            partnerId = value;
            Outgoing.Observe(DateTime.MinValue, null);
#if DEBUG
            RawContact = null;
#endif
            tracker.Reset();
        }
    }

    internal string FitStatus => $"自己 {own.Fit.Source}　搭档 {theirs.Fit.Source}";
    internal void FitSnapshot(IPlayerCharacter player, System.Collections.Generic.Dictionary<string, System.Numerics.Vector3> bones)
    {
        if (player.EntityId == partnerId) theirs.Fit.Apply(player.Address, bones);
        else if (player.EntityId == Plugin.ObjectTable.LocalPlayer?.EntityId) own.Fit.Apply(player.Address, bones);
    }

    public ContactState State => tracker.State;
#if DEBUG
    public bool CompareBones { get; set; }
    public Contact? RawContact { get; private set; }
#endif

    /// What one reading costs, averaged, for the Debug page.
    public double AverageMilliseconds { get; private set; }

    public void Update(DateTime now, SceneEngine engine, SlappyTargets? targets)
    {
        if (partnerId == 0 || !engine.IsVerified || engine.IsSolo)
        {
            if (tracker.State != ContactState.None) tracker.Reset();
            return;
        }
        if (now < next) return;
        next = now + Interval;

        // A switch of direction or opening is not a momentary loss of bone tracking.
        var active = targets is { HasOpening: true } ? targets : null;
        if (active != lastTargets)
        {
            if (lastTargets is null || active is null || !lastTargets.Links.SequenceEqual(active.Links))
                tracker.Reset();
            lastTargets = active;
        }
#if DEBUG
        RawContact = null;
#endif
        var started = Stopwatch.GetTimestamp();
        if (Plugin.ObjectTable.LocalPlayer is { } me && Plugin.ObjectTable.SearchByEntityId(partnerId) is IPlayerCharacter partner
            && engine.Status.Partner is { } record && own.Read(me, now, active != null) && theirs.Read(partner, now, active != null))
        {
            var outgoing = engine.AnimationPartner?.Key == record.Key && !theirs.Fit.Pending
                ? ContactAim.Choose(ContactAim.Readings(own.Lookup, theirs.Lookup,
                    ContactAim.Openings(engine.BodyOf(record)?.Anatomy ?? Anatomy.NotSet, engine.Save.OwnAnatomy, own.Lookup)), requireClear: true)
                : null;
            Outgoing.Observe(now, outgoing?.Opening);
            var (contact, readable) = ContactAim.Between(own.Lookup, engine.Save.OwnAnatomy, theirs.Lookup, engine.BodyOf(record)?.Anatomy ?? Anatomy.NotSet, targets, tracker.State.Contact);
#if DEBUG
            if (CompareBones)
                RawContact = active is null ? contact : ContactAim.Between(own.Lookup, engine.Save.OwnAnatomy, theirs.Lookup,
                    engine.BodyOf(record)?.Anatomy ?? Anatomy.NotSet).Contact;
#endif
            tracker.Update(now, contact, readable);
        }
        // Not drawn right now: no contact, but the bodies may well be readable again in a moment.
        else
        {
            Outgoing.Observe(now, null);
            tracker.Update(now, null);
        }
        AverageMilliseconds += (Stopwatch.GetElapsedTime(started).TotalMilliseconds - AverageMilliseconds) * 0.05;
    }
}
