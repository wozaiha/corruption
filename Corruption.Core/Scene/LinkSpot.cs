using System.Collections.Generic;
using System.Numerics;

namespace Corruption.Core;

/// Where an opening is on a body that has no bone for it, placed from the hips the way Slappy & Grabby places its own
/// spots as they come: a fixed step from the hips bone in that bone's own axes, then a nudge in the body's directions.
/// Only a link uses it. Slappy says the shaft is in there, so this is for how deep, never for whether.
public static class LinkSpot
{
    /// The names these go by in a bone lookup, beside the real bones.
    public const string Pussy = "~pussy";
    public const string Ass = "~ass";

    private static readonly Dictionary<string, (string Name, Vector3 At, Vector3 Nudge)> Spots = new()
    {
        [CreampieAim.Pussy] = (Pussy, new(0.18637f, -0.0107f, 0.00021f), new(0f, 0f, -0.025f)),
        [CreampieAim.Ass] = (Ass, new(0.1739f, 0.04225f, -0.00756f), new(0.007f, 0f, -0.005f)),
    };

    /// The lookup name for that opening's spot; null for the mouth, which has its own bones on every face.
    public static string? NameOf(string opening) => Spots.TryGetValue(opening, out var spot) ? spot.Name : null;

    /// Every spot as (name, point) in the model's space, from the hips bone as posed and how it's turned at rest.
    public static IEnumerable<(string Name, Vector3 At)> Of(Vector3 hipsAt, Quaternion hipsTurn, Quaternion hipsRest)
    {
        // How the body is turned from how it rests: lying down or bent over, "forward" is still out of its front.
        var lean = Quaternion.Normalize(hipsTurn * Quaternion.Inverse(hipsRest));
        if (!float.IsFinite(lean.W)) lean = Quaternion.Identity;
        foreach (var (name, at, nudge) in Spots.Values)
            yield return (name, hipsAt + Vector3.Transform(at, hipsTurn) + Vector3.Transform(nudge, lean));
    }
}
