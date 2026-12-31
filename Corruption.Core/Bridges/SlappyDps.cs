namespace Corruption.Core;

public sealed class SlappyDps
{
    private readonly Dictionary<int, SlappyTargets> targets = [];
    private SlappyDps(HashSet<int> selfSpots) => SelfSpots = selfSpots;
    public IReadOnlyCollection<int> SelfSpots { get; }
    public bool ReceivingBelly => SelfSpots.Any(x => x is 0 or 1)
        || targets.Values.Any(group => group.Links.Any(x => !x.Entering && x.Spot is 0 or 1));
    public bool SelfLinked => SelfSpots.Count > 0;
    public IReadOnlyCollection<int> Partners => targets.Keys;
    public SlappyTargets? ForPartner(int index) => targets.GetValueOrDefault(index);

    // Live.Pairs uses object table indices. Zero is a valid index for the local player.
    public static SlappyDps Read(IEnumerable<(int Giver, int Receiver, int Spot, bool Mine)> links, int self)
    {
        var partners = new Dictionary<int, HashSet<SlappyTarget>>();
        var selfSpots = new HashSet<int>();
        foreach (var (giver, receiver, spot, _) in links)
        {
            if (giver < 0 || receiver < 0) continue;
            if (giver == self && receiver == self)
            {
                selfSpots.Add(spot);
                continue;
            }
            if (giver != self && receiver != self) continue;
            var partner = giver == self ? receiver : giver;
            if (!partners.TryGetValue(partner, out var linksForPartner)) partners.Add(partner, linksForPartner = []);
            linksForPartner.Add(new(giver == self, spot));
        }
        var result = new SlappyDps(selfSpots);
        foreach (var (index, spots) in partners) result.targets.Add(index, new(spots));
        return result;
    }
}

// Entering describes the IPC direction, independent of who started the link (Mine).
public readonly record struct SlappyTarget(bool Entering, int Spot)
{
    public static string PartName(int spot) => spot switch
    {
        0 => "阴道", 1 => "肛门", 2 => "口部", 3 => "左手", 4 => "右手", 5 => "胸部", _ => $"未知部位 #{spot}",
    };

    public string Direction(string partner) => Entering
        ? $"自己 → {partner}的{PartName(Spot)}"
        : $"{partner} → 自己的{PartName(Spot)}";

    public bool Matches(Contact contact) => contact.Entering == Entering && contact.Opening == Opening;

    public string? Opening => Spot switch
    {
        0 => CreampieAim.Pussy, 1 => CreampieAim.Ass, 2 => ContactAim.Mouth, _ => null,
    };
}

public sealed class SlappyTargets
{
    public IReadOnlyList<SlappyTarget> Links { get; }
    private readonly string[] outgoing;
    private readonly string[] incoming;
    public bool HasOpening => outgoing.Length + incoming.Length > 0;

    internal SlappyTargets(IEnumerable<SlappyTarget> links)
    {
        Links = links.OrderBy(x => x.Entering).ThenBy(x => x.Spot).ToArray();
        outgoing = Openings(true);
        incoming = Openings(false);
    }

    private string[] Openings(bool entering) =>
        Links.Where(x => x.Entering == entering).Select(x => x.Opening).OfType<string>().ToArray();

    internal IReadOnlyList<string> Filter(bool entering, IReadOnlyList<string> allowed)
        => HasOpening ? (entering ? outgoing : incoming).Where(allowed.Contains).ToArray() : allowed;

    // A single explicit hole takes precedence. Never infer an inside landing from a mouth
    // or a link in the opposite direction. Two possible holes need the bone measurement.
    public bool TryInside(bool entering, Anatomy giver, Anatomy receiver, out string? hole)
    {
        hole = null;
        if (!HasOpening) return false;
        foreach (var opening in entering ? outgoing : incoming)
        {
            if (!LandingSpots.IsHole(opening) || !LandingSpots.CanTake(opening, giver, receiver)) continue;
            if (hole != null) { hole = null; return false; }
            hole = opening;
        }
        return true;
    }
}

public readonly record struct SlappyScene(VisiblePlayer? Partner, float Speed,
    bool Untagged = false, int? Heart = null, IReadOnlyList<(PeerRecord Giver, string Hole)>? Incoming = null,
    IReadOnlyList<PeerRecord>? LinkedPlayers = null)
{
    public bool PositiveSpeed => float.IsFinite(Speed) && Speed > 0;
}
