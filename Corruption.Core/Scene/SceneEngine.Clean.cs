namespace Corruption.Core;

public sealed partial class SceneEngine
{
    public sealed record CleanWindow(PeerRecord Partner, DateTime Until, CleanPart Suggested)
    {
        public bool Paid { get; internal set; }
    }

    public CleanWindow? Cleaning { get; private set; }

    // Apply the actual post-clean sample before comparing the next Heart.Fill reading.
    public void NoteCleanedFill(CleanPart part, float remaining)
    {
        if (fillLink is not { PerSpot: true } link || !float.IsFinite(remaining) || remaining < 0) return;
        if (part == CleanPart.Front && link.Hole == CreampieAim.Pussy ||
            part == CleanPart.Rear && link.Hole == CreampieAim.Ass)
            lastAmount = remaining;
    }

    public bool RecentForClean(PeerRecord who, DateTime now)
        => currentSource == FluidSource.Slappy && !save.Hidden && !save.Paused && !IsExcluded && save.Setup != null
            && lastTickWith.TryGetValue(who.Key, out var last) && now - last <= AftercareRules.RecentPartner;

    private void OfferCleaning(PeerRecord who, DateTime now)
    {
        var hole = host.InsideOnto(who, save.OwnAnatomy, BodyOf(who)?.Anatomy ?? Anatomy.NotSet);
        var part = (hole ?? host.AimOnto(who, save.OwnAnatomy)?.FirstOrDefault()) switch
        {
            CreampieAim.Pussy => CleanPart.Front, CreampieAim.Ass => CleanPart.Rear,
            "mo" => CleanPart.Face, "ch" => CleanPart.Chest, "bk" => CleanPart.Back,
            "bt" => CleanPart.Butt, "al" or "ar" or "hl" or "hr" => CleanPart.Arms,
            "ll" or "lr" or "bl" or "br" or "fl" or "fr" => CleanPart.Legs, _ => CleanPart.Belly
        };
        Cleaning = new(who, now + AftercareRules.OfferFor, part);
    }

    public bool CreditCleaning(CleanWindow window, bool inside, DateTime now)
    {
        if (!ReferenceEquals(Cleaning, window) || window.Paid || now >= window.Until
            || currentSource != FluidSource.Slappy || save.Paused || save.Hidden || IsExcluded) return false;
        window.Paid = true;
        GiveXp((inside ? AftercareRules.CreampieLickXp : AftercareRules.LickXp) * ModifierBook.For(save).LickXp);
        goals.Record(GoalKind.Licks);
        Bonds.AddSeconds(window.Partner.Key, AftercareRules.LickBondSeconds);
        host.SaveProgress();
        return true;
    }
}
