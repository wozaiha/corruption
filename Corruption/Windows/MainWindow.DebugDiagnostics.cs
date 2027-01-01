#if DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Linq;
using System.Text;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.SubKinds;

namespace Corruption.Windows;

public sealed partial class MainWindow
{
    private string tagSnapshot = "", pluginSnapshot = "", peerSnapshot = "";
    private DateTime nextTagRead, nextPluginRead, nextPeerRead;
    private nint tagTarget, peerTarget;
    private int peerProgress = 100;
    private BellyTuning peerTuning = BellyTuning.Default;

    private void DrawTimeline(SceneEngine engine)
    {
        if (ImGui.SmallButton("清空时间线"))
        {
            engine.DebugTimeline.Clear();
            debugReadings.Remove("timeline");
        }
        ImGui.SameLine();
        Theme.MutedText("最近 180 条 · 最新在前");
        DrawReadings("timeline", 10, r =>
        {
            foreach (var entry in engine.DebugTimeline.Reverse()) r.Add(entry, Theme.Text);
        });
    }

    private void DrawDebugTags() => DrawReadings("tags", 12, r =>
    {
        var pc = Plugin.TargetManager.Target as IPlayerCharacter;
        var now = DateTime.UtcNow;
        if (now >= nextTagRead || tagTarget != (pc?.Address ?? 0))
        {
            tagTarget = pc?.Address ?? 0;
            nextTagRead = now.AddSeconds(1);
            tagSnapshot = $"自己 · {now.ToLocalTime():HH:mm:ss}\n{heels.DebugTags(0)}" +
                (pc == null ? "未选中玩家" : $"目标 #{pc.ObjectIndex} · {pc.Name.TextValue}\n{heels.DebugTags(pc.ObjectIndex)}");
        }
        if (scene.Sandbox) r.Add("沙盒不发布自身标签", Theme.VioletSoft);
        r.Add(tagSnapshot);
    });

    private readonly List<(string Name, string Status, Vector4 Color)> debugPlugins = [];

    private void RefreshPluginChecks()
    {
        scene.DebugSlappyRequested = true;
        var now = DateTime.UtcNow;
        if (now >= nextPluginRead)
        {
            nextPluginRead = now.AddSeconds(2);
            var pi = Plugin.PluginInterface;
            var installed = pi.InstalledPlugins.ToArray();
            debugPlugins.Clear();
            var report = new StringBuilder();
            Check("Penumbra", () => penumbra.TryGetModDirectory() != null);
            Check("SimpleHeels", () => pi.GetIpcSubscriber<(int, int)>("SimpleHeels.ApiVersion").InvokeFunc().Item1 == 2);
            Check("Cummy", () => pi.GetIpcSubscriber<int>("Cummy.ApiVersion").InvokeFunc() > 0, cummy.Status);
            Check("Glamourer", () => bridges.Glamourer.IsAvailable);
            Check("Moodles", () => bridges.Moodles.IsAvailable);
            Check("Slappy", () => scene.SlappyAvailable, scene.DebugSlappyStatus, scene.SlappyMs);
            report.AppendLine("自动联动 · " + scene.IntegrationStatus);
            pluginSnapshot = report.ToString();
            void Check(string name, Func<bool> probe, string detail = "", double? cost = null)
            {
                var plugin = installed.FirstOrDefault(p => p.InternalName.Contains(name, StringComparison.OrdinalIgnoreCase)
                    || p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                var start = Stopwatch.GetTimestamp();
                bool ok;
                try { ok = probe(); }
                catch (Exception ex) { ok = false; detail = ex.Message; }
                var ms = cost ?? Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                debugPlugins.Add((name, ok ? "可用" : plugin == null ? "未加载" : "接口不可用", ok ? Theme.Good : plugin == null ? Theme.Muted : Theme.Danger));
                report.AppendLine($"{name} {plugin?.Version?.ToString() ?? "未知版本"} · {(ok ? "可用" : "不可用")} · {ms:0.000} ms  {detail}");
            }
        }
    }

    private void DrawPluginChecks() => DrawReadings("plugins", 9, r =>
    {
        RefreshPluginChecks();
        r.Add(pluginSnapshot);
    });

    private void DrawPeerPreview()
    {
        if (Plugin.TargetManager.Target is not IPlayerCharacter pc || pc.Address == Plugin.ObjectTable.LocalPlayer?.Address)
        {
            Theme.MutedText("请选中其他玩家。");
            return;
        }
        var now = DateTime.UtcNow;
        if (peerTarget != pc.Address || now >= nextPeerRead)
        {
            peerTarget = pc.Address;
            nextPeerRead = now.AddSeconds(1);
            var tag = heels.ReadBelly(pc.ObjectIndex);
            peerSnapshot = $"#{pc.ObjectIndex} {pc.Name.TextValue} · 标签 {heels.Read(pc.ObjectIndex)?.Paused switch { true => "暂停", false => "正常", null => "无" }} · 孕期 {heels.ReadBody(pc.ObjectIndex)?.Stage.ToString() ?? "未知"}\n" +
                (tag switch
                {
                    { Percent: { } size } g => $"G1 · 收到 {size}% · 折算进度 {g.Progress:P1} · 尺寸倍率 {g.Tuning.Size:P0}",
                    { } b => $"B1 · 同步进度 {b.Progress:P1} · 大小 {b.Tuning.Size:P0} · 上下 {b.Tuning.Pitch}° · 左右 {b.Tuning.Yaw}°",
                    null => "未收到孕腹参数",
                });
        }
        Theme.MutedWrapped(peerSnapshot);
        Theme.MutedWrapped(scene.Belly.Peers.Describe(pc));
        Theme.MutedWrapped("仅本地显示，限 50 星码内。切换目标或关闭窗口结束预览，恢复同步参数。");
        if (!settings.ShowPeerBellies) { Theme.MutedText("请先在设置开启显示其他玩家的孕腹。"); return; }
        ImGui.PushID("peerPreview");
        ImGui.SliderInt("孕期进度", ref peerProgress, 1, 100, "%d%%", ImGuiSliderFlags.AlwaysClamp);
        DrawBellySliders(ref peerTuning, out _);
        var active = scene.PreviewPeer?.Id == pc.EntityId;
        if (ImGui.SmallButton(active ? "停止目标预览" : "开始目标预览")) active = !active;
        scene.PreviewPeer = active ? (pc.EntityId, pc.Address, new BellyTag(peerProgress / 100f, peerTuning.Clamped())) : null;
        ImGui.PopID();
    }
}
#endif
