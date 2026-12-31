using System;
using System.Collections.Generic;
using System.Linq;
using Corruption.Core;
using Corruption.Mods;

namespace Corruption.Bridges;

/// Puts the tier's visual and, while pregnant, the trimester's on the character, and takes off only what it put on.
/// When either changes, everything Corruption applied comes off and goes on again in order, tier first, so the
/// trimester wins where they overlap. Framework thread.
public sealed class TierVisualService : IDisposable
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

    /// Glamourer events from Corruption's own applies arrive during and just after the call.
    private static readonly TimeSpan OwnApplyWindow = TimeSpan.FromSeconds(2);

    private readonly GlamourerIpc glamourer;
    private readonly PenumbraIpc penumbra;

    private TierVisual? appliedTier;
    private TierVisual? appliedPregnancy;
    private readonly List<(Guid Collection, string Mod)> appliedMods = [];
    private readonly HashSet<(Guid Collection, string Mod)> pendingBellyRemoval = [];
    private bool appliedDesign;
    private bool superseded;
    private DateTime ownApplyUntil = DateTime.MinValue;
    private DateTime nextTry = DateTime.MinValue;

    public TierVisualService(GlamourerIpc glamourer, PenumbraIpc penumbra)
    {
        this.glamourer = glamourer;
        this.penumbra = penumbra;
        glamourer.LocalPlayerChanged += OnGlamourerChanged;
    }

    public void Dispose()
    {
        glamourer.LocalPlayerChanged -= OnGlamourerChanged;
        RemoveApplied();
    }

    /// What's on the character from Corruption, for the Settings page.
    public bool PregnancyApplied => appliedPregnancy != null || pendingBellyRemoval.Count > 0;
    public TierVisual? Applied => appliedPregnancy ?? appliedTier;

    public string AppliedText => string.Join("、", new[] { appliedTier, appliedPregnancy }.OfType<TierVisual>().Select(VisualSet.Describe));

    /// Something else changed the character after Corruption's design, so it won't be reverted.
    public bool Superseded => superseded;

    /// The last thing that went wrong, for the Settings page.
    public string? Problem { get; private set; }

    private void OnGlamourerChanged()
    {
        if (appliedDesign && DateTime.UtcNow > ownApplyUntil) superseded = true;
    }

    /// Run once a second with what should be on now.
    public void Update(DateTime now, TierVisual? tier, TierVisual? pregnancy)
    {
        // Only the local renderer handles bone visuals. Remove any prior pregnancy mod first.
        if (pregnancy?.Kind == VisualKind.BoneBelly) pregnancy = null;
        if (tier?.Kind == VisualKind.BoneBelly) tier = null;
        var same = Same(tier, appliedTier) && Same(pregnancy, appliedPregnancy);
        if ((same && pendingBellyRemoval.Count == 0) || now < nextTry) return;

        RemoveApplied();
        if (pendingBellyRemoval.Count > 0)
        {
            Problem = "外观模组移除失败，已暂停切换，稍后重试。";
            nextTry = now + RetryInterval;
            return;
        }
        Problem = null;
        var ok = true;
        if (tier is not null) ok &= Apply(tier, now, ref appliedTier);
        if (pregnancy is not null) ok &= Apply(pregnancy, now, ref appliedPregnancy);
        if (!ok)
        {
            RemoveApplied();
            nextTry = now + RetryInterval;
        }
        else if (appliedMods.Count > 0) penumbra.TryRedrawPlayer();
    }

    private static bool Same(TierVisual? wanted, TierVisual? applied)
        => wanted is null ? applied is null : wanted.SameAs(applied);

    /// Takes off whatever Corruption applied: on logout, unload, or turning the feature off.
    public void RemoveApplied()
    {
        if (appliedDesign)
        {
            if (!superseded) glamourer.Revert();
            else Plugin.Log.Information("Tier visual: left the Glamourer design alone, since something else changed the character after it.");
        }
        var redraw = appliedMods.Count > 0 || pendingBellyRemoval.Count > 0;
        foreach (var item in appliedMods) pendingBellyRemoval.Add(item);
        pendingBellyRemoval.RemoveWhere(item => penumbra.TryRemoveTemporary(item.Collection, item.Mod));
        if (redraw) penumbra.TryRedrawPlayer();

        appliedMods.Clear();
        appliedDesign = false;
        superseded = false;
        appliedTier = null;
        appliedPregnancy = null;
    }

    private bool Apply(TierVisual visual, DateTime now, ref TierVisual? slot)
    {
        foreach (var part in VisualSet.Parts(visual))
            if (!ApplyPart(part, now)) return false;
        slot = visual;
        return true;
    }

    private bool ApplyPart(TierVisual visual, DateTime now)
    {
        if (visual.Kind == VisualKind.Glamourer)
        {
            if (!glamourer.IsAvailable)
            {
                Problem = "Glamourer 不可用。已保留选择，恢复后生效。";
                return false;
            }
            ownApplyUntil = now + OwnApplyWindow;
            if (!glamourer.Apply(visual.DesignId))
            {
                Problem = $"Glamourer 无法应用「{visual.Name}」，该设计可能已删除。";
                return false;
            }
            appliedDesign = true;
            return true;
        }

        if (!penumbra.IsAvailable || penumbra.TryGetPlayerCollection() is not { } collection)
        {
            Problem = "Penumbra 不可用。已保留选择，恢复后生效。";
            return false;
        }
        if (!penumbra.TrySetTemporary(collection, visual.ModDirectory, visual.Options))
        {
            Problem = $"Penumbra 无法应用「{visual.Name}」，该模组可能已移除。";
            return false;
        }
        appliedMods.Add((collection, visual.ModDirectory));
        return true;
    }
}
