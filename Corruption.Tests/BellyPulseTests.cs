using System.Numerics;
using Corruption.Core;

namespace Corruption.Tests;

public class BellyPulseTests
{
    private static readonly BellyPose Original = new(Vector3.One, Vector3.UnitY);
    private static readonly BellyPose Base = new(new(1.38f, 1.46f, 1.49f), new(0, .985f, .074f));

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 1)]
    [InlineData(.25f, .9f)]
    [InlineData(.6f, .6f)]
    [InlineData(.8f, .45f)]
    [InlineData(1, .3f)]
    [InlineData(2, .3f)]
    [InlineData(float.NaN, 1)]
    public void Curve(float progress, float keep) => Assert.Equal(keep, BellyPulse.Keep(progress), 5);

    [Theory]
    [InlineData(10, 0, 0, true)]
    [InlineData(10, 0, 1, true)]
    [InlineData(0, 0, 0, true)]
    [InlineData(0, 10, 1, false)]
    [InlineData(10, 0, 2, false)]
    [InlineData(0, 0, 3, false)]
    [InlineData(1, 2, 0, false)]
    public void OnlyReceiving(int giver, int receiver, int spot, bool enabled)
        => Assert.Equal(enabled, SlappyDps.Read([(giver, receiver, spot, false)], 0).ReceivingBelly);

    [Fact]
    public void RepeatedBulgePreservesPregnancyAndRecoversOriginal()
    {
        var facing = Quaternion.CreateFromYawPitchRoll(.8f, .6f, .2f);
        var rest = Quaternion.CreateFromYawPitchRoll(.4f, .5f, .3f);
        var move = Vector3.Transform(new Vector3(0, -.07f, 1) * .054f, facing);
        var gain = BellyShape.Axes(rest, new(6.6f, 4.8f, 7)) * .054f;
        var pulse = default(BellyPulse);
        for (int i = 0; i < 1000; i++)
        {
            var input = pulse.Compensate(Base, facing, .3f);
            var final = new BellyPose(input.Scale * (Vector3.One + gain), input.Position + move);
            var frame = new BellyFrame(Original, input, final);
            pulse = BellyPulse.Detect(frame, rest, facing, false);
            Assert.NotEqual(default, pulse);
            Assert.Equal(Original, frame.Recover(final, out _));
            Assert.Equal(Base, pulse.Compensate(Base, facing, 1));
            if (i == 0) continue;
            Assert.True(Vector3.Distance(Base.Scale * (Vector3.One + gain * .3f), final.Scale) < 1e-5f);
            Assert.True(Vector3.Distance(Base.Position + move * .3f, final.Position) < 1e-5f);
        }
    }

    [Theory]
    [InlineData(.2f, .12f)]
    [InlineData(.9f, .3f)]
    public void SpineTracksLocalForwardAndCappedWidth(float amount, float across)
    {
        var rest = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        var gain = new Vector3(amount, 0, across);
        var final = Base with { Scale = Base.Scale * (Vector3.One + gain) };
        var pulse = BellyPulse.Detect(new(Original, Base, final), rest, Quaternion.Identity, true);
        var adjusted = pulse.Compensate(Base, Quaternion.Identity, .6f);
        Assert.Equal(Base.Position, adjusted.Position);
        Assert.True(Vector3.Distance(adjusted.Scale * (Vector3.One + gain), Base.Scale * (Vector3.One + gain * .6f)) < 1e-5f);
    }

    [Fact]
    public void UnexplainedTransformsPassThrough()
    {
        foreach (var final in new[] { Base, Base with { Scale = Base.Scale * 1.1f },
            Base with { Position = Base.Position + Vector3.UnitZ * .03f },
            Base with { Scale = Base.Scale * new Vector3(1.045f, 1, 1.1f) } })
        foreach (var spine in new[] { false, true })
        {
            var pulse = BellyPulse.Detect(new(Original, Base, final), Quaternion.Identity, Quaternion.Identity, spine);
            Assert.Equal(default, pulse);
            Assert.Equal(Base, pulse.Compensate(Base, Quaternion.Identity, .3f));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MovingPoseTracksEveryRenderAfterAcquisition(bool spine)
    {
        var tracker = new BellyPulseTracker();
        var rest = Quaternion.Identity;
        var previous = default(BellyFrame);
        for (int i = 0; i < 1000; i++)
        {
            long now = i * 120L;
            var angle = i * .03f;
            var facing = Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle);
            var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle + (i == 0 ? 0 : .12f));
            var pulse = tracker.Begin(now, .3f);
            if (i > 0)
            {
                Assert.NotEqual(default, pulse);
                Assert.Equal(spine, pulse.Spine);
                Assert.Equal(Original, previous.Recover(previous.Final, out _));
            }
            var applied = pulse.Compensate(Base, facing, .3f);
            float strength = .03f + .02f * MathF.Cos(angle);
            var gain = (spine ? new Vector3(.6f, 0, 1) : new Vector3(6.6f, 4.8f, 7)) * strength;
            var move = spine ? Vector3.Zero : Vector3.Transform(new Vector3(0,-.07f,1) * strength, turned);
            if (i > 0) move += Vector3.UnitX * .0003f;
            previous = new(Original, applied, new(applied.Scale * (Vector3.One + gain), applied.Position + move));
            tracker.Record(now, spine ? null : previous, rest, facing, spine ? previous : null, rest);
            Assert.Equal(i, tracker.Consecutive);
        }
        Assert.Equal(999, tracker.Total);
    }

    [Fact]
    public void TrackingExpiresOnMissingSamplesAndStopsOnZeroOrBypass()
    {
        var tracker = new BellyPulseTracker();
        var id = Quaternion.Identity;
        var final = Base with { Scale = Base.Scale * new Vector3(1.12f,1,1.2f) };
        var frame = new BellyFrame(Original, Base, final);
        void Record(long at, BellyFrame? sample) => tracker.Record(at, null, id, id, sample, id);
        Record(0, frame);
        for (int t = 1; t <= 3; t++)
        {
            Assert.NotEqual(default, tracker.Begin(t, .3f));
            Record(t, null);
        }
        Assert.Equal(default, tracker.Begin(4, .3f));
        Record(4, frame);
        Assert.NotEqual(default, tracker.Begin(5, .3f));
        Record(5, frame with { Final = Base });
        Assert.Equal(default, tracker.Begin(6, .3f));
        Record(6, frame);
        Assert.Equal(default, tracker.Begin(7, 1));
        Assert.Equal(default, tracker.Begin(8, .3f));
        Record(8, frame);
        Assert.Equal(default, tracker.Begin(509, .3f));
    }

    [Theory]
    [InlineData(.057584f, -.002226f, .002799f, -.002750f)]
    [InlineData(.000282f, -.00371f, .003372f, -.004582f)]
    [InlineData(.000049f, -.00371f, .003372f, -.004582f)]
    public void DedicatedBoneRetainsIndependentMotion(float by, float x, float y, float z)
    {
        var rest = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2);
        var gain = new Vector3(7, 4.8f, 6.6f) * by;
        var extra = new Vector3(x, y, z);
        var move = new Vector3(0, -.07f, 1) * by;
        var final = new BellyPose(Base.Scale * (Vector3.One + gain), Base.Position + move + extra);
        var pulse = BellyPulse.Detect(new(Original, Base, final), rest, Quaternion.Identity, false);
        Assert.Equal(by, pulse.Forward, 6);
        var corrected = pulse.Compensate(Base, Quaternion.Identity, .3f);
        Assert.True(Vector3.Distance(Base.Position + .3f * move + extra, corrected.Position + move + extra) < 1e-6f);
    }

    [Theory]
    [InlineData(.894f, .908f, .909f)]
    [InlineData(1.02f, 1.13f, .87f)]
    public void SpineLearnsFixedScaleAndIgnoresIndependentMovement(float height, float depth, float width)
    {
        var tracker = new BellyPulseTracker();
        var basis = new Vector3(height, depth, width);
        var rest = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2);
        var move = new Vector3(.001f, -.003f, .007f);
        var amounts = new[] { .12f, .16f, .21f, .3f, .57f, .68f, .34f, 0f };
        for (int i = 0; i < amounts.Length; i++)
        {
            var bypass = i < 4;
            var pulse = tracker.Begin(i, bypass ? 1 : .3f, bypass);
            if (bypass) Assert.Equal(default, pulse);
            else Assert.Equal(amounts[i - 1], pulse.Gain.Y, 4);
            var applied = pulse.Compensate(Base, Quaternion.Identity, .3f);
            Assert.Equal(Base.Position, applied.Position);
            var strength = amounts[i];
            var growth = new Vector3(1, 1 + strength, 1 + Math.Min(.3f, .6f * strength));
            var result = new BellyPose(applied.Scale * growth * basis, applied.Position + move);
            tracker.Record(i, null, rest, Quaternion.Identity, new(Original, applied, result), rest);
            if (i >= 3) Assert.True(Vector3.Distance(basis, tracker.SpineBaseline) < .00005f);
        }
        Assert.Equal(default, tracker.Begin(8, .3f));
        tracker.Record(8, null, rest, Quaternion.Identity, new(Original, Base, Base), rest);
        Assert.Equal(default, tracker.SpineBaseline);
    }

    [Fact]
    public void ConstantBodyScalingDoesNotTriggerCalibration()
    {
        var tracker = new BellyPulseTracker();
        var result = Base with { Scale = Base.Scale * new Vector3(.9f, 1.1f, 1.2f) };
        for (int i = 0; i < 60; i++)
        {
            Assert.Equal(default, tracker.Begin(i, .3f));
            tracker.Record(i, null, Quaternion.Identity, Quaternion.Identity, new(Original, Base, result), Quaternion.Identity);
            Assert.Equal(default, tracker.SpineBaseline);
        }
    }

    [Theory]
    [InlineData(.894f, .908f, .909f)]
    [InlineData(1.15f, .82f, 1.09f)]
    [InlineData(.9f, .9f, .9f)]
    public void DedicatedCalibrationDoesNotRequireZeroDepth(float x, float y, float z)
    {
        var tracker = new BellyPulseTracker();
        var basis = new Vector3(x, y, z);
        var rest = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2);
        var pattern = new Vector3(7, 4.8f, 6.6f);
        var extra = new Vector3(.006f, -.008f, -.005f);
        var depths = new[] { .023f, .035f, .043f, .04f, .051f, .051f, 0 };
        for (int i = 0; i < depths.Length; i++)
        {
            var bypass = i < 4;
            var pulse = tracker.Begin(i, bypass ? 1 : .3f, bypass);
            if (bypass) Assert.Equal(default, pulse);
            else Assert.Equal(depths[i - 1], pulse.Forward, 5);
            var applied = pulse.Compensate(Base, Quaternion.Identity, .3f);
            var move = new Vector3(0, -.07f, 1) * depths[i];
            var final = new BellyPose(applied.Scale * basis * (Vector3.One + pattern * depths[i]),
                applied.Position + move + extra);
            tracker.Record(i, new(Original, applied, final), rest, Quaternion.Identity, null, rest);
            if (i >= 3) Assert.True(Vector3.Distance(basis, tracker.BellyBaseline) < .00005f);
            if (i == 5)
            {
                Assert.True(Vector3.Distance(Base.Scale * basis * (Vector3.One + pattern * depths[i] * .3f), final.Scale) < .00005f);
                Assert.True(Vector3.Distance(Base.Position + move * .3f + extra, final.Position) < .00001f);
            }
        }
        Assert.Equal(default, tracker.Begin(7, .3f));
    }

    [Fact]
    public void ChangingPresetRequiresNewEvidence()
    {
        var tracker = new BellyPulseTracker();
        var id = Quaternion.Identity;
        void Record(int frame, Vector3 basis, float by)
        {
            tracker.Begin(frame, .3f);
            var final = Base with { Scale = Base.Scale * basis * (Vector3.One + new Vector3(6.6f, 4.8f, 7) * by) };
            tracker.Record(frame, new(Original, Base, final), id, id, null, id);
        }

        var first = new Vector3(.8f, .9f, 1.1f);
        var second = new Vector3(1.05f, .88f, 1.02f);
        for (int i = 0; i < 20; i++) Record(i, first, .02f);
        Assert.Equal(default, tracker.BellyBaseline);
        Assert.Equal(default, tracker.Sample);
        for (int i = 20; i < 24; i++) Record(i, first, (i - 20) * .01f);
        Assert.True(Vector3.Distance(first, tracker.BellyBaseline) < .00005f);
        Record(24, second, .01f);
        Assert.Equal(default, tracker.BellyBaseline);
        Assert.Equal(default, tracker.Sample);
        for (int i = 25; i < 28; i++) Record(i, second, (i - 23) * .01f);
        Assert.True(Vector3.Distance(second, tracker.BellyBaseline) < .00005f);
        tracker.Reset("手动重新校准");
        Assert.Equal(default, tracker.BellyBaseline);
        Assert.Equal(default, tracker.Sample);
        Assert.Equal(default, tracker.Begin(28, .3f));
    }
}
