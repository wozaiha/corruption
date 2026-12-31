using System.Numerics;

namespace Corruption.Core;

/// One body entering another: which opening, how deep as a fraction of the shaft, and how far the opening sits from it.
public readonly record struct Entry(string Opening, float Depth, float Distance);

/// What two scene partners' bodies are doing now. Entering is true when the local character is the one entering.
public readonly record struct Contact(bool Entering, string Opening, double Depth)
{
    public bool Estimated { get; init; }
    /// The other opening used for a depth estimate. Opening stays the one linked by Slappy.
    public string? BorrowedFrom { get; init; }
}

/// Where a shaft goes in, from both skeletons' bones. The depth idea, a fraction of the shaft past the opening, is as in
/// Entwine; nothing here moves a bone.
public static class ContactAim
{
    /// The third opening, which Cummy has no name for.
    public const string Mouth = "mouth";

    /// How far the shaft's direction may be from straight into the body, so one lying across the outside doesn't count.
    public const float MaxAngleDegrees = 60;

    /// Less of the shaft than this past the opening is still outside it.
    public const float MinDepth = 0.03f;

    private static readonly string[] Hips = ["j_kosi"];
    private static readonly string[] Head = ["j_kao"];

    /// An opening measured against the shaft: how far it is from it, how much of the shaft is past it, and the angle
    /// between the shaft and the way in (null when the body has no bone to tell by).
    public readonly record struct Reading(string Opening, float Distance, float Depth, float? Angle)
    {
        public bool IsInside => Distance <= ShotAim.InsideRadius && Depth >= MinDepth && Angle is <= MaxAngleDegrees;
    }

    /// Every opening among <paramref name="openings"/> the receiver's bones have, against the giver's shaft. Empty without
    /// a shaft: both its tip and base, far enough apart not to be a collapsed, hidden one.
    public static List<Reading> Readings(ShotAim.BoneLookup giver, ShotAim.BoneLookup receiver, IEnumerable<string> openings)
    {
        var readings = new List<Reading>();
        if (ShotAim.PenisTipPoint(giver) is not { } tip || ShotAim.PenisBasePoint(giver) is not { } root) return readings;
        var shaft = tip - root;
        var length = shaft.Length();
        if (length < ShotAim.MinShaft) return readings;

        foreach (var opening in openings)
        {
            if (PointOf(receiver, opening) is not { } at) continue;
            var along = Math.Clamp(Vector3.Dot(at - root, shaft) / (length * length), 0, 1);
            float? angle = null;
            if (receiver(opening == Mouth ? Head : Hips) is { } inward && (inward - at).Length() is > 1e-4f and var reach)
                angle = MathF.Acos(Math.Clamp(Vector3.Dot(shaft, inward - at) / (length * reach), -1, 1)) * 180 / MathF.PI;
            readings.Add(new Reading(opening, Vector3.Distance(at, root + shaft * along), 1 - along, angle));
        }
        return readings;
    }

    // Use a small hysteresis only between front and rear, never for the mouth.
    public const float TieDistance = .005f;

    public static Entry? Choose(IReadOnlyList<Reading> readings, string? previous = null, bool requireClear = false)
    {
        Entry? best = null;
        foreach (var r in readings)
        {
            if (!r.IsInside) continue;
            if (best is null || r.Distance < best.Value.Distance) best = new(r.Opening, r.Depth, r.Distance);
        }
        if (best is not { } hit || hit.Opening == Mouth) return best;
        foreach (var other in readings)
        {
            if (other.Opening == hit.Opening || other.Opening == Mouth || other.Depth < MinDepth
                || other.Distance > ShotAim.InsideRadius || other.Angle is not <= MaxAngleDegrees + 5) continue;
            if (other.Distance + .01f < hit.Distance) return new(other.Opening, other.Depth, other.Distance);
            if (MathF.Abs(other.Distance - hit.Distance) > TieDistance) continue;
            if (requireClear) return null;
            if (other.Opening == previous && other.IsInside) return new(other.Opening, other.Depth, other.Distance);
        }
        return best;
    }

    /// The opening the shaft has gone into, the nearest when several qualify, or null.
    public static Entry? Find(ShotAim.BoneLookup giver, ShotAim.BoneLookup receiver, IEnumerable<string> openings, string? previous = null)
        => Choose(Readings(giver, receiver, openings), previous);

    /// What a giver can enter on this receiver, by the creampie rules plus the mouth. Empty for a giver without a penis.
    /// With an anatomy left at Not set, the bones have to look like a shown penis: many bodies carry hidden ones.
    public static IReadOnlyList<string> Openings(Anatomy receiver, Anatomy giver, ShotAim.BoneLookup giverBones)
    {
        var shown = ShotAim.PenisTipPoint(giverBones) is not null && ShotAim.PenisLooksShown(giverBones);
        var holes = CreampieAim.Holes(receiver, giver, shown);
        return holes.Count == 0 ? [] : [.. holes, Mouth];
    }

    /// Contact between the local character and their partner, whichever way round. Readable is false when no contact could
    /// be seen at all, because neither body has what it takes to enter or the other has nothing to enter by its bones.
    public static (Contact? Contact, bool Readable) Between(ShotAim.BoneLookup own, Anatomy ownAnatomy, ShotAim.BoneLookup theirs, Anatomy theirAnatomy, SlappyTargets? targets = null, Contact? previous = null)
    {
        var out1 = Openings(theirAnatomy, ownAnatomy, own);
        var out2 = Openings(ownAnatomy, theirAnatomy, theirs);
        var readable = CanRead(own, theirs, out1) || CanRead(theirs, own, out2);
        if (!readable && targets is not { HasOpening: true }) return (null, false);

        var linked = targets is { HasOpening: true };
        var preferred1 = linked ? targets!.Filter(true, out1) : out1;
        var preferred2 = linked ? targets!.Filter(false, out2) : out2;
        var entering = Find(own, theirs, preferred1, previous is { Entering: true } a1 ? a1.Opening : null);
        var entered = Find(theirs, own, preferred2, previous is { Entering: false } a2 ? a2.Opening : null);
        // Both directions get a chance at an exact match before either borrows a measurement.
        if (linked && entering is null && entered is null)
        {
            var outgoing = Alternative(own, theirs, out1, preferred1, true);
            var incoming = Alternative(theirs, own, out2, preferred2, false);
            if (outgoing != null || incoming != null)
                return (outgoing is { } a && (incoming is null || a.Distance <= incoming.Value.Distance)
                    ? a.Contact : incoming?.Contact, true);
            Contact? estimate = null;
            foreach (var link in targets!.Links)
            {
                if (link.Opening is not { } opening) continue;
                var depth = link.Entering
                    ? Estimate(own, ownAnatomy, theirs, theirAnatomy, opening)
                    : Estimate(theirs, theirAnatomy, own, ownAnatomy, opening);
                if (depth >= MinDepth && (estimate == null || depth > estimate.Value.Depth))
                    estimate = new Contact(link.Entering, opening, depth) { Estimated = true };
            }
            return (estimate, readable || estimate != null);
        }
        if (entering is { } e && (entered is null || e.Distance <= entered.Value.Distance)) return (new Contact(true, e.Opening, e.Depth), true);
        return (entered is { } r ? new Contact(false, r.Opening, r.Depth) : null, true);
    }

    // Upstream linked depth, only for missing bones. Never override a negative measurement
    // with both real bones present, or use a simulated position to initiate a link.
    private static float Estimate(ShotAim.BoneLookup giver, Anatomy from, ShotAim.BoneLookup receiver, Anatomy to, string opening)
    {
        if (from == Anatomy.Vagina || (opening == CreampieAim.Pussy && to == Anatomy.Penis)) return 0;
        var root = ShotAim.PenisBasePoint(giver);
        var tip = ShotAim.PenisTipPoint(giver);
        var at = PointOf(receiver, opening);
        if (root is null || tip is null || Vector3.Distance(root.Value, tip.Value) < ShotAim.MinShaft)
        {
            root = giver(SoftBase);
            tip = giver(SoftTip);
        }
        else if (at != null || (from == Anatomy.NotSet && !ShotAim.PenisLooksShown(giver))) return 0;
        if (at == null && LinkSpot.NameOf(opening) is { } spot) at = receiver([spot]);
        if (root is not { } start || tip is not { } end || at is not { } point) return 0;
        var length = Vector3.Distance(start, end);
        return float.IsFinite(length) && length >= ShotAim.MinShaft ? 1 - Vector3.Distance(start, point) / length : 0;
    }

    private static readonly string[] SoftTip = ["iv_funyachin_phy_d"];
    private static readonly string[] SoftBase = ["iv_funyachin_phy_a"];

    private static (Contact Contact, float Distance)? Alternative(ShotAim.BoneLookup giver,
        ShotAim.BoneLookup receiver, IReadOnlyList<string> allowed, IReadOnlyList<string> preferred, bool entering)
    {
        if (!allowed.Contains(CreampieAim.Pussy) || !allowed.Contains(CreampieAim.Ass)) return null;
        var front = preferred.Contains(CreampieAim.Pussy);
        var rear = preferred.Contains(CreampieAim.Ass);
        if (front == rear) return null; // Neither linked, or both already measured.
        var target = front ? CreampieAim.Pussy : CreampieAim.Ass;
        var other = front ? CreampieAim.Ass : CreampieAim.Pussy;
        if (Find(giver, receiver, [other]) is not { } hit) return null;
        return (new Contact(entering, target, hit.Depth) { BorrowedFrom = other }, hit.Distance);
    }

    /// The mouth has vanilla bones, so it alone doesn't show that a body is made for this: a hole bone does.
    private static bool CanRead(ShotAim.BoneLookup giver, ShotAim.BoneLookup receiver, IReadOnlyList<string> openings)
        => openings.Any(o => o != Mouth && PointOf(receiver, o) is not null)
           && ShotAim.PenisTipPoint(giver) is not null && ShotAim.PenisBasePoint(giver) is not null;

    private static Vector3? PointOf(ShotAim.BoneLookup bones, string opening)
        => opening == Mouth ? ShotAim.LipsPoint(bones) : ShotAim.HolePoints(bones, [opening]).TryGetValue(opening, out var at) ? at : null;

    /// Every bone any of this reads, for a reader that fetches only these.
    public static readonly IReadOnlyList<string> Bones =
        [.. SoftBase, .. SoftTip, "iv_ochinko_f", "iv_ochinko_a", "iv_omanko", "iv_koumon", "j_kosi", "j_kao", "j_f_ulip_01_l", "j_f_ulip_01_r", "j_f_dlip_01_l", "j_f_dlip_01_r"];
}
