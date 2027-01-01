namespace Corruption.Core;

// These values determine the persistent Moodles GUIDs. Never renumber or reuse one.
public enum MoodleKind
{
    Aroused = 0, Marked = 1, Watched = 2, Bonded = 3, Refractory = 4, Fading = 5,
    Fertile = 6, Pregnant = 7, Craving = 8, Unsatisfied = 9, Recovering = 10, Dripping = 11,
    Aphrodisiac = 12, NumbingBalm = 13, LustIncense = 14, Perfume = 15, FatigueSalve = 16,
    AfterglowWine = 17, HairTrigger = 18, CumMagnet = 19, StreakCharm = 20, FertilityCharm = 21,
    VirilityTonic = 22, Contraceptive = 23, Toy = 24, VanityMirror = 25, AfterglowCandle = 26,
    Absolution = 27, Fatigue = 28, Lactating = 29, InLabour = 30,
    Queasy = 31, Settled = 32, Aching = 33, Charging = 34, Charged = 35, OnStage = 36,
    StudsDraught = 37, SecondWind = 38, DoubleDose = 39, RutTonic = 40,
}

// Compare absolute deadlines, not ticking seconds. Reapplying a timed item extends the same status.
public readonly record struct MoodleState(int Level, DateTime? UntilUtc = null, string? Father = null,
    bool Slappy = false, SkinRegion Regions = SkinRegion.None)
{
    // Moodles V2 reads milliseconds, then truncates to whole seconds.
    public long DurationMs(DateTime now) => UntilUtc is { } end
        ? Math.Max(1L, (long)Math.Ceiling((end - now).TotalSeconds)) * 1000L
        : -1L;
}

/// What Corruption's Moodles statuses should be right now.
/// <param name="Visible">False when hidden or before setup: no statuses, since they'd show the plugin.</param>
/// <param name="InScene">A verified scene is running.</param>
/// <param name="WithBondedPartner">The scene's partner is the formed bond.</param>
/// <param name="Trimester">1 to 3 while pregnant, else 0.</param>
/// <param name="Dripping">The holes dripping, from Cummy version 6 ("pussy", "ass").</param>
/// <param name="Father">The father's character name while confirmed pregnant, else null.</param>
public readonly record struct MoodlesInput(bool Visible, double Arousal, int LayersWorn, bool InScene, int Watchers,
    bool WithBondedPartner, bool Refractory, bool Fading,
    bool Fertile = false, int Trimester = 0, bool Craving = false, bool Unsatisfied = false, bool Recovering = false,
    IReadOnlyCollection<string>? Dripping = null, string? Father = null, int Milk = 0, bool Labour = false,
    bool Queasy = false, bool Settled = false, bool Aching = false, double Edge = 0, bool OnStage = false,
    bool Slappy = false, SkinCoverage? Coverage = null);

public static class MoodlesPlan
{
    public const int ArousedSteps = 5;

    /// Dripping's levels: which holes drip.
    public const int DrippingPussy = 1;
    public const int DrippingAss = 2;

    public const int MilkLactating = 1;
    public const int MilkFull = 2;

    /// The pregnancy statuses for this state. A secret pregnancy shows only the cycle it started in, so Fertile can still
    /// show and nothing else does.
    public static MoodlesInput WithPregnancy(MoodlesInput input, PregnancyState p, DateTime now)
    {
        var fertile = PregnancyBook.ShowsCycle(p, now)
            && CycleClock.PhaseOf(CycleClock.DayAt(p.CycleStartUtc, now)).Phase is CyclePhase.Fertile or CyclePhase.Ovulation;
        var stage = PregnancyBook.ShownStage(p, now);
        var pregnant = PregnancyBook.IsConfirmed(p);
        return input with
        {
            Fertile = fertile,
            Trimester = pregnant ? (int)stage : 0,
            Craving = pregnant && p.Craving is not null && !p.CravingMet,
            Unsatisfied = pregnant && p.Unsatisfied,
            Recovering = stage == PregnancyStage.Recovering,
            Milk = !Lactation.IsLactating(p, now) ? 0 : Lactation.IsFull(p, now) ? MilkFull : MilkLactating,
            Queasy = Nurture.IsQueasy(p, now),
            Settled = Nurture.IsSettled(p, now),
            Aching = p.Aching,
            Labour = pregnant && Labour.IsOn(p),
            Father = pregnant && ApiSnapshots.Split(p.FatherKey).Name.Trim() is { Length: > 0 } name ? name : null,
        };
    }

    /// The Pregnant status's description: the father by name only, never the world.
    public static string PregnantDescription(string? father)
        => string.IsNullOrWhiteSpace(father) ? "正在孕育新生命。" : $"怀着 {father.Trim()} 的孩子。";

    /// Each status that applies, with its level: the Aroused step from 1 to 5, the Marked layer count, the dripping holes
    /// (pussy 1, ass 2, both 3), else 1.
    public static IReadOnlyDictionary<MoodleKind, int> Plan(in MoodlesInput input)
    {
        var plan = new Dictionary<MoodleKind, int>();
        if (!input.Visible) return plan;

        var step = ArousedStep(input.Arousal);
        if (step > 0) plan[MoodleKind.Aroused] = step;
        if (input.LayersWorn > 0) plan[MoodleKind.Marked] = input.LayersWorn;
        if (input.InScene && input.Watchers > 0) plan[MoodleKind.Watched] = 1;
        if (input.InScene && input.WithBondedPartner) plan[MoodleKind.Bonded] = 1;
        if (input.Refractory) plan[MoodleKind.Refractory] = 1;
        if (input.Fading) plan[MoodleKind.Fading] = 1;
        if (input.Fertile) plan[MoodleKind.Fertile] = 1;
        if (input.OnStage) plan[MoodleKind.OnStage] = 1;
        if (input.Edge > 0) plan[input.Edge >= 1 ? MoodleKind.Charged : MoodleKind.Charging] = 1;
        if (input.Milk > 0)
        {
            if (input.Aching) plan[MoodleKind.Aching] = 1;
            else plan[MoodleKind.Lactating] = input.Milk;
        }
        if (!input.Labour && input.Trimester == 1)
        {
            if (input.Queasy) plan[MoodleKind.Queasy] = 1;
            else if (input.Settled) plan[MoodleKind.Settled] = 1;
        }
        if (input.Labour) plan[MoodleKind.InLabour] = 1;
        else if (input.Trimester is >= 1 and <= 3) plan[MoodleKind.Pregnant] = input.Trimester;
        if (input.Craving) plan[MoodleKind.Craving] = 1;
        if (input.Unsatisfied) plan[MoodleKind.Unsatisfied] = 1;
        if (input.Recovering) plan[MoodleKind.Recovering] = 1;
        var dripping = (input.Dripping?.Contains(CreampieAim.Pussy) == true ? DrippingPussy : 0)
                       | (input.Dripping?.Contains(CreampieAim.Ass) == true ? DrippingAss : 0);
        if (dripping > 0) plan[MoodleKind.Dripping] = dripping;
        return plan;
    }

    public static Dictionary<MoodleKind, MoodleState> Build(in MoodlesInput input, CharacterSave save,
        DateTime now, bool includeEffects, double fatigue)
    {
        var result = new Dictionary<MoodleKind, MoodleState>();
        foreach (var (kind, level) in Plan(input))
            result[kind] = new(level, Father: kind == MoodleKind.Pregnant ? input.Father : null);
        if (!input.Visible) return result;

        if (input.Slappy && result.ContainsKey(MoodleKind.Marked))
            result[MoodleKind.Marked] = new(input.Coverage?.Tier ?? 0, Slappy: true,
                Regions: input.Coverage?.Regions ?? SkinRegion.None);

        // These are base statuses, independent of whether the player shares item details.
        if (ItemBook.PreventsConception(save, now)) result.Remove(MoodleKind.Fertile);
        if (save.Xp <= 0 && save.Level <= Progression.TierFloor(save.Level))
            result.Remove(MoodleKind.Fading);
        if (!includeEffects) return result;

        foreach (var (id, effect) in save.Effects)
        {
            if (!MoodleCatalog.Items.TryGetValue(id, out var kind) || !ItemBook.IsActive(save, id, now)
                || ItemCatalog.Find(id) is not { } item || !ItemBook.IsOffered(save, item)) continue;
            result[kind] = new(effect.UntilUtc.HasValue ? 1 : effect.UsesLeft, effect.UntilUtc,
                Slappy: kind == MoodleKind.CumMagnet && input.Slappy);
        }
        if (Absolution.IsActive(save, now)) result[MoodleKind.Absolution] = new(1, save.AbsolvedUntilUtc);
        if (input.InScene && fatigue < 1 && !ItemBook.NoFatigue(save, now))
        {
            // Compare the remaining multiplier directly so 1 - 0.8 does not fall below 20%.
            result[MoodleKind.Fatigue] = new(fatigue switch { > 0.8 => 1, > 0.6 => 2, > 0.3 => 3, _ => 4 });
        }
        return result;
    }

    /// ceil(arousal / 20), so 0 has none and 100 is step 5.
    public static int ArousedStep(double arousal)
        => (int)Math.Clamp(Math.Ceiling(PlateComposer.ArousalNumber(arousal) / 20.0), 0, ArousedSteps);
}
