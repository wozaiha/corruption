namespace Corruption.Core;

/// The holes Corruption has counted a creampie in while Slappy is the judge's eyes: Slappy says whether the player is
/// filled, never which hole, so the holes are kept here. They're forgotten when Slappy stops reporting the player
/// filled (pushed out, cleaned up), or never started to.
public sealed class SlappyFill
{
    private readonly HashSet<string> holes = new(StringComparer.Ordinal);
    private DateTime since;
    private bool shown;

    public IReadOnlyCollection<string> Holes => holes;

    /// Counts a creampie in that hole: "creampied", or "refreshed" when it's still counted as filled.
    public string Creampie(DateTime now, string hole)
    {
        if (holes.Count == 0) shown = false;
        since = now;
        return holes.Add(hole) ? "creampied" : "refreshed";
    }

    /// Each second, with whether Slappy reports the player filled.
    public void Update(DateTime now, bool filled)
    {
        if (holes.Count == 0) return;
        if (filled) shown = true;
        else if (shown || now - since >= TimeSpan.FromSeconds(60)) holes.Clear();
    }

    public void Clear() => holes.Clear();
}

public sealed partial class SceneEngine
{
    private const int Filled = 8;
    public bool SlappyOnly { get; set; }
    public bool TakePussyCreampies { get; set; } = true;
    public bool TakeAssCreampies { get; set; } = true;
    private readonly SlappyFill slappyFill = new();
    private int? slappyHeart;
    private bool SlappyInUse => SlappyOnly && slappyHeart.HasValue;
    public bool IsMarked => (slappyHeart & 4) is > 0;
    public bool IsFilled => (slappyHeart & Filled) is > 0;
    public bool SlappyMarked => (slappyHeart & (4 | Filled)) is > 0;

    public string SlappyFluidStatus => slappyHeart == null ? "未读取" : (IsMarked, IsFilled) switch
    {
        (true, true) => "体表覆盖和体内填充",
        (true, false) => "体表覆盖",
        (false, true) => "体内填充",
        _ => "无覆盖或填充",
    };

    private void ObserveHeart(DateTime now, int? heart)
    {
        slappyHeart = SlappyOnly ? heart : null;
        if (slappyHeart is { } mask)
        {
            slappyFill.Update(now, (mask & Filled) != 0);
            if (!save.HadSlappy && save.Setup != null)
            {
                save.HadSlappy = true;
                dirty = true;
            }
        }
        else slappyFill.Clear();
        NotePainted(now);
    }

    private bool? wasMarked;

    /// Slappy only says whether there is fluid on the character, never where, how much or whose. Going from clean to
    /// marked in a scene with a partner is being painted by them, unless it follows the character's own climax and no
    /// climax of the partner's. A second load while still marked changes nothing, so it isn't seen.
    private void NotePainted(DateTime now)
    {
        if (!SlappyInUse)
        {
            wasMarked = null;
            return;
        }
        var marked = IsMarked;
        var appeared = wasMarked == false && marked;
        wasMarked = marked;
        if (!appeared || save.Setup is null || save.Paused || Exclusion != Exclusion.None) return;
        if (lastTickPartner is not { } partner || (now - lastTickUtc).TotalSeconds > balance.PartnerClimaxRecencySeconds) return;
        var theirs = lastClimaxCredit.TryGetValue(partner, out var credited) && now - credited <= TimeSpan.FromSeconds(30);
        var mine = lastOwnClimax is { } own && now - own <= TimeSpan.FromSeconds(15);
        if (mine && !theirs) return;
        goals.Record(GoalKind.LayersReceived);
        Crave(now, CravingKind.Layer);
        dirty = true;
    }


    private (string Partner, string Hole)? emptyLink;
    private int emptySamples;
    private DateTime lastHeartSample;
    public string SlappyFillStatus { get; private set; } = "等待连接";

    private void ResetFill(string reason)
    {
        emptySamples = 0;
        emptyLink = null;
        SlappyFillStatus = reason;
    }

    // Heart.State is global. Never carry a baseline over to a different partner or opening.
    private void NoteSlappyFill(DateTime now, SlappyScene? scene, PeerRecord? partner)
    {
        if (!SlappyInUse || !verified || partner is null || scene is not { Heart: { } heart, Incoming: { Count: > 0 } links })
        {
            ResetFill("等待有效入向连接和心形状态");
            return;
        }
        var candidates = links.Count == 1 ? links : links.GroupBy(l => l.Giver.Key).SelectMany(group =>
        {
            var giver = group.First().Giver;
            var hole = host.InsideByBones(giver, BodyOf(giver)?.Anatomy ?? Anatomy.NotSet, save.Anatomy);
            return group.Where(l => l.Hole == hole);
        }).ToArray();
        if (candidates.Count != 1 || candidates[0].Giver.Key != partner.Key)
        {
            ResetFill("无法唯一确认当前搭档和部位");
            return;
        }
        var hole = candidates[0].Hole;
        if (emptyLink != (partner.Key, hole) || (now - lastHeartSample).TotalSeconds > 2)
            ResetFill("连接变化");
        lastHeartSample = now;
        if ((heart & Filled) == 0)
        {
            emptyLink = (partner.Key, hole);
            emptySamples = Math.Min(3, emptySamples + 1);
            SlappyFillStatus = $"未填充　连续采样 {emptySamples}/3";
            return;
        }
        var ready = emptySamples >= 3;
        ResetFill("已填充，等待清空");
        if (ready) CreditPartnerClimax(now, partner, hole);
    }
}
