namespace Corruption.Core;

public readonly record struct SlappyCame(PeerRecord Partner, bool Giving, int Spot);
public readonly record struct SlappyShot(PeerRecord Giver, bool Inside);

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

    public static SlappyFluidBonus Calculate(bool marked, SlappyLevels levels, Balance balance, Modifiers mods, SkinCoverage? coverage = null)
    {
        var perLayer = mods.MarkedPerLayer ?? balance.XpPerLayerWorn;
        var baseLayers = mods.HoleStages ?? CreampieRules.HoleStages;
        double Inside(float amount, double step)
        {
            if (amount <= 0) return 0;
            // Fade the base together with the volume bonus below the first 50 units.
            return (baseLayers * Math.Min(1, amount / 50d) + Math.Min(3, amount / step)) * perLayer;
        }
        return new(marked ? (coverage?.BonusTier(mods) ?? 3) * perLayer : 0, Inside(levels.Front.Amount, 50), Inside(levels.Rear.Amount, 100),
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
    private FluidSource? currentSource;
    public bool UsesSlappy => currentSource == FluidSource.Slappy;
    public void SelectFluidSource(FluidSource source)
    {
        if (currentSource == source) return;
        currentSource = source;
        Cleaning = null;
        lickOffer = null;
        // Basic mode retains Corr's own landing checks without sending anything to Cummy.
        SlappyOnly = source != FluidSource.Cummy;
        pendingShot = null;
        wasMarked = null;
        ResetSurface();
        slappyFill.Clear();
        ResetFill("切换来源，重新采样");
        SlappyEventStatus = "暂无事件";
        climaxCounts.Clear();
        picker.Reset();
        landingWait.Clear();
    }

    public bool TakePussyCreampies { get; set; } = true;
    public bool TakeAssCreampies { get; set; } = true;
    private readonly SlappyFill slappyFill = new();
    private int? slappyHeart;
    private SlappyLevels? levels;
    private bool SlappyInUse => SlappyOnly && (slappyHeart.HasValue || levels.HasValue || Coverage.HasValue);
    public SkinCoverage? Coverage { get; private set; }
    public bool IsMarked => Coverage is { } surface ? surface.Score > 0 : (slappyHeart & 4) is > 0;
    public bool IsFilled => levels?.Any ?? ((slappyHeart & Filled) is > 0);
    public bool SlappyMarked => IsMarked || IsFilled;
    public SlappyFluidBonus FluidBonus { get; private set; }

    private string SurfaceLabel => Coverage?.Label ?? "体表覆盖";
    public string SlappyFluidStatus => !SlappyInUse ? "未读取" : (IsMarked, IsFilled) switch
    {
        (true, true) => SurfaceLabel + "和体内填充",
        (true, false) => SurfaceLabel,
        (false, true) => "体内填充",
        _ => Coverage?.Label ?? "无覆盖或填充",
    };

    private void ObserveHeart(DateTime now, int? heart, SlappyLevels? sample, SkinCoverage? coverage = null, bool hasLandings = false)
    {
        slappyHeart = SlappyOnly ? heart : null;
        levels = SlappyOnly && sample is { Valid: true } ? sample : null;
        Coverage = SlappyOnly ? coverage : null;
        FluidBonus = levels is { } current
            ? SlappyFluidBonus.Calculate(IsMarked, current, balance, ModifierBook.For(save), Coverage)
            : Coverage.HasValue
                ? SlappyFluidBonus.Calculate(IsMarked, default, balance, ModifierBook.For(save), Coverage)
                : new(0, 0, 0, 0.09, SlappyMarked ? 0.09 : 0);
        if (levels == null && Coverage.HasValue && IsFilled && FluidBonus.Surface < .09)
            FluidBonus = new(0, 0, 0, .09, .09);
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
        if (Coverage is { Regions: { } regions } skin && save.Setup != null && !save.Hidden && !save.Paused)
        {
            if (regions == SkinRegion.All && save.HeadToToe == 0) { save.HeadToToe = 1; dirty = true; }
            if (skin.Face >= 15 && save.Glazed == 0) { save.Glazed = 1; dirty = true; }
        }
        if (hasLandings) wasMarked = null;
        else NotePainted(now);
    }

    private bool? wasMarked;

    /// Surface counts do not identify the source. Going from clean to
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

    private (string Partner, string Hole, bool PerSpot)? fillLink;
    private float? lastAmount;
    private int emptySamples;
    private DateTime lastHeartSample;
    public string SlappyFillStatus { get; private set; } = "等待连接";

    private void ResetFill(string reason)
    {
        emptySamples = 0;
        lastAmount = null;
        fillLink = null;
        SlappyFillStatus = reason;
    }

    private readonly Dictionary<string, DateTime> insideXp = new(StringComparer.OrdinalIgnoreCase);
    public string SlappyEventStatus { get; private set; } = "暂无事件";

    // A single verified primary partner. Merge independent signals before deciding the landing.
    private sealed class PendingShot(string key, DateTime at)
    {
        public string Key => key;
        public DateTime At => at;
        public bool Resolved;
        public string? FillHole;
        public Landing? Corr;
        public int Count;
    }

    private readonly Dictionary<string, DateTime> lastCameTaken = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> lastCreampieFrom = new(StringComparer.OrdinalIgnoreCase);

    private bool RecentCame(Dictionary<string, DateTime> times, string key, DateTime now) =>
        times.TryGetValue(key, out var last) && (now - last).TotalSeconds < balance.SlappyCameRepeatSeconds;

    private readonly Dictionary<string, DateTime> lastCameGiven = new();
    private readonly Dictionary<(string Partner, string Hole), DateTime> givenHoles = [];

    private void CameInThem(DateTime now, PeerRecord receiver, int spot)
    {
        if (spot is not (0 or 1) || RecentCame(lastCameGiven, receiver.Key, now)) return;
        var hole = spot == 0 ? CreampieAim.Pussy : CreampieAim.Ass;
        lastCameGiven[receiver.Key] = now;

        var key = receiver.Key.ToLowerInvariant();
        var other = hole == CreampieAim.Pussy ? CreampieAim.Ass : CreampieAim.Pussy;
        var stillFull = givenHoles.TryGetValue((key, hole), out var before) && now - before <= CreampieRules.StillFullFor;
        var bothWays = givenHoles.TryGetValue((key, other), out var there) && now - there <= CreampieRules.BothWaysWithin;
        givenHoles[(key, hole)] = now;

        var mods = ModifierBook.For(save);
        var draught = ItemBook.IsActive(save, ItemIds.StudsDraught, now) ? 2 : 1;
        // Double Dose: this one is two, for the count, the goals and the pay.
        var doses = ItemBook.TrySpendUse(save, ItemIds.DoubleDose) ? 2 : 1;
        GiveXp(CreampieRules.Xp * CreampieRules.GivenShare * mods.CreampieGivenXp * draught * doses);
        goals.Record(GoalKind.CreampiesGiven, doses);
        if (ItemBook.IsActive(save, ItemIds.RutTonic, now)) save.Arousal = Math.Min(100, save.Arousal + CreampieRules.RutArousal);
        save.CreampieGivenPartners.Add(BondHashes.Of(receiver.Key));
        if (bothWays) save.GivenBothWays++;
        if (stillFull)
        {
            save.GivenRefreshes++;
            if (mods.GivenRefreshArousal > 0) save.Arousal = Math.Min(100, save.Arousal + mods.GivenRefreshArousal);
        }
        // Second Wind: ready again at once, and only spent when there was something to end.
        if (Arousal.InRefractory(save, now) && ItemBook.IsActive(save, ItemIds.SecondWind, DateTime.MaxValue)
            && ItemBook.TrySpendUse(save, ItemIds.SecondWind))
            save.RefractoryUntilUtc = now;
        host.Notify($"你内射了 {receiver.Name} 的{Zh.Part(hole)}。");
        dirty = true;
    }

    private PendingShot? pendingShot;
    private static readonly TimeSpan MergeWindow = TimeSpan.FromSeconds(3);

    private void ObservePartnerEvents(DateTime now, in SceneSample sample, PeerRecord? partner, List<PeerRecord> climaxed)
    {
        if (!SlappyOnly || !verified || partner == null || save.Paused || save.Hidden)
        {
            pendingShot = null;
            ResetSurface();
            ResetFill("等待有效场景");
            return;
        }
        var scene = sample.Slappy;
        var fill = NoteSlappyFill(now, scene, partner);
        if (pendingShot?.Key != partner.Key) pendingShot = null;
        bool? inside = null;
        if (sample.Shots != null)
            foreach (var shot in sample.Shots)
            {
                if (shot.Giver.Key == partner.Key) inside = shot.Inside;
                else if (groupKeys.Contains(shot.Giver.Key))
                    CreditParticipantClimax(now, shot.Giver);
            }
        if (lastTickPartner != partner.Key || (now - lastTickUtc).TotalSeconds > balance.PartnerClimaxRecencySeconds)
            return;

        var corr = climaxed.Count > 0 && climaxed.Any(p => p.Key == partner.Key);
        ObserveSurface(now, partner.Key, sample, climaxed);
        int? spot = null;
        if (sample.Cames != null)
            foreach (var report in sample.Cames)
            {
                if (report.Partner.Key != partner.Key) continue;
                if (report.Giving) CameInThem(now, partner, report.Spot);
                else if (report.Spot is >= 0 and <= 2) spot ??= report.Spot;
            }
        if (RecentCame(lastCameTaken, partner.Key, now)) return;
        if (spot.HasValue)
        {
            landingWait.Forget(partner.Key);
            // A fallback may already have landed. A late duplicate must not restart its window.
            if (RecentCame(lastCreampieFrom, partner.Key, now))
            {
                lastCameTaken[partner.Key] = lastCreampieFrom[partner.Key];
                pendingShot = null;
                return;
            }
            lastCameTaken[partner.Key] = now;
        }
        if (pendingShot is { } old && now - old.At > MergeWindow)
        {
            if (!spot.HasValue && !old.Resolved) ResolveShot(now, partner, old, null, null);
            pendingShot = null;
        }
        if (spot.HasValue || corr || fill != null || inside.HasValue)
        {
            if (pendingShot == null)
            {
                pendingShot = new(partner.Key, now);
                partnerClimaxes[partner.Key] = now;
                CreditPartnerClimax(now, partner);
            }
            // An outside or ambiguous reflection closes the fallback, not a confirmed IPC landing.
            if (spot.HasValue)
            {
                ResolveShot(now, partner, pendingShot, null, scene, spot);
                return;
            }
            if (pendingShot.Resolved) return;
            if (corr && BodyOf(partner) is { } body && scene?.Incoming?.Count(l => l.Giver.Key == partner.Key) is not > 1)
            {
                // Freeze the fallback at the time of the tag, before anyone moves.
                pendingShot.Corr = new(host.InsideOf(partner, body.Anatomy, save.OwnAnatomy) ?? ForcedHole(body), null, false, body);
                pendingShot.Count = tags[partner.Key].ClimaxCount;
            }
            pendingShot.FillHole ??= fill;
            SlappyEventStatus = $"{partner.Name} · 等待合并信号";
        }
        if (pendingShot is { Resolved: false } pending && (inside.HasValue || now - pending.At >= MergeWindow))
            ResolveShot(now, partner, pending, inside, scene);
    }

    private void ResolveShot(DateTime now, PeerRecord partner, PendingShot shot, bool? inside, SlappyScene? scene, int? spot = null)
    {
        shot.Resolved = true;
        string? hole = shot.FillHole;
        if (spot.HasValue)
        {
            hole = spot switch { 0 => CreampieAim.Pussy, 1 => CreampieAim.Ass, _ => null };
            SlappyEventStatus = $"{partner.Name} · Dps.Live.Came · {(hole == null ? "口部" : Zh.Part(hole))}";
            if (hole == null) return;
        }
        else if (inside.HasValue)
        {
            // Inside alone does not identify the receiver, and may also mean oral.
            hole = null;
            if (inside.Value && scene?.Incoming is { } links)
                foreach (var link in links)
                {
                    if (link.Giver.Key != partner.Key) continue;
                    if (hole != null) { hole = null; break; }
                    hole = link.Hole;
                }
            SlappyEventStatus = $"{partner.Name} · 反射 · " + (!inside.Value ? "外射" : hole == null ? "无法唯一确认入向部位" : Zh.Part(hole));
        }
        else if (hole != null) SlappyEventStatus = $"{partner.Name} · 填充增加 · {Zh.Part(hole)}";
        else if (shot.Corr is { } landing)
        {
            SlappyEventStatus = $"{partner.Name} · Corr 上报，按落点结算";
            if (landingWait.Expect(shot.At, partner, shot.Count, landing) is { } older) Land(now, older);
            return;
        }
        if (hole == null)
        {
            if (!inside.HasValue) SlappyEventStatus = $"{partner.Name} · Corr 上报，部位或身体信息不明确";
            return;
        }
        // Dps.Live.Came confirms this landing even if the giver's Corr tag disagrees.
        var giver = spot.HasValue ? Anatomy.Penis : BodyOf(partner)?.Anatomy ?? Anatomy.NotSet;
        if (!LandingSpots.CanTake(hole, giver, save.OwnAnatomy)
            || !CreampieFor(now, partner, hole, []))
            SlappyEventStatus += " · 部位不允许";
        else if (shot.FillHole != null)
            slappyFill.Update(now, IsFilled, levels);
    }

    private string? NoteSlappyFill(DateTime now, SlappyScene? scene, PeerRecord partner)
    {
        if (!SlappyInUse || scene is not { Incoming: { Count: 1 } links } || links[0].Giver.Key != partner.Key)
        {
            ResetFill("无唯一有效入向连接");
            return null;
        }
        var hole = links[0].Hole;
        var link = (partner.Key, hole, levels.HasValue);
        if (fillLink != link || (now - lastHeartSample).TotalSeconds > 2)
            ResetFill("连接变化");
        fillLink = link;
        lastHeartSample = now;
        if (levels is { } live)
        {
            var amount = (hole == CreampieAim.Pussy ? live.Front : live.Rear).Amount;
            var rose = lastAmount is { } before && amount > before;
            lastAmount = amount;
            SlappyFillStatus = $"{Zh.Part(hole)}　储量 {amount:0.##}";
            return rose ? hole : null;
        }
        if (!IsFilled)
        {
            emptySamples = Math.Min(3, emptySamples + 1);
            SlappyFillStatus = $"全局未填充　连续采样 {emptySamples}/3";
            return null;
        }
        var ready = emptySamples >= 3;
        ResetFill("全局已填充，等待清空");
        return ready ? hole : null;
    }
}
