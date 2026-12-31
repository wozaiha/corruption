using System.Numerics;

namespace Corruption.Core;

/// The numbers of the pose a carrier lies in during labour: on the back, knees up and apart. Lengths are in the
/// model's own units, about a metre each.
/// <param name="TiltDegrees">How far the body tips back: 90 is flat on the back.</param>
/// <param name="Floor">How high the hips rest above the ground.</param>
/// <param name="Slide">How far the hips move forward as the body goes down.</param>
/// <param name="RaiseDegrees">How far the thighs lift off the ground.</param>
/// <param name="SpreadDegrees">How far each thigh turns out to its side.</param>
/// <param name="AnkleHeight">How high the ankles rest above the ground.</param>
public readonly record struct LieShape(float TiltDegrees, float Floor, float Slide, float RaiseDegrees, float SpreadDegrees, float AnkleHeight)
{
    public static readonly LieShape Default = new(90f, 0.13f, 0f, 50f, 32f, 0.09f);
}

/// The lying pose's arithmetic, apart from the game: the model stands on the ground at height 0, up is Y, and it
/// faces along Z. Everything is weighted from 0, standing as posed, to 1, lying, so the body can ease down and up.
public static class LabourLie
{
    public const string Hips = "j_kosi";
    public static readonly string[] Thighs = ["j_asi_a_l", "j_asi_a_r"];
    public static readonly string[] Knees = ["j_asi_b_l", "j_asi_b_r"];
    public static readonly string[] Feet = ["j_asi_d_l", "j_asi_d_r"];
    public static readonly string[] Toes = ["j_asi_e_l", "j_asi_e_r"];

    /// How long the body takes to go down, or come back up.
    public const float EaseSeconds = 1.5f;

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;

    /// Slow at both ends.
    public static float Ease(float weight)
    {
        var w = Math.Clamp(weight, 0f, 1f);
        return w * w * (3f - 2f * w);
    }

    /// The whole body's turn: back over the hips, so the head ends up behind and the front faces up.
    public static Quaternion Tilt(LieShape shape, float weight)
        => Quaternion.CreateFromAxisAngle(Vector3.UnitX, -Radians(shape.TiltDegrees) * weight);

    /// Where the hips go: down to the floor, and forward by the slide.
    public static Vector3 HipsAt(LieShape shape, Vector3 hips, float weight)
        => new(hips.X, hips.Y + (shape.Floor - hips.Y) * weight, hips.Z + shape.Slide * weight);

    /// A point carried along with something that turned about a pivot which itself moved.
    public static Vector3 Carry(Vector3 at, Vector3 pivot, Vector3 pivotTo, Quaternion turn)
        => pivotTo + Vector3.Transform(at - pivot, turn);

    /// Which way a thigh points when lying: up off the ground, forward, and out to its own side (+1 or -1 along X).
    public static Vector3 ThighDirection(LieShape shape, float side)
    {
        var raise = Radians(shape.RaiseDegrees);
        var spread = Radians(shape.SpreadDegrees);
        var forward = new Vector3(0, MathF.Sin(raise), MathF.Cos(raise));
        return Vector3.Normalize(new Vector3(MathF.Sin(spread) * MathF.Sign(side), forward.Y * MathF.Cos(spread), forward.Z * MathF.Cos(spread)));
    }

    /// Which way the shin points so the ankle comes down to its resting height: on from the knee the way the thigh
    /// was heading along the ground, and down as far as it has to go.
    public static Vector3 ShinDirection(Vector3 thigh, float kneeHeight, float shinLength, float ankleHeight)
    {
        var along = Flat(thigh) ?? Vector3.UnitZ;
        var drop = shinLength > 1e-4f ? Math.Clamp((kneeHeight - ankleHeight) / shinLength, 0f, 1f) : 0f;
        return Vector3.Normalize(along * MathF.Sqrt(1f - drop * drop) - Vector3.UnitY * drop);
    }

    /// A direction laid flat on the ground, or null when it points straight up or down.
    public static Vector3? Flat(Vector3 direction)
    {
        var flat = new Vector3(direction.X, 0, direction.Z);
        return flat.LengthSquared() > 1e-6f ? Vector3.Normalize(flat) : null;
    }

    /// The shortest turn that takes one direction to another. Neither has to be of length one.
    public static Quaternion FromTo(Vector3 from, Vector3 to)
    {
        if (from.LengthSquared() < 1e-10f || to.LengthSquared() < 1e-10f) return Quaternion.Identity;
        var a = Vector3.Normalize(from);
        var b = Vector3.Normalize(to);
        var dot = Vector3.Dot(a, b);
        if (dot > 0.99999f) return Quaternion.Identity;
        if (dot < -0.99999f)
        {
            // Straight back: half a turn about anything across it.
            var across = Vector3.Cross(a, MathF.Abs(a.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY);
            return Quaternion.CreateFromAxisAngle(Vector3.Normalize(across), MathF.PI);
        }
        var axis = Vector3.Cross(a, b);
        return Quaternion.Normalize(new Quaternion(axis.X, axis.Y, axis.Z, 1f + dot));
    }

    /// Part of a turn, from none at 0 to all of it at 1.
    public static Quaternion Part(Quaternion turn, float weight)
        => weight >= 1f ? turn : Quaternion.Normalize(Quaternion.Slerp(Quaternion.Identity, turn, Math.Clamp(weight, 0f, 1f)));
}

// Only the components touched by lying down and rubbing. Never restore scale or Havok flags.
public readonly record struct PoseMotion(Vector3 Position, Quaternion Rotation)
{
    public bool Valid => float.IsFinite(Position.LengthSquared()) && Rotation.LengthSquared() is > .5f and < 1.5f;

    public PoseMotion Turn(Vector3 pivot, Vector3 to, Quaternion turn)
        => new(LabourLie.Carry(Position, pivot, to, turn), Quaternion.Normalize(turn * Rotation));

    public PoseMotion Recover(PoseMotion original, PoseMotion written, PoseMotion final)
        => new(original.Position != written.Position && (Position == written.Position || Position == final.Position)
                ? original.Position : Position,
            original.Rotation != written.Rotation && (Rotation == written.Rotation || Rotation == final.Rotation)
                ? original.Rotation : Rotation);
}
