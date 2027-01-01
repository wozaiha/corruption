using System.Numerics;

namespace Corruption.Core;

/// The numbers of a hand rubbing a belly. Lengths are in the model's own units, about a metre each.
/// <param name="Up">How far above the hips the middle of the belly is.</param>
/// <param name="Forward">How far in front of the hips its skin is with no belly grown.</param>
/// <param name="Radius">How wide a circle the hand draws.</param>
/// <param name="Rounds">How many circles it draws in a second.</param>
public readonly record struct RubShape(float Up, float Forward, float Radius, float Rounds)
{
    public static readonly RubShape Default = new(0.07f, 0.12f, 0.035f, 0.55f);
}

/// A hand laid on the belly and moved in small circles, apart from the game: where the hand goes, and where the
/// elbow has to be for it to get there.
public static class BellyRub
{
    public const string UpperArm = "j_ude_a_r";
    public const string Forearm = "j_ude_b_r";
    public const string Hand = "j_te_r";

    /// How long the hand stays, and how long it takes to get there and back.
    public const float Seconds = 4.5f;
    public const float EaseSeconds = 0.6f;

    /// How much of the pose is on, 0 to 1, that long after it began. 0 once it's over.
    public static float Weight(float elapsed)
    {
        if (!float.IsFinite(elapsed) || elapsed <= 0f || elapsed >= Seconds) return 0f;
        return LabourLie.Ease(MathF.Min(elapsed, Seconds - elapsed) / EaseSeconds);
    }

    /// Where the hand is: on the belly in front of the hips, further out the bigger the belly, going round.
    /// The three directions are the body's own, as its hips lean.
    public static Vector3 HandAt(RubShape shape, Vector3 hips, Vector3 forward, Vector3 up, Vector3 right, float bellyOut, float elapsed)
    {
        var (sin, cos) = MathF.SinCos(MathF.Tau * shape.Rounds * elapsed);
        return hips + up * (shape.Up + sin * shape.Radius) + forward * (shape.Forward + MathF.Max(0f, bellyOut)) + right * (cos * shape.Radius);
    }

    // Predict the two arm rotations before writing the pose. Centre the palm laterally
    // without changing the fitted wrist depth or the height of the circle.
    public static Vector3 WristTarget(Vector3 target, Vector3 right, Vector3 shoulder, Vector3 elbow,
        Vector3 wrist, Vector3 knuckle, Vector3 pole)
    {
        var palm = (knuckle - wrist) * .5f;
        var upper = Vector3.Distance(shoulder, elbow);
        var fore = Vector3.Distance(elbow, wrist);
        if (!(palm.LengthSquared() > 0 && palm.LengthSquared() < fore * fore * .25f)) return target;

        var aim = target;
        for (int i = 0; i < 2; i++)
        {
            var bent = Elbow(shoulder, aim, upper, fore, pole);
            var turn = LabourLie.FromTo(elbow - shoulder, bent - shoulder);
            var bend = LabourLie.FromTo(Vector3.Transform(wrist - elbow, turn), aim - bent);
            var offset = Vector3.Transform(palm, bend * turn);
            aim = target - right * Vector3.Dot(offset, right);
        }
        return aim;
    }

    /// Where the elbow goes so the wrist reaches the target: the arm's two lengths kept, bent toward the pole. A
    /// target too far away gets a straight arm pointing at it, and one too close a fully bent one.
    public static Vector3 Elbow(Vector3 shoulder, Vector3 target, float upper, float fore, Vector3 pole)
    {
        var to = target - shoulder;
        var distance = to.Length();
        if (distance < 1e-5f || upper <= 0f || fore <= 0f) return shoulder + Vector3.UnitY * -upper;
        var along = to / distance;
        var reach = Math.Clamp(distance, MathF.Abs(upper - fore) + 1e-4f, upper + fore - 1e-4f);
        var near = (upper * upper + reach * reach - fore * fore) / (2f * upper * reach);
        near = Math.Clamp(near, -1f, 1f);
        var side = pole - along * Vector3.Dot(pole, along);
        if (side.LengthSquared() < 1e-8f) side = Vector3.Cross(along, Vector3.UnitY);
        if (side.LengthSquared() < 1e-8f) side = Vector3.Cross(along, Vector3.UnitX);
        side = Vector3.Normalize(side);
        return shoulder + along * (upper * near) + side * (upper * MathF.Sqrt(1f - near * near));
    }
}

// Approximate the drawn surface from the skin weights, including the limited bone changes.
// The wrist sits a little above the skin. No fitted mesh (e.g. Penumbra) uses the stock reach.
internal readonly record struct BellySurface(float Depth, float HipZ, float SpineZ, float BulgeZ,
    float HipWeight, float SpineWeight, float BulgeWeight, float LowerWeight)
{
    internal float Reach(bool special, BellyAdjustment change)
    {
        if (Depth <= 0) return RubShape.Default.Forward;
        var main = (special ? BulgeWeight : HipWeight) *
            (change.Main.Offset.Z + change.Main.Gain.Z * (special ? BulgeZ : HipZ));
        var spine = SpineWeight * (change.Spine.Offset.Z + change.Spine.Gain.Z * SpineZ);
        var reach = Depth + .02f + main + spine + LowerWeight * change.Lower;
        return float.IsFinite(reach) ? Math.Clamp(reach, .075f, .35f) : RubShape.Default.Forward;
    }
}
