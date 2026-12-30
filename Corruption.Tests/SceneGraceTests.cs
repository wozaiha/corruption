using Corruption.Core;

namespace Corruption.Tests;

public class SceneGraceTests
{
    private readonly EngineRig rig = new(balance: new Balance().WithoutMoon());
    private readonly SceneSample live;
    private SceneEngine Engine => rig.Engine;

    public SceneGraceTests()
    {
        var bob = new VisiblePlayer(rig.Bob, 1, null, rig.BobTag with { Pose = null });
        live = new SceneSample(null, null, default, [bob], Slappy: new(bob, 1));
        rig.Save.SeenPartners.Add(rig.Bob.Key);
        rig.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        At(0, live);
        rig.Save.SeenActs.Add(Engine.Status.Act!.Key);
    }

    private void At(double second, SceneSample sample) => Engine.Sample(rig.Now.AddSeconds(second), sample);
    private SceneSample Gap(SignalLoss reason = SignalLoss.EmptyPairs) => live with { Slappy = null, Loss = reason };

    [Theory]
    [InlineData(SignalLoss.EmptyPairs)]
    [InlineData(SignalLoss.SlappyError)]
    [InlineData(SignalLoss.PartnerTag)]
    public void ThreeMissedSamplesFreezeBothRewardClocks(SignalLoss loss)
    {
        At(10, live);
        for (var i = 11; i <= 13; i++)
        {
            At(i, Gap(loss));
            Assert.Equal(loss, Engine.Retrying);
            Assert.Equal(i - 10, Engine.RetrySamples);
            Assert.False(Engine.IsVerified);
            Assert.False(Engine.CountingSlappyDps);
            Assert.Equal(0, Engine.LastRewardXp);
            Assert.Equal(6, rig.Save.Xp, 6);
            Assert.Equal(1.5, rig.Save.Arousal, 6);
            Assert.Null(Engine.SlappySecondsLeft(rig.Now.AddSeconds(i)));
        }
        At(14, live);
        Assert.Equal(SignalLoss.None, Engine.Retrying);
        Assert.Equal(6.6, rig.Save.Xp, 6);
        Assert.Equal(1.65, rig.Save.Arousal, 6);
        for (var i = 15; i < 23; i++) At(i, live);
        Assert.Equal(10, rig.Save.Wallet.SceneSecondsUnpaid);
        At(23, live);
        Assert.Equal(20, rig.Save.Wallet.SceneSecondsUnpaid);
        Assert.Equal(12, rig.Save.Xp, 6);
    }

    [Fact]
    public void MissedFirstRewardIsDelayedAndNotPaidTwice()
    {
        At(9, live);
        At(10, Gap());
        At(11, Gap());
        Assert.Equal(0, rig.Save.Xp);
        At(12, live);
        Assert.Equal(6, rig.Save.Xp, 6);
        At(13, live);
        Assert.Equal(6.6, rig.Save.Xp, 6);
    }

    [Theory]
    [InlineData("timeout")]
    [InlineData("late")]
    [InlineData("pause")]
    [InlineData("off")]
    [InlineData("partner")]
    [InlineData("act")]
    [InlineData("range")]
    public void BrokenContinuityStartsANewWindow(string reason)
    {
        At(10, live);
        At(11, Gap());
        var next = live;
        switch (reason)
        {
            case "timeout": At(14, Gap()); break;
            case "late": break;
            case "pause": Engine.Pause(); Engine.Resume(); break;
            case "off": At(12, Gap(SignalLoss.None)); break;
            case "partner":
                var other = live.Visible[0] with { Player = new PeerRecord { Name = "Else" } };
                next = live with { Visible = [other], Slappy = new(other, 1) };
                break;
            case "act": next = live with { OwnAct = rig.Act, OwnPose = rig.Act.Pose }; break;
            case "range":
                var far = live.Visible[0] with { Distance = 4 };
                At(12, live with { Visible = [far], Slappy = new(far, 1) });
                break;
        }
        At(reason is "timeout" or "late" ? 15 : 13, next);
        Assert.True(Engine.IsVerified);
        Assert.Equal(SignalLoss.None, Engine.Retrying);
        Assert.Equal(6, rig.Save.Xp, 6);
        Assert.Equal(0, Engine.LastRewardXp);
    }

    [Fact]
    public void MissingPartnerTagDoesNotSpendSoloTimeOrTriggerClimax()
    {
        rig.Act.Solo = true;
        var bob = new VisiblePlayer(rig.Bob, 1, EngineRig.BobPose, rig.BobTag);
        var normal = new SceneSample(rig.Act, rig.Act.Pose, default, [bob]);
        At(1, normal);
        At(11, normal);
        var before = Engine.SoloSecondsLeft(rig.Now);
        rig.Save.Arousal = 100;
        At(12, normal with { Visible = [], Loss = SignalLoss.PartnerTag });
        Assert.Equal(SceneFailure.Reconnecting, Engine.Status.Failure);
        Assert.Equal(before, Engine.SoloSecondsLeft(rig.Now));
        Assert.NotNull(Engine.TryManualClimax(rig.Now.AddSeconds(12)));
        Assert.Equal(100, rig.Save.Arousal);
        rig.Save.Arousal = 10;
        At(13, normal);
        Assert.Equal(0.6, Engine.LastRewardXp, 6);
    }

    [Fact]
    public void ChangingTheFailureReasonDoesNotRestartTheDeadline()
    {
        At(10, live);
        At(11, Gap());
        At(12, Gap(SignalLoss.PartnerTag));
        At(13, Gap(SignalLoss.SlappyError));
        Assert.Equal(1, Engine.RetrySecondsLeft(rig.Now.AddSeconds(13)));
        At(14, Gap());
        Assert.Equal(SignalLoss.None, Engine.Retrying);
        Assert.False(Engine.IsVerified);
        At(15, live);
        Assert.Equal(10, Engine.VerificationSecondsLeft(rig.Now.AddSeconds(15)));
    }

    [Fact]
    public void IndependentVerifiedDuoStillEarnsWhenDpsDrops()
    {
        var bob = new VisiblePlayer(rig.Bob, 1, EngineRig.BobPose, rig.BobTag);
        var sample = new SceneSample(rig.Act, rig.Act.Pose, default, [bob], Slappy: new(bob, 1));
        rig.Save.SeenActs.Add(rig.Act.Key);
        At(1, sample);
        At(11, sample);
        At(12, sample with { Slappy = null, Loss = SignalLoss.EmptyPairs });
        Assert.True(Engine.IsVerified);
        Assert.False(Engine.CountingSlappyDps);
        Assert.Equal(SignalLoss.None, Engine.Retrying);
        Assert.Equal(0.6, Engine.LastRewardXp, 6);
    }

    [Fact]
    public void SelfDpsCanResumeWithoutSpendingTheGap()
    {
        var self = live with { Slappy = new(null, 1), Visible = [] };
        At(1, self);
        At(11, self);
        var before = Engine.SoloSecondsLeft(rig.Now);
        At(12, Gap());
        Assert.Equal(before, Engine.SoloSecondsLeft(rig.Now));
        At(13, self);
        Assert.Equal(0.3, Engine.LastRewardXp, 6);
        Assert.Equal(before - 1, Engine.SoloSecondsLeft(rig.Now));
    }
}
