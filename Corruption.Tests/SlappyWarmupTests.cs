using Corruption.Core;

namespace Corruption.Tests;

public class SlappyWarmupTests
{
    [Theory]
    [InlineData(true, false, true, 2, 0)]
    [InlineData(false, false, true, 3, 0)]
    [InlineData(false, false, true, 2, 1)]
    [InlineData(false, true, true, 3, 1)]
    [InlineData(false, true, false, 3, 1)]
    [InlineData(false, false, false, 3, 1)]
    public void PredictionNeverReleasesAndPlainNeverStartsSequence(bool warmup, bool plain, bool linked, int state, int button)
        => Assert.Equal(button, SlappyWarmup.Button(warmup, plain, linked, state));

    [Theory]
    [InlineData(1, 200)]
    [InlineData(1.5, 134)]
    [InlineData(2, 100)]
    [InlineData(3, 67)]
    public void PredictionUsesTheCurrentTickAndMultiplier(double rate, double seconds)
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Save.Arousal = 70;
        r.Save.Setup!.ArousalGain = rate;
        r.Run(5);
        Assert.Equal(seconds, r.Engine.SecondsToFull(EngineRig.T0));
        Assert.Equal(seconds - 5, r.Engine.SlappySecondsLeft(r.Now));
        r.Save.Setup.AutoClimax = false;
        Assert.Null(r.Engine.SlappySecondsLeft(r.Now));
        r.Save.Setup.AutoClimax = true;
        r.Save.RefractoryUntilUtc = r.Now.AddSeconds(1);
        Assert.Null(r.Engine.SlappySecondsLeft(r.Now));
        r.Playing = false;
        r.Run(1);
        Assert.Null(r.Engine.SlappySecondsLeft(r.Now));
    }

    [Theory]
    [InlineData(10, 0)]
    [InlineData(20, 6)]
    [InlineData(30, 16)]
    public void OneShotUsesTheAgreedCountdownInsteadOfTheForecast(int seconds, int delay)
    {
        var r = new EngineRig();
        r.Save.Arousal = 75;
        r.Run(1);
        Assert.Null(r.Engine.AskToFinish(r.Now, seconds));
        var ask = r.Engine.Finish.Tag(r.Now)!.Value;
        r.BobSignal = new SignalTag(BondHashes.Of(r.SelfKey!), false, SignalState.Run, ask.Ask, seconds);
        var warmup = new SlappyWarmup();
        for (var i = 0; i <= delay; i++)
        {
            var time = r.Now;
            r.Run(1);
            Assert.Equal(i == delay, warmup.TryStart(time, r.Engine.SlappySecondsLeft(time), false, () => true));
        }
    }

    [Fact]
    public void OldContinuousCountdownCannotBeMistakenForTheNewOne()
    {
        var tag = new SignalTag("0123abcd", false, SignalState.Ask, 1, 3, 0);
        Assert.Null(SignalTag.Parse(tag.Format()));
        var updated = tag with { Seconds = 14, State = SignalState.Due };
        Assert.Equal(updated, SignalTag.Parse(updated.Format()));
    }

    [Theory]
    [InlineData(true, 9)]
    [InlineData(false, 14)]
    public void RetryOnlyUntilAcceptedAndConsumeOnce(bool solo, int lead)
    {
        var warmup = new SlappyWarmup();
        var now = EngineRig.T0;
        var calls = 0;
        bool Press() => ++calls > 1;
        Assert.False(warmup.TryStart(now, null, solo, Press));
        Assert.False(warmup.TryStart(now, lead + 1, solo, Press));
        Assert.False(warmup.TryStart(now, lead, solo, Press));
        Assert.True(warmup.TryStart(now.AddSeconds(1), lead - 1, solo, Press));
        Assert.False(warmup.TryStart(now.AddSeconds(2), lead - 2, solo, Press));
        Assert.Equal(2, calls);
        Assert.True(warmup.Consume(now.AddSeconds(lead)));
        Assert.False(warmup.Consume(now.AddSeconds(lead)));
    }
}
