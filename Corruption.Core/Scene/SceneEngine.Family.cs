namespace Corruption.Core;

public sealed partial class SceneEngine
{
    private readonly Dictionary<string, KinTag> kins = new(StringComparer.OrdinalIgnoreCase);
    private KinTag? lastKin;
    private bool refreshKin;

    private bool fullTold;
    public event Action<double>? Milked;

    public bool IsLactating(DateTime now) => Lactation.IsLactating(save.Pregnancy, now);

    public double MilkLevel(DateTime now) => Lactation.Level(save.Pregnancy, now);

    /// Once a second: the day turning over, being told about a full chest once, and milk not filling while paused.
    private void UpdateLactation(DateTime now, double elapsed)
    {
        var p = save.Pregnancy;
        if (!Lactation.IsLactating(p, now))
        {
            fullTold = false;
            return;
        }
        if (save.Paused && elapsed > 0)
        {
            Lactation.Hold(p, now, elapsed);
            dirty = true;
        }
        if (Lactation.Rollover(p, now))
        {
            host.Notify("乳汁满盈且当日未排乳。排乳前会持续胀痛。");
            host.SaveProgress();
        }
        var full = Lactation.IsFull(p, now);
        if (full && !fullTold) host.Notify("乳汁已满。可使用排乳按钮或 /corr milk，场景中高潮也会自动排乳。");
        fullTold = full;
    }

    /// The button and `/corr milk`. Null when it happened, otherwise why not.
    public string? MilkByHand(DateTime now)
    {
        if (IsExcluded) return SceneCheck.Describe(SceneFailure.Lalafell) + ".";
        if (!Lactation.IsLactating(save.Pregnancy, now)) return "目前不在泌乳期。";
        if (save.Paused) return "已暂停。";
        if (save.Hidden) return "已隐藏。";
        var level = Lactation.Level(save.Pregnancy, now);
        if (level < Lactation.MilkFrom) return $"乳汁不足，当前 {Math.Floor(level):0}%。";
        // Anywhere, any time: with a partner in a scene it's theirs, otherwise nobody's.
        TakeMilk(now, verified && !solo ? Status.Partner : null);
        return null;
    }

    private void TakeMilk(DateTime now, PeerRecord? partner)
    {
        if (save.Paused || save.Hidden) return;
        var amount = Lactation.Milk(save.Pregnancy, now);
        if (amount <= 0) return;
        var sins = Lactation.SinsFor(amount);
        Sins.Earn(save.Wallet, sins);
        save.Pregnancy.LastMilkedBy = partner?.Key;
        fullTold = false;
        host.Notify(partner is null ? $"已排乳，+{sins} 罪币。" : $"{partner.Name} 帮你排乳，+{sins} 罪币。");
        Milked?.Invoke(amount);
        host.SaveProgress();
    }

    /// Settings: lactation after a birth. Off ends it at once.
    public void SetLactation(bool on)
    {
        var p = save.Pregnancy;
        if (p.LactationEnabled == on) return;
        p.LactationEnabled = on;
        if (!on) Lactation.Clear(p);
        host.SaveProgress();
    }

    public KinTag? KinOf(PeerRecord player) => kins.TryGetValue(player.Key, out var kin) ? kin : null;

    public KinTag? OwnKin()
    {
        var p = save.Pregnancy;
        if (!p.Enabled || save.Hidden || save.Setup is null || IsExcluded) return null;
        var expecting = PregnancyBook.IsConfirmed(p) ? PregnancyBook.ChildrenExpected(p) : 0;
        var born = p.ChildrenBorn;
        if (born == 0 && p.Fathered == 0 && expecting == 0) return null;
        return KinTag.Of(born, p.Fathered, 0, expecting);
    }

    private void PublishKin()
    {
        var tag = OwnKin();
        if (!refreshKin && tag == lastKin) return;
        if (!host.PublishKinTag(tag?.Format())) return;
        lastKin = tag;
        refreshKin = false;
    }
}
