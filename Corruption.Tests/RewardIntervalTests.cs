using Corruption.Core;

namespace Corruption.Tests;

public class RewardIntervalTests
{
    private static EngineRig Plain()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Save.SeenActs.Add(r.Act.Key);
        r.Save.SeenPartners.Add(r.Bob.Key);
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        return r;
    }

    [Theory]
    [InlineData(9, 0, 0, 0)]
    [InlineData(10, 6, 1.5, 10)]
    [InlineData(11, 6.6, 1.65, 10)]
    [InlineData(15, 9, 2.25, 10)]
    [InlineData(20, 12, 3, 20)]
    [InlineData(30, 18, 4.5, 30)]
    public void PaysTheFirstWindowOnceThenEachSecond(int seconds, double xp, double arousal, int credited)
    {
        var r = Plain();
        r.Run(seconds + 1); // t=0 establishes the first window.
        Assert.Equal(xp, r.Save.Xp, 6);
        Assert.Equal(arousal, r.Save.Arousal, 6);
        Assert.Equal(credited, r.Save.Wallet.SceneSecondsUnpaid);
        Assert.Equal(credited, r.Save.Goals.Stats.GetValueOrDefault("SceneSeconds"));
    }

    [Theory]
    [InlineData("act")]
    [InlineData("partner")]
    [InlineData("break")]
    [InlineData("pause")]
    public void ANewWindowCannotInheritPerSecondRewards(string change)
    {
        var r = Plain();
        r.Run(16);
        switch (change)
        {
            case "act": r.Act.Option = "new"; r.Save.SeenActs.Add(r.Act.Key); break;
            case "partner": r.Bob.Name = "Other"; r.Save.SeenPartners.Add(r.Bob.Key); break;
            case "break": r.Playing = false; r.Run(1); r.Playing = true; break;
            case "pause": r.Engine.Pause(); r.Engine.Resume(); break;
        }
        r.Run(10);
        Assert.Equal(9, r.Save.Xp, 6);
        r.Run(1);
        Assert.Equal(15, r.Save.Xp, 6);
        r.Run(1);
        Assert.Equal(15.6, r.Save.Xp, 6);
    }

    [Theory]
    [InlineData(true, 1, 0.3)]
    [InlineData(false, 0, 0.3)]
    [InlineData(false, 1, 0.6)]
    public void DpsKeepsItsRateAfterVerification(bool solo, float speed, double expected)
    {
        var r = Plain();
        var bob = new VisiblePlayer(r.Bob, 1, null, r.BobTag with { Pose = null });
        var sample = new SceneSample(null, null, default, solo ? [] : [bob], Slappy: new(solo ? null : bob, speed));
        for (var i = 0; i < 10; i++) r.Engine.Sample(r.Now.AddSeconds(i), sample);
        Assert.Equal(0, r.Save.Xp);
        r.Save.SeenActs.Add(r.Engine.Status.Act!.Key);
        r.Engine.Sample(r.Now.AddSeconds(10), sample);
        Assert.Equal(10 * expected, r.Save.Xp, 6);
        r.Engine.Sample(r.Now.AddSeconds(11), sample);
        Assert.Equal(11 * expected, r.Save.Xp, 6);
        Assert.Equal(1.65, r.Save.Arousal, 6);
    }

    [Fact]
    public void ForecastIncludesVerificationAndThenTracksEachSecond()
    {
        var r = Plain();
        r.Save.Arousal = 99;
        r.Run(1);
        Assert.Equal(9, r.Engine.SecondsToFull(r.Now));
        r.Save.Arousal = 67.5;
        r.Run(10);
        Assert.Equal(69, r.Save.Arousal, 6);
        Assert.Equal(206, r.Engine.SecondsToFull(r.Now));
        r.Run(6);
        Assert.NotNull(r.Engine.ClimaxRefusal(r.Now));
        r.Run(1);
        Assert.Null(r.Engine.ClimaxRefusal(r.Now));
        Assert.Equal(70.05, r.Save.Arousal, 6);
    }
}
