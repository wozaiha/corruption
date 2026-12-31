namespace Corruption.Core;

/// A candidate comes only from the two skeletons, never from the link it would be changing.
public sealed class StableOpening
{
    private DateTime since, last;
    private string? candidate;
    public string? Ready(DateTime now) => (now - last).TotalSeconds <= .25 && (now - since).TotalSeconds >= 2 ? candidate : null;

    public void Observe(DateTime now, string? opening)
    {
        if (opening != candidate || (now - last).TotalSeconds > .25) since = now;
        candidate = opening;
        last = now;
    }
}

/// One verified animation partner. A successful Start can also mean a pending prompt.
/// Only a subsequent, matching local link can be ended, never a pre-existing one.
public sealed class SlappyAutoLink
{
    // Slappy waits 40 seconds for consent. Allow one more sample for publication.
    private static readonly TimeSpan PromptWindow = TimeSpan.FromSeconds(41);
    private readonly HashSet<int> asked = [];
    private int? requested;
    private DateTime requestedAt;
    private bool confirmed;
    public string Status { get; private set; } = "等待双人动作";

    public void Update(DateTime now, string? opening, int? localSpot, bool otherLink, Func<int, string> start, Func<int, bool> end)
    {
        if (requested is { } spot)
        {
            if ((!confirmed && now - requestedAt >= PromptWindow) || (confirmed && localSpot != spot))
            {
                requested = null;
                confirmed = false;
            }
            else if (localSpot == spot) confirmed = true;
            else { Status = "已请求，等待 Slappy 确认"; return; }
        }
        if (otherLink || localSpot != requested) { Status = "已有其他连接，不干预"; return; }
        int? next = opening switch { CreampieAim.Pussy => 0, CreampieAim.Ass => 1, _ => null };
        if (next == null) { Status = "等待部位连续稳定 2 秒"; return; }
        if (next == requested) { Status = "Corr 已建立连接"; return; }
        if (asked.Contains(next.Value)) { Status = "本场已请求过该部位"; return; }
        if (requested is { } old)
        {
            if (!end(old)) { Status = "旧连接未结束，暂不切换"; return; }
            asked.Remove(old);
            requested = null;
            confirmed = false;
        }
        asked.Add(next.Value);
        var reply = start(next.Value);
        if (reply.Length != 0) { Status = reply; return; }
        requested = next;
        requestedAt = now;
        Status = "已提交连接请求";
    }

    public void Stop(Func<int, bool> end)
    {
        if (confirmed && requested is { } spot) end(spot);
        asked.Clear();
        requested = null;
        confirmed = false;
        Status = "等待双人动作";
    }
}
