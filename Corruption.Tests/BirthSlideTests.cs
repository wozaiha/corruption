using System.Numerics;
using Corruption.Core;
using Xunit;

namespace Corruption.Tests;

public class BirthSlideTests
{
    private static void Near(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, got {actual}");

    [Fact]
    public void NothingShowsBeforeTheFirstPush()
    {
        Assert.Equal(0f, BirthSlide.Target(0, 5, false));
        Assert.Equal(0f, BirthSlide.Target(3, 0, false));
    }

    [Fact]
    public void EachPushBringsItFurtherAndTheBirthBringsItOut()
    {
        var two = BirthSlide.Target(2, 5, false);
        var four = BirthSlide.Target(4, 5, false);
        Assert.True(two > 0 && four > two && four < 1f);
        Assert.Equal(BirthSlide.Crowning, BirthSlide.Target(9, 5, false));
        Assert.Equal(1f, BirthSlide.Target(0, 5, true));
    }

    [Fact]
    public void ItSlidesOutOverTimeAndNeverBackIn()
    {
        var shown = BirthSlide.Step(0f, 1f, BirthSlide.SlideSeconds / 2f);
        Assert.Equal(0.5f, shown, 3);
        Assert.Equal(1f, BirthSlide.Step(shown, 1f, 10f));
        Assert.Equal(0.6f, BirthSlide.Step(0.6f, 0.2f, 1f));
        Assert.Equal(0f, BirthSlide.Step(float.NaN, 1f, 1f));
    }

    [Fact]
    public void ItStartsWithTheHeadAtTheOpeningAndEndsPastIt()
    {
        var shape = SlideShape.Default;
        var start = BirthSlide.FeetAt(shape, 0f, 1f);
        Assert.Equal(shape.OpeningForward, start.Z + shape.Length, 4);
        Assert.Equal(shape.OpeningHeight, start.Y, 4);
        var end = BirthSlide.FeetAt(shape, 1f, 1f);
        Assert.Equal(shape.OpeningForward + shape.Gap, end.Z, 4);
        Assert.Equal(shape.RestHeight, end.Y, 4);
    }

    [Fact]
    public void ItLiesOnItsBackWithTheHeadAwayFromHer()
    {
        var turn = BirthSlide.Turn();
        Near(Vector3.UnitZ, Vector3.Transform(Vector3.UnitY, turn));
        Near(Vector3.UnitY, Vector3.Transform(Vector3.UnitZ, turn));
    }

    [Fact]
    public void ItFollowsWhichWaySheFaces()
    {
        var shape = SlideShape.Default;
        var mother = new Vector3(10, 2, -4);
        var (at, turn) = BirthSlide.Place(shape, mother, MathF.PI / 2f, 1f, 1f);
        // Facing a quarter turn, her forward is along X.
        Near(mother + new Vector3(shape.OpeningForward + shape.Gap, shape.RestHeight, 0), at);
        Near(Vector3.UnitX, Vector3.Transform(Vector3.UnitY, turn));
        Near(Vector3.UnitY, Vector3.Transform(Vector3.UnitZ, turn));
    }

    [Fact]
    public void ABiggerOneLiesHigherAndFurtherOut()
    {
        var shape = SlideShape.Default;
        var small = BirthSlide.FeetAt(shape, 1f, 1f);
        var big = BirthSlide.FeetAt(shape, 1f, 2f);
        Assert.True(big.Y > small.Y);
        Assert.Equal(small.Z, big.Z, 4);
        Assert.True(BirthSlide.FeetAt(shape, 0f, 2f).Z < BirthSlide.FeetAt(shape, 0f, 1f).Z);
    }
}

public class BirthDisplayTests
{
    [Fact]
    public void RequiresLyingAndDoesNotShowAfterCancellation()
    {
        var display = new BirthDisplay();
        Assert.Null(display.Update(0, true, false, 0, 2, 5, default, 0));
        Assert.Null(display.Update(1, true, true, 0, 0, 5, default, 0));
        Assert.NotNull(display.Update(2, true, true, 0, 1, 5, default, 0));
        Assert.Null(display.Update(3, false, false, 0, 1, 5, default, 0));
        Assert.False(display.Active);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void KeepsBirthLocationForFourSeconds(int count)
    {
        var display = new BirthDisplay();
        display.Update(0, true, true, 3, 3, 4, Vector3.UnitX, 1.5f);
        Assert.Equal((1f, Vector3.UnitX, 1.5f), display.Update(10, false, false, 3 + count, 0, 4, default, 0));
        Assert.NotNull(display.Update(4009, false, false, 3 + count, 0, 4, default, 0));
        Assert.Null(display.Update(4010, false, false, 3 + count, 0, 4, default, 0));
        Assert.False(display.Active);
    }

    [Fact]
    public void ResetAndInterruptedPoseDoNotReuseOldLocation()
    {
        var display = new BirthDisplay();
        display.Update(0, true, true, 0, 2, 5, default, 0);
        display.Reset();
        Assert.Null(display.Update(1, false, false, 1, 0, 5, default, 0));
        display.Update(2, true, true, 1, 2, 5, default, 0);
        Assert.Null(display.Update(3, true, false, 1, 2, 5, default, 0));
        Assert.Null(display.Update(4, false, false, 2, 0, 5, default, 0));
    }
}
