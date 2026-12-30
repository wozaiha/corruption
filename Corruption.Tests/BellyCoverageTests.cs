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

    [Fact]
    public void SizeAndDirectionAreIndependentOfProgress()
    {
        var q = Quaternion.Identity;
        Assert.Equal(Vector3.One, BellyShape.Growth(q, true, 1, 0));
        Assert.Equal(1.75f, BellyShape.Growth(q, true, 1, 1.5f).Z);
        Assert.Equal(Vector3.Zero, BellyShape.Offset(q, 1, false, BellyTuning.Default));
        foreach (var dedicated in new[] { true, false })
        {
            var right = BellyShape.Offset(q, 1, dedicated, new(1.5f, 45, 45));
            var left = BellyShape.Offset(q, 1, dedicated, new(1.5f, -45, -45));
            Assert.True(right.Y > 0 && left.Y < 0);
            Assert.True(right.X > 0 && left.X < 0);
            Assert.True(BellyShape.TryApply(new(Vector3.One, Vector3.Zero),
                BellyShape.Growth(q, dedicated, 1, 1.5f), right, out _));
        }
        Assert.Equal(new BellyTuning(1.5f, 45, -45), new BellyTuning(20, 90, -90).Clamped());
        Assert.Equal(BellyTuning.Default, new BellyTuning(float.NaN, float.NaN, float.NaN).Clamped());
    }
}
