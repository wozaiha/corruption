using Corruption.Core;

namespace Corruption.Tests;

public class ContinuousFinishTests
{
    // Each client sees the other client's last published signal, one sample later.
    private sealed class Pair
    {
        public readonly EngineRig Alice = new();
        public readonly EngineRig Bob = new();
        public int AliceCount, BobCount;
        public int ExtraDelay;
        private readonly Queue<(SignalTag? FromBob, SignalTag? FromAlice)> signals = new();

        public Pair()
        {
            Bob.SelfKey = Alice.Bob.Key;
            Bob.Bob.Name = "Alice A";
            Alice.Engine.Climaxed += () => AliceCount++;
            Bob.Engine.Climaxed += () => BobCount++;
            Run(2);
        }

        private static SignalTag? Signal(EngineRig client) => SignalTag.Parse(client.Host.SignalTags.LastOrDefault());

        public void Run(int seconds)
        {
            for (var i = 0; i < seconds; i++)
            {
                signals.Enqueue((Signal(Bob), Signal(Alice)));
                if (signals.Count > ExtraDelay) (Alice.BobSignal, Bob.BobSignal) = signals.Dequeue();
                Alice.Run(1);
                Bob.Run(1);
            }
        }

        public void Invite()
        {
            Assert.Null(Alice.Engine.AskToFinish(Alice.Now, 10, continuous: true));
            Run(2);
            Assert.Equal(FinishPhase.Asked, Bob.Engine.Finish.Phase);
            Assert.True(Bob.Engine.Finish.Continuous);
        }

        public void FirstRound()
        {
            Alice.Save.Arousal = Bob.Save.Arousal = 85;
            Invite();
            Assert.Null(Bob.Engine.AcceptFinish(Bob.Now));
            Run(13);
            Assert.Equal((1, 1), (AliceCount, BobCount));
            Assert.Equal(FinishPhase.Waiting, Alice.Engine.Finish.Phase);
            Assert.Equal(FinishPhase.Waiting, Bob.Engine.Finish.Phase);
        }

        public void NextRound(bool aliceFirst)
        {
            Alice.Save.RefractoryUntilUtc = Bob.Save.RefractoryUntilUtc = default;
            Alice.Save.Arousal = aliceFirst ? 100 : 85;
            Bob.Save.Arousal = aliceFirst ? 85 : 100;
            Run(3);
            Assert.Equal(FinishPhase.Counting, Alice.Engine.Finish.Phase);
            Assert.Equal(FinishPhase.Counting, Bob.Engine.Finish.Phase);
            Assert.Equal(3, Alice.Engine.Finish.Seconds);
            Assert.Equal(Alice.Engine.Finish.SecondsLeft(Alice.Now), Bob.Engine.Finish.SecondsLeft(Bob.Now));
            Run(4);
        }

        public void Stopped()
        {
            Assert.False(Alice.Engine.Finish.Continuous);
            Assert.False(Bob.Engine.Finish.Continuous);
        }
    }

    [Fact]
    public void EitherCanReachFullAndBothFinishOncePerRound()
    {
        var pair = new Pair();
        pair.FirstRound();
        pair.NextRound(true);
        Assert.Equal((2, 2), (pair.AliceCount, pair.BobCount));
        pair.NextRound(false);
        Assert.Equal((3, 3), (pair.AliceCount, pair.BobCount));
    }

    [Fact]
    public void SlowAcknowledgementStillFinishesTheSameRound()
    {
        var pair = new Pair();
        pair.FirstRound();
        pair.ExtraDelay = 1;
        pair.Alice.Save.RefractoryUntilUtc = pair.Bob.Save.RefractoryUntilUtc = default;
        pair.Alice.Save.Arousal = 100;
        pair.Bob.Save.Arousal = 80;
        pair.Run(12);
        Assert.Equal((2, 2), (pair.AliceCount, pair.BobCount));
        Assert.Equal(FinishPhase.Waiting, pair.Alice.Engine.Finish.Phase);
        Assert.Equal(FinishPhase.Waiting, pair.Bob.Engine.Finish.Phase);
    }

    [Fact]
    public void CancellingDuringAutomaticCountdownStopsFutureRounds()
    {
        var pair = new Pair();
        pair.FirstRound();
        pair.Alice.Save.RefractoryUntilUtc = pair.Bob.Save.RefractoryUntilUtc = default;
        pair.Alice.Save.Arousal = 100;
        pair.Bob.Save.Arousal = 80;
        pair.Run(3);
        var stale = pair.Alice.Engine.Finish.Tag(pair.Alice.Now);
        Assert.Equal(FinishPhase.Counting, pair.Bob.Engine.Finish.Phase);
        pair.Bob.Engine.CallOffFinish(pair.Bob.Now);
        pair.Run(3);
        pair.Stopped();
        pair.Bob.BobSignal = stale;
        pair.Bob.Run(5);
        pair.Stopped();
        Assert.Equal(1, pair.BobCount);
    }

    [Fact]
    public void NoConsentNoRepeat()
    {
        var pair = new Pair();
        pair.Invite();
        pair.Bob.Engine.RefuseFinish(pair.Bob.Now);
        pair.Run(4);
        pair.Stopped();
        Assert.Equal((0, 0), (pair.AliceCount, pair.BobCount));
    }

    [Fact]
    public void DoesNotRepeatWhenFirstRoundFails()
    {
        var pair = new Pair();
        pair.Invite();
        Assert.Null(pair.Bob.Engine.AcceptFinish(pair.Bob.Now));
        pair.Run(14);
        pair.Stopped();
        Assert.Equal((0, 0), (pair.AliceCount, pair.BobCount));
    }

    [Fact]
    public void KeepsFullArousalAndEarnsUntilPartnerRecovers()
    {
        var pair = new Pair();
        pair.FirstRound();
        pair.Alice.Save.RefractoryUntilUtc = default;
        pair.Alice.Save.Arousal = pair.Bob.Save.Arousal = 100;
        pair.Bob.Save.RefractoryUntilUtc = pair.Bob.Now.AddMinutes(5);
        var save = pair.Alice.Save;
        var before = (save.Level, save.Xp);
        pair.Alice.Balance.ArousalDecaySeconds = 2;
        pair.Run(299);
        Assert.Equal((1, 1), (pair.AliceCount, pair.BobCount));
        Assert.True(pair.Alice.Engine.Finish.WaitingForPartner);
        Assert.True(pair.Bob.Engine.Finish.PartnerAtFull);
        Assert.Equal(100, save.Arousal);
        Assert.True((save.Level, save.Xp).CompareTo(before) > 0);
        pair.Run(10);
        Assert.Equal((2, 2), (pair.AliceCount, pair.BobCount));
        Assert.Equal(FinishPhase.Waiting, pair.Alice.Engine.Finish.Phase);
    }

    [Fact]
    public void CancellingAfterLongWaitReleasesOnlyTheHeldAutomaticClimax()
    {
        var pair = new Pair();
        pair.FirstRound();
        pair.Alice.Save.RefractoryUntilUtc = default;
        pair.Alice.Save.Arousal = 100;
        pair.Bob.Save.Arousal = 20;
        pair.Run(120);
        Assert.Equal((1, 1), (pair.AliceCount, pair.BobCount));
        pair.Bob.Engine.CallOffFinish(pair.Bob.Now);
        pair.Run(4);
        pair.Stopped();
        Assert.Equal((2, 1), (pair.AliceCount, pair.BobCount));
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("pause")]
    [InlineData("hidden")]
    [InlineData("disabled")]
    [InlineData("lost")]
    [InlineData("partner")]
    public void SessionEndsForBoth(string reason)
    {
        var pair = new Pair();
        pair.FirstRound();
        var b = pair.Bob;
        switch (reason)
        {
            case "cancel": b.Engine.CallOffFinish(b.Now); break;
            case "pause": b.Engine.Pause(); break;
            case "hidden": b.Engine.SetHidden(true); break;
            case "disabled": b.Engine.AllowFinishAsks = false; break;
            case "lost": b.BobVisible = false; break;
            case "partner": b.Bob.Name = "New partner"; break;
        }
        pair.Run(10);
        pair.Stopped();
        Assert.Equal((1, 1), (pair.AliceCount, pair.BobCount));
    }

    [Fact]
    public void OneShotResponseCannotAuthorizeContinuousMode()
    {
        var plan = new FinishPlan();
        var now = EngineRig.T0;
        plan.Update(now, "Bob", null);
        Assert.Null(plan.Ask(now, 10, true));
        var tag = plan.Tag(now)!.Value;
        var oldAnswer = new SignalTag(tag.TargetHash, false, SignalState.Run, tag.Ask, 10);
        plan.Update(now.AddSeconds(1), "Bob", oldAnswer);
        Assert.Equal(FinishPhase.Asking, plan.Phase);
        plan.Update(now.AddSeconds(31), "Bob", oldAnswer);
        Assert.False(plan.Continuous);
    }
}
