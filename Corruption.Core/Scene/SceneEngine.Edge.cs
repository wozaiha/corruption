namespace Corruption.Core;

public sealed partial class SceneEngine
{
    private readonly EdgeCharge edge = new();

    /// The edge charge now, 0 to 1, and whether it's draining.
    public double EdgeFraction => edge.Fraction;
    public bool EdgeDraining => edge.IsDraining;

    public bool EdgeLocked { get; private set; }
    public bool CanLockEdge => save.Setup?.AutoClimax == false && !save.Paused && !save.Hidden
        && verified && !solo && edge.Fraction < 1 && !(finish.Continuous && finish.Phase == FinishPhase.Counting);

    public void ToggleEdgeLock()
    {
        if (EdgeLocked || CanLockEdge) EdgeLocked = !EdgeLocked;
    }

    private void ClearEdge()
    {
        EdgeLocked = false;
        edge.Clear();
    }

    /// For the Debug page.
    public void ForceEdge(double fraction) => edge.Force(fraction, balance);

    /// Once a second. Only climax by hand can hold, so only it builds; a pause or hiding empties it.
    private void UpdateEdge(DateTime now)
    {
        if (save.Setup?.AutoClimax != false || save.Paused || save.Hidden)
        {
            ClearEdge();
            return;
        }
        if (verified && save.Arousal >= balance.EdgeArousal && !Arousal.InRefractory(save, now)) edge.Build(1, balance);
        else edge.Idle(1, balance);
        if (edge.Fraction >= 1) EdgeLocked = false;
    }

    /// The climax takes the charge: its XP again times the charge, and Sins. Returns the XP to pay.
    private double ReleaseEdge(double climaxXp)
    {
        EdgeLocked = false;
        var charge = edge.Release();
        if (charge <= 0) return climaxXp;
        var added = climaxXp * charge;
        var sins = (int)Math.Round(balance.EdgeSins * charge, MidpointRounding.AwayFromZero);
        Sins.Earn(save.Wallet, sins);
        save.ChargedClimaxes++;
        if (charge >= 1) save.FullChargeClimaxes++;
        save.BestCharge = Math.Max(save.BestCharge, charge);
        var shown = added * (save.Setup?.XpMultiplier ?? 1);
        if (tally is not null)
        {
            tally.BestEdge = Math.Max(tally.BestEdge, charge);
            tally.EdgeXp += shown;
        }
        host.Notify(charge >= 1
            ? $"满蓄力，高潮经验翻倍！额外获得 {shown:0} 经验、{sins} 罪币。"
            : $"蓄力 {charge * 100:0}%，额外获得 {shown:0} 经验、{sins} 罪币。");
        return climaxXp + added;
    }
}
