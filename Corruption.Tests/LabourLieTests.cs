using System.Numerics;
using Corruption.Core;

namespace Corruption.Tests;

public class LabourLieTests
{
    private static readonly LieShape Shape = LieShape.Default;

    private static void Near(Vector3 expected, Vector3 actual, float within = 1e-4f)
        => Assert.True(Vector3.Distance(expected, actual) <= within, $"expected {expected}, got {actual}");

    [Fact]
    public void RestoreOnlyComponentsStillMatchingTheRenderedPose()
    {
        var original = new PoseMotion(Vector3.UnitY, Quaternion.Identity);
        var applied = original.Turn(original.Position, Vector3.Zero, LabourLie.Tilt(Shape, 1));
        var final = applied with { Position = Vector3.UnitX };
        Assert.Equal(original, applied.Recover(original, applied, final));
        Assert.Equal(original, final.Recover(original, applied, final));
        var fresh = new PoseMotion(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitY, .7f));
        Assert.Equal(fresh, fresh.Recover(original, applied, final));
        var partial = final with { Rotation = fresh.Rotation };
        Assert.Equal(original with { Rotation = fresh.Rotation }, partial.Recover(original, applied, final));
    }

    [Fact]
    public void LyingPutsTheHeadBehindAndTheFrontUp()
    {
        var hips = new Vector3(0, 0.95f, 0.02f);
        var turn = LabourLie.Tilt(Shape, 1);
        var to = LabourLie.HipsAt(Shape, hips, 1);
        Near(new Vector3(0, Shape.Floor, 0.02f), to);
        // The head, straight above the hips, ends up behind them at the same height off the floor.
        Near(new Vector3(0, Shape.Floor, 0.02f - 0.6f), LabourLie.Carry(hips + new Vector3(0, 0.6f, 0), hips, to, turn));
        // The belly, in front of the hips, ends up above them.
        Near(new Vector3(0, Shape.Floor + 0.1f, 0.02f), LabourLie.Carry(hips + new Vector3(0, 0, 0.1f), hips, to, turn));
        // The feet, below, end up out in front. A side stays its side.
        Near(new Vector3(0.1f, Shape.Floor, 0.02f + 0.9f), LabourLie.Carry(hips + new Vector3(0.1f, -0.9f, 0), hips, to, turn));
    }

    [Fact]
    public void AtNoWeightNothingMoves()
    {
        var hips = new Vector3(0, 0.95f, 0.02f);
        var at = new Vector3(0.2f, 1.4f, -0.1f);
        Near(at, LabourLie.Carry(at, hips, LabourLie.HipsAt(Shape, hips, 0), LabourLie.Tilt(Shape, 0)));
        Assert.Equal(Quaternion.Identity, LabourLie.Part(LabourLie.Tilt(Shape, 1), 0));
        Assert.Equal(0, LabourLie.Ease(0));
        Assert.Equal(1, LabourLie.Ease(1));
        Assert.Equal(0.5f, LabourLie.Ease(0.5f), 5);
        Assert.Equal(1, LabourLie.Ease(4));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void ThighsLiftAndSpreadToTheirOwnSide(float side)
    {
        var direction = LabourLie.ThighDirection(Shape, side);
        Assert.Equal(1, direction.Length(), 5);
        Assert.True(direction.Y > 0.5f);
        Assert.True(direction.Z > 0.3f);
        Assert.Equal(side, MathF.Sign(direction.X));
        Assert.Equal(MathF.Sin(Shape.SpreadDegrees * MathF.PI / 180), MathF.Abs(direction.X), 5);
    }

    [Fact]
    public void TheShinBringsTheAnkleDownToItsHeight()
    {
        var thigh = LabourLie.ThighDirection(Shape, 1);
        var knee = new Vector3(0.1f, Shape.Floor, 0) + thigh * 0.42f;
        var shin = LabourLie.ShinDirection(thigh, knee.Y, 0.40f, Shape.AnkleHeight);
        Assert.Equal(1, shin.Length(), 5);
        Assert.Equal(Shape.AnkleHeight, (knee + shin * 0.40f).Y, 4);
        // On the way the thigh was going along the ground, never back under it.
        Assert.True(shin.Z > 0);
        Assert.True(shin.X > 0);
    }

    [Fact]
    public void AShinTooShortToReachPointsStraightDown()
    {
        var shin = LabourLie.ShinDirection(Vector3.UnitZ, 1.0f, 0.3f, 0.09f);
        Near(-Vector3.UnitY, shin);
        Near(Vector3.UnitZ, LabourLie.ShinDirection(Vector3.UnitZ, 0.05f, 0.3f, 0.09f));
        // A thigh pointing straight up still has somewhere to go.
        Assert.True(float.IsFinite(LabourLie.ShinDirection(Vector3.UnitY, 0.5f, 0.4f, 0.09f).Length()));
    }

    [Theory]
    [InlineData(0, 0, 1, 0, 1, 0)]
    [InlineData(0, 0, 1, 0.5f, 0.7f, 0.5f)]
    [InlineData(1, 0, 0, -1, 0, 0)]
    [InlineData(0, 1, 0, 0, -1, 0)]
    [InlineData(0, 0, 2, 0, 0, 5)]
    public void FromToTurnsOneDirectionIntoTheOther(float ax, float ay, float az, float bx, float by, float bz)
    {
        var from = new Vector3(ax, ay, az);
        var to = new Vector3(bx, by, bz);
        var turn = LabourLie.FromTo(from, to);
        Assert.Equal(1, turn.Length(), 5);
        Near(Vector3.Normalize(to), Vector3.Transform(Vector3.Normalize(from), turn), 1e-3f);
    }

    [Fact]
    public void FromToOfNothingIsNoTurn()
    {
        Assert.Equal(Quaternion.Identity, LabourLie.FromTo(Vector3.Zero, Vector3.UnitY));
        Assert.Equal(Quaternion.Identity, LabourLie.FromTo(Vector3.UnitY, Vector3.Zero));
    }

    [Fact]
    public void PartOfATurnGoesPartOfTheWay()
    {
        var whole = LabourLie.FromTo(Vector3.UnitZ, Vector3.UnitY);
        var half = Vector3.Transform(Vector3.UnitZ, LabourLie.Part(whole, 0.5f));
        Near(Vector3.Normalize(new Vector3(0, 1, 1)), half, 1e-3f);
        Assert.Equal(whole, LabourLie.Part(whole, 1));
    }

    [Fact]
    public void FlatDropsTheHeight()
    {
        Near(Vector3.UnitZ, LabourLie.Flat(new Vector3(0, 3, 2))!.Value);
        Assert.Null(LabourLie.Flat(Vector3.UnitY));
    }
}
