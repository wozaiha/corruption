using System.Globalization;

namespace Corruption.Core;

/// What a player is saying to their scene partner about finishing together. Run means a countdown is on, which is also how
/// an ask is accepted.
public enum SignalState { None, Ask, Run, No, Off, Waiting, Ready, Full }

/// The sixth tag: signals for one scene partner, named only by a hash. Ask numbers each countdown, so an old tag seen again
/// isn't taken for a new one.
public readonly record struct SignalTag(string TargetHash, bool Close, SignalState State, int Ask, int Seconds, int Round = -1, long Deadline = 0)
{
    public const string Key = "CorruptionSignal";
    public bool Continuous => Round >= 0;
    public const int MaxAsk = 9999;

    public string Format()
        => Continuous
            ? string.Create(CultureInfo.InvariantCulture, $"F2|{TargetHash}|{(Close ? 1 : 0)}|{Letter(State)}|{Ask}|{Seconds}|{Round}|{Deadline}")
            : string.Create(CultureInfo.InvariantCulture, $"F1|{TargetHash}|{(Close ? 1 : 0)}|{Letter(State)}|{Ask}|{Seconds}");

    /// Null for anything that isn't well formed for this version, or says something this version doesn't know.
    public static SignalTag? Parse(string? text)
    {
        var parts = text?.Split('|');
        if (parts is not (["F1", _, _, _, _, _] or ["F2", _, _, _, _, _, _, _])) return null;
        var (hash, close, letter, number, length) = (parts[1], parts[2], parts[3], parts[4], parts[5]);
        if (close is not ("0" or "1") || !BondHashes.IsHash(hash) || StateOf(letter) is not { } state) return null;
        if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var ask) || ask > MaxAsk) return null;
        if (!int.TryParse(length, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) || seconds > 60) return null;
        // F1 remains one-shot. Older clients ignore F2 instead of silently accepting a different request.
        if (parts.Length == 8)
        {
            if (!int.TryParse(parts[6], NumberStyles.None, CultureInfo.InvariantCulture, out var round)
                || !long.TryParse(parts[7], NumberStyles.None, CultureInfo.InvariantCulture, out var deadline)
                || ask == 0 || state == SignalState.None || (state == SignalState.Run) != (deadline > 0)
                || deadline > DateTimeOffset.MaxValue.ToUnixTimeMilliseconds()) return null;
            if (round == 0)
            {
                if (!FinishPlan.Lengths.Contains(seconds) || state is SignalState.Waiting or SignalState.Ready or SignalState.Full) return null;
            }
            else if (seconds != FinishPlan.RepeatSeconds || state is SignalState.Ask or SignalState.No) return null;
            return new SignalTag(hash, close == "1", state, ask, seconds, round, deadline);
        }
        if (state is SignalState.Waiting or SignalState.Ready or SignalState.Full) return null;
        if (state != SignalState.None && !FinishPlan.Lengths.Contains(seconds)) return null;
        return new SignalTag(hash, close == "1", state, ask, seconds);
    }

    private static string Letter(SignalState state) => state switch
    {
        SignalState.Ask => "a",
        SignalState.Run => "r",
        SignalState.No => "n",
        SignalState.Off => "o",
        SignalState.Waiting => "w",
        SignalState.Ready => "y",
        SignalState.Full => "f",
        _ => "-",
    };

    private static SignalState? StateOf(string letter) => letter switch
    {
        "-" => SignalState.None,
        "a" => SignalState.Ask,
        "r" => SignalState.Run,
        "n" => SignalState.No,
        "o" => SignalState.Off,
        "w" => SignalState.Waiting,
        "y" => SignalState.Ready,
        "f" => SignalState.Full,
        _ => null,
    };
}
