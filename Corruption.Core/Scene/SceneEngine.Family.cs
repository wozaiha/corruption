namespace Corruption.Core;

public sealed partial class SceneEngine
{
    private readonly Dictionary<string, KinTag> kins = new(StringComparer.OrdinalIgnoreCase);
    private KinTag? lastKin;
    private bool refreshKin;

    private int sessionMilkings;
    private readonly SeenCounts milkCounts = new();
    private readonly Dictionary<string, DateTime> lastMilkCredit = new(StringComparer.OrdinalIgnoreCase);
    private MilkTag? lastMilk;
    private bool refreshMilk;

    /// How close someone has to stand to milk, or be milked.
    public const double MilkReachYalms = 5;

    /// How long between asks to milk someone.
    public const double MilkAskSeconds = 5;

    /// How long after asking a rise in their milkings still counts as this character's doing.
    private const double MilkAskCreditSeconds = 15;

    private int milkAsks;
    private string? milkAskTarget;
    private DateTime lastMilkAsk = DateTime.MinValue;
    private readonly Dictionary<string, double> reach = new(StringComparer.OrdinalIgnoreCase);
    private readonly SeenCounts milkAsksSeen = new();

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
        if (CanGropeOnMilk) host.SlappyGrope(null);
        return null;
    }

    private bool AllowsCare(MilkConsent consent, string key, string? fatherKey)
    {
        var father = !string.IsNullOrEmpty(fatherKey) && string.Equals(fatherKey, key, StringComparison.OrdinalIgnoreCase);
        return consent switch
        {
            MilkConsent.FatherOnly => father,
            MilkConsent.FatherAndBonds => father || Bonds.IsBondedWith(key),
            MilkConsent.Partners => father || Bonds.IsBondedWith(key)
                || (verified && !solo && string.Equals(Status.Partner?.Key, key, StringComparison.OrdinalIgnoreCase)),
            MilkConsent.Anyone => true,
            _ => false,
        };
    }

    /// Whether this nearby player has milk to take and stands close enough. Whether they let it happen is theirs to say.
    public bool CanMilk(PeerRecord player)
        => !save.Paused && !save.Hidden && !IsExcluded && save.Setup is not null
            && kins.TryGetValue(player.Key, out var kin) && kin.Milk >= KinTag.MilkReady
            && reach.GetValueOrDefault(player.Key, double.MaxValue) <= MilkReachYalms;

    /// Asks to milk a nearby player. Null when the ask went out, otherwise why not. Their own Corruption decides
    /// whether it happens.
    public string? MilkOther(DateTime now, PeerRecord player)
    {
        if (IsExcluded) return SceneCheck.Describe(SceneFailure.Lalafell) + ".";
        if (save.Setup is null) return "请先完成初始设置。";
        if (save.Paused) return "已暂停。";
        if (save.Hidden) return "已隐藏。";
        if (!kins.TryGetValue(player.Key, out var kin) || kin.Milk == KinTag.MilkNone) return $"{player.Name} 不在泌乳期。";
        if (kin.Milk < KinTag.MilkReady) return $"{player.Name} 的乳汁不足。";
        if (reach.GetValueOrDefault(player.Key, double.MaxValue) > MilkReachYalms) return $"{player.Name} 距离过远。";
        if ((now - lastMilkAsk).TotalSeconds < MilkAskSeconds) return "请等待 5 秒再请求。";
        milkAsks = milkAsks % MilkTag.MaxCount + 1;
        milkAskTarget = player.Key;
        lastMilkAsk = now;
        return null;
    }

    /// The ask stays up for half a minute, then goes.
    private void PublishMilk(DateTime now)
    {
        if (save.Paused || save.Hidden || IsExcluded || save.Setup is null || (now - lastMilkAsk).TotalSeconds >= MilkTag.Seconds)
            milkAskTarget = null;
        MilkTag? tag = milkAskTarget is null ? null : new MilkTag(BondHashes.Of(milkAskTarget), milkAsks);
        if ((refreshMilk || tag != lastMilk) && host.PublishMilkTag(tag?.Format()))
        {
            lastMilk = tag;
            refreshMilk = false;
        }
    }

    private void ReadMilk(DateTime now, VisiblePlayer player, string? mine)
    {
        var key = player.Player.Key;
        reach[key] = player.Distance;
        var p = save.Pregnancy;
        if (milkAsksSeen.Changed(key, player.Milk?.Count ?? 0) && player.Milk is { } ask && ask.Target == mine
            && save.Setup is not null && !save.Paused && !save.Hidden && !IsExcluded && player.Distance <= MilkReachYalms
            && IsLactating(now) && AllowsCare(p.MilkedBy, key, p.LactationFatherKey))
            TakeMilk(now, player.Player);

        if (player.Kin is not { } kin) return;
        var previous = milkCounts.Before(key);
        milkCounts.Changed(key, kin.Milkings);
        if (previous is not { } last || kin.Milkings <= last || save.Paused || save.Hidden || IsExcluded) return;
        var inScene = string.Equals(lastTickPartner, key, StringComparison.OrdinalIgnoreCase)
            && (now - lastTickUtc).TotalSeconds <= balance.PartnerClimaxRecencySeconds;
        var askedThem = string.Equals(milkAskTarget, key, StringComparison.OrdinalIgnoreCase)
            && (now - lastMilkAsk).TotalSeconds <= MilkAskCreditSeconds;
        if (!inScene && !askedThem) return;
        if (lastMilkCredit.TryGetValue(key, out var credited) && (now - credited).TotalSeconds < balance.PartnerClimaxLimitSeconds) return;
        lastMilkCredit[key] = now;
        save.Pregnancy.MilkingsGiven++;
        // KinTag has no actor attribution. Only animate a recent, published request for this nearby player.
        if (askedThem && lastMilk?.Count == milkAsks && player.Distance <= MilkReachYalms && CanGropeOnMilk)
            host.SlappyGrope(player.Player);
        dirty = true;
    }

    /// Settings: who else may milk this character.
    public void SetMilkedBy(MilkConsent who)
    {
        if (save.Pregnancy.MilkedBy == who) return;
        save.Pregnancy.MilkedBy = who;
        host.SaveProgress();
    }

    private void TakeMilk(DateTime now, PeerRecord? partner)
    {
        if (save.Paused || save.Hidden) return;
        var amount = Lactation.Milk(save.Pregnancy, now);
        if (amount <= 0) return;
        var sins = Lactation.SinsFor(amount);
        Sins.Earn(save.Wallet, sins);
        sessionMilkings++;
        save.Pregnancy.LastMilkedBy = partner?.Key;
        fullTold = false;
        host.Notify(partner is null ? $"已排乳，+{sins} 罪币。" : $"{partner.Name} 帮你排乳，+{sins} 罪币。");
        if (save.Pregnancy.ShowMilk && CanShowMilk) host.SlappyMilk();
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

    public bool CanGropeOnMilk => (SlappyOnly || SlappyEffectsOnly) && save.Pregnancy.GropeOnMilk && !save.Hidden && !save.Paused && !IsExcluded;

    public void SetGropeOnMilk(bool on)
    {
        if (save.Pregnancy.GropeOnMilk == on) return;
        save.Pregnancy.GropeOnMilk = on;
        host.SaveProgress();
    }

    public bool CanShowMilk => CanPlaySlappy && !save.Hidden && !IsExcluded;

    /// Settings: whether a milking asks Slappy & Grabby to draw it.
    public void SetShowMilk(bool on)
    {
        if (save.Pregnancy.ShowMilk == on) return;
        save.Pregnancy.ShowMilk = on;
        host.SaveProgress();
    }

    public KinTag? KinOf(PeerRecord player) => kins.TryGetValue(player.Key, out var kin) ? kin : null;

    /// What this character's family tag says now, or null for nothing to say.
    public KinTag? OwnKin()
    {
        var now = lastTickOrNow;
        var p = save.Pregnancy;
        if (!p.Enabled || save.Hidden || save.Setup is null || IsExcluded) return null;
        var expecting = PregnancyBook.IsConfirmed(p) ? PregnancyBook.ChildrenExpected(p) : 0;
        var born = p.ChildrenBorn;
        if (born == 0 && p.Fathered == 0 && expecting == 0 && !Lactation.IsLactating(p, now)) return null;
        var milk = !Lactation.IsLactating(p, now) ? KinTag.MilkNone
            : Lactation.IsFull(p, now) ? KinTag.MilkFull
            : Lactation.Level(p, now) >= Lactation.MilkFrom ? KinTag.MilkReady : KinTag.MilkLow;
        return KinTag.Of(born, p.Fathered, sessionMilkings, expecting, milk);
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
