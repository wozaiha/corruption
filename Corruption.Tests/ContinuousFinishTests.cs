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
            Alice.Save.Arousal = 100;
            Bob.Save.Arousal = 85;
            Invite();
            Assert.Null(Bob.Engine.AcceptFinish(Bob.Now));
            Run(24);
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
            Assert.Equal(14, Alice.Engine.Finish.Seconds);
            Assert.Equal(Alice.Engine.Finish.SecondsLeft(Alice.Now), Bob.Engine.Finish.SecondsLeft(Bob.Now));
            Run(15);
        }

        public void Stopped()
        {
            Assert.False(Alice.Engine.Finish.Continuous);
            Assert.False(Bob.Engine.Finish.Continuous);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFullPartnerWaitsForTheLockedSideToFinishCharging(bool lockSender)
    {
        var pair = new Pair();
        var locked = lockSender ? pair.Alice : pair.Bob;
        var other = lockSender ? pair.Bob : pair.Alice;
        locked.Engine.SetAutoClimax(false);
        locked.Save.Arousal = 75;
        other.Save.Arousal = 100;
        locked.Engine.ToggleEdgeLock();
        pair.Invite();
        Assert.Null(pair.Bob.Engine.AcceptFinish(pair.Bob.Now));
        pair.Run(40);
        Assert.Equal(FinishPhase.Waiting, other.Engine.Finish.Phase);
        Assert.Equal(100, other.Save.Arousal);
        Assert.True(locked.Engine.EdgeLocked);
        Assert.Equal((0, 0), (pair.AliceCount, pair.BobCount));
        locked.Save.Arousal = 100;
        locked.Engine.ForceEdge(299d / 300);
        pair.Run(4);
        Assert.False(locked.Engine.EdgeLocked);
        Assert.Equal(FinishPhase.Counting, other.Engine.Finish.Phase);
        Assert.Equal(FinishPhase.Counting, locked.Engine.Finish.Phase);
        pair.Run(16);
        Assert.Equal((1, 1), (pair.AliceCount, pair.BobCount));
        Assert.Equal(1, locked.Save.FullChargeClimaxes);
    }

    [Fact]
    public void UnlockResumesCountdownAndLockCannotInterruptIt()
    {
        var pair = new Pair();
        pair.Bob.Engine.SetAutoClimax(false);
        pair.Bob.Save.Arousal = 92;
        pair.Alice.Save.Arousal = 100;
        pair.Bob.Engine.ToggleEdgeLock();
        pair.Invite();
        Assert.Null(pair.Bob.Engine.AcceptFinish(pair.Bob.Now));
        pair.Run(6);
        Assert.Null(pair.Bob.Engine.SlappySecondsLeft(pair.Bob.Now));
        pair.Bob.Engine.ToggleEdgeLock();
        pair.Run(4);
        Assert.Equal(FinishPhase.Counting, pair.Bob.Engine.Finish.Phase);
        pair.Bob.Engine.ToggleEdgeLock();
        Assert.False(pair.Bob.Engine.EdgeLocked);
        pair.Run(16);
        Assert.Equal((1, 1), (pair.AliceCount, pair.BobCount));
        Assert.Equal(1, pair.Bob.Save.ChargedClimaxes);
        Assert.Equal(0, pair.Bob.Save.FullChargeClimaxes);
    }

    [Fact]
    public void PartnersManualReleaseDoesNotSpendTheLockedCharge()
    {
        var pair = new Pair();
        pair.Bob.Engine.SetAutoClimax(false);
        pair.Bob.Save.Arousal = 95;
        pair.Alice.Save.Arousal = 100;
        pair.Bob.Engine.ToggleEdgeLock();
        pair.Invite();
        Assert.Null(pair.Bob.Engine.AcceptFinish(pair.Bob.Now));
        pair.Run(8);
        var charge = pair.Bob.Engine.EdgeFraction;
        Assert.Null(pair.Alice.Engine.TryManualClimax(pair.Alice.Now));
        pair.Run(4);
        Assert.True(pair.Bob.Engine.EdgeFraction > charge);
        Assert.True(pair.Bob.Engine.EdgeLocked);
        Assert.Equal(FinishPhase.Waiting, pair.Bob.Engine.Finish.Phase);
        Assert.Null(pair.Bob.Engine.TryManualClimax(pair.Bob.Now));
        Assert.False(pair.Bob.Engine.EdgeLocked);
        Assert.Equal(0, pair.Bob.Engine.EdgeFraction);
        Assert.Equal(1, pair.Bob.Save.ChargedClimaxes);
    }

    [Fact]
    public void AOneTimeCountdownStillSpendsTheLockedCharge()
    {
        var pair = new Pair();
        pair.Bob.Engine.SetAutoClimax(false);
        pair.Bob.Save.Arousal = pair.Alice.Save.Arousal = 95;
        pair.Bob.Engine.ToggleEdgeLock();
        Assert.Null(pair.Alice.Engine.AskToFinish(pair.Alice.Now, 10));
        pair.Run(2);
        Assert.Null(pair.Bob.Engine.AcceptFinish(pair.Bob.Now));
        pair.Run(13);
        Assert.Equal((1, 1), (pair.AliceCount, pair.BobCount));
        Assert.Equal(1, pair.Bob.Save.ChargedClimaxes);
        Assert.False(pair.Bob.Engine.EdgeLocked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ForecastFromEitherClientStartsOnlyWithBothReady(bool senderFirst)
    {
        var pair = new Pair();
        var first = senderFirst ? pair.Alice : pair.Bob;
        var second = senderFirst ? pair.Bob : pair.Alice;
        // Classic earns 3 per tick, so 94 needs two ticks at t=10 and t=20.
        first.Save.Arousal = 94;
        second.Save.Arousal = 72;
        pair.Invite();
        Assert.Null(pair.Bob.Engine.AcceptFinish(pair.Bob.Now));
        pair.Run(2);
        Assert.Equal(FinishPhase.Waiting, pair.Alice.Engine.Finish.Phase);
        Assert.Null(first.Engine.SlappySecondsLeft(first.Now));
        pair.Run(3);
        Assert.Equal(94, first.Save.Arousal);
        Assert.Equal(FinishPhase.Counting, first.Engine.Finish.Phase);
        Assert.Equal(FinishPhase.Counting, second.Engine.Finish.Phase);
        Assert.Equal(first.Engine.SlappySecondsLeft(first.Now), second.Engine.SlappySecondsLeft(second.Now));
        Assert.InRange(first.Engine.SlappySecondsLeft(first.Now)!.Value, 11, 12);
        pair.Run(13);
        Assert.Equal((1, 1), (pair.AliceCount, pair.BobCount));
    }

    [Fact]
    public void ForecastDoesNotPreheatWhenPartnerIsBelowMinimum()
    {
        var pair = new Pair();
        pair.Alice.Save.Arousal = 94;
        pair.Bob.Save.Arousal = 20;
        pair.Invite();
        Assert.Null(pair.Bob.Engine.AcceptFinish(pair.Bob.Now));
        pair.Run(26);
        Assert.Equal(100, pair.Alice.Save.Arousal);
        Assert.Null(pair.Alice.Engine.SlappySecondsLeft(pair.Alice.Now));
        Assert.Null(pair.Bob.Engine.SlappySecondsLeft(pair.Bob.Now));
        Assert.Equal((0, 0), (pair.AliceCount, pair.BobCount));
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

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void DelayedNotificationStillFinishesTheSameRound(int extraDelay)
    {
        var pair = new Pair();
        pair.FirstRound();
        pair.ExtraDelay = extraDelay;
        pair.Alice.Save.RefractoryUntilUtc = pair.Bob.Save.RefractoryUntilUtc = default;
        pair.Alice.Save.Arousal = 100;
        pair.Bob.Save.Arousal = 80;
        pair.Run(27);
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FirstRoundWaitsForBothWithoutAnotherInvitation(bool senderReady)
    {
        var pair = new Pair();
        var early = senderReady ? pair.Alice : pair.Bob;
        var late = senderReady ? pair.Bob : pair.Alice;
        early.Save.Arousal = 100;
        late.Save.Arousal = 10;
        pair.Invite();
        Assert.Null(pair.Bob.Engine.AcceptFinish(pair.Bob.Now));
        pair.Run(40);
        Assert.Equal(FinishPhase.Waiting, early.Engine.Finish.Phase);
        Assert.Equal(FinishPhase.Waiting, late.Engine.Finish.Phase);
        late.Save.Arousal = 85;
        late.Save.RefractoryUntilUtc = late.Now.AddSeconds(20);
        pair.Run(20);
        Assert.Equal((0, 0), (pair.AliceCount, pair.BobCount));
        Assert.Equal(FinishPhase.Waiting, early.Engine.Finish.Phase);
        pair.Run(3);
        Assert.Equal(FinishPhase.Counting, early.Engine.Finish.Phase);
        Assert.Equal(14, late.Engine.Finish.Seconds);
        pair.Run(15);
        Assert.Equal((1, 1), (pair.AliceCount, pair.BobCount));
        Assert.True(early.Engine.Finish.Continuous);
        Assert.True(late.Engine.Finish.Continuous);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FirstRoundWaitsUntilEitherPlayerIsNearFullEvenWhenBothReady(bool senderFirst)
    {
        var pair = new Pair();
        pair.Alice.Save.Arousal = pair.Bob.Save.Arousal = 80;
        pair.Invite();
        Assert.Null(pair.Bob.Engine.AcceptFinish(pair.Bob.Now));
        pair.Run(15);
        Assert.Equal((0, 0), (pair.AliceCount, pair.BobCount));
        Assert.Equal(FinishPhase.Waiting, pair.Alice.Engine.Finish.Phase);
        Assert.Equal(FinishPhase.Waiting, pair.Bob.Engine.Finish.Phase);
        (senderFirst ? pair.Alice : pair.Bob).Save.Arousal = 100;
        pair.Run(3);
        Assert.Equal(FinishPhase.Counting, pair.Alice.Engine.Finish.Phase);
        Assert.Equal(FinishPhase.Counting, pair.Bob.Engine.Finish.Phase);
        Assert.Equal(14, pair.Alice.Engine.Finish.Seconds);
        pair.Run(25);
        Assert.Equal((1, 1), (pair.AliceCount, pair.BobCount));
    }

    [Fact]
    public void CancellingFirstWaitCannotRestartFromStaleReadiness()
    {
        var pair = new Pair();
        pair.Alice.Save.Arousal = 85;
        pair.Invite();
        Assert.Null(pair.Bob.Engine.AcceptFinish(pair.Bob.Now));
        pair.Run(4);
        var stale = pair.Alice.Engine.Finish.Tag(pair.Alice.Now);
        Assert.Equal(SignalState.Ready, stale?.State);
        pair.Bob.Engine.CallOffFinish(pair.Bob.Now);
        pair.Run(3);
        pair.Stopped();
        pair.Bob.Save.Arousal = 85;
        pair.Bob.BobSignal = stale;
        pair.Bob.Run(14);
        pair.Stopped();
        Assert.Equal((0, 0), (pair.AliceCount, pair.BobCount));
    }

    [Fact]
    public void SenderFiresOnceWithoutCountdownConfirmation()
    {
        var pair = new Pair();
        pair.Alice.Save.Arousal = 100;
        pair.Bob.Save.Arousal = 85;
        pair.Invite();
        Assert.Null(pair.Bob.Engine.AcceptFinish(pair.Bob.Now));
        pair.Run(2);
        Assert.Equal(FinishPhase.Counting, pair.Alice.Engine.Finish.Phase);
        Assert.Equal(SignalState.Ready, pair.Alice.BobSignal?.State);
        pair.Alice.Run(20);
        Assert.True(pair.Alice.Engine.Finish.Continuous);
        Assert.Equal(1, pair.AliceCount);
    }

    [Fact]
    public void FirstCountdownPreservesThresholdUntilZero()
    {
        var pair = new Pair();
        pair.Alice.Save.Arousal = 100;
        pair.Bob.Save.Arousal = 70;
        pair.Alice.Balance.ArousalDecaySeconds = pair.Bob.Balance.ArousalDecaySeconds = 8;
        pair.Invite();
        Assert.Null(pair.Bob.Engine.AcceptFinish(pair.Bob.Now));
        pair.Run(25);
        Assert.Equal((1, 1), (pair.AliceCount, pair.BobCount));
    }

    [Fact]
    public void MissingSignalAtZeroDoesNotDelayCountdown()
    {
        var pair = new Pair();
        pair.FirstRound();
        pair.Alice.Save.RefractoryUntilUtc = pair.Bob.Save.RefractoryUntilUtc = default;
        pair.Alice.Save.Arousal = 100;
        pair.Bob.Save.Arousal = 85;
        pair.Run(15);
        Assert.Equal(0, pair.Alice.Engine.Finish.SecondsLeft(pair.Alice.Now));
        pair.Alice.BobSignal = null;
        pair.Alice.Run(1);
        pair.Bob.Run(1);
        Assert.Equal((2, 2), (pair.AliceCount, pair.BobCount));
        pair.Run(4);
        Assert.Equal((2, 2), (pair.AliceCount, pair.BobCount));
        Assert.True(pair.Alice.Engine.Finish.Continuous);
        Assert.True(pair.Bob.Engine.Finish.Continuous);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ContinuousSessionSurvivesUntilFifteenSecondsOfLoss(bool sceneLost)
    {
        var pair = new Pair();
        pair.FirstRound();
        var a = pair.Alice;
        a.BobVisible = !sceneLost;
        if (!sceneLost) a.BobSignal = null;
        a.Run(15);
        Assert.True(a.Engine.Finish.Continuous);
        a.Run(1);
        Assert.False(a.Engine.Finish.Continuous);
    }

    [Fact]
    public void MissedNotificationSkipsOneRoundAndResynchronizes()
    {
        var pair = new Pair();
        pair.FirstRound();
        pair.Alice.Save.RefractoryUntilUtc = pair.Bob.Save.RefractoryUntilUtc = default;
        pair.Alice.Save.Arousal = 100;
        pair.Bob.Save.Arousal = 85;
        pair.Run(2);
        var stale = pair.Alice.Engine.Finish.Tag(pair.Alice.Now);
        Assert.Equal(SignalState.Run, stale?.State);
        // Bob keeps the last waiting signal. A complete outage of 15 seconds ends the session.
        Assert.NotEqual(SignalState.Run, pair.Bob.BobSignal?.State);
        pair.Alice.Run(16);
        pair.Bob.Run(16);
        pair.Run(3);
        Assert.Equal((2, 1), (pair.AliceCount, pair.BobCount));
        pair.Bob.BobSignal = stale;
        pair.Bob.Run(1);
        pair.Alice.Run(1);
        Assert.Equal(1, pair.BobCount);
        pair.NextRound(false);
        Assert.Equal((3, 2), (pair.AliceCount, pair.BobCount));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FailedRoundDoesNotCancelSession(bool earlyClimax)
    {
        var pair = new Pair();
        pair.FirstRound();
        pair.Alice.Save.RefractoryUntilUtc = pair.Bob.Save.RefractoryUntilUtc = default;
        pair.Alice.Save.Arousal = 100;
        pair.Bob.Save.Arousal = 85;
        pair.Run(3);
        Assert.Equal(SignalState.Waiting, pair.Bob.Engine.Finish.Tag(pair.Bob.Now)?.State);
        if (earlyClimax) Assert.Null(pair.Bob.Engine.TryManualClimax(pair.Bob.Now));
        else pair.Bob.Save.Arousal = 0;
        pair.Run(16);
        Assert.Equal((2, earlyClimax ? 2 : 1), (pair.AliceCount, pair.BobCount));
        pair.NextRound(true);
        Assert.Equal((3, earlyClimax ? 3 : 2), (pair.AliceCount, pair.BobCount));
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
        Assert.True(pair.Bob.Engine.Finish.PartnerDue);
        Assert.Equal(100, save.Arousal);
        Assert.True((save.Level, save.Xp).CompareTo(before) > 0);
        pair.Run(21);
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
            case "pause":
                b.Engine.Pause();
                b.Run(1);
                // Pause is published on the presence tag, separate from the countdown signal.
                pair.Alice.BobTag = b.Host.LastTag!.Value;
                break;
            case "hidden": b.Engine.SetHidden(true); break;
            case "disabled": b.Engine.AllowFinishAsks = false; break;
            case "lost": b.BobVisible = false; break;
            case "partner": b.Bob.Name = "New partner"; break;
        }
        // A one-sided disappearance is only visible to the other client once the first drops its tag.
        pair.Run(reason == "lost" ? 35 : reason is "hidden" or "partner" ? 18 : 10);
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
