using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace Corruption.Windows;

/// Lick clean after a climax, and what Cummy says is layered now.
public sealed partial class MainWindow
{
    /// How long the last lick's answer stays on screen after the offer closes.
    private static readonly TimeSpan LickMessageFor = TimeSpan.FromSeconds(20);

    private long cleanHoverUntil;
    private static readonly CleanPart[] CleanParts = [CleanPart.Face, CleanPart.Chest, CleanPart.Belly, CleanPart.Back,
        CleanPart.Butt, CleanPart.Arms, CleanPart.Legs, CleanPart.Front, CleanPart.Rear];

    private void DrawSlappyCleaning(SceneEngine engine, PeerRecord? onlyFor, DateTime now)
    {
        if (scene.Sandbox || engine.IsPaused || engine.Save.Hidden || engine.IsExcluded) return;
        if (onlyFor == null && scene.PendingClean is { } ask && ask.Tag.Until > now)
        {
            bool inside = ask.Tag.Inside;
            Theme.MutedWrapped($"{ask.Peer.Name} 想为你舔净{CleanTag.Name(ask.Tag.Part)}。" +
                (inside ? "将减少最多 50 单位储量。" : "优先清理最新的 50 分，跨区液丝会整条移除。"));
            if (ImGui.Button("接受##clean")) scene.AnswerClean(ask.Tag, true);
            ImGui.SameLine();
            if (ImGui.Button("拒绝##clean")) scene.AnswerClean(ask.Tag, false);
            ImGui.SameLine();
            Theme.MutedText($"剩余 {Math.Ceiling((ask.Tag.Until-now).TotalSeconds)} 秒");
        }
        if (engine.Cleaning is not { } offer || offer.Until <= now ||
            onlyFor != null && offer.Partner.Key != onlyFor.Key) return;
        if (scene.CleanWaiting)
        {
            Theme.MutedText($"等待 {offer.Partner.Name} 确认护理…");
            return;
        }
        if (ImGui.Button($"为 {offer.Partner.Name} 舔净##slpClean")) scene.AskClean(offer, offer.Suggested);
        var at = new Vector2(ImGui.GetItemRectMin().X, ImGui.GetItemRectMax().Y);
        var tick = Environment.TickCount64;
        if (ImGui.IsItemHovered()) cleanHoverUntil = tick + 300;
        ImGui.SameLine();
        Theme.MutedText($"剩余 {Math.Ceiling((offer.Until-now).TotalSeconds)} 秒" + (offer.Paid ? " · 已结算" : ""));
        if (scene.CleanStatus is { } message) Theme.MutedWrapped(message);
        if (tick >= cleanHoverUntil || scene.CleanWaiting) return;
        ImGui.SetNextWindowPos(at, ImGuiCond.Always);
        ImGui.SetNextWindowBgAlpha(.89f);
        if (ImGui.Begin("##slpCleanParts", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoDecoration |
            ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoMove))
        {
            if (ImGui.IsWindowHovered()) cleanHoverUntil = tick + 300;
            Theme.MutedText("体表 · 每次 50 分，液丝整条移除");
            foreach (var part in CleanParts)
            {
                if (part == CleanPart.Front) Theme.MutedText("体内 · 每次最多 50");
                else if (part is not (CleanPart.Face or CleanPart.Butt)) ImGui.SameLine();
                if (ImGui.Button(CleanTag.Name(part))) scene.AskClean(offer, part);
            }
            if (ImGui.Button($"自动选择 · {CleanTag.Name(offer.Suggested)}")) scene.AskClean(offer, offer.Suggested);
            if (scene.CleanWaiting) cleanHoverUntil = 0;
        }
        ImGui.End();
    }

    /// The Lick clean button and its state. With <paramref name="onlyFor"/>, only when the offer is for that player,
    /// such as on their Nearby card.
    private void DrawLickClean(SceneEngine engine, PeerRecord? onlyFor)
    {
        var now = DateTime.UtcNow;
        if (scene.UseSlappy) { DrawSlappyCleaning(engine, onlyFor, now); return; }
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
