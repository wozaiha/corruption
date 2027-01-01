#if DEBUG
using System;
using System.Linq;
using System.Numerics;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace Corruption.Windows;

public sealed partial class MainWindow
{
    private enum DebugGroup { Overview, Scene, Slappy, Rewards, Character, Family, Bones, Visuals, Plugins }
    private static readonly string[] DebugGroups = ["运行概览", "场景检测", "Slappy", "收益结算", "角色管理", "怀孕家庭", "骨骼外观", "特效演出", "插件诊断"];
    private static readonly string[] FocusGroups = ["全部分类", "本次新增", "回归测试", .. DebugGroups];
    private DebugGroup debugGroup;
    private string? debugJump;
    private string debugSearch = "";

    private sealed record DebugPanel(DebugGroup Group, string Id, string Title, Action<MainWindow, SceneEngine> Draw);
    private static readonly DebugPanel[] DebugPanels =
    [
        new(DebugGroup.Overview, "debugOverview", "实时状态与异常", (w, e) => w.DrawOverview(e)),
        new(DebugGroup.Scene, "debugDetection", "动作检测与骨骼接触", (w, e) => w.DrawDetectionSpike()),
        new(DebugGroup.Scene, "debugTimeline", "场景时间线与同步", (w, e) => w.DrawTimeline(e)),
        new(DebugGroup.Scene, "debugSimulator", "搭档模拟器", (w, e) => w.DrawSimulator(e)),
        new(DebugGroup.Slappy, "debugSlappy", "DPS 连接、搭档与深度", (w, e) => w.DrawSlappyDps(e)),
        new(DebugGroup.Slappy, "debugIpc", "原始 IPC 与连接历史", (w, e) => w.DrawRawSlappy()),
        new(DebugGroup.Slappy, "debugFluid", "体液 · 体内储量、体表覆盖与成就", (w, e) => w.DrawFluidDebug(e)),
        new(DebugGroup.Slappy, "debugHeart", "高潮联动与预热", (w, e) => w.DrawHeartDebug(e)),
        new(DebugGroup.Slappy, "debugClean", "事后护理与清理回执", (w, e) => w.DrawCleanDiagnostics(e)),
        new(DebugGroup.Rewards, "debugXp", "经验结算明细与倍率", (w, e) => w.DrawXpDebug(e)),
        new(DebugGroup.Rewards, "debugAudience", "蓄力、多人场景、舞台与每日额度", (w, e) => w.DrawAudienceDebug(e)),
        new(DebugGroup.Character, "debugProgress", "角色进度与计时器", (w, e) => w.DrawDebugProgress(e)),
        new(DebugGroup.Character, "debugProfile", "修改已锁定的角色资料", (w, e) => w.DrawLockedProfile(e)),
        new(DebugGroup.Character, "debugItems", "物品管理", (w, e) => w.DrawInventory(e)),
        new(DebugGroup.Character, "debugEffects", "增益管理 · Buff", (w, e) => w.DrawEffects(e)),
        new(DebugGroup.Character, "debugGoals", "每日与每周目标", (w, e) => w.DrawGoalEditor(e)),
        new(DebugGroup.Character, "debugTitles", "称号管理", (w, e) => w.DrawTitleEditor(e)),
        new(DebugGroup.Character, "debugMoon", "月相模拟", (w, e) => w.DrawMoonTest(e)),
        new(DebugGroup.Character, "debugPrestige", "转生模拟", (w, e) => w.DrawPrestigeTest(e)),
        new(DebugGroup.Character, "debugOffline", "离线衰减模拟", (w, e) => w.DrawOfflineTest(e)),
        new(DebugGroup.Family, "debugPregnancy", "怀孕状态与恢复", (w, e) => w.DrawPregnancyDebug(e, PregnancyPanel.Status)),
        new(DebugGroup.Family, "debugCycle", "生理周期与易孕期", (w, e) => w.DrawPregnancyDebug(e, PregnancyPanel.Cycle)),
        new(DebugGroup.Family, "debugConception", "受孕判定与双胞胎", (w, e) => w.DrawPregnancyDebug(e, PregnancyPanel.Conception)),
        new(DebugGroup.Family, "debugTrimester", "孕期进度与胎动", (w, e) => w.DrawPregnancyDebug(e, PregnancyPanel.Progress)),
        new(DebugGroup.Family, "debugCare", "产检与照护", (w, e) => w.DrawPregnancyDebug(e, PregnancyPanel.Care)),
        new(DebugGroup.Family, "debugCraving", "渴求与满足度", (w, e) => w.DrawPregnancyDebug(e, PregnancyPanel.Craving)),
        new(DebugGroup.Family, "debugLabour", "互动分娩", (w, e) => w.DrawPregnancyDebug(e, PregnancyPanel.Labour)),
        new(DebugGroup.Family, "debugMilk", "产后泌乳与胀痛", (w, e) => w.DrawPregnancyDebug(e, PregnancyPanel.Milk)),
        new(DebugGroup.Family, "debugFamily", "家庭记录编辑", (w, e) => w.DrawFamilyEditor(e)),
        new(DebugGroup.Bones, "debugBelly", "骨骼孕腹、衣物与 SLP 补偿", (w, e) => w.DrawBellyDebug()),
        new(DebugGroup.Bones, "debugPeerBelly", "目标孕腹与本地预览", (w, e) => w.DrawPeerPreview()),
        new(DebugGroup.Visuals, "debugMilkFx", "Slappy 用力、排乳与挤压动作", (w, e) => w.DrawMilkFx(e)),
        new(DebugGroup.Visuals, "debugMoodlesVfx", "Moodles 特效预览", (w, e) => w.DrawMoodlePreview(e)),
        new(DebugGroup.Visuals, "debugVfxCandidates", "候选特效测试 · AVFX", (w, e) => w.DrawVfxCandidates(e)),
        new(DebugGroup.Visuals, "debugLabourAudio", "分娩音效测试", (w, e) => w.DrawLabourAudio()),
        new(DebugGroup.Visuals, "debugIcons", "状态图标", (w, e) => w.DrawStatusIconBrowser(e)),
        new(DebugGroup.Plugins, "debugPlugins", "插件连接与耗时", (w, e) => w.DrawPluginChecks()),
        new(DebugGroup.Plugins, "debugTags", "SimpleHeels 标签 · 自己与目标", (w, e) => w.DrawDebugTags()),
        new(DebugGroup.Plugins, "debugApi", "插件 API 自检", (w, e) => w.DrawApiSelfTest()),
    ];

    private void JumpDebug(string id)
    {
        debugSearch = "";
        debugJump = id;
    }

    private void DrawDebug(SceneEngine engine)
    {
        DrawSandbox(engine);
        DrawDebugFocus();
        if (debugJump != null) debugGroup = DebugPanels.First(p => p.Id == debugJump).Group;
        var wide = ImGui.GetContentRegionAvail().X >= 610 * Scale;
        if (!wide)
        {
            var group = (int)debugGroup;
            ImGui.SetNextItemWidth(120 * Scale);
            if (ImGui.Combo("##debugGroup", ref group, DebugGroups, DebugGroups.Length))
            {
                debugGroup = (DebugGroup)group;
                debugSearch = "";
            }
            ImGui.SameLine();
        }
        ImGui.SetNextItemWidth(-54 * Scale);
        ImGui.InputTextWithHint("##debugSearch", "搜索全部调试功能…", ref debugSearch, 64);
        ImGui.SameLine();
        if (ImGui.SmallButton("清空")) debugSearch = "";
        if (wide)
        {
            ImGui.BeginChild("##debugNavigation", new Vector2(114 * Scale, 0));
            for (var i = 0; i < DebugGroups.Length; i++)
            {
                if (ImGui.Selectable(DebugGroups[i], debugGroup == (DebugGroup)i && debugSearch.Length == 0))
                {
                    debugGroup = (DebugGroup)i;
                    debugSearch = "";
                }
                ImGuiHelpers.ScaledDummy(6);
            }
            ImGui.EndChild();
            ImGui.SameLine();
        }
        var query = debugSearch.Trim();
        ImGui.BeginChild(query.Length == 0 ? $"##debugSections{debugGroup}" : "##debugResults", Vector2.Zero);
        if (query.Length > 0)
        {
            var any = false;
            foreach (var p in DebugPanels)
            {
                var label = $"{DebugGroups[(int)p.Group]}　·　{p.Title}";
                if (!label.Contains(query, StringComparison.OrdinalIgnoreCase)
                    && !FocusChecks.Any(c => c.Panel == p.Id && c.Name.Contains(query, StringComparison.OrdinalIgnoreCase))) continue;
                any = true;
                if (ImGui.Selectable(label)) JumpDebug(p.Id);
            }
            if (!any) Theme.MutedText("没有匹配的分类或分栏。");
        }
        else
        {
            bool? expand = null;
            if (debugGroup != DebugGroup.Overview)
            {
                if (ImGui.SmallButton("展开本组")) expand = true;
                ImGui.SameLine();
                if (ImGui.SmallButton("收起本组")) expand = false;
            }
            if (debugGroup == DebugGroup.Slappy)
            {
                ImGui.SameLine();
                if (ImGui.SmallButton("复制完整 SLP 诊断"))
                {
                    var report = new DebugReadout();
                    CollectSlappyDps(report, engine);
                    CollectRawSlappy(report);
                    CollectFluidDebug(report, engine);
                    CollectHeartDebug(report, engine);
                    CollectCleanDiagnostics(report, engine);
                    ImGui.SetClipboardText(report.Text);
                }
                if (ImGui.IsItemHovered()) ImGui.SetTooltip("重新读取全部 Slappy 分栏，包含角色名。复制暂停时的读数请使用分栏内的复制诊断。");
            }
            foreach (var p in DebugPanels)
            {
                if (p.Group != debugGroup) continue;
                var jump = p.Id == debugJump;
                if (debugGroup != DebugGroup.Overview && (jump || expand.HasValue)) ImGui.SetNextItemOpen(jump || expand == true, ImGuiCond.Always);
                var active = p.Id == "debugSimulator" && scene.DebugPartnerActive || p.Id == "debugBelly" && scene.Belly.Preview.HasValue;
                var open = debugGroup == DebugGroup.Overview || ImGui.CollapsingHeader($"{p.Title}{(active ? " · 运行中" : "")}###{p.Id}");
                if (jump)
                {
                    if (debugGroup == DebugGroup.Overview) ImGui.SetScrollY(0);
                    else ImGui.SetScrollHereY(0);
                    debugJump = null;
                }
                if (!open) continue;
                ImGui.PushID(p.Id);
                if (debugGroup == DebugGroup.Slappy || p.Id == "debugDetection") scene.DebugSlappyRequested = true;
                p.Draw(this, engine);
                ImGui.PopID();
                ImGuiHelpers.ScaledDummy(4);
            }
        }
        ImGui.EndChild();
    }
}
#endif
