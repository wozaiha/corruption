using System.Numerics;

namespace Corruption.Core;

// Live.Pairs has no depth or strength. Only accept the transforms produced by
// Slappy's BellyByBone or its spine fallback. Never attenuate the whole pose.
public readonly record struct BellyPulse(Vector3 Gain, float Forward)
{
    public bool Spine => Forward == 0;
    public static float Keep(float progress)
    {
        if (!float.IsFinite(progress)) return 1;
        var t = Math.Clamp(progress, 0, 1);
        if (t <= .25f) return 1 - .4f * t;
        if (t <= .6f) return .9f - (.3f / .35f) * (t - .25f);
        return .6f - .75f * (t - .6f);
    }

    private static readonly Vector3 Direction = new(0, -.07f, 1);

    internal static Vector3 Pattern(Quaternion rest) => BellyShape.Axes(rest, new(6.6f, 4.8f, 7f));

    public static BellyPulse Detect(BellyFrame frame, Quaternion rest, Quaternion facing, bool spine, bool tracking = false)
    {
        if (!frame.Applied.Valid || !frame.Final.Valid) return default;
        var gain = frame.Final.Scale / frame.Applied.Scale - Vector3.One;
        var move = frame.Final.Position - frame.Applied.Position;
        if (!spine)
        {
            // The hip may turn between Corr's write and Slappy's pass. Fit the
            // magnitude from all three scale axes independently of that rotation.
            var pattern = Pattern(rest);
            var by = Vector3.Dot(gain, pattern) / pattern.LengthSquared();
            if (!(by is > .00002f and <= .54f)) return default;
            var expected = pattern * by;
            if (Vector3.Distance(expected, gain) > (tracking ? .002f : .0005f)) return default;
            // Impact reactions also translate this bone. A precise, non-uniform
            // three-axis match identifies the bulge even when the net motion
            // points backwards. Never feed that extra translation into compensation.
            var spread = Math.Max(expected.X, Math.Max(expected.Y, expected.Z))
                - Math.Min(expected.X, Math.Min(expected.Y, expected.Z));
            if (spread > .00002f && Vector3.DistanceSquared(expected, gain) <= 1e-10f)
                return new(expected, by);
            var axis = Vector3.Transform(Direction, facing);
            var distance = by * Direction.Length();
            // Ambiguous or noisy scale still requires matching translation.
            if (Math.Abs(move.Length() - distance) > (tracking ? .0015f : .0004f)) return default;
            if (!(Vector3.Dot(move, axis) >= move.Length() * Direction.Length() * (tracking ? .94f : .985f)))
                return default;
            return new(expected, by);
        }

        if (move.LengthSquared() > (tracking ? 2.25e-6f : 1e-8f)) return default;
        var z = Vector3.Abs(Vector3.Transform(Vector3.UnitZ, Quaternion.Inverse(rest)));
        int forward = z.X >= z.Y && z.X >= z.Z ? 0 : z.Y >= z.Z ? 1 : 2;
        float amount = gain[forward];
        if (!(amount is > .001f and <= 6f)) return default;
        var across = Math.Min(.6f * amount, .3f);
        for (int i = 0; i < 3; i++)
        {
            if (i == forward) continue;
            var expected = Vector3.Zero;
            expected[forward] = amount;
            expected[i] = across;
            if (Vector3.Distance(expected, gain) < (tracking ? Math.Min(.001f, amount * .05f) : .00015f)) return new(expected, 0);
        }
        return default;
    }

    // Offset is additive, scale multiplicative. Pre-compensate the next render
    // using the last observed gain, preserving Corr's own unattenuated transform.
    public BellyPose Compensate(BellyPose applied, Quaternion facing, float keep)
    {
        if (keep >= 1 || this == default) return applied;
        var scale = applied.Scale * ((Vector3.One + Gain * keep) / (Vector3.One + Gain));
        var offset = Vector3.Transform(Direction * (Forward * (1 - keep)), facing);
        return new(scale, applied.Position - offset);
    }
}

// One sample per completed render, regardless of the number of clothing bones.
// A missing read may bridge two frames. An explicit zero or unrelated transform
// must release immediately, even if there is still a live DPS connection.
public sealed class BellyPulseTracker
{
    private readonly DedicatedBulge dedicated = new();
    public Vector3 BellyBaseline => dedicated.Baseline;
    public string BellyCalibration => dedicated.Status;
    private readonly SpineBulge spineBulge = new();
    public Vector3 SpineBaseline => spineBulge.Baseline;
    private BellyPulse last;
    private long sampledAt;
    private int missed;
    public int Consecutive { get; private set; }
    public int Total { get; private set; }
    public string Status { get; private set; } = "等待采样";
    public BellyPulse Current { get; private set; }
    public BellyPulse Sample => last;

    public void Reset(string reason)
    {
        dedicated.Clear();
        spineBulge.Clear();
        Current = last = default;
        missed = Consecutive = 0;
        Status = reason;
    }

    public BellyPulse Begin(long now, float keep, bool observeOnly = false)
    {
        if (observeOnly)
        {
            Current = default;
            Consecutive = 0;
            return default;
        }
        if (!(keep < 1)) Reset("未启用衰减");
        else if (last != default && (now - sampledAt > 500 || missed >= 3)) Reset("采样中断");
        Current = last;
        if (Current != default) missed++;
        return Current;
    }

    public void Record(long now, BellyFrame? belly, Quaternion rest, Quaternion facing,
        BellyFrame? spine, Quaternion spineRest)
    {
        var pulse = default(BellyPulse);
        if (belly is { } b)
        {
            pulse = dedicated.Read(now, b, rest);
            if (BellyBaseline == default)
                pulse = BellyPulse.Detect(b, rest, facing, false, Current != default && !Current.Spine);
        }
        if (pulse == default && spine is { } s)
        {
            pulse = spineBulge.Read(now, s, spineRest);
            if (SpineBaseline == default)
                pulse = BellyPulse.Detect(s, spineRest, facing, true, Current != default && Current.Spine);
        }
        else if (pulse != default) spineBulge.Clear();
        if (pulse != default)
        {
            last = pulse;
            sampledAt = now;
            missed = 0;
            Status = pulse.Spine ? "跟踪下脊柱" : "跟踪腹骨";
        }
        else if (Current != default && (Current.Spine ? spine : belly) == null)
            Status = "骨骼读数缺失";
        else
        {
            last = default;
            Status = (belly is { } a && a.Applied != a.Final) || (spine is { } c && c.Applied != c.Final)
                ? "变化不符合 SLP 特征" : "未测到额外膨起";
        }

        if (Current == default) Consecutive = 0;
        else { Consecutive++; Total++; }
    }
}
