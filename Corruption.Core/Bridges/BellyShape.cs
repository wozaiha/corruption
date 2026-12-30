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
            if (Original.Scale[i] == Applied.Scale[i] || Near(scale[i], Original.Scale[i])) continue;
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

public enum BellyMode { Auto, Bulge, Spine }

public readonly record struct BellyTuning(float Size, float Pitch, float Yaw)
{
    public static BellyTuning Default => new(1, 0, 0);
    public BellyTuning Clamped() => new(float.IsFinite(Size) ? Math.Clamp(Size, 0, 1.5f) : 1,
        float.IsFinite(Pitch) ? Math.Clamp(Pitch, -45, 45) : 0,
        float.IsFinite(Yaw) ? Math.Clamp(Yaw, -45, 45) : 0);
}

public static class BellyShape
{
    public static BellyMode? Select(BellyMode mode, bool bulge, bool spine) => mode switch
    {
        BellyMode.Auto when bulge => BellyMode.Bulge,
        BellyMode.Auto when spine => BellyMode.Spine,
        BellyMode.Bulge when bulge => BellyMode.Bulge,
        BellyMode.Spine when spine => BellyMode.Spine,
        _ => null,
    };

    // Forward and width are in the reference skeleton's axes, independent of the current animation.
    public static Vector3 Growth(Quaternion rest, bool dedicated, float progress, float size = 1)
    {
        var t = Math.Clamp(progress, 0, 1);
        var amount = t * (0.35f + 0.65f * t) * Math.Clamp(size, 0, 1.5f);
        var gain = dedicated ? new Vector3(.44f, .32f, .5f) : new Vector3(.14f, 0, .35f);
        float Axis(Vector3 axis)
        {
            var direction = Vector3.Transform(axis, rest);
            return 1 + amount * Vector3.Dot(direction * direction, gain);
        }
        return new(Axis(Vector3.UnitX), Axis(Vector3.UnitY), Axis(Vector3.UnitZ));
    }

    public static Vector3 Offset(Quaternion hips, float progress, bool dedicated, BellyTuning tuning)
    {
        var t = Math.Clamp(progress, 0, 1);
        var safe = tuning.Clamped();
        const float radians = MathF.PI / 180;
        var tilt = Quaternion.CreateFromYawPitchRoll(safe.Yaw * radians, -safe.Pitch * radians, 0);
        // Keep the spine centered at neutral. Only displace it slightly when explicitly angled.
        var move = dedicated ? Vector3.Transform(new Vector3(0, -.006f, .075f), tilt)
            : (Vector3.Transform(Vector3.UnitZ, tilt) - Vector3.UnitZ) * .025f;
        return Vector3.Transform(move * (t * (.35f + .65f * t) * safe.Size), hips);
    }

    public static bool TryApply(BellyPose original, Vector3 growth, Vector3 offset, out BellyPose applied)
    {
        applied = new(original.Scale * growth, original.Position + offset);
        return original.Valid && applied.Valid && applied.Scale.X <= 2 && applied.Scale.Y <= 2 && applied.Scale.Z <= 2
            && growth.X is >= 1 and <= 1.751f && growth.Y is >= 1 and <= 1.751f && growth.Z is >= 1 and <= 1.751f
            && offset.LengthSquared() <= .115f * .115f;
    }
}
