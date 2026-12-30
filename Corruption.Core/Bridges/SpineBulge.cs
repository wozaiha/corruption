using System.Numerics;

namespace Corruption.Core;

// The renderer may multiply the spine by a separate, fixed body scale.
// Fit that scale from changes in width vs depth, not the smallest observed
// value: a moving toy may never reach zero depth.
internal sealed class SpineBulge
{
    private readonly Vector3[] ratios = new Vector3[16];
    private int count, next, forward, side;
    private long sampled;
    internal Vector3 Baseline { get; private set; }

    internal void Clear()
    {
        Baseline = default;
        count = next = 0;
    }

    internal BellyPulse Read(long now, BellyFrame frame, Quaternion rest)
    {
        if (!frame.Applied.Valid || !frame.Final.Valid) return default;
        var ratio = frame.Final.Scale / frame.Applied.Scale;
        var z = Vector3.Abs(Vector3.Transform(Vector3.UnitZ, Quaternion.Inverse(rest)));
        int axis = z.X >= z.Y && z.X >= z.Z ? 0 : z.Y >= z.Z ? 1 : 2;
        if (axis != forward || now - sampled > 500) Clear();
        forward = axis;
        sampled = now;

        if (Baseline != default)
        {
            if (Matches(ratio, Baseline, side)) return Pulse(ratio);
            Clear();
        }
        ratios[next] = ratio;
        next = (next + 1) % ratios.Length;
        count = Math.Min(count + 1, ratios.Length);
        if (count < 4) return default;

        var low = ratios[0];
        for (int i = 1; i < count; i++)
            if (ratios[i][axis] < low[axis]) low = ratios[i];

        // Below the width cap, W = W0 * (.4 + .6 * D / D0).
        // The intercept gives W0, then the slope gives D0. Check every
        // sample against the capped curve and require a stationary third axis.
        for (int i = 0; i < count; i++)
        {
            var high = ratios[i];
            float span = high[axis] - low[axis];
            if (span < .02f) continue;
            for (int j = 0; j < 3; j++)
            {
                if (j == axis) continue;
                float slope = (high[j] - low[j]) / span;
                if (!(slope > 0)) continue;
                var basis = low;
                basis[j] = (low[j] - slope * low[axis]) / .4f;
                basis[axis] = .6f * basis[j] / slope;
                if (!(basis[axis] is >= .25f and <= 3 && basis[j] is >= .25f and <= 3)) continue;
                int linear = 0;
                bool valid = true;
                for (int k = 0; k < count; k++)
                {
                    if (!Matches(ratios[k], basis, j)) { valid = false; break; }
                    if (ratios[k][axis] < basis[axis] * 1.5f) linear++;
                }
                if (!valid || linear < 4) continue;
                Baseline = basis;
                side = j;
                return Pulse(ratio);
            }
        }
        return default;
    }

    private bool Matches(Vector3 ratio, Vector3 basis, int width)
    {
        var gain = ratio / basis - Vector3.One;
        return gain[forward] is >= -.00005f and <= 6.00005f
            && Math.Abs(gain[3 - forward - width]) < .00005f
            && Math.Abs(gain[width] - Math.Min(.6f * gain[forward], .3f)) < .00005f;
    }

    private BellyPulse Pulse(Vector3 ratio)
    {
        float amount = ratio[forward] / Baseline[forward] - 1;
        if (amount <= .001f) return default;
        var gain = Vector3.Zero;
        gain[forward] = amount;
        gain[side] = Math.Min(.6f * amount, .3f);
        return new(gain, 0);
    }
}
