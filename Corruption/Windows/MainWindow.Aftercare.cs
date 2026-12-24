using System;
using System.Collections.Generic;
using System.Linq;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace Corruption.Windows;

/// Lick clean after a climax, and what Cummy says is layered now.
public sealed partial class MainWindow
{
    /// How long the last lick's answer stays on screen after the offer closes.
    private static readonly TimeSpan LickMessageFor = TimeSpan.FromSeconds(20);

    /// The Lick clean button and its state. With <paramref name="onlyFor"/>, only when the offer is for that player,
    /// such as on their Nearby card.
    private void DrawLickClean(SceneEngine engine, PeerRecord? onlyFor)
    {
        var now = DateTime.UtcNow;
        var open = engine.LickOfferAt(now);
        var last = engine.LastLick;
        var shown = open ?? (last is { Message: not null } && now - (last.Until - AftercareRules.OfferFor) < AftercareRules.OfferFor + LickMessageFor ? last : null);
        if (shown is null) return;
        if (onlyFor is not null && !shown.Partner.Matches(onlyFor.Name, onlyFor.World)) return;

        if (open is { State: LickState.Offered })
        {
            if (ImGui.Button($"为 {open.Partner.Name} 舔净##lick{onlyFor?.Key}"))
                engine.TryLickClean(now);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(open.Hole is { } hole
                    ? $"你在对方的{Zh.Part(hole)}内射精，点击舔净。是否生效由 Cummy 的规则决定。"
                    : "舔净最可能的落点，是否生效由 Cummy 的规则决定。");
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            Theme.MutedText($"剩余 {(int)open.Left(now).TotalSeconds} 秒");
        }
        else if (open is { State: LickState.Waiting })
        {
            Theme.Icon(FontAwesomeIcon.Tint, Theme.PinkSoft);
            ImGui.SameLine();
            Theme.MutedText($"正在为 {open.Partner.Name} 舔净…");
        }
        if (shown.Message is { } message)
            ImGui.TextColored(shown.State == LickState.Paid ? Theme.Good : Theme.Warning, message);
    }

    /// Cummy version 5: each layered part with its stage out of its stage count, and the blocked parts. Version 6 adds
    /// each dripping hole with the time it has left.
    private void DrawLayeredNow()
    {
        if (!cummy.HasV5) return;
        var layered = cummy.Stages.Where(s => s.Value > 0).ToList();
        var dripping = DrippingLeft();
        if (layered.Count == 0 && cummy.Blocked.Count == 0 && dripping.Count == 0) return;
        ImGui.Spacing();
        Theme.MutedText("当前覆盖效果");
        var first = true;
        foreach (var (part, stage) in layered.OrderBy(s => CummyParts.All.ToList().IndexOf(s.Key)))
        {
            var label = $"{ClimaxPickerWindow.PartLabel(part, cummy)} {stage}/{cummy.PartSizes.GetValueOrDefault(part, stage)}";
            if (first) Theme.Pill(label, Theme.VioletSoft);
            else Theme.NextPill(label, Theme.VioletSoft);
            first = false;
        }
        if (layered.Count == 0) Theme.MutedText("目前没有覆盖效果。");
        foreach (var (hole, left) in dripping)
        {
            Theme.Icon(FontAwesomeIcon.Tint, Theme.PinkSoft);
            ImGui.SameLine();
            Theme.MutedText($"{(hole == CreampieAim.Pussy ? "阴道" : "肛门")}滴漏中，{(int)left.TotalMinutes}:{left.Seconds:00}");
        }
        if (cummy.Blocked.Count > 0)
            Theme.MutedWrapped($"已屏蔽：{string.Join(", ", cummy.Blocked.Select(p => ClimaxPickerWindow.PartLabel(p, cummy)))}");
    }

    /// Each dripping hole and the time it has left, counted down from Cummy's last answer. Empty below version 6.
    private List<(string Hole, TimeSpan Left)> DrippingLeft()
    {
        if (!cummy.HasV6) return [];
        var since = DateTime.UtcNow - cummy.CreampiesReadUtc;
        return [.. new[] { CreampieAim.Pussy, CreampieAim.Ass }
            .Where(cummy.Creampies.ContainsKey)
            .Select(h => (h, TimeSpan.FromSeconds(cummy.Creampies[h]) - since))
            .Where(d => d.Item2 > TimeSpan.Zero)];
    }
}
