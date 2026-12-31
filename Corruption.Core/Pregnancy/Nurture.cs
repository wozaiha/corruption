namespace Corruption.Core;

/// What a birth earned from the care the pregnancy had.
public enum BirthOutcome { None, CaredFor, Cherished, DotedOn }

/// Nurture: how much care a confirmed pregnancy has had, from 0 to 100. It only goes up, and the birth pays by it.
public static class Nurture
{
    public const double Max = 100;

    public const double CheckUp = 5;
    public const double Push = 2;
    public const double Companion = 3;
    public const double CloseCompanion = 5;
    public const double Kick = 1;
    public const double Craving = 8;
    public const double Settled = 2;
    public const double SettleSeconds = 300;
    public const double SelfRub = 2;
    public const double Rub = 3;
    public const int RubsADay = 3;

    /// Scene time: one for every five minutes with the father or a bonded partner, one for every ten otherwise, and
    /// six a day from scene time in all.
    public const double CloseSceneSeconds = 300;
    public const double SceneSeconds = 600;
    public const int SceneADay = 6;

    public const double CaredForFrom = 40;
    public const double CherishedFrom = 70;

    /// A new game day starts the day's counts again.
    public static void Rollover(PregnancyState p, DateTime now)
    {
        var today = ResetClock.DayKey(now);
        if (p.NurtureDay == today) return;
        p.NurtureDay = today;
        ResetDaily(p);
    }

    private static void ResetDaily(PregnancyState p)
    {
        p.KicksToday = 0;
        p.RubsToday = 0;
        p.RubbedByToday.Clear();
        p.SceneNurtureToday = 0;
        p.CloseSceneSecondsToday = 0;
        p.OtherSceneSecondsToday = 0;
    }

    /// Adds to a confirmed pregnancy's Nurture, up to 100. Returns what was added.
    public static double Add(PregnancyState p, double amount)
    {
        if (!PregnancyBook.IsConfirmed(p) || amount <= 0) return 0;
        var added = Math.Min(amount, Max - p.Nurture);
        if (added <= 0) return 0;
        p.Nurture += added;
        return added;
    }

    /// Verified scene time. Returns the Nurture it added, which is 0 until a step is reached or once the day's six are in.
    public static double SceneTime(PregnancyState p, DateTime now, double seconds, bool close)
    {
        if (!PregnancyBook.IsConfirmed(p) || seconds <= 0) return 0;
        Rollover(p, now);
        if (close) p.CloseSceneSecondsToday += seconds;
        else p.OtherSceneSecondsToday += seconds;
        var due = Math.Min(SceneADay, (int)(p.CloseSceneSecondsToday / CloseSceneSeconds) + (int)(p.OtherSceneSecondsToday / SceneSeconds));
        if (due <= p.SceneNurtureToday) return 0;
        var step = due - p.SceneNurtureToday;
        p.SceneNurtureToday = due;
        return Add(p, step);
    }

    /// Verified scene time today, of either kind.
    public static double SceneSecondsToday(PregnancyState p, DateTime now)
        => p.NurtureDay == ResetClock.DayKey(now) ? p.CloseSceneSecondsToday + p.OtherSceneSecondsToday : 0;

    /// Whether the first trimester's morning is still queasy: confirmed, first trimester, and not settled today.
    public static bool IsQueasy(PregnancyState p, DateTime now)
        => PregnancyBook.IsConfirmed(p) && PregnancyBook.StageOf(p, now) == PregnancyStage.First && p.SettledDay != ResetClock.DayKey(now);

    /// Settled today, in the first trimester: arousal builds a little faster for the rest of the day.
    public static bool IsSettled(PregnancyState p, DateTime now)
        => PregnancyBook.IsConfirmed(p) && PregnancyBook.StageOf(p, now) == PregnancyStage.First && p.SettledDay == ResetClock.DayKey(now);

    public static BirthOutcome Outcome(double nurture)
        => nurture >= Max ? BirthOutcome.DotedOn : nurture >= CherishedFrom ? BirthOutcome.Cherished
            : nurture >= CaredForFrom ? BirthOutcome.CaredFor : BirthOutcome.None;

    public static string Name(BirthOutcome outcome) => outcome switch
    {
        BirthOutcome.CaredFor => "悉心照料",
        BirthOutcome.Cherished => "备受珍爱",
        BirthOutcome.DotedOn => "万般呵护",
        _ => "",
    };

    public static double SinsFactor(BirthOutcome outcome) => outcome switch
    {
        BirthOutcome.CaredFor => 1.25,
        BirthOutcome.Cherished => 1.5,
        BirthOutcome.DotedOn => 2,
        _ => 1,
    };

    /// Days lactation lasts longer.
    public static double LactationDays(BirthOutcome outcome) => outcome switch
    {
        BirthOutcome.Cherished => 1,
        BirthOutcome.DotedOn => 2,
        _ => 0,
    };

    /// The next outcome up and where it starts, or null at the top.
    public static (BirthOutcome Outcome, double From)? Next(double nurture)
        => nurture < CaredForFrom ? (BirthOutcome.CaredFor, CaredForFrom)
            : nurture < CherishedFrom ? (BirthOutcome.Cherished, CherishedFrom)
            : nurture < Max ? (BirthOutcome.DotedOn, Max) : null;

    /// Everything a pregnancy's care kept, gone with the pregnancy. Totals and settings stay.
    public static void Clear(PregnancyState p)
    {
        Labour.Clear(p);
        p.MilkComingTold = false;
        p.Kicks = 0;
        p.LastKickUtc = default;
        p.CheckUps.Clear();
        p.Nurture = 0;
        p.NurtureDay = "";
        p.SettledDay = "";
        p.SelfRubDay = "";
        ResetDaily(p);
    }
}

/// Labour: the birth as a short run of contractions the carrier pushes through. A contraction comes every twelve
/// seconds and is open for the last six. Time is counted in seconds the character was logged in.
public static class Labour
{
    public const double Every = 12;
    public const double Open = 6;
    public const int Pushes = 5;
    public const int PushesWithCompany = 4;

    /// How close someone has to stand to be with the carrier.
    public const double ReachYalms = 5;

    /// Nobody, someone, and the father or a bonded partner.
    public const int Alone = 0;
    public const int Someone = 1;
    public const int Close = 2;

    public static bool IsOn(PregnancyState p) => PregnancyBook.IsPregnant(p) && p.LabourSecondsLeft is not null;

    public static void Start(PregnancyState p, double seconds)
    {
        p.LabourSecondsLeft = seconds;
        p.LabourSeconds = seconds;
        p.LabourPushes = 0;
        p.LabourMissed = 0;
        p.LabourContraction = 0;
        p.LabourPushedContraction = -1;
        p.LabourCompanion = Alone;
        p.LabourPushedOut = false;
    }

    public static void Clear(PregnancyState p)
    {
        p.LabourSecondsLeft = null;
        p.LabourSeconds = 0;
        p.LabourPushes = 0;
        p.LabourMissed = 0;
        p.LabourContraction = 0;
        p.LabourPushedContraction = -1;
        p.LabourCompanion = Alone;
        p.LabourPushedOut = false;
    }

    /// Seconds of labour so far.
    public static double Elapsed(PregnancyState p) => Math.Max(0, p.LabourSeconds - (p.LabourSecondsLeft ?? 0));

    public static int ContractionAt(double elapsed) => (int)Math.Floor(elapsed / Every);

    public static bool IsOpenAt(double elapsed) => elapsed % Every >= Every - Open;

    /// Seconds until the next contraction opens, 0 while one is open.
    public static double UntilOpen(double elapsed) => IsOpenAt(elapsed) ? 0 : Every - Open - elapsed % Every;

    public static int Needed(bool company) => company ? PushesWithCompany : Pushes;

    /// Logged-in time passing. Counts a contraction that closed with no push as missed. True when time ran out.
    public static bool Advance(PregnancyState p, double seconds)
    {
        if (!IsOn(p) || p.LabourSecondsLeft <= 0) return IsOn(p);
        p.LabourSecondsLeft = Math.Max(0, p.LabourSecondsLeft.GetValueOrDefault() - Math.Max(0, seconds));
        var now = ContractionAt(Elapsed(p));
        while (p.LabourContraction < now)
        {
            if (p.LabourPushedContraction != p.LabourContraction) p.LabourMissed++;
            p.LabourContraction++;
        }
        return p.LabourSecondsLeft <= 0;
    }

    public enum PushResult { NotInLabour, NotYet, Already, Counted }

    /// A push: counted once per contraction, while it's open.
    public static PushResult Push(PregnancyState p)
    {
        if (!IsOn(p) || p.LabourSecondsLeft <= 0) return PushResult.NotInLabour;
        var elapsed = Elapsed(p);
        if (!IsOpenAt(elapsed)) return PushResult.NotYet;
        var contraction = ContractionAt(elapsed);
        if (p.LabourPushedContraction == contraction) return PushResult.Already;
        p.LabourPushedContraction = contraction;
        p.LabourPushes++;
        return PushResult.Counted;
    }

    /// Labour is over: by the last push, or by time.
    public static void Finish(PregnancyState p, bool pushedOut)
    {
        p.LabourSecondsLeft = 0;
        p.LabourPushedOut = pushedOut;
    }
}
