using System.Numerics;
using Corruption.Core;

namespace Corruption.Tests;

public class BellyCoverageTests
{
    [Theory]
    [InlineData(7, 0, 0, false)]
    [InlineData(8, 0, 0, true)]
    [InlineData(8, 1, 2, true)]
    [InlineData(8, 2, 0, false)]
    [InlineData(9, 2, 0, true)]
    [InlineData(10, 0, 3, false)]
    public void CoverageMatchesSlappyThresholds(int count, int covered, int split, bool expected)
    {
        static Vector3 Point(int i) => new(-.191f + .03f * i, .99f, .1f);
        var grid = new BellyGrid();
        for (int i = 0; i < count; i++)
        {
            grid.Add(Point(i), .1f);
            grid.Add(Point(i), 0);
        }
        grid.FinishMesh(true);
        for (int i = 0; i < count; i++) grid.Add(Point(i), i < covered ? .019f : .02f);
        grid.FinishMesh(false);
        for (int i = 0; i < split; i++) grid.Add(Point(i), 0);
        grid.FinishMesh(true);
        var fit = grid.Measure();
        Assert.Equal(new BellyCoverage(count, covered, split), fit);
        Assert.Equal(expected, fit.Compatible);
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(7, 2, false)]
    [InlineData(8, 2, true)]
    [InlineData(9, 2, false)]
    public void ClothingWarningRequiresEnoughFollowingRegions(int following, int covered, bool expected)
        => Assert.Equal(expected, new BellyCoverage(following, covered, 0).ClothingRisk);

    [Fact]
    public void RigidSkinNeedsOtherSkinToCountAsSplit()
    {
        var grid = new BellyGrid();
        grid.Add(new(-.001f), 0);
        grid.Add(new(.001f), .099f);
        grid.FinishMesh(true);
        grid.Add(new(-.002f), .5f);
        grid.FinishMesh(false);
        Assert.Equal(new BellyCoverage(1, 0, 0), grid.Measure());
    }

    [Theory]
    [InlineData("/mt_c0201b0001_bibo.mtrl", true)]
    [InlineData("MT_C1801F0001_fac_a", true)]
    [InlineData("mt_c0101e0080_top_a.mtrl", false)]
    public void ClassifiesByMaterial(string material, bool expected)
        => Assert.Equal(expected, BellyGrid.IsSkin(material));

    [Fact]
    public void SavedTuningRoundTrips()
    {
        var original = new BellyTuning(1.25f, 35, -14);
        var json = System.Text.Json.JsonSerializer.Serialize(original);
        Assert.Equal(original, System.Text.Json.JsonSerializer.Deserialize<BellyTuning>(json));
    }

    private static BellyFit Sample(bool special, float rear = -.05f)
    {
        var joint = new BellyJoint(new(0, 1.037f, 0), Quaternion.Identity);
        var fitter = new BellyFitter(joint, joint, joint);
        for (int i = 0; i < 12; i++)
        {
            fitter.Add(new(i * .005f, 1.10f, rear), .6f, .15f, 0);
            fitter.Add(new(i * .005f, .92f, -.11f), 0, .8f, 0);
            fitter.Add(new(i * .005f, 1.22f, .11f), .09f, 0, 0);
        }
        return fitter.Fit(special);
    }

    [Fact]
    public void SpecialSpineCompensatesAtActualBackDepth()
    {
        var a = Sample(true);
        var b = Sample(true, -.06f);
        Assert.Equal(.05f * a.Spine.Gain.Z, a.Spine.Offset.Z, 5);
        Assert.True(a.Spine.Offset.Z < b.Spine.Offset.Z);
        Assert.True(a.Peaks.Back < .001f);
        Assert.Equal(0, a.Peaks.Seat);
        Assert.Equal(.074f, a.Main.Offset.Z);
    }

    [Fact]
    public void SpineCapDoesNotSuppressIsolatedBelly()
    {
        var fit = Sample(true) with { Peaks = new(0, 0, 0, 0, 3) };
        var large = fit.Adjust(1, new(1.5f, 0, 0));
        Assert.Equal(3, large.Estimate.Chest, 5);
        Assert.Equal(.074f * 1.5f, large.Main.Offset.Z, 5);
        Assert.Equal(fit.Spine.Gain.Z, large.Spine.Gain.Z, 5);
    }

    [Fact]
    public void StandardTargetsEightyPercentOfDedicatedProjection()
    {
        var joint = new BellyJoint(new(0, 1.037f, 0), Quaternion.Identity);
        var fitter = new BellyFitter(joint, joint, null);
        for (int i = 0; i < 12; i++)
        {
            var x = i * .003f;
            fitter.Add(new(x, 1.10f, -.05f), .6f, .15f, 0);
            fitter.Add(new(x, .92f, -.10f), 0, .8f, 0);
            fitter.Add(new(x, 1.03f, .10f), .4f, .6f, 0);
        }
        var fit = fitter.Fit(false);
        var a = fit.Adjust(1, BellyTuning.Default);
        float Forward(BellyChange c) => .10f * c.Gain.Z + c.Offset.Z;
        Assert.Equal(.032f, .4f * Forward(a.Spine) + .6f * Forward(a.Main), 5);
        Assert.InRange(a.Estimate.StandardRatio, 0, 1.00001f);
    }

    [Fact]
    public void MissingSeatSamplesDisablePelvisMotion()
    {
        var joint = new BellyJoint(new(0, 1.037f, 0), Quaternion.Identity);
        var fit = new BellyFitter(joint, joint, null).Fit(false);
        Assert.True(fit.Sparse);
        Assert.Equal(default, fit.Main);
        Assert.True(fit.Spine.Gain.Z > 0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LimitsAndRestorationAtAllStages(bool special)
    {
        var fit = Sample(special);
        Assert.False(fit.Sparse);
        Assert.True(fit.Main.Gain.Z > 0);
        Assert.Equal(default, fit.Adjust(0, BellyTuning.Default).Main);
        Assert.Equal(default, fit.Adjust(1, new(0,0,0)).Spine);
        foreach (var stage in new[] { .25f, .6f, 1f })
        foreach (var angle in new[] { -45f, 0, 45f })
        {
            var applied = fit.Adjust(stage, new(1.5f, angle, angle));
            Assert.InRange(special ? applied.Estimate.Ratio : applied.Estimate.StandardRatio, 0, 1.00001f);
            Assert.Equal(MathF.Sign(angle), MathF.Sign(applied.Main.Offset.X));
            foreach (var change in new[] { applied.Main, applied.Spine })
            {
                var (scale, move) = change.Transform(Quaternion.Identity, Quaternion.Identity);
                var start = new BellyPose(Vector3.One, Vector3.UnitY);
                Assert.True(BellyShape.TryApply(start, scale, move, out var end));
                var final = end with { Scale = end.Scale * 1.2f };
                var restored = new BellyFrame(start, end, final).Recover(end, out _);
                Assert.Equal(start, restored);
            }
        }
    }

    [Fact]
    public void InvalidSettingsAreClamped()
    {
        Assert.Equal(new BellyTuning(1.5f, 45, -45), new BellyTuning(20, 90, -90).Clamped());
        Assert.Equal(BellyTuning.Default, new BellyTuning(float.NaN, float.NaN, float.NaN).Clamped());
    }
}
