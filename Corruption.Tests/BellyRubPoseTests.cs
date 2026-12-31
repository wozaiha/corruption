using System.Numerics;
using Corruption.Core;
using Xunit;

namespace Corruption.Tests;

public class BellyRubPoseTests
{
    [Fact]
    public void WristUsesTheFittedSkinAndTheAppliedBoneWeights()
    {
        var surface = new BellySurface(.10f, .10f, .08f, .02f, .3f, .2f, .5f, 0);
        var change = new BellyAdjustment(new(Vector3.UnitZ * .2f, Vector3.UnitZ * .04f),
            new(Vector3.UnitZ * .1f, Vector3.UnitZ * .002f), default, 1);
        Assert.Equal(.12f, surface.Reach(true, default), 5);
        Assert.Equal(.144f, surface.Reach(true, change), 5);
        Assert.Equal(.14f, surface.Reach(false, change), 5);
        Assert.Equal(RubShape.Default.Forward, default(BellySurface).Reach(false, change));
    }

    [Fact]
    public void TheHandComesEasesInStaysAndGoes()
    {
        Assert.Equal(0f, BellyRub.Weight(0f));
        Assert.True(BellyRub.Weight(0.2f) is > 0f and < 1f);
        Assert.Equal(1f, BellyRub.Weight(BellyRub.Seconds / 2f));
        Assert.True(BellyRub.Weight(BellyRub.Seconds - 0.2f) is > 0f and < 1f);
        Assert.Equal(0f, BellyRub.Weight(BellyRub.Seconds));
        Assert.Equal(0f, BellyRub.Weight(float.NaN));
    }

    [Fact]
    public void TheHandCirclesInFrontOfTheHipsAndFurtherOutOnABiggerBelly()
    {
        var shape = RubShape.Default;
        var hips = new Vector3(0, 1, 0);
        var centre = hips + Vector3.UnitY * shape.Up + Vector3.UnitZ * shape.Forward;
        for (var t = 0f; t < 2f; t += 0.13f)
        {
            var at = BellyRub.HandAt(shape, hips, Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX, 0f, t);
            Assert.Equal(shape.Radius, Vector3.Distance(at, centre), 4);
            Assert.Equal(centre.Z, at.Z, 5);
        }
        var big = BellyRub.HandAt(shape, hips, Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX, 0.2f, 0f);
        Assert.Equal(centre.Z + 0.2f, big.Z, 5);
    }

    [Fact]
    public void TheElbowKeepsBothLengthsAndBendsTowardThePole()
    {
        var shoulder = new Vector3(-0.2f, 1.4f, 0);
        var target = new Vector3(0, 1.05f, 0.15f);
        var pole = new Vector3(-1, -0.5f, 0);
        var elbow = BellyRub.Elbow(shoulder, target, 0.27f, 0.25f, pole);
        Assert.Equal(0.27f, Vector3.Distance(shoulder, elbow), 4);
        Assert.Equal(0.25f, Vector3.Distance(elbow, target), 4);
        var middle = (shoulder + target) / 2f;
        Assert.True(Vector3.Dot(elbow - middle, pole) > 0);
    }

    [Fact]
    public void ATargetOutOfReachGetsAStraightArmTowardIt()
    {
        var shoulder = new Vector3(0, 1.4f, 0);
        var elbow = BellyRub.Elbow(shoulder, shoulder + Vector3.UnitZ * 5f, 0.27f, 0.25f, -Vector3.UnitY);
        Assert.Equal(0.27f, Vector3.Distance(shoulder, elbow), 4);
        Assert.True(Vector3.Dot(Vector3.Normalize(elbow - shoulder), Vector3.UnitZ) > 0.99f);
        Assert.True(float.IsFinite(BellyRub.Elbow(shoulder, shoulder, 0.27f, 0.25f, Vector3.UnitX).Y));
    }
}
