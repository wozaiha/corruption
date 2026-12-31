using Corruption.Core;

namespace Corruption.Tests;

public class LabourTests
{
    private static readonly DateTime T0 = EngineRig.T0;

    [Fact]
    public void SoundCuesOnlyFollowNewEventsInTheSameSession()
    {
        var p = Expecting.State(14, T0);
        Labour.Start(p, 300);
        var cues = new LabourCues();
        Assert.Null(cues.Update(p));
        Labour.Advance(p, 6);
        Assert.Equal(LabourCue.Contraction, cues.Update(p));
        Assert.Null(cues.Update(p));
        Labour.Push(p);
        Assert.Equal(LabourCue.Push, cues.Update(p));
        Assert.Null(cues.Update(null));
        Assert.Null(cues.Update(p));
        Labour.Advance(p, 12);
        Labour.Push(p);
        Assert.Equal(LabourCue.Push, cues.Update(p));
        Assert.Null(cues.Update(p));
        p.LabourSecondsLeft = null;
        p.BirthLog.Add(new BirthRecord());
        Assert.Equal(LabourCue.Birth, cues.Update(p));
        Assert.Null(cues.Update(p));
    }

    [Theory]
    [InlineData(0, false, 0)]
    [InlineData(5.9, false, 0)]
    [InlineData(6, true, 0)]
    [InlineData(11.9, true, 0)]
    [InlineData(12, false, 1)]
    [InlineData(18, true, 1)]
    [InlineData(54, true, 4)]
    public void AContractionEveryTwelveSecondsOpenForSix(double elapsed, bool open, int contraction)
    {
        Assert.Equal(open, Labour.IsOpenAt(elapsed));
        Assert.Equal(contraction, Labour.ContractionAt(elapsed));
    }

    [Fact]
    public void OnePushCountsPerContraction()
    {
        var p = Expecting.State(14, T0);
        Assert.Equal(Labour.PushResult.NotInLabour, Labour.Push(p));
        Labour.Start(p, 300);
        Assert.Equal(Labour.PushResult.NotYet, Labour.Push(p));
        for (var s = 0; s < 6; s++) Labour.Advance(p, 1);
        Assert.Equal(Labour.PushResult.Counted, Labour.Push(p));
        Labour.Advance(p, 3);
        Assert.Equal(Labour.PushResult.Already, Labour.Push(p));
        Labour.Advance(p, 3);
        Assert.Equal(Labour.PushResult.NotYet, Labour.Push(p));
        Assert.Equal(1, p.LabourPushes);
        Assert.Equal(0, p.LabourMissed);
        // The next one closes with no push: missed, and nothing more.
        for (var s = 0; s < 12; s++) Labour.Advance(p, 1);
        Assert.Equal(1, p.LabourMissed);
        Assert.Equal(1, p.LabourPushes);
        Assert.Equal(5, Labour.Needed(false));
        Assert.Equal(4, Labour.Needed(true));
    }

    [Fact]
    public void LabourWaitsWhileBusyAndStartsOnceFree()
    {
        var p = Expecting.State(14, T0);
        Assert.Equal(PregnancyEvent.None, PregnancyBook.Update(p, T0, 300, busy: true));
        Assert.False(Labour.IsOn(p));
        Assert.True(PregnancyBook.IsPregnant(p));
        Assert.Equal(PregnancyEvent.None, PregnancyBook.Update(p, T0.AddHours(3), 300, busy: true));
        Assert.Equal(0, p.Births);
        Assert.Equal(PregnancyEvent.LabourStarted, PregnancyBook.Update(p, T0.AddHours(3), 300));

        // Once it's under way, getting busy doesn't stop it or the birth.
        Labour.Advance(p, 300);
        Assert.Equal(PregnancyEvent.Birth, PregnancyBook.Update(p, T0.AddHours(4), 300, busy: true));
    }

    [Fact]
    public void LabourNeverStartsByItselfAndTheEngineSaysOnceThatTheBabyIsDue()
    {
        var r = Expecting.Rig(14, started: false);
        r.Balance.LabourSeconds = 300;
        r.Run(600);
        Assert.False(r.Engine.InLabour);
        Assert.True(r.Engine.LabourDue);
        Assert.Equal(0, r.Save.Pregnancy.Births);
        Assert.Single(r.Host.Notes, n => n.Contains("已到预产期"));
    }

    [Fact]
    public void WithLabourTurnedOffTheBabyIsSimplyBornWhenDue()
    {
        var r = Expecting.Rig(14, started: false);
        r.Balance.LabourSeconds = 300;
        r.Engine.SetLabour(false);
        r.Run(5);
        Assert.False(r.Engine.InLabour);
        Assert.False(r.Engine.LabourDue);
        Assert.Equal(1, r.Save.Pregnancy.Births);
        Assert.DoesNotContain(r.Host.Notes, n => n.Contains("已到预产期"));
        Assert.Contains(r.Host.Notes, n => n.Contains("你已分娩"));
    }

    [Fact]
    public void TurningLabourOffInTheMiddleOfOneBringsTheBirth()
    {
        var r = Expecting.Rig(14, started: false);
        r.Balance.LabourSeconds = 300;
        r.Run(2);
        Assert.Null(r.Engine.StartLabour(r.Now));
        r.Run(5);
        Assert.Equal(0, r.Save.Pregnancy.Births);

        r.Engine.SetLabour(false);
        r.Run(2);
        Assert.False(r.Engine.InLabour);
        Assert.Equal(1, r.Save.Pregnancy.Births);
    }

    [Fact]
    public void LabourStartsWhenAskedOnceDueAndFree()
    {
        var r = Expecting.Rig(13);
        r.Balance.LabourSeconds = 300;
        r.Run(5);
        Assert.Equal("还没到预产期。", r.Engine.StartLabour(r.Now));
        Assert.False(r.Engine.InLabour);

        r.Save.Pregnancy.DueUtc = r.Now;
        r.Run(2);
        r.Engine.Busy = true;
        Assert.Contains("空闲时", r.Engine.StartLabour(r.Now));
        Assert.False(r.Engine.InLabour);

        r.Engine.Busy = false;
        Assert.Null(r.Engine.StartLabour(r.Now));
        Assert.True(r.Engine.InLabour);
        Assert.False(r.Engine.LabourDue);
        Assert.Contains(r.Host.Notes, n => n.Contains("分娩开始"));
        Assert.Equal("你已经在分娩了。", r.Engine.StartLabour(r.Now));

        // Under way it runs out by itself, busy or not.
        r.Engine.Busy = true;
        r.Run(310);
        Assert.Equal(1, r.Save.Pregnancy.Births);
    }

    [Fact]
    public void DueStartsLabourAndTheBirthComesWhenItIsOver()
    {
        var p = Expecting.State(14, T0);
        Assert.Equal(PregnancyEvent.LabourStarted, PregnancyBook.Update(p, T0, 300));
        Assert.True(PregnancyBook.IsPregnant(p));
        Assert.Equal(PregnancyStage.Third, PregnancyBook.StageOf(p, T0.AddMinutes(2)));
        Assert.Equal(PregnancyEvent.None, PregnancyBook.Update(p, T0.AddMinutes(2), 300));
        Assert.Equal(0, p.Births);
        Labour.Advance(p, 300);
        var born = T0.AddMinutes(5);
        Assert.Equal(PregnancyEvent.Birth, PregnancyBook.Update(p, born, 300));
        Assert.Equal(born, p.BirthLog[^1].BornUtc);
        Assert.False(PregnancyBook.IsPregnant(p));
        Assert.Null(p.LabourSecondsLeft);
    }

    [Fact]
    public void DueWhileAwayStartsLabourOnTheWayBackIn()
    {
        var p = Expecting.State(17, T0, confirmed: false);
        Assert.Equal(PregnancyEvent.LabourStarted, PregnancyBook.Update(p, T0, 300));
        Assert.True(PregnancyBook.IsConfirmed(p));
        Labour.Finish(p, true);
        Assert.Equal(PregnancyEvent.Birth, PregnancyBook.Update(p, T0.AddSeconds(60), 300));
        Assert.Equal(T0.AddSeconds(60), p.BirthLog[^1].BornUtc);
        Assert.True(p.BirthLog[^1].PushedOut);
    }

    [Fact]
    public void WithNoLabourTheBirthComesAtOnce()
    {
        var p = Expecting.State(17, T0);
        Assert.Equal(PregnancyEvent.Birth, PregnancyBook.Update(p, T0));
        Assert.Equal(T0.AddDays(-3), p.BirthLog[^1].BornUtc);
    }

    /// Every other achievement already earned, so the birth's Sins are the only ones paid.
    /// A carrier whose pregnancy just came due, already in labour.
    private static EngineRig InLabour(bool bobClose, string father = "Bob B@W")
    {
        var r = Expecting.Rig(14, father: father, started: false);
        r.Playing = false;
        r.BobVisible = bobClose;
        r.Distance = 2;
        Assert.Null(r.Engine.StartLabour(r.Now));
        r.Run(1);
        Assert.True(r.Engine.InLabour);
        return r;
    }

    private static void PushThrough(EngineRig r, int pushes)
    {
        r.Run(6);
        for (var i = 0; i < pushes; i++)
        {
            Assert.Null(r.Engine.Push(r.Now));
            if (i < pushes - 1) r.Run(12);
        }
    }

    [Fact]
    public void FivePushesEndIt()
    {
        var r = InLabour(bobClose: false);
        Assert.Contains(r.Host.Notes, n => n.StartsWith("分娩开始。"));
        Assert.Equal(5, r.Engine.PushesNeeded);
        Assert.Equal("请等待宫缩。", r.Engine.Push(r.Now));
        PushThrough(r, 4);
        Assert.True(r.Engine.InLabour);
        Assert.Equal("本次已用力，请等待下一次宫缩。", r.Engine.Push(r.Now));
        r.Run(12);
        Assert.Null(r.Engine.Push(r.Now));
        Assert.False(r.Engine.InLabour);
        var born = r.Save.Pregnancy.BirthLog[^1];
        Assert.Equal(5, born.Pushes);
        Assert.Equal(0, born.Missed);
        Assert.True(born.PushedOut);
        Assert.Equal(Labour.Alone, born.Companion);
        Assert.Equal(10, born.Nurture);
        // About a minute after it began.
        Assert.Equal(55, (born.BornUtc - EngineRig.T0).TotalSeconds, 0);
    }

    [Fact]
    public void FourWithTheFatherClose()
    {
        var r = InLabour(bobClose: true);
        r.Run(1);
        Assert.Equal(4, r.Engine.PushesNeeded);
        Assert.Equal(Labour.Close, r.Engine.LabourCompany);
        Assert.Equal(5, r.Save.Pregnancy.Nurture);
        r.Run(5);
        for (var i = 0; i < 4; i++)
        {
            Assert.Null(r.Engine.Push(r.Now));
            if (i < 3) r.Run(12);
        }
        Assert.False(r.Engine.InLabour);
        var born = r.Save.Pregnancy.BirthLog[^1];
        Assert.Equal(Labour.Close, born.Companion);
        Assert.Equal(13, born.Nurture);
    }

    [Fact]
    public void SomeoneElseCloseCountsForThree()
    {
        var r = InLabour(bobClose: true, father: "Carl C@W");
        r.Run(1);
        Assert.Equal(Labour.Someone, r.Engine.LabourCompany);
        Assert.Equal(3, r.Save.Pregnancy.Nurture);
        r.Distance = 9;
        r.Run(1);
        Assert.Equal(5, r.Engine.PushesNeeded);
        // Once a labour.
        r.Distance = 2;
        r.Run(1);
        Assert.Equal(3, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void NothingPressedStillEndsInTheBirth()
    {
        var r = InLabour(bobClose: false);
        r.Run(299);
        Assert.True(r.Engine.InLabour);
        r.Run(3);
        Assert.False(r.Engine.InLabour);
        var born = r.Save.Pregnancy.BirthLog[^1];
        Assert.Equal(1, r.Save.Pregnancy.Births);
        Assert.False(born.PushedOut);
        Assert.Equal(0, born.Nurture);
        r.Run(1);
    }

    [Fact]
    public void PushingWorksWhilePaused()
    {
        var r = InLabour(bobClose: false);
        r.Engine.Pause();
        r.Run(6);
        Assert.Null(r.Engine.Push(r.Now));
        Assert.Equal(2, r.Save.Pregnancy.Nurture);
        r.Run(300);
        Assert.Equal(1, r.Save.Pregnancy.Births);
    }
    [Fact]
    public void ACountedPushStrainsThroughSlappy()
    {
        var r = InLabour(bobClose: false);
        r.Engine.SlappyOnly = true;
        r.SlappyHeart = 0;
        r.Run(1);
        Assert.NotNull(r.Engine.Push(r.Now));
        Assert.Equal(0, r.Host.Pushes);
        r.Run(5);
        Assert.Null(r.Engine.Push(r.Now));
        Assert.Equal(1, r.Host.Pushes);
        // Not a second time in the same contraction, and not with the setting off.
        Assert.NotNull(r.Engine.Push(r.Now));
        Assert.Equal(1, r.Host.Pushes);
        r.Engine.SetShowPush(false);
        r.Run(12);
        Assert.Null(r.Engine.Push(r.Now));
        Assert.Equal(1, r.Host.Pushes);
    }

    [Fact]
    public void NoStrainWithCummyOrWithoutAPussy()
    {
        var cummy = InLabour(bobClose: false);
        cummy.Run(6);
        Assert.Null(cummy.Engine.Push(cummy.Now));
        Assert.Equal(0, cummy.Host.Pushes);

        var penis = InLabour(bobClose: false);
        penis.Engine.SlappyOnly = true;
        penis.SlappyHeart = 0;
        penis.Save.Anatomy = Anatomy.Penis;
        penis.Run(6);
        Assert.Null(penis.Engine.Push(penis.Now));
        Assert.Equal(0, penis.Host.Pushes);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, null)]
    public void HiddenOrMissingSlappyStillCountsThePush(bool hidden, int? heart)
    {
        var r = InLabour(bobClose: false);
        r.Engine.SlappyOnly = true;
        r.SlappyHeart = heart;
        r.Save.Hidden = hidden;
        r.Run(6);
        Assert.Null(r.Engine.Push(r.Now));
        Assert.Equal(0, r.Host.Pushes);
        Assert.Equal(1, r.Save.Pregnancy.LabourPushes);
        Assert.Equal(Nurture.Push, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void TimeAwayDoesNotCountDown()
    {
        var r = InLabour(bobClose: false);
        r.Run(60);
        r.Now = r.Now.AddDays(1);
        r.Run(1);
        Assert.True(r.Engine.InLabour);
        Assert.Equal(240, r.Save.Pregnancy.LabourSecondsLeft!.Value, 0);
    }

    [Fact]
    public void NoCravingStartsInLabour()
    {
        var r = Expecting.Rig(14);
        r.Playing = false;
        r.Save.Pregnancy.CravingDay = "2025-12-31";
        r.Run(5);
        Assert.True(r.Engine.InLabour);
        Assert.Null(r.Save.Pregnancy.Craving);
    }

    [Fact]
    public void SwiftLabourIsRefusedInLabour()
    {
        var r = InLabour(bobClose: false);
        r.Save.Inventory[ItemIds.SwiftLabour] = 1;
        Assert.Equal("你已经在分娩了。", r.Engine.UseItem(ItemIds.SwiftLabour, r.Now));
        Assert.Equal(1, r.Save.Inventory[ItemIds.SwiftLabour]);
    }

    [Fact]
    public void TurningPregnancyOffInLabourEndsItWithNoBirth()
    {
        var r = InLabour(bobClose: false);
        r.Engine.DisablePregnancy();
        r.Run(400);
        Assert.False(r.Engine.InLabour);
        Assert.Equal(0, r.Save.Pregnancy.Births);
        Assert.Equal("你目前没有在分娩。", r.Engine.Push(r.Now));
    }

    [Fact]
    public void BornFiresWhenLabourEnds()
    {
        var r = Expecting.Rig(14);
        r.Playing = false;
        r.BobVisible = false;
        var births = new List<string>();
        r.Engine.Born += (name, _) => births.Add(name);
        r.Run(100);
        Assert.Empty(births);
        r.Run(210);
        Assert.Equal(["Bob B"], births);
    }
}
