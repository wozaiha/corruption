using System.Numerics;

namespace Corruption.Core;

public readonly record struct BellyJoint(Vector3 Origin, Quaternion Rest)
{
    // Vertex motion for a unit gain along character Z, before blending by skin weights.
    internal Vector3 Forward(Vector3 point) => Displacement(point, Vector3.UnitZ);

    internal Vector3 Displacement(Vector3 point, Vector3 gain)
        => Vector3.Transform(Vector3.Transform(point - Origin, Quaternion.Inverse(Rest))
            * BellyShape.Axes(Rest, gain), Rest);
}

public readonly record struct BellyChange(Vector3 Gain, Vector3 Offset)
{
    public (Vector3 Growth, Vector3 Move) Transform(Quaternion rest, Quaternion facing)
        => (Vector3.One + BellyShape.Axes(rest, Gain), Vector3.Transform(Offset, facing));

    internal BellyChange Multiply(float factor) => new(Gain * factor, Offset * factor);
}

public readonly record struct BellyEstimate(float Back, float Waist, float Seat, float Leg, float Chest)
{
    internal float Ratio => Math.Max(Math.Max(Back / 2, Waist / 2), Math.Max(Seat / 3, Math.Max(Leg / 2, Chest / 3)));
    internal float StandardRatio => Math.Max(Math.Max(Back / 7, Waist / 7), Math.Max(Seat / 9, Math.Max(Leg / 4, Chest / 7)));
    internal float ProfileRatio => Math.Max(Math.Max(Back / 10, Waist / 15), Math.Max(Seat / 15, Math.Max(Leg / 6, Chest / 10)));
    internal BellyEstimate At(float amount, BellyEstimate weights, float extra)
        => new(Back * amount + weights.Back * extra, Waist * amount + weights.Waist * extra,
            Seat * amount + weights.Seat * extra, Leg * amount + weights.Leg * extra,
            Chest * amount + weights.Chest * extra);
}

public readonly record struct BellyAdjustment(BellyChange Main, BellyChange Spine, BellyEstimate Estimate, float Limit)
{
    public float Lower { get; init; }
    public float Retained { get; init; } = 1;
}

public sealed record BellyFit(bool Special, BellyChange Main, BellyChange Spine, BellyEstimate Peaks,
    BellyEstimate MainWeights, bool Sparse)
{
    internal BellySurface Surface { get; init; }
    public float WristReach(BellyAdjustment change) => Surface.Reach(Special, change);
    internal BellyCurve? Curve { get; init; }
    public BellyProfile Profile => Curve?.Profile ?? BellyProfile.Generic;

    public BellyAdjustment Adjust(float progress, BellyTuning tuning, bool bypassRue = false)
    {
        var t = float.IsFinite(progress) ? Math.Clamp(progress, 0, 1) : 0;
        var safe = tuning.Clamped();
        var amount = t * (.35f + .65f * t) * safe.Size;
        // The pelvis also carries the seat. Keep most of its compensation aligned with the body.
        float radians = MathF.PI / 180 * (Special ? 1 : .15f);
        var turn = Quaternion.CreateFromYawPitchRoll(safe.Yaw * radians, -safe.Pitch * radians, 0);
        if (Curve != null) return Curve.Adjust(t, safe, turn, MainWeights, bypassRue);
        var move = Vector3.Transform(Main.Offset, turn);
        float extra = Vector3.Distance(move, Main.Offset) * 1000;
        // Dedicated belly weights usually never touch the protected regions. In that case
        // only the supporting spine needs a cap, even for an oversized preview.
        if (Special && MainWeights == default)
        {
            var support = amount * t;
            var keep = 1 / Math.Max(1, Peaks.Ratio * support);
            return new((Main with { Offset = move }).Multiply(amount), Spine.Multiply(support * keep),
                Peaks.At(support * keep, default, 0), keep);
        }
        var estimate = Peaks.At(amount, MainWeights, extra * amount);
        var limit = 1 / Math.Max(1, Special || Sparse ? estimate.Ratio : estimate.StandardRatio);
        amount *= limit;
        return new((Main with { Offset = move }).Multiply(amount), Spine.Multiply(amount * (Special ? t : .65f + .35f * t)),
            estimate.At(limit, default, 0), limit);
    }
}

/// Fits the visible rest mesh on the outfit worker. Only the compact results reach the frame hook.
public sealed class BellyFitter(BellyJoint hip, BellyJoint spine, BellyJoint? bulge)
{
    private enum Area { Back, Waist, Seat, Leg, Chest }
    private readonly record struct Point(Area Area, Vector3 Spine, Vector3 Hip, Vector3 BulgeX, float S, float H, float B,
        float Lower, Vector3 BulgeY, Vector3 SpineX, Vector3 BulgeZ);
    private readonly List<Point> points = [];
    // Mean forward displacement per abdominal band, linear in the two gains and shifts.
    private readonly Vector4[] front = new Vector4[3];
    private readonly int[] samples = new int[3];
    private Vector3 rear;
    private float rearWeight;
    private int backCount, seatCount;
    private readonly float height = Math.Clamp(hip.Origin.Y / 1.037f, .65f, 1.45f);
    private static readonly Vector3 BulgeGain = new(.49f, .46f, .38f);

    private readonly float[] depth = new float[3];
    private readonly int[] skinCount = new int[3];
    private float maxBulge, maxLower;
    private BellySurface surface;

    public void Add(Vector3 vertex, float s, float h, float b, float lower = 0, bool skin = false)
    {
        if (s + h + b + lower <= 0 || !float.IsFinite(s + h + b + lower + vertex.LengthSquared())) return;
        var p = (vertex - hip.Origin) / height;
        var x = Math.Abs(p.X);
        if (x > .17f || p.Y is < -.302f or > .293f) return;
        var rearPoint = x < .13f && p.Z < -.025f;
        var leg = x > .035f && p.Y < -.222f;
        var chest = p.Y >= .153f && p.Z > .08f && x < .14f;
        if (x < .045f && p.Z > .055f && p.Y is > -.107f and <= .113f)
        {
            int band = p.Y <= -.037f ? 0 : p.Y <= .028f ? 1 : 2;
            front[band] += new Vector4(h * hip.Forward(vertex).Z, h, s * spine.Forward(vertex).Z, s);
            samples[band]++;
            if (skin)
            {
                // A front skin sample near the centre of the hand path, in model space.
                if (band == 2 && p.Y < .085f && x < .025f && vertex.Z - hip.Origin.Z > surface.Depth)
                    surface = new(vertex.Z - hip.Origin.Z, hip.Forward(vertex).Z, spine.Forward(vertex).Z,
                        bulge?.Forward(vertex).Z ?? 0, h, s, b, lower);
                depth[band] = Math.Max(depth[band], p.Z);
                skinCount[band]++;
                maxBulge = Math.Max(maxBulge, b);
                maxLower = Math.Max(maxLower, lower);
            }
        }
        if (!rearPoint && !leg && !chest) return;
        var upper = spine.Forward(vertex);
        var point = new Point(default, upper, hip.Forward(vertex),
            bulge?.Displacement(vertex, Vector3.UnitX) ?? default, s, h, b, lower,
            bulge?.Displacement(vertex, Vector3.UnitY) ?? default,
            spine.Displacement(vertex, Vector3.UnitX), bulge?.Forward(vertex) ?? default);
        if (rearPoint && p.Y is >= -.257f and < .253f)
        {
            var region = p.Y >= .008f ? Area.Back : p.Y >= -.052f ? Area.Waist : Area.Seat;
            points.Add(point with { Area = region });
            if (region != Area.Seat && s > .01f)
            {
                rear += upper * (s * s);
                rearWeight += s * s;
                backCount++;
            }
            if (region == Area.Seat && h > .01f) seatCount++;
        }
        if (leg) points.Add(point with { Area = Area.Leg });
        if (chest) points.Add(point with { Area = Area.Chest });
    }

    private BellyEstimate Measure(bool special, BellyChange main, BellyChange support, bool weights = false, float lower = 0)
    {
        Span<float> peaks = stackalloc float[5];
        peaks.Clear();
        foreach (var p in points)
        {
            var w = special ? p.B : p.H;
            // Sum lengths rather than vectors so turning the hips against the spine cannot hide a peak.
            var delta = special
                ? p.BulgeX * main.Gain.X + p.BulgeY * main.Gain.Y + p.BulgeZ * main.Gain.Z
                : p.Hip * main.Gain.Z;
            float value = weights ? w : 1000 * (p.Lower * lower + w * (delta + main.Offset).Length()
                + p.S * (p.Spine * support.Gain.Z + p.SpineX * support.Gain.X + support.Offset).Length());
            int i = (int)p.Area;
            peaks[i] = Math.Max(peaks[i], value);
        }
        return new(peaks[0], peaks[1], peaks[2], peaks[3], peaks[4]);
    }

    // Skin only: clothing can enlarge the visible envelope. Skeleton names alone
    // are shared by many bodies, including ones with no abdominal weights at all.
    public BellyProfile Identify(bool special, bool lowerCompatible)
    {
        if (backCount < 8 || (!special && seatCount < 8) || skinCount.Any(n => n < 8))
            return BellyProfile.Generic;
        var (low, mid, high) = (depth[0], depth[1], depth[2]);
        if (special && bulge != null && maxBulge is > .22f and < .50f)
        {
            if (mid is > .105f and < .114f && high > .104f) return BellyProfile.Eve;
            if (mid is > .098f and < .105f && high < .104f) return BellyProfile.Belly04;
        }
        if (!special && maxLower is > .04f and < .15f && lowerCompatible && mid is > .111f and < .123f)
            return BellyProfile.Rue;
        if (!special && maxLower == 0 && maxBulge == 0 && mid is > .098f and < .105f)
        {
            if (low is > .0995f and < .104f && high < .101f) return BellyProfile.Yab;
            if (low is > .094f and < .0995f && high > .100f) return BellyProfile.Neo;
        }
        return BellyProfile.Generic;
    }

    public BellyFit Fit(bool special, bool lowerCompatible = false)
    {
        var profile = Identify(special, lowerCompatible);
        if (profile == BellyProfile.Generic) return Generic(special) with { Surface = surface };
        var curve = new BellyCurve(profile, height, (m,s,y) => Measure(special,m,s,false,y));
        var weights = Measure(special, default, default, true);
        var full = curve.Adjust(1, BellyTuning.Default, Quaternion.Identity, weights, false);
        return new(special, full.Main, full.Spine, full.Estimate, weights, false) { Curve = curve, Surface = surface };
    }

    private BellyFit Generic(bool special)
    {
        bool sparse = backCount < 8 || (!special && seatCount < 8);
        var weights = Measure(special, default, default, true);
        if (special)
        {
            // Least-squares translation minimizes rear movement for the compensated spine.
            float gain = sparse ? .12f : .184f;
            var shift = sparse ? new Vector3(0, .00025f, .0035f) * height : -rear * (gain / rearWeight);
            shift = Vector3.Clamp(shift, new(0, -.002f, 0), new(0, .002f, .012f));
            var support = new BellyChange(Vector3.UnitZ * gain, shift);
            var main = new BellyChange(BulgeGain, new(0, -.015f, .074f));
            return new(true, main, support, Measure(true, main, support), weights, sparse);
        }

        if (sparse)
        {
            var support = new BellyChange(Vector3.UnitZ * .15f, new Vector3(0, -.006f, .024f) * (.15f * height));
            var peaks = Measure(false, default, support);
            var keep = .98f / Math.Max(1, peaks.Ratio);
            return new(false, default, support.Multiply(keep), peaks.At(keep, default, 0), weights, true);
        }

        // Aim for 32 mm at mid abdomen (80% of the 40 mm dedicated-bone reference).
        // Limit the surrounding bands too, so increasing projection doesn't thicken the entire torso.
        float Projection(int band, Vector4 changes, float fallback)
            => samples[band] >= 8 ? Vector4.Dot(front[band], changes) / samples[band] : fallback * height;
        BellyFit? best = null;
        float score = float.NegativeInfinity;
        foreach (float hipGain in new float[] { .14f, .16f, .17f })
        foreach (float spineGain in new float[] { .32f, .35f, .38f })
        foreach (float anchor in new float[] { .048f, .051f, .069f })
        foreach (float depth in new float[] { .036f, .043f, .047f })
        {
            var main = new BellyChange(Vector3.UnitZ * hipGain,
                new Vector3(0, .015f, anchor) * (hipGain * height));
            var support = new BellyChange(Vector3.UnitZ * spineGain,
                new Vector3(0, .001f, depth) * (spineGain * height));
            var peaks = Measure(false, main, support);
            var changes = new Vector4(hipGain, main.Offset.Z, spineGain, support.Offset.Z);
            var low = Projection(0, changes, 0);
            var mid = Projection(1, changes, hipGain * (.066f + .68f * anchor) + spineGain * (.03f + .3f * depth));
            var high = Projection(2, changes, 0);
            var ratio = Math.Max(peaks.StandardRatio, Math.Max(low / (.023f * height), high / (.034f * height)));
            var factor = 1 / Math.Max(1, Math.Max(ratio, mid / (.032f * height)));
            // Prefer lower strain among candidates that reach the target.
            var projection = (mid - .001f * height * peaks.StandardRatio) * factor;
            if (projection <= score) continue;
            score = projection;
            best = new(false, main.Multiply(factor), support.Multiply(factor), peaks.At(factor, default, 0), weights, false);
        }
        return best!;
    }
}
