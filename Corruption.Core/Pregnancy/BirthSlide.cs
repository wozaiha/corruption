using System.Numerics;

namespace Corruption.Core;

/// The numbers of the newborn's way out, in the carrier's own space: she stands at the origin, up is Y, and she faces
/// along Z, so lying on her back her legs point along Z. Lengths are in yalms.
/// <param name="OpeningHeight">How high the opening is above the ground while she lies.</param>
/// <param name="OpeningForward">How far in front of where she stands the opening is.</param>
/// <param name="Length">How long the newborn's model is from feet to head, at size 1.</param>
/// <param name="RestHeight">How high its middle rests above the ground once out, at size 1.</param>
/// <param name="Gap">How far past the opening its feet come to rest.</param>
public readonly record struct SlideShape(float OpeningHeight, float OpeningForward, float Length, float RestHeight, float Gap)
{
    public static readonly SlideShape Default = new(0.12f, 0.06f, 0.42f, 0.06f, 0.12f);
}

/// The newborn sliding out during labour, apart from the game. It comes head first and face up, a little further with
/// each push, and all the way with the birth.
public static class BirthSlide
{
    /// How far out it is before the birth when every push but the last is done.
    public const float Crowning = 0.7f;

    /// How long it takes to move as far as from fully in to fully out.
    public const float SlideSeconds = 2.5f;

    /// How long it stays after the birth before it's taken away: long enough to come all the way out and be seen.
    public const double RestSeconds = 4;

    /// How far out it should be: 0 not showing, 1 out and resting.
    public static float Target(int pushes, int needed, bool born)
    {
        if (born) return 1f;
        if (needed <= 0 || pushes <= 0) return 0f;
        return Crowning * Math.Clamp(pushes / (float)needed, 0f, 1f);
    }

    /// One step from where it is toward where it should be. It never slides back in.
    public static float Step(float shown, float target, float seconds)
    {
        if (!float.IsFinite(shown) || !float.IsFinite(target) || !float.IsFinite(seconds)) return 0f;
        if (target <= shown) return Math.Clamp(shown, 0f, 1f);
        return Math.Min(target, shown + Math.Max(0f, seconds) / SlideSeconds);
    }

    /// Where its feet are in her space: at nothing out its head is at the opening, and fully out it lies past it.
    public static Vector3 FeetAt(SlideShape shape, float outBy, float size)
    {
        var t = Math.Clamp(outBy, 0f, 1f);
        var length = shape.Length * size;
        var head = shape.OpeningForward + t * (length + shape.Gap);
        var height = shape.OpeningHeight + (shape.RestHeight * size - shape.OpeningHeight) * t;
        return new Vector3(0, height, head - length);
    }

    /// Its turn in her space: on its back, the head away from her.
    public static Quaternion Turn()
        => Quaternion.Concatenate(
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI),
            Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2f));

    /// Where it is and how it's turned in the world, from where she stands and which way she faces.
    public static (Vector3 At, Quaternion Turn) Place(SlideShape shape, Vector3 mother, float facing, float outBy, float size)
    {
        var yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, facing);
        return (mother + Vector3.Transform(FeetAt(shape, outBy, size), yaw), Quaternion.Normalize(Quaternion.Concatenate(Turn(), yaw)));
    }
}

/// One display per labour, including twins. Keep the last lying position for the short post-birth display.
public sealed class BirthDisplay
{
    private int? before;
    private long? bornAt;
    private Vector3 position;
    private float rotation;
    public bool Active => before.HasValue || bornAt.HasValue;

    public void Reset()
    {
        before = null;
        bornAt = null;
    }

    public (float Amount, Vector3 Position, float Rotation)? Update(long now, bool inLabour, bool lying,
        int children, int pushes, int needed, Vector3 at, float facing)
    {
        if (inLabour)
        {
            Reset();
            if (!lying) return null;
            before = children;
            position = at;
            rotation = facing;
            var amount = BirthSlide.Target(pushes, needed, false);
            return amount > 0 ? (amount, position, rotation) : null;
        }
        if (before is { } previous)
        {
            before = null;
            if (children > previous) bornAt = now;
        }
        if (bornAt is { } born && now - born < BirthSlide.RestSeconds * 1000)
            return (1f, position, rotation);
        bornAt = null;
        return null;
    }
}
