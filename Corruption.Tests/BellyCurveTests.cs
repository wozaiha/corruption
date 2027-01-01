using System.Numerics;
using Corruption.Core;

namespace Corruption.Tests;

public class BellyCurveTests
{
    private static BellyFit Fit(BellyProfile profile, bool compatible = true, bool skin = true)
    {
        var joint = new BellyJoint(new(0, 1.037f, 0), Quaternion.Identity);
        var special = profile is BellyProfile.Belly04 or BellyProfile.Eve;
        var fitter = new BellyFitter(joint, joint, special ? joint : null);
        var depths = profile switch
        {
            BellyProfile.Eve => new Vector3(.1042f, .1091f, .1087f),
            BellyProfile.Rue => new Vector3(.1163f, .1167f, .1125f),
            BellyProfile.Neo => new Vector3(.0977f, .1012f, .1013f),
            _ => new Vector3(.101f, .1014f, .0998f)
        };
        for (int i = 0; i < 12; ++i)
        {
            var x = i * .003f;
            fitter.Add(new(x,1.1f,-.05f), .2f,0,0);
            fitter.Add(new(x,.92f,-.1f), 0,.25f,0);
            for (int j = 0; j < 3; ++j)
                fitter.Add(new(x,.96f + j*.07f,depths[j]), .3f,.3f,special ? .34f : 0,
                    profile == BellyProfile.Rue ? .09f : 0,skin);
            fitter.Add(new(x,1.03f,.15f), .5f,.5f,0); // loose garment
        }
        return fitter.Fit(special, compatible);
    }

    [Theory]
    [InlineData(BellyProfile.Belly04, 112f)]
    [InlineData(BellyProfile.Eve, 113f)]
    [InlineData(BellyProfile.Rue, 6.04222f)]
    [InlineData(BellyProfile.Yab, 18.52465f)]
    [InlineData(BellyProfile.Neo, 17.44483f)]
    public void SkinSelectsCurveAndEveryStepStaysWithinLimits(BellyProfile profile, float offset)
    {
        var fit = Fit(profile);
        Assert.Equal(profile, fit.Profile);
        Assert.Equal(offset, fit.Adjust(1,BellyTuning.Default).Main.Offset.Z * 1000, 2);
        var width = fit.Special ? .075f : 0;
        Assert.Equal(width, fit.Adjust(1,BellyTuning.Default).Spine.Gain.X, 5);
        Assert.Equal(width * .3f, fit.Adjust(.5f,BellyTuning.Default).Spine.Gain.X, 5);
        var initial = new BellyPose(Vector3.One,Vector3.UnitY);
        for (int i = 0; i <= 100; ++i)
        foreach (float angle in new[] { -45f, 0, 45f })
        {
            var a = fit.Adjust(i / 100f, new(1.5f, angle, angle));
            Assert.InRange(a.Estimate.ProfileRatio, 0, 1.00001f);
            foreach (var change in new[] { a.Main, a.Spine, new BellyChange(default,Vector3.UnitZ*a.Lower) })
            {
                var (scale,move) = change.Transform(Quaternion.Identity,Quaternion.Identity);
                Assert.True(BellyShape.TryApply(initial,scale,move,out var end));
                Assert.Equal(initial,new BellyFrame(initial,end,end).Recover(end,out _));
            }
        }
    }

    [Fact]
    public void RueCompensationCoversAllBonesAndCatchesUp()
    {
        var fit = Fit(BellyProfile.Rue);
        var early = fit.Adjust(.44f,BellyTuning.Default);
        Assert.Equal(default,early.Main);
        Assert.Equal(default,early.Spine);
        Assert.Equal(0,early.Lower);
        var mid = fit.Adjust(.6f,BellyTuning.Default);
        var raw = fit.Adjust(.6f,BellyTuning.Default,true);
        Assert.Equal(.607016f,mid.Retained,5);
        Assert.Equal(raw.Main.Gain.Z*mid.Retained,mid.Main.Gain.Z,6);
        Assert.Equal(raw.Spine.Offset.Z*mid.Retained,mid.Spine.Offset.Z,6);
        Assert.Equal(raw.Lower*mid.Retained,mid.Lower,6);
        Assert.Equal(fit.Adjust(.9f,BellyTuning.Default,true),fit.Adjust(.9f,BellyTuning.Default));
        Assert.Equal(.114f,fit.Adjust(1,BellyTuning.Default).Lower,5);
    }

    [Fact]
    public void IncompatibleRueOrUnidentifiedSkinFallsBack()
    {
        Assert.Equal(BellyProfile.Generic,Fit(BellyProfile.Rue,false).Profile);
        Assert.Equal(BellyProfile.Generic,Fit(BellyProfile.Yab,skin:false).Profile);
        Assert.Equal(0,Fit(BellyProfile.Rue,false).Adjust(1,BellyTuning.Default).Lower);
    }
}
