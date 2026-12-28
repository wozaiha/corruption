namespace Corruption.Core;

public sealed record SlappyDps(HashSet<int> Partners, bool SelfLinked)
{
    // Live.Pairs uses object table indices. Zero is a valid index for the local player.
    public static SlappyDps Read(IEnumerable<(int Giver, int Receiver, int Spot, bool Mine)> links, int self)
    {
        var partners = new HashSet<int>();
        var selfLinked = false;
        foreach (var (giver, receiver, _, _) in links)
        {
            if (giver < 0 || receiver < 0) continue;
            if (giver == self && receiver == self)
            {
                selfLinked = true;
                continue;
            }
            if (giver == self) partners.Add(receiver);
            else if (receiver == self) partners.Add(giver);
        }
        return new(partners, selfLinked);
    }
}

public readonly record struct SlappyScene(VisiblePlayer? Partner, float Speed)
{
    public bool PositiveSpeed => float.IsFinite(Speed) && Speed > 0;
}
