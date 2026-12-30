using System.Numerics;

namespace Corruption.Core;

// Each measured axis is B[i] * (1 + k[i] * depth). The fixed transform B
// cancels in the ratio of two frames. Solve using the most distinct axes
// and validate the resulting model against all three axes of every sample.
internal sealed class DedicatedBulge
{
    private readonly Vector3[] ratios = new Vector3[16];
    private int count, next;
    private long sampled;
    private Vector3 pattern;
    internal Vector3 Baseline { get; private set; }
    internal string Status { get; private set; } = "等待采样";

    internal void Clear()
    {
        count = next = 0;
        Baseline = default;
        Status = "等待采样";
    }

    internal BellyPulse Read(long now, BellyFrame frame, Quaternion rest)
    {
        if (!frame.Applied.Valid || !frame.Final.Valid) return default;
        var ratio = frame.Final.Scale / frame.Applied.Scale;
        var axes = BellyPulse.Pattern(rest);
        if (axes != pattern || now - sampled > 500) Clear();
        sampled = now;
        pattern = axes;
        if (Baseline != default)
        {
            if (Fits(ratio, Baseline, out var depth))
                return depth > .00002f ? new(pattern * depth, depth) : default;
            Clear();
        }

        int fast = 0, slow = 0;
        for (int i = 1; i < 3; i++)
        {
            if (pattern[i] > pattern[fast]) fast = i;
            if (pattern[i] < pattern[slow]) slow = i;
        }
        if (pattern[fast] - pattern[slow] < .2f)
        {
            Status = "轴向差异不足";
            return default;
        }

        ratios[next] = ratio;
        next = (next + 1) % ratios.Length;
        count = Math.Min(count + 1, ratios.Length);
        Status = "等待膨起变化";
        if (count < 4) return default;
        var low = ratios[0];
        var high = low;
        for (int i = 1; i < count; i++)
        {
            if (ratios[i][fast] < low[fast]) low = ratios[i];
            if (ratios[i][fast] > high[fast]) high = ratios[i];
        }

        double a = (double)high[fast] / low[fast] - 1;
        double b = (double)high[slow] / low[slow] - 1;
        if (a < .02 || a - b < .001) return default;
        Status = "校验三轴变化";
        var minDepth = (float)((b / pattern[slow] - a / pattern[fast]) / (a - b));
        if (!(minDepth is >= -.00002f and <= .54f)) return default;
        var basis = low / (Vector3.One + pattern * Math.Max(0, minDepth));
        if (!(basis.X is >= .25f and <= 3 && basis.Y is >= .25f and <= 3 && basis.Z is >= .25f and <= 3))
            return default;
        // A single abrupt preset switch is not a stroke.
        bool intermediate = false;
        for (int i = 0; i < count; i++)
        {
            if (!Fits(ratios[i], basis, out _)) return default;
            var fraction = (ratios[i][fast] - low[fast]) / (high[fast] - low[fast]);
            if (fraction is > .05f and < .95f) intermediate = true;
        }
        if (!intermediate || !Fits(ratio, basis, out var by)) return default;
        Baseline = basis;
        Status = "已校准";
        return by > .00002f ? new(pattern * by, by) : default;
    }

    private bool Fits(Vector3 ratio, Vector3 basis, out float depth)
    {
        var gain = ratio / basis - Vector3.One;
        depth = Vector3.Dot(gain, pattern) / pattern.LengthSquared();
        return depth is >= -.00002f and <= .54002f
            && Vector3.DistanceSquared(gain, pattern * depth) < 2.5e-9f;
    }
}
