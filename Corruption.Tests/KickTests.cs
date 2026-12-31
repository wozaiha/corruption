using Corruption.Core;

namespace Corruption.Tests;

public class KickTests
{
    [Fact]
    public void NoKickBeforeDaySeven()
    {
        var r = Expecting.Rig(6.9, roll: 0);
        r.Run(600);
        Assert.Equal(0, r.Save.Pregnancy.Kicks);
    }

    [Fact]
    public void KicksComeTenMinutesApartAndFourADay()
    {
        var r = Expecting.Rig(7.5, roll: 0);
        r.Run(11);
        var p = r.Save.Pregnancy;
        Assert.Equal(1, p.Kicks);
        Assert.Contains("宝宝踢了一下。", r.Host.Notes);
        Assert.Equal("U1|1|0|0", r.Host.BumpTags[^1]);
        Assert.Equal(1, p.Nurture);
        r.Run(590);
        Assert.Equal(1, p.Kicks);
        r.Run(20);
        Assert.Equal(2, p.Kicks);
        r.Run(3600);
        Assert.Equal(4, p.Kicks);
        Assert.Equal(4, p.KicksTotal);
        Assert.Equal(4, p.KicksToday);
        // The next game day there are four more to have.
        r.Now = EngineRig.T0.AddDays(1);
        r.Run(30);
        Assert.Equal(5, p.Kicks);
    }

    [Fact]
    public void AHighRollIsNoKick()
    {
        var r = Expecting.Rig(8, roll: 0.5);
        r.Run(600);
        Assert.Equal(0, r.Save.Pregnancy.Kicks);
    }
    [Fact]
    public void DaySevenRollsOnlyOnFullTicks()
    {
        var r = Expecting.Rig(7, roll: 0);
        r.Balance.KickGapSeconds = 0;
        r.Run(10);
        Assert.Equal(0, r.Save.Pregnancy.Kicks);
        r.Run(10);
        Assert.Equal(1, r.Save.Pregnancy.Kicks);
        r.Run(1);
        Assert.Equal(2, r.Save.Pregnancy.Kicks);
    }

    [Fact]
    public void BeijingResetDoesNotBypassCooldown()
    {
        var r = Expecting.Rig(8, roll: 0);
        r.Now = EngineRig.T0.AddHours(15).AddSeconds(-11);
        r.Run(11);
        var p = r.Save.Pregnancy;
        Assert.Equal(1, p.KicksToday);
        r.Run(599);
        Assert.Equal(0, p.KicksToday);
        r.Run(1);
        Assert.Equal(1, p.KicksToday);
        Assert.Equal(2, p.Kicks);
        PregnancyBook.Disable(p);
        Assert.Equal(0, p.Kicks);
        Assert.Equal(0, p.KicksToday);
        Assert.Equal(default, p.LastKickUtc);
        Assert.Equal(2, p.KicksTotal);
    }

    [Fact]
    public void NoKickWhileHiddenPausedOrAfterBirth()
    {
        var paused = Expecting.Rig(8, roll: 0);
        paused.Engine.Pause();
        paused.Run(120);
        Assert.Equal(0, paused.Save.Pregnancy.KicksTotal);
        var due = Expecting.Rig(14, roll: 0);
        due.Run(120);
        Assert.Equal(0, due.Save.Pregnancy.KicksTotal);
        var hidden = Expecting.Rig(8, roll: 0);
        hidden.Engine.SetHidden(true);
        hidden.Run(120);
        Assert.Equal(0, hidden.Save.Pregnancy.Kicks);
    }
}
