using System.Numerics;

namespace Corruption.Core;

public readonly record struct BellyJoint(Vector3 Origin, Quaternion Rest)
{
    // Vertex motion for a unit gain along character Z, before blending by skin weights.
    internal Vector3 Forward(Vector3 point)
        => Vector3.Transform(Vector3.Transform(point - Origin, Quaternion.Inverse(Rest))
            * BellyShape.Axes(Rest, Vector3.UnitZ), Rest);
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
    internal BellyEstimate At(float amount, BellyEstimate weights, float extra)
        => new(Back * amount + weights.Back * extra, Waist * amount + weights.Waist * extra,
            Seat * amount + weights.Seat * extra, Leg * amount + weights.Leg * extra,
            Chest * amount + weights.Chest * extra);
}

public readonly record struct BellyAdjustment(BellyChange Main, BellyChange Spine, BellyEstimate Estimate, float Limit);

public sealed record BellyFit(bool Special, BellyChange Main, BellyChange Spine, BellyEstimate Peaks,
    BellyEstimate MainWeights, bool Sparse)
{
    public BellyAdjustment Adjust(float progress, BellyTuning tuning)
    {
        var t = Math.Clamp(progress, 0, 1);
        var safe = tuning.Clamped();
        var amount = t * (.35f + .65f * t) * safe.Size;
        // The pelvis also carries the seat. Keep most of its compensation aligned with the body.
        float radians = MathF.PI / 180 * (Special ? 1 : .15f);
        var turn = Quaternion.CreateFromYawPitchRoll(safe.Yaw * radians, -safe.Pitch * radians, 0);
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
    private readonly record struct Point(Area Area, Vector3 Spine, Vector3 Hip, Vector3 Bulge, float S, float H, float B);
    private readonly List<Point> points = [];
    // Mean forward displacement per abdominal band, linear in the two gains and shifts.
    private readonly Vector4[] front = new Vector4[3];
    private readonly int[] samples = new int[3];
    private Vector3 rear;
    private float rearWeight;
    private int backCount, seatCount;
    private readonly float height = Math.Clamp(hip.Origin.Y / 1.037f, .65f, 1.45f);
    private static readonly Vector3 BulgeGain = new(.49f, .46f, .38f);

    public void Add(Vector3 vertex, float s, float h, float b)
    {
        if (s + h + b <= 0 || !float.IsFinite(s + h + b + vertex.LengthSquared())) return;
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
        }
        if (!rearPoint && !leg && !chest) return;
        var upper = spine.Forward(vertex);
        var local = bulge is { } joint ? Vector3.Transform(Vector3.Transform(vertex - joint.Origin,
            Quaternion.Inverse(joint.Rest)) * BellyShape.Axes(joint.Rest, BulgeGain), joint.Rest) : Vector3.Zero;
        var point = new Point(default, upper, hip.Forward(vertex), local, s, h, b);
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

    private BellyEstimate Measure(bool special, BellyChange main, BellyChange support, bool weights = false)
    {
        Span<float> peaks = stackalloc float[5];
        peaks.Clear();
        foreach (var p in points)
        {
            var w = special ? p.B : p.H;
            // Sum lengths rather than vectors so turning the hips against the spine cannot hide a peak.
            float value = weights ? w : 1000 * (w * ((special ? p.Bulge : p.Hip * main.Gain.Z) + main.Offset).Length()
                + p.S * (p.Spine * support.Gain.Z + support.Offset).Length());
            int i = (int)p.Area;
            peaks[i] = Math.Max(peaks[i], value);
        }
        return new(peaks[0], peaks[1], peaks[2], peaks[3], peaks[4]);
    }

    public BellyFit Fit(bool special)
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
