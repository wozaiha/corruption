namespace Corruption.Core;

/// Asking is waiting for the partner's answer; Asked is the partner waiting for this player's.
public enum FinishPhase { Idle, Asking, Asked, Counting, Waiting }

/// Something the player should hear about, or the engine has to act on.
public enum FinishEvent { PartnerClose, PartnerAsked, Started, Refused, NoAnswer, CalledOff, Lost, Zero }

/// One-shot countdowns start locally when the partner agrees. Continuous countdowns share a deadline
/// and a round number. Each engine validates and handles its own character at zero.
public sealed class FinishPlan(Random? random = null)
{
    public const int RepeatSeconds = 14;
    public static readonly IReadOnlyList<int> Lengths = [10, 20, 30];

    public static readonly TimeSpan AskFor = TimeSpan.FromSeconds(30);

    /// Shorter than the ask itself, so an answer at the last moment still finds the asker waiting.
    public static readonly TimeSpan AnswerWithin = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan AfterRefusal = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan CloseFor = TimeSpan.FromSeconds(60);

    /// The partner can fail the scene check for a moment, such as in a redraw, without ending anything.
    public static readonly TimeSpan Grace = TimeSpan.FromSeconds(3);

    private static readonly TimeSpan SessionGrace = TimeSpan.FromSeconds(15);

    /// How long a "no" or a call-off stays up, so a slow sync still delivers it.
    private static readonly TimeSpan Linger = TimeSpan.FromSeconds(15);

    private readonly HashSet<(string Partner, int Ask)> handled = [];
    private readonly Dictionary<string, DateTime> refused = new(StringComparer.OrdinalIgnoreCase);

    /// Where this session's asks start, so an ask from before a relog can't have the same number.
    private int lastAsk = (random ?? Random.Shared).Next(1, 9000);
    private string? partner;
    private int number;
    private DateTime since;
    private DateTime endsAt;
    private DateTime? missingSince;
    private DateTime closeUntil = DateTime.MinValue;
    private (SignalState State, int Ask, int Seconds, int Round, DateTime Until)? lingering;

    // Round zero is the explicitly accepted invitation. Only its sender schedules countdowns.
    private int round = -1;
    private bool initiator;
    private SignalState readiness;
    private DateTime? signalLostSince;
    public bool Continuous => round >= 0;
    public bool FirstRound => round == 0;
    public bool WaitingForPartner => readiness == SignalState.Due;
    public bool PartnerDue { get; private set; }

    /// An own ask that ended without a countdown. An answer to it that arrives anyway is called off.
    private int? expired;

    public FinishPhase Phase { get; private set; }

    /// The countdown's length, once there's an ask.
    public int Seconds { get; private set; }

    public bool PartnerIsClose { get; private set; }

    public bool IsClose(DateTime now) => now < closeUntil;

    public double SecondsLeft(DateTime now) => Phase == FinishPhase.Counting ? Math.Max(0, (endsAt - now).TotalSeconds) : 0;

    /// Once a second. <paramref name="with"/> is the partner of the verified scene, or null without one;
    /// <paramref name="theirs"/> is their signal tag when it names this character.
    public IReadOnlyList<FinishEvent> Update(DateTime now, string? with, SignalTag? theirs, bool partnerPaused = false, bool allowAsks = true, bool ready = false, bool due = false)
    {
        var events = new List<FinishEvent>();
        if (partner is not null && !Same(partner, with))
        {
            missingSince ??= now;
            if (with is null && !partnerPaused && (!Continuous || allowAsks)
                && now - missingSince < (Continuous ? SessionGrace : Grace)) return events;
            if (Phase == FinishPhase.Counting || Continuous) events.Add(FinishEvent.Lost);
            Reset();
        }
        missingSince = null;
        if (with is null) return events;
        partner = with;
        if (lingering is { } old && now >= old.Until) lingering = null;

        var close = theirs?.Close == true;
        if (close && !PartnerIsClose) events.Add(FinishEvent.PartnerClose);
        PartnerIsClose = close;

        var (state, ask) = theirs is { } t ? (t.State, t.Ask) : (SignalState.None, 0);
        if (Continuous && (partnerPaused || !allowAsks))
        {
            if (!CallOff(now)) Refuse(now);
            events.Add(FinishEvent.Lost);
            return events;
        }
        if (Continuous && Phase is FinishPhase.Waiting or FinishPhase.Counting)
        {
            UpdateContinuous(now, theirs, ready, due, events);
            return events;
        }
        switch (Phase)
        {
            case FinishPhase.Idle:
                if (state == SignalState.Ask && handled.Add((with, ask)))
                {
                    if (!allowAsks || partnerPaused && theirs?.Continuous == true) break;
                    Enter(FinishPhase.Asked, ask, theirs!.Value.Seconds, now, theirs.Value.Round);
                    events.Add(FinishEvent.PartnerAsked);
                }
                else if (state == SignalState.Run && ask == expired && theirs?.Continuous == false)
                {
                    expired = null;
                    Say(SignalState.Off, ask, theirs!.Value.Seconds, now);
                }
                break;

            case FinishPhase.Asking:
                if (FirstRound && ask == number && theirs?.Round == 0 && theirs.Value.Seconds == Seconds
                    && state is SignalState.Waiting or SignalState.Ready or SignalState.Due)
                {
                    Phase = FinishPhase.Waiting;
                    UpdateContinuous(now, theirs, ready, due, events);
                }
                else if (!Continuous && state == SignalState.Run && ask == number && theirs?.Round == round)
                    Start(now, events);
                else if (state is SignalState.No or SignalState.Off && ask == number && theirs?.Round == round)
                {
                    refused[with] = now;
                    End();
                    events.Add(FinishEvent.Refused);
                }
                // Both asked at once, so both want it. The lower number is the one that counts, which each side can tell.
                else if (state == SignalState.Ask && theirs?.Round == round && handled.Add((with, ask)) && ask < number)
                {
                    Enter(FinishPhase.Asked, ask, theirs!.Value.Seconds, now, theirs.Value.Round);
                    Accept(now);
                    if (!Continuous) events.Add(FinishEvent.Started);
                }
                else if (now - since >= AskFor)
                {
                    if (!Continuous) expired = number;
                    End();
                    events.Add(FinishEvent.NoAnswer);
                }
                break;

            case FinishPhase.Asked:
                if (state != SignalState.Ask || ask != number || theirs?.Round != round || now - since >= AnswerWithin) End();
                break;

            case FinishPhase.Counting:
                if (state == SignalState.Off && ask == number && theirs?.Round == round)
                {
                    Phase = FinishPhase.Idle;
                    events.Add(FinishEvent.CalledOff);
                }
                else if (now >= endsAt)
                {
                    Phase = FinishPhase.Idle;
                    events.Add(FinishEvent.Zero);
                }
                break;
        }
        return events;
    }

    private static bool Same(string a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    // Follow the sender's UTC deadline, without restarting the timer on receipt.
    private void JoinCountdown(DateTime now, SignalTag signal, List<FinishEvent> events)
    {
        var deadline = DateTimeOffset.FromUnixTimeMilliseconds(signal.Deadline).UtcDateTime;
        if (signal.Seconds != Seconds || deadline > now.AddSeconds(Seconds) + Grace) return;
        endsAt = deadline;
        Phase = FinishPhase.Counting;
        if (deadline <= now) TickCountdown(now, events);
        else events.Add(FinishEvent.Started);
    }

    private void NextRound()
    {
        round++;
        Seconds = RepeatSeconds;
        Phase = FinishPhase.Waiting;
        readiness = SignalState.Waiting;
        PartnerDue = false;
    }

    private void UpdateContinuous(DateTime now, SignalTag? theirs, bool ready, bool due, List<FinishEvent> events)
    {
        if (theirs is not { Continuous: true } peer || peer.Ask != number || peer.Seconds != Seconds)
        {
            signalLostSince ??= now;
            if (now - signalLostSince >= SessionGrace)
            {
                CallOff(now);
                events.Add(FinishEvent.Lost);
            }
            else if (Phase == FinishPhase.Counting) TickCountdown(now, events);
            return;
        }
        signalLostSince = null;
        if (peer.State is SignalState.Off or SignalState.No)
        {
            End();
            events.Add(FinishEvent.CalledOff);
            return;
        }

        if (Phase == FinishPhase.Counting)
        {
            TickCountdown(now, events);
            return;
        }

        // Only the sender schedules rounds. If an entire notification was missed, skip it.
        if (!initiator && peer.Round > round)
        {
            round = peer.Round;
            Seconds = RepeatSeconds;
        }
        readiness = !ready ? SignalState.Waiting : due ? SignalState.Due : SignalState.Ready;
        PartnerDue = peer.Round == round && peer.State == SignalState.Due;
        if (peer.Round != round || !ready) return;
        if (initiator && (PartnerDue || due && peer.State == SignalState.Ready))
            Start(now, events);
        else if (!initiator && peer.State == SignalState.Run)
            JoinCountdown(now, peer, events);
    }

    private void TickCountdown(DateTime now, List<FinishEvent> events)
    {
        if (now < endsAt) return;
        NextRound();
        if (now - endsAt < SessionGrace) events.Add(FinishEvent.Zero);
    }

    private void End()
    {
        Phase = FinishPhase.Idle;
        round = -1;
        PartnerDue = false;
        signalLostSince = null;
        readiness = SignalState.Waiting;
    }

    private void Enter(FinishPhase phase, int ask, int seconds, DateTime now, int sessionRound)
    {
        round = sessionRound;
        initiator = phase == FinishPhase.Asking;
        Phase = phase;
        number = ask;
        Seconds = seconds;
        since = now;
        lingering = null;
    }

    private void Start(DateTime now, List<FinishEvent>? events = null)
    {
        Phase = FinishPhase.Counting;
        endsAt = now.AddSeconds(Seconds);
        events?.Add(FinishEvent.Started);
    }

    private void Say(SignalState state, int ask, int seconds, DateTime now) => lingering = (state, ask, seconds, round, now + Linger);

    // ── The player's own presses ───────────────────────────────────────────────

    /// Asks the current partner. Null when the ask is out, otherwise why not.
    public string? Ask(DateTime now, int seconds, bool continuous = false)
    {
        if (partner is null) return "目前没有与你互动的伴侣。";
        if (continuous) seconds = RepeatSeconds;
        else if (!Lengths.Contains(seconds)) return "请选择 10、20 或 30 秒。";
        if (Phase != FinishPhase.Idle) return "已有倒计时在进行中。";
        if (refused.TryGetValue(partner, out var at) && now - at < AfterRefusal)
            return $"对方刚刚拒绝，请在 {Math.Ceiling((AfterRefusal - (now - at)).TotalSeconds):0} 秒后再试。";
        lastAsk = lastAsk % SignalTag.MaxAsk + 1;
        expired = null;
        Enter(FinishPhase.Asking, lastAsk, seconds, now, continuous ? 0 : -1);
        return null;
    }

    public bool Accept(DateTime now)
    {
        if (Phase != FinishPhase.Asked) return false;
        if (Continuous) Phase = FinishPhase.Waiting;
        else Start(now);
        return true;
    }

    public bool Refuse(DateTime now)
    {
        if (Phase != FinishPhase.Asked) return false;
        Say(SignalState.No, number, Seconds, now);
        End();
        return true;
    }

    /// Ends a countdown for both, or takes an ask back.
    public bool CallOff(DateTime now)
    {
        if (Phase is not (FinishPhase.Counting or FinishPhase.Asking or FinishPhase.Waiting)) return false;
        if (Phase == FinishPhase.Asking && !Continuous) expired = number;
        else Say(SignalState.Off, number, Seconds, now);
        End();
        return true;
    }

    /// Tells the partner this player is close, or takes it back. False without a partner to tell.
    public bool SetClose(DateTime now, bool close)
    {
        if (close && partner is null) return false;
        closeUntil = close ? now + CloseFor : DateTime.MinValue;
        return true;
    }

    /// An early climax consumes only this round in a continuous session.
    public void Climaxed(DateTime now)
    {
        SetClose(now, false);
        if (Phase != FinishPhase.Counting) return;
        if (Continuous) NextRound();
        else CallOff(now);
    }

    /// Drops everything, saying nothing: the safeword, hiding, and the scene ending all show in other ways.
    public void Reset()
    {
        End();
        partner = null;
        missingSince = null;
        lingering = null;
        expired = null;
        closeUntil = DateTime.MinValue;
        PartnerIsClose = false;
    }

    /// What this character's signal tag should say now, or null for no tag.
    public SignalTag? Tag(DateTime now)
    {
        if (partner is null) return null;
        var (state, ask, seconds) = Phase switch
        {
            FinishPhase.Asking => (SignalState.Ask, number, Seconds),
            FinishPhase.Counting when Continuous && !initiator => (SignalState.Waiting, number, Seconds),
            FinishPhase.Counting => (SignalState.Run, number, Seconds),
            FinishPhase.Waiting => (readiness, number, Seconds),
            _ when lingering is { } said && now < said.Until => (said.State, said.Ask, said.Seconds),
            _ => (SignalState.None, 0, 0),
        };
        if (state == SignalState.None && !IsClose(now)) return null;
        var signalRound = Phase == FinishPhase.Idle ? lingering?.Round ?? -1 : round;
        return new SignalTag(BondHashes.Of(partner), IsClose(now), state, ask, seconds,
            state == SignalState.None ? -1 : signalRound,
            Continuous && state == SignalState.Run ? new DateTimeOffset(endsAt).ToUnixTimeMilliseconds() : 0);
    }
}
