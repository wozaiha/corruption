using System.Numerics;
using Corruption.Core;

namespace Corruption.Tests;

public class BellyShapeTests
{
    private static readonly BellyPose Base = new(Vector3.One, new(0, 1, 0));
    private static readonly BellyPose Applied = new(new(1.4f, 1.3f, 1.5f), new(0, .994f, .075f));
    private static readonly BellyPose Final = new(new(1.7f, 1.6f, 2.34f), new(0, .99f, .1f));
    private static readonly BellyFrame Previous = new(Base, Applied, Final);

    [Fact]
    public void FrozenPoseDoesNotCompoundOverTenThousandFrames()
    {
        var previous = Previous;
        for (int i = 0; i < 10000; ++i)
        {
            var original = previous.Recover(previous.Final, out int restored);
            Assert.Equal(4, restored);
            Assert.Equal(Base, original);
            Assert.True(BellyShape.TryApply(original, BellyShape.Growth(Quaternion.Identity, true, 1),
                BellyShape.Offset(Quaternion.Identity, 1, true, BellyTuning.Default), out var applied));
            var final = new BellyPose(applied.Scale * 1.56f, applied.Position + new Vector3(0,0,.03f));
            Assert.Equal(2.34f, final.Scale.Z, 5);
            previous = new(original, applied, final);
        }
    }

    [Fact]
    public void PartialAnimationRetainsFreshAxesAndPosition()
    {
        var now = new BellyPose(new(1.03f, Applied.Scale.Y, Final.Scale.Z + .00001f), new(.1f, 1, .3f));
        var recovered = Previous.Recover(now, out int restored);
        Assert.Equal(2, restored);
        Assert.Equal(new Vector3(1.03f, 1, 1), recovered.Scale);
        Assert.Equal(now.Position, recovered.Position);
    }

    [Fact]
    public void DoesNotUndoUnownedChanges()
    {
        var frame = new BellyFrame(Base, Base with { Scale = new(1.1f, 1, 1.3f) }, Final);
        var result = frame.Recover(Final, out int restored);
        Assert.Equal(2, restored);
        Assert.Equal(Final.Position, result.Position);
        Assert.Equal(Final.Scale.Y, result.Scale.Y);
    }

    [Fact]
    public void FreshAnimationPreservedAndCorrAloneRecoverable()
    {
        var fresh = new BellyPose(new(1.02f), new(.2f, .8f, .3f));
        Assert.Equal(fresh, Previous.Recover(fresh, out int restored));
        Assert.Equal(0, restored);
        Assert.Equal(Base, Previous.Recover(Applied, out restored));
        Assert.Equal(4, restored);
    }

    [Fact]
    public void SpineLeavesHeightAndUsesReferenceOrientation()
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        var growth = BellyShape.Growth(turn, false, 1);
        Assert.Equal(1.35f, growth.X, 5);
        Assert.Equal(1, growth.Y);
        Assert.Equal(1.14f, growth.Z, 5);
        Assert.Equal(.075f, BellyShape.Offset(turn, 1, true, BellyTuning.Default).X, 5);
    }

    [Theory]
    [InlineData(BellyMode.Auto, true, true, BellyMode.Bulge)]
    [InlineData(BellyMode.Auto, false, true, BellyMode.Spine)]
    [InlineData(BellyMode.Auto, false, false, null)]
    [InlineData(BellyMode.Bulge, false, true, null)]
    [InlineData(BellyMode.Spine, true, false, null)]
    [InlineData(BellyMode.Spine, true, true, BellyMode.Spine)]
    [InlineData(BellyMode.Bulge, true, true, BellyMode.Bulge)]
    public void SelectsOnlyRequestedBone(BellyMode mode, bool bulge, bool spine, BellyMode? expected)
        => Assert.Equal(expected, BellyShape.Select(mode, bulge, spine));

    [Fact]
    public void UnexplainedScaleJumpIsRejected()
    {
        var partial = Final with { Scale = new(1f, 1f, 1.95f) };
        Assert.False(Previous.Plausible(Previous.Recover(partial, out _)));
        Assert.True(Previous.Plausible(Previous.Recover(Final, out _)));
    }

    [Fact]
    public void GrowthIsBounded()
    {
        Assert.Equal(Vector3.One, BellyShape.Growth(Quaternion.Identity, true, -1));
        Assert.Equal(1.5f, BellyShape.Growth(Quaternion.Identity, true, 3).Z);
        Assert.False(BellyShape.TryApply(Base, new(float.NaN), default, out _));
        Assert.False(BellyShape.TryApply(Base, Vector3.One, new(.12f,0,0), out _));
        Assert.False(BellyShape.TryApply(Applied, new(1.5f), default, out _));
    }
}
