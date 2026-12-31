namespace Corruption.Core;

// A disabled or unavailable Heart.Fill returns a default tuple. A valid empty spot still has capacity.
public readonly record struct SlappyLevels(
    (float Amount, float Capacity, bool Draining) Front,
    (float Amount, float Capacity, bool Draining) Rear)
{
    public bool Valid => Usable(Front) && Usable(Rear);
    private static bool Usable((float Amount, float Capacity, bool Draining) spot) =>
        float.IsFinite(spot.Capacity) && spot.Capacity > 0 && float.IsFinite(spot.Amount) && spot.Amount >= 0;
    public bool Any => Front.Amount > 0 || Rear.Amount > 0;
    public bool Has(string hole) => hole == CreampieAim.Pussy ? Front.Amount > 0 : hole == CreampieAim.Ass && Rear.Amount > 0;
}

public readonly record struct SlappyFluidBonus(double Surface, double Front, double Rear, double Cap, double? Legacy = null)
{
    public double Factor => 1 + (Legacy ?? Math.Min(Cap, Surface + Front + Rear));

    public static SlappyFluidBonus Calculate(bool marked, SlappyLevels levels, Balance balance, Modifiers mods)
    {
        var perLayer = mods.MarkedPerLayer ?? balance.XpPerLayerWorn;
        var baseLayers = mods.HoleStages ?? CreampieRules.HoleStages;
        double Inside(float amount, double step)
        {
            if (amount <= 0) return 0;
            // The first unit grants the base. Interpolate to the 50-unit point, then cap at three extra layers.
            double units = amount < 50 ? 50 * Math.Max(0, amount - 1d) / 49 : amount;
            return (baseLayers + Math.Min(3, units / step)) * perLayer;
        }
        return new(marked ? 3 * perLayer : 0, Inside(levels.Front.Amount, 50), Inside(levels.Rear.Amount, 100),
            (mods.MarkedCap ?? balance.MarkedFactorCap) - 1);
    }
}

/// Only credited openings carry the buff. Allow up to a minute for each to appear in Slappy.
public sealed class SlappyFill
{
    private readonly Dictionary<string, DateTime?> holes = new(StringComparer.Ordinal);
    public IReadOnlyCollection<string> Holes => holes.Keys;

    public string Creampie(DateTime now, string hole)
    {
        if (holes.TryAdd(hole, now)) return "creampied";
        if (holes[hole] != null) holes[hole] = now;
        return "refreshed";
    }

    public void Update(DateTime now, bool filled, SlappyLevels? levels)
    {
        if (holes.Count == 0) return;
        Check(CreampieAim.Pussy);
        Check(CreampieAim.Ass);

        void Check(string hole)
        {
            if (!holes.TryGetValue(hole, out var pending)) return;
            if (levels?.Has(hole) ?? filled) holes[hole] = null;
            else if (pending == null || now - pending.Value >= TimeSpan.FromSeconds(60)) holes.Remove(hole);
        }
    }

    public void Clear() => holes.Clear();
}

public sealed partial class SceneEngine
{
    private const int Filled = 8;
    public bool SlappyOnly { get; set; }
    // In dual mode Heart/Fill must never enter the fluid reward or conception path.
    public bool SlappyEffectsOnly { get; set; }
    private bool CanPlaySlappy => SlappyInUse || SlappyEffectsOnly;
    public bool TakePussyCreampies { get; set; } = true;
    public bool TakeAssCreampies { get; set; } = true;
    private readonly SlappyFill slappyFill = new();
    private int? slappyHeart;
    private SlappyLevels? levels;
    private bool SlappyInUse => SlappyOnly && (slappyHeart.HasValue || levels.HasValue);
    public bool IsMarked => (slappyHeart & 4) is > 0;
    public bool IsFilled => levels?.Any ?? ((slappyHeart & Filled) is > 0);
    public bool SlappyMarked => IsMarked || IsFilled;
    public SlappyFluidBonus FluidBonus { get; private set; }

    public string SlappyFluidStatus => !SlappyInUse ? "未读取" : (IsMarked, IsFilled) switch
    {
        (true, true) => "体表覆盖和体内填充",
        (true, false) => "体表覆盖",
        (false, true) => "体内填充",
        _ => "无覆盖或填充",
    };

    private void ObserveHeart(DateTime now, int? heart, SlappyLevels? sample)
    {
        slappyHeart = SlappyOnly ? heart : null;
        levels = SlappyOnly && sample is { Valid: true } ? sample : null;
        FluidBonus = levels is { } current
            ? SlappyFluidBonus.Calculate(IsMarked, current, balance, ModifierBook.For(save))
            : new(0, 0, 0, 0.09, SlappyMarked ? 0.09 : 0);
        if (SlappyInUse)
        {
            slappyFill.Update(now, IsFilled, levels);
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
        if (slappyHeart == null)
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


    private (string Partner, string Hole, bool PerSpot)? emptyLink;
    private int emptySamples;
    private DateTime lastHeartSample;
    public string SlappyFillStatus { get; private set; } = "等待连接";

    private void ResetFill(string reason)
    {
        emptySamples = 0;
        emptyLink = null;
        SlappyFillStatus = reason;
    }

    // Never carry an empty baseline between global and per-spot readings.
    private void NoteSlappyFill(DateTime now, SlappyScene? scene, PeerRecord? partner)
    {
        if (!SlappyInUse || !verified || partner is null || scene is not { Incoming: { Count: > 0 } links })
        {
            ResetFill("等待有效入向连接和填充状态");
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
        var link = (partner.Key, hole, levels.HasValue);
        if (emptyLink != link || (now - lastHeartSample).TotalSeconds > 2)
            ResetFill("连接变化");
        lastHeartSample = now;
        var scope = levels == null ? "全局" : hole == CreampieAim.Pussy ? "前穴" : "后穴";
        if (!(levels?.Has(hole) ?? IsFilled))
        {
            emptyLink = link;
            emptySamples = Math.Min(3, emptySamples + 1);
            SlappyFillStatus = $"{scope}未填充　连续采样 {emptySamples}/3";
            return;
        }
        var ready = emptySamples >= 3;
        ResetFill($"{scope}已填充，等待清空");
        if (ready) CreditPartnerClimax(now, partner, hole);
    }
}
