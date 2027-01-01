using System.Numerics;

namespace Corruption.Core;

public enum BellyProfile { Generic, Belly04, Eve, Rue, Yab, Neo }

// Calibrated on the visible rest meshes. The render hook only interpolates adjacent
// keys. Linear interpolation of the two displacement bounds is conservative.
internal sealed class BellyCurve
{
    private readonly record struct Key(BellyChange Main, BellyChange Spine, float Lower, BellyEstimate Peaks);
    private readonly Key[] keys = new Key[21];
    internal BellyProfile Profile { get; }

    // 5% steps of the shared progression, relative spine contribution and vertical bias (mm).
    private static ReadOnlySpan<float> Amount =>
        [0,0,0,.00422222f,.01511111f,.03f,.0563879f,.09877581f,.15f,.21785906f,.30f,
         .3891947f,.48f,.56261797f,.64187636f,.72f,.80632439f,.8915613f,.95f,.983034f,1];

    internal static float AmountAt(float progress)
    {
        var x = Math.Clamp(progress, 0, 1) * 20;
        var i = Math.Min((int)x, 19);
        return float.Lerp(Amount[i], Amount[i + 1], x - i);
    }

    internal static float ProgressAt(float amount)
    {
        if (amount <= 0) return 0;
        var keys = Amount;
        for (int i = 1; i < keys.Length; i++)
            if (amount <= keys[i])
                return (i - 1 + (Math.Max(0, amount) - keys[i - 1]) / (keys[i] - keys[i - 1])) / 20;
        return 1;
    }

    private static ReadOnlySpan<float> Rise =>
        [.4f,.403223f,.412069f,.425303f,.441691f,.46f,.487442f,.528496f,.577829f,.630109f,.68f,
         .729515f,.781788f,.833167f,.88f,.928287f,.978171f,1.017221f,1.033f,1.025188f,1];
    private static ReadOnlySpan<float> Lift =>
        [-10,-9.9302f,-9.73219f,-9.42308f,-9.01994f,-8.53989f,-8,-6.9716f,-5.21681f,-3.03894f,
         -.7413f,1.37278f,3,4.34092f,5.68353f,6.85569f,7.68523f,8,7,4.42539f,0];

    // Retained motion from the Rue 70% simulation (14.70 mm native difference).
    // 1% resolution from 44 through 90; this is not a constant 30% scale.
    internal static float RueFactor(float t)
    {
        ReadOnlySpan<float> retained =
        [
            0,.002534f,.022560f,.059395f,.109305f,.167109f,.220971f,.270173f,.316075f,.359142f,
            .399760f,.438255f,.474897f,.509916f,.543505f,.575826f,.607016f,.637174f,.666248f,
            .694136f,.720751f,.746020f,.769887f,.792316f,.813279f,.832762f,.850764f,.867477f,
            .883086f,.897586f,.910979f,.923276f,.934494f,.944656f,.953789f,.961927f,.969109f,
            .975486f,.981144f,.986036f,.990144f,.993472f,.996046f,.997913f,.999138f,.999802f,1
        ];
        float x = Math.Clamp(t * 100 - 44, 0, retained.Length - 1);
        int i = Math.Min((int)x, retained.Length - 2);
        return float.Lerp(retained[i], retained[i + 1], x - i);
    }

    internal BellyCurve(BellyProfile profile, float height, Func<BellyChange, BellyChange, float, BellyEstimate> measure)
    {
        Profile = profile;
        BellyChange Joint(float gain, float y, float z) => new(Vector3.UnitZ * gain, new Vector3(0,y,z) * (.001f * height));
        BellyChange Bulge(float gainY, float y, float z) => new(new(.44f,gainY,.74f), new Vector3(0,y,z) * (.001f * height));
        // End pose and fraction of the middle band's forward movement supplied by the spine.
        var (main, spine, share) = profile switch
        {
            BellyProfile.Belly04 => (Bulge(.66f,-21,112), Joint(.26f,1,10), .1541085f),
            BellyProfile.Eve => (Bulge(.60f,-16,113), Joint(.16f,0,7), .0658923f),
            BellyProfile.Rue => (Joint(.2130141f,6.25165f,6.04222f), Joint(.3130093f,-4.7628f,19.26246f), .4002797f),
            BellyProfile.Yab => (Joint(.3076142f,5.04f,18.52465f), Joint(.444732f,2.33091f,11.2637f), .3192585f),
            BellyProfile.Neo => (Joint(.2443091f,2.19757f,17.44483f), Joint(.4347363f,.13336f,14.71144f), .4106632f),
            _ => throw new ArgumentOutOfRangeException(nameof(profile))
        };
        for (int i = 1; i < keys.Length; i++)
        {
            var factor = Amount[i] / (1 + share * (Rise[i] - 1));
            var root = main;
            if (profile is BellyProfile.Belly04 or BellyProfile.Eve)
            {
                var gain = main.Gain;
                gain.Y *= .78f + .22f * i / 20;
                root = new(gain, main.Offset + Vector3.UnitY * (.001f * height * Lift[i]));
            }
            root = root.Multiply(factor);
            var support = spine.Multiply(factor * Rise[i]);
            if (profile is BellyProfile.Belly04 or BellyProfile.Eve)
                support = support with { Gain = support.Gain + Vector3.UnitX * (.075f * Amount[i]) };
            var lower = profile == BellyProfile.Rue ? .114f * height * factor : 0;
            keys[i] = new(root, support, lower, measure(root, support, lower));
        }
    }

    internal BellyAdjustment Adjust(float t, BellyTuning tuning, Quaternion turn, BellyEstimate weights, bool bypassRue)
    {
        float x = t * 20;
        int i = Math.Min((int)x, 19);
        float u = x - i;
        var a = keys[i];
        var b = keys[i + 1];
        static BellyChange Blend(BellyChange a, BellyChange b, float f)
            => new(Vector3.Lerp(a.Gain,b.Gain,f), Vector3.Lerp(a.Offset,b.Offset,f));
        var main = Blend(a.Main,b.Main,u);
        var spine = Blend(a.Spine,b.Spine,u);
        var lower = float.Lerp(a.Lower,b.Lower,u);
        var moved = Vector3.Transform(main.Offset, turn);
        var extra = 1000 * Vector3.Distance(main.Offset, moved);
        main = main with { Offset = moved };
        var peaks = a.Peaks.At(1-u,b.Peaks,u).At(1,weights,extra);
        var retained = Profile == BellyProfile.Rue && !bypassRue ? RueFactor(t) : 1;
        var size = tuning.Size * retained;
        var ratio = peaks.ProfileRatio;
        // Keep oversized previews inside the pose writer's per-bone limits.
        var length = Math.Max(lower, Math.Max(moved.Length(), spine.Offset.Length()));
        ratio = Math.Max(ratio, Math.Max(length / .11499f, Math.Max(main.Gain.Y, main.Gain.Z) / .75f));
        var limit = 1 / Math.Max(1, size * ratio);
        var applied = size * limit;
        return new(main.Multiply(applied), spine.Multiply(applied), peaks.At(applied,default,0), limit)
            { Lower = lower * applied, Retained = retained };
    }
}
