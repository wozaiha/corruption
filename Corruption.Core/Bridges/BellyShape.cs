using System.Numerics;

namespace Corruption.Core;

/// Only the components we change. Rotation and Havok bookkeeping always belong to the current pose.
public readonly record struct BellyPose(Vector3 Scale, Vector3 Position)
{
    public bool Valid => float.IsFinite(Position.LengthSquared()) && Position.LengthSquared() < 100
        && Scale.X is > 0.01f and < 5 && Scale.Y is > 0.01f and < 5 && Scale.Z is > 0.01f and < 5;
}

public readonly record struct BellyFrame(BellyPose Original, BellyPose Applied, BellyPose Final)
{
    private static bool Near(float a, float b) => MathF.Abs(a - b) <= 0.0001f;

    // Don't multiply an unexplained positive jump, e.g. a partial undo by another plugin.
    public bool Plausible(BellyPose recovered)
    {
        var ratio = recovered.Scale / Original.Scale;
        return ratio.X <= 1.08f && ratio.Y <= 1.08f && ratio.Z <= 1.08f;
    }

    // A moving character may get a fresh translation but retain last frame's scale on just one axis.
    public BellyPose Recover(BellyPose current, out int restored)
    {
        var scale = current.Scale;
        var position = current.Position;
        restored = 0;
        for (var i = 0; i < 3; i++)
        {
            // Early growth can be smaller than the tolerance. Recover an exact write
            // even then, or a frozen pose accumulates it once per frame.
            if (Original.Scale[i] == Applied.Scale[i]) continue;
            if (scale[i] != Applied.Scale[i] && Near(scale[i], Original.Scale[i])) continue;
            if (!Near(scale[i], Applied.Scale[i]) && !Near(scale[i], Final.Scale[i])) continue;
            scale[i] = Original.Scale[i];
            restored++;
        }
        // Treat translation as a vector. Mixing individual axes from two poses breaks turns.
        if (Original.Position != Applied.Position &&
            (Vector3.DistanceSquared(position, Applied.Position) <= 4e-8f ||
             Vector3.DistanceSquared(position, Final.Position) <= 4e-8f))
        {
            position = Original.Position;
            restored++;
        }
        return new(scale, position);
    }
}

public enum BellyMode { Auto, Special, Standard }

public readonly record struct BellyTuning(float Size, float Pitch, float Yaw)
{
    public static BellyTuning Default => new(1, 0, 0);
    public BellyTuning Clamped() => new(float.IsFinite(Size) ? Math.Clamp(Size, 0, 1.5f) : 1,
        float.IsFinite(Pitch) ? Math.Clamp(Pitch, -45, 45) : 0,
        float.IsFinite(Yaw) ? Math.Clamp(Yaw, -45, 45) : 0);
}

public static class BellyShape
{
    public static BellyMode? Select(BellyMode mode, bool compatibleBulge, bool spineAndHips)
    {
        if (!spineAndHips || mode == BellyMode.Special && !compatibleBulge) return null;
        return compatibleBulge && mode != BellyMode.Standard ? BellyMode.Special : BellyMode.Standard;
    }

    internal static Vector3 Axes(Quaternion rest, Vector3 gain)
    {
        float Axis(Vector3 axis)
        {
            var direction = Vector3.Transform(axis, rest);
            return Vector3.Dot(direction * direction, gain);
        }
        return new(Axis(Vector3.UnitX), Axis(Vector3.UnitY), Axis(Vector3.UnitZ));
    }

    public static bool TryApply(BellyPose original, Vector3 growth, Vector3 offset, out BellyPose applied)
    {
        applied = new(original.Scale * growth, original.Position + offset);
        return original.Valid && applied.Valid && applied.Scale.X <= 2 && applied.Scale.Y <= 2 && applied.Scale.Z <= 2
            && growth.X is >= 1 and <= 1.751f && growth.Y is >= 1 and <= 1.751f && growth.Z is >= 1 and <= 1.751f
            && offset.LengthSquared() <= .115f * .115f;
    }
}
