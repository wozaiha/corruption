#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Core;
using Dalamud.Bindings.ImGui;

namespace Corruption.Windows;

public sealed partial class MainWindow
{
    // Store formatted values only. Never retain actors, IPC handles or the live save in a frozen panel.
    private sealed class DebugReadout
    {
        public readonly List<(string Label, string Value, Vector4 Color, string? Target)> Rows = [];
        public string Text => string.Join("\n", Rows.Select(r => r.Label.Length == 0 ? r.Value : $"{r.Label}　{r.Value}"));
        public bool Frozen;
        public DateTime Sampled;

        public void Add(string value, Vector4? color = null)
        {
            if (!value.Contains('\n'))
            {
                Rows.Add(("", value, color ?? Theme.Muted, null));
                return;
            }
            foreach (var line in value.Split('\n')) Rows.Add(("", line.TrimEnd('\r'), color ?? Theme.Muted, null));
        }

        public void Link(string label, string value, Vector4 color, string panel)
            => Rows.Add((label, value, color, panel));
    }

    private readonly Dictionary<string, DebugReadout> debugReadings = [];

    private void DrawReadings(string id, int lines, Action<DebugReadout> collect)
    {
        if (!debugReadings.TryGetValue(id, out var data)) debugReadings[id] = data = new();
        ImGui.PushID(id);
        if (ImGui.SmallButton(data.Frozen ? "恢复刷新" : "暂停刷新")) data.Frozen = !data.Frozen;
        var now = DateTime.UtcNow;
        if (data.Sampled == default || !data.Frozen && (now - data.Sampled).TotalMilliseconds >= 150)
        {
            data.Rows.Clear();
            collect(data);
            data.Sampled = now;
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("复制诊断"))
            ImGui.SetClipboardText($"{data.Sampled.ToLocalTime():HH:mm:ss.fff}\n{data.Text}");
        ImGui.SameLine();
        ImGui.TextColored(data.Frozen ? Theme.Warning : Theme.Muted, $"{(data.Frozen ? "已暂停" : "采样")} {data.Sampled.ToLocalTime():HH:mm:ss}");
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("仅暂停本栏读数，游戏、结算和操作按钮仍然生效。");
        var height = ImGui.GetWindowHeight() / ImGui.GetTextLineHeightWithSpacing();
        var visible = lines == 0 || BeginLivePanel("##readings", Math.Min(lines, Math.Max(5, (int)height - 5)));
        if (visible)
        {
            for (var i = 0; i < data.Rows.Count; i++)
            {
                var row = data.Rows[i];
                if (row.Target != null)
                {
                    if (ImGui.Selectable(row.Label, false, ImGuiSelectableFlags.None, new Vector2(98 * Scale, 0))) JumpDebug(row.Target);
                    ImGui.SameLine(108 * Scale);
                }
                var width = ImGui.GetContentRegionAvail().X;
                ImGui.TextColored(row.Color, row.Value);
                if (ImGui.IsItemHovered() && ImGui.GetItemRectSize().X > width) ImGui.SetTooltip(row.Value);
            }
        }
        if (lines != 0) ImGui.EndChild();
        ImGui.PopID();
    }

    private void DrawOverview(SceneEngine engine)
    {
        scene.DebugSlappyRequested = true;
        Theme.MutedText("点击左侧名称定位分栏，悬停查看完整读数。");
        DrawReadings("overview", 0, r =>
        {
            var s = engine.Status;
            var now = DateTime.UtcNow;
            var verified = engine.IsVerified;
            var retry = engine.Retrying != SignalLoss.None;
            var state = s.State == SceneState.Paused ? "已暂停" : retry ? $"重试中 · {engine.Retrying}" : verified ? engine.CountingSlappyDps ? "Slappy DPS" : "普通动作"
                : SceneCheck.Describe(s.Failure);
            var elapsed = s.SceneStartedUtc is { } start ? $" · {SceneSummaries.Length((now - start).TotalSeconds)}" : "";
            r.Link("角色进度", $"Lv. {engine.Save.Level} · {(scene.Sandbox ? "沙盒" : "真实进度")}", scene.Sandbox ? Theme.VioletSoft : Theme.Text, "debugProgress");
            r.Link("联动模式", scene.IntegrationStatus, Theme.Text, "debugPlugins");
            r.Link("当前场景", state + elapsed, retry ? Theme.Warning : Theme.StateColor(s.State), "debugTimeline");
            r.Link("搭档", s.Partner?.Key ?? (engine.IsSolo ? "单人" : "无"), s.Partner == null ? Theme.Muted : Theme.Good, "debugDetection");
            r.Link("动作识别", scene.DebugDetectedAct ?? scene.DpsAnimation ?? detector.NotServed ?? "未识别", scene.DebugDetectedAct == null ? Theme.Muted : Theme.Good, "debugDetection");
            r.Link("DPS 连接", scene.DebugSlappyStatus, engine.CountingSlappyDps ? Theme.Good : scene.DebugSlappyLinks == null ? Theme.Muted : Theme.Warning, "debugSlappy");
            var depth = scene.DebugGoalDepth;
            r.Link("深度", depth.Length > 0 ? depth : scene.Contact.Contact is { } hit ? $"骨骼估算 {hit.Depth:P0}" : "未知",
                depth.Length > 0 ? Theme.Good : verified && !engine.IsSolo ? Theme.Warning : Theme.Muted, "debugSlappy");
            r.Link("收益", retry ? "重试中，收益暂停" : engine.VerificationSecondsLeft(now) is { } wait ? $"距首次结算 {wait:0.0} 秒" :
                verified ? engine.DebugRate : engine.Audience is { SecondsLeft: > 0 } ? "舞台旁观中" : "未结算场景经验", verified && !retry ? Theme.Good : Theme.Muted, "debugXp");
            r.Link("兴奋度", $"{engine.Save.Arousal:0.##} / 100 · 蓄力 {engine.EdgeFraction:P0}", Theme.Text, "debugAudience");
            r.Link("参与人数", $"{(verified ? engine.IsSolo ? 1 : engine.GroupSize : 0)} 人 · 旁观 {s.Watchers} 人", Theme.Text, "debugAudience");
            RefreshPluginChecks();
            foreach (var (name, status, color) in debugPlugins) r.Link(name, status, color, "debugPlugins");
        });
    }

    private void DrawXpDebug(SceneEngine engine) => DrawReadings("xp", 8, r =>
    {
        r.Add($"最近结算 · {engine.DebugRate}", Theme.Text);
        r.Add(engine.DebugXp);
    });

    private void DrawAudienceDebug(SceneEngine engine) => DrawReadings("audience", 7, r =>
    {
        var now = DateTime.UtcNow;
        r.Add($"蓄力 {engine.EdgeFraction:P1} · {(engine.EdgeLocked ? "锁定" : engine.EdgeDraining ? "消耗中" : "未锁定")} · 兴奋度 {engine.Save.Arousal:0.###}");
        r.Add($"参与 {(engine.IsVerified ? engine.IsSolo ? 1 : engine.GroupSize : 0)} 人 · 旁观 {engine.Status.Watchers} 人 · 共同高潮 {engine.Save.SharedMoments} 次");
        r.Add($"舞台 {(engine.OnStage ? "已登台" : "未登台")} · 观看 {engine.Audience?.Performer.Name ?? "无"}");
        var today = ResetClock.Day(now);
        var solo = engine.Save.SoloDayUtc == today ? engine.SoloSecondsLeft(now)
            : (SoloRules.DailyMinutes + ModifierBook.For(engine.Save).SoloBudgetMinutes) * 60;
        var audience = engine.Save.AudienceDayUtc == today ? AudienceBook.SecondsLeft(engine.Save, now, balance)
            : balance.AudienceDailyMinutes * 60;
        r.Add($"单人剩余 {SceneSummaries.Length(solo)} · 旁观剩余 {SceneSummaries.Length(audience)}");
        r.Add(DailyResetText(now));
    });
}
#endif
