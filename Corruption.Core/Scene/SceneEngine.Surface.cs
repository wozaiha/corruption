namespace Corruption.Core;

public sealed partial class SceneEngine
{
    private readonly Dictionary<string, DateTime> surfaceXp = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<DateTime> recentCoats = new();
    private sealed class Coat(DateTime at, int need)
    {
        public readonly DateTime At = at;
        public readonly int Need = need;
        public int Points;
        public bool Credited;
    }

    private readonly Dictionary<string, Coat> coats = new(StringComparer.OrdinalIgnoreCase);
    private bool? previousClean;
    public string SurfaceStatus { get; private set; } = "等待附着";
    public int RecentCoats => recentCoats.Count;
    public double SurfaceCooldown(string key, DateTime now) => surfaceXp.TryGetValue(key, out var last)
        ? Math.Max(0, balance.PartnerClimaxLimitSeconds - (now - last).TotalSeconds) : 0;

    private void ResetSurface()
    {
        coats.Clear();
        previousClean = null;
        recentCoats.Clear();
        SurfaceStatus = "等待附着";
    }

    private void ObserveSurface(DateTime now, string partner, in SceneSample sample, List<PeerRecord> climaxed)
    {
        if (sample.Landings is not { } hits)
        {
            ResetSurface();
            return;
        }
        while (recentCoats.TryPeek(out var at) && now - at >= FullBodyWindow) recentCoats.Dequeue();
        foreach (var (key, coat) in coats)
        {
            if ((now - coat.At).TotalSeconds <= 5 && (key == partner || groupKeys.Contains(key))) continue;
            coats.Remove(key);
            if (!coat.Credited) SurfaceStatus = "附着不足，未结算";
        }
        // Corr and Slappy can report the same shot in different samples.
        foreach (var peer in climaxed) Begin(peer.Key);
        if (sample.Shots != null)
            foreach (var shot in sample.Shots)
                if (!shot.Inside) Begin(shot.Giver.Key);
        previousClean = SlappyInUse ? !IsMarked : null;
        foreach (var (key, points) in hits)
        {
            if (points <= 0 || !coats.TryGetValue(key, out var coat) || coat.Credited) continue;
            coat.Points += points;
            SurfaceStatus = $"{key} · 附着 {coat.Points}/{coat.Need} 分";
            if (coat.Points < coat.Need || save.Setup == null) continue;
            coat.Credited = true;
            CreditSurface(now, key);
        }

        void Begin(string key)
        {
            if ((key == partner || groupKeys.Contains(key)) && !coats.ContainsKey(key))
                coats.Add(key, new(now, previousClean == true ? 1 : 5));
        }
    }

    private void CreditSurface(DateTime now, string partner)
    {
        goals.Record(GoalKind.LayersReceived);
        Crave(now, CravingKind.Layer);
        recentCoats.Enqueue(now);
        if (recentCoats.Count >= FullBodyClimaxes)
        {
            goals.Record(GoalKind.FullBodyLayers);
            recentCoats.Clear();
        }
        dirty = true;
        if (SurfaceCooldown(partner, now) > 0)
        {
            SurfaceStatus = "覆盖已计数，经验冷却中";
            return;
        }
        surfaceXp[partner] = now;
        var magnet = ItemBook.TrySpendUse(save, ItemIds.CumMagnet);
        if (magnet) goals.Record(GoalKind.LayersReceived);
        GiveXp(balance.LayerXp * (magnet ? 2 : 1));
        SurfaceStatus = magnet ? "覆盖已结算 · 磁石额外奖励一次" : "覆盖已结算";
    }
}
