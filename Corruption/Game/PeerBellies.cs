using System;
using System.Collections.Generic;
using Corruption.Core;
using Dalamud.Game.ClientState.Objects.SubKinds;

namespace Corruption.Game;

// Each peer owns its pose history. Revalidate object slots before every
// native access, including after the downstream render hooks have run.
internal sealed class PeerBellies
{
    private sealed class Peer(IPlayerCharacter pc)
    {
        internal readonly int Index = pc.ObjectIndex;
        internal readonly uint Id = pc.EntityId;
        internal readonly nint Address = pc.Address;
        internal readonly BellyOutfit Outfit = new();
        internal readonly BellyRig Rig = new(pc.ObjectIndex, pc.EntityId);
        internal BellyTag Tag;
        internal bool Wanted, Active, Captured, Failed;
        internal bool Valid => Plugin.ObjectTable[Index] is IPlayerCharacter current &&
            current.EntityId == Id && current.Address == Address && current.Address != Plugin.ObjectTable.LocalPlayer?.Address;
    }

    private readonly List<Peer> peers = [];
    internal int Count => peers.Count;
    internal int Applied { get; private set; }
    internal void BeginSample()
    {
        foreach (var peer in peers) peer.Wanted = false;
    }

    internal void See(IPlayerCharacter pc, BellyTag tag, bool receiving)
    {
        var peer = peers.Find(p => p.Id == pc.EntityId && p.Address == pc.Address && p.Index == pc.ObjectIndex);
        if (peer == null)
        {
            peer = new Peer(pc);
            peers.Add(peer);
        }
        peer.Wanted = true;
        peer.Tag = tag;
        peer.Rig.Tuning = tag.Tuning;
        peer.Rig.Keep = receiving ? BellyPulse.Keep(tag.Progress) : 1;
    }

    internal void Update(bool visible)
    {
        if (peers.Count == 0) return;
        for (int i = peers.Count - 1; i >= 0; --i)
        {
            var peer = peers[i];
            if (!peer.Valid || (!peer.Wanted && !peer.Rig.Pending))
            {
                peers.RemoveAt(i);
                if (peers.Count == 0) Applied = 0;
                continue;
            }
            peer.Active = false;
            if (!visible || !peer.Wanted || peer.Failed) continue;
            peer.Outfit.Update(peer.Address);
            peer.Rig.Analysis = peer.Outfit.Result;
            peer.Active = peer.Rig.Analysis != null;
        }
    }

    internal void Apply(bool restore = false)
    {
        Applied = 0;
        foreach (var peer in peers)
        {
            peer.Captured = false;
            try
            {
                if (!peer.Valid) continue;
                if (restore || !peer.Wanted || !peer.Active || peer.Failed)
                {
                    if (peer.Rig.Pending) peer.Rig.Restore(peer.Address);
                    continue;
                }
                peer.Captured = peer.Rig.Apply(peer.Address, peer.Tag.Progress);
                if (peer.Captured) Applied++;
            }
            catch (Exception ex) { Fail(peer, ex); }
        }
    }

    internal void Capture()
    {
        foreach (var peer in peers)
        {
            if (!peer.Captured) continue;
            peer.Captured = false;
            try { peer.Rig.Capture(peer.Address); }
            catch (Exception ex) { Fail(peer, ex); }
        }
    }

    private static void Fail(Peer peer, Exception ex)
    {
        if (!peer.Failed) Plugin.Log.Warning(ex, "Peer belly rendering disabled for this actor");
        peer.Failed = true;
    }
}
