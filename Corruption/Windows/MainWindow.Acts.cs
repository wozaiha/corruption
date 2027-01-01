using System;
using System.Linq;
using System.Numerics;
using Corruption.Mods;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;

namespace Corruption.Windows;

/// The Acts page: folders and the mods that count.
public sealed partial class MainWindow
{
    internal const string PlappySoloHint = "单人播放 Plappy 动画时，请在“动作”页手动勾选动画模组或开启文件夹自动计入，再勾选模组旁的“单人时计入”。仅播放动画不会自动建立单人 DPS 连接。";

    private string[]? untickTargets;
    private int pickedRows, unpickedRows;

    private void DrawActs()
    {
        if (scene.UseSlappy) Theme.CardBox("slappyDps", () =>
        {
            Theme.Icon(FontAwesomeIcon.Link, Theme.Pink);
            ImGui.SameLine();
            ImGui.TextColored(Theme.PinkSoft, "Slappy DPS 联动");

            var countDps = acts.File.CountSlappyDps;
            if (ImGui.Checkbox("将 Slappy DPS 互动计入进度", ref countDps))
            {
                acts.File.CountSlappyDps = countDps;
                acts.Save();
            }
            Theme.NextPill(countDps ? "已启用" : "未启用", countDps ? Theme.Good : Theme.Muted);

            Theme.MutedWrapped(PlappySoloHint);
            Theme.MutedWrapped("在 Slappy 的 DPS 菜单中选择对自己操作，即可按单人 DPS 计数，无需另加动作。");
            Theme.MutedWrapped("双人 DPS 需要搭档在范围内，无需对方安装 Corr。周期经验按本机 DPS 速度计算。");
            Theme.Pill("速度大于 0", Theme.Good);
            Theme.NextPill("单人 50%　双人 100%", Theme.Good);
            Theme.Pill("速度为 0", Theme.Warning);
            Theme.NextPill("单人不计时　双人 50%", Theme.Warning);
            Theme.MutedWrapped("单人 DPS 与普通单人动作共用每日额度。其他插件暂停动画不会改变 DPS 收益。符合条件的普通双人动作仍获全额经验，不重复计数。");
        }, stripe: Theme.Pink, border: true);

        if (!penumbra.IsAvailable)
        {
            ImGui.TextColored(Theme.Warning, "Penumbra 不可用。");
            return;
        }

        var foldersOpen = ImGui.CollapsingHeader("第一步：选择动作所在的文件夹", acts.File.Folders.Count == 0 ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None);
        TourService.Anchor(TourAnchors.ActFolders);
        if (foldersOpen)
        {
            Theme.NewBadge(inline: false);
            ImGui.SameLine();
            Theme.MutedWrapped("自动计入包含子文件夹和以后新增的模组。移动模组后请刷新。取消扫描会同时关闭该文件夹的自动计入。");
            ImGui.BeginChild("##folders", new Vector2(0, 170 * Scale), true);
            foreach (var folder in acts.AllFolders)
            {
                ImGui.PushID(folder);
                var auto = acts.File.AutoFolders.Contains(folder, StringComparer.OrdinalIgnoreCase);
                if (ImGui.Checkbox("自动计入##auto", ref auto)) acts.SetAutoFolder(folder, auto);
                ImGui.SameLine();
                var ticked = acts.File.Folders.Contains(folder, StringComparer.OrdinalIgnoreCase);
                if (ImGui.Checkbox(folder.Length == 0 ? "(未归类模组)" : folder, ref ticked)) acts.SetFolderTicked(folder, ticked);
                if (!auto && acts.File.IsInAutoFolder(folder))
                {
                    ImGui.SameLine();
                    Theme.MutedText("随上级自动计入");
                }
                ImGui.PopID();
            }
            if (acts.AllFolders.Count == 0) Theme.MutedText("未找到 Penumbra 文件夹。");
            ImGui.EndChild();
        }

        ImGui.BeginGroup();
        Theme.Heading(FontAwesomeIcon.Fire, "第二步：选择计入进度的模组");
        ImGui.EndGroup();
        TourService.Anchor(TourAnchors.ActMods);
        Theme.MutedWrapped("勾选框只控制手动选择。标有“自动计入”的模组无需勾选，已排除的动作仍不计入。");

        ImGui.SetNextItemWidth(220 * Scale);
        ImGui.InputTextWithHint("##filter", "筛选", ref filter, 64);
        ImGui.SameLine();
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.SyncAlt, "刷新")) acts.RequestRescan();

        if (rowsVersion != acts.Version || rowsFilter != filter)
        {
            rowsVersion = acts.Version;
            rowsFilter = filter;
            rows = acts.Mods
                .Where(m => filter.Length == 0 || m.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(m => acts.File.Find(m.Directory) is not null).ThenByDescending(acts.IsNew).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            newCount = acts.Mods.Count(acts.IsNew);
            var picked = acts.File.Mods.Select(x => x.ModDirectory).ToHashSet(StringComparer.OrdinalIgnoreCase);
            pickedRows = rows.Count(x => x.Countable > 0 && picked.Contains(x.Directory));
            unpickedRows = rows.Count(x => x.Countable > 0) - pickedRows;
            untickTargets = null;
        }

        if (!acts.IsListCurrent) untickTargets = null;
        Theme.SameLineOrWrap(90 * Scale);
        ImGui.BeginDisabled(!acts.IsListCurrent || unpickedRows == 0);
        if (ImGui.Button("全选当前列表")) acts.PickAll(rows);
        ImGui.EndDisabled();
        Theme.SameLineOrWrap(90 * Scale);
        ImGui.BeginDisabled(!acts.IsListCurrent || pickedRows == 0);
        if (ImGui.Button("取消全选"))
            untickTargets = rows.Where(x => x.Countable > 0 && acts.File.FindTicked(x.Directory) != null).Select(x => x.Directory).ToArray();
        ImGui.EndDisabled();
        if (untickTargets is { Length: > 0 } targets)
        {
            Theme.MutedWrapped($"将取消勾选当前列表中的 {targets.Length} 个模组，同时移除其单人计入设置。文件夹自动计入仍然有效。");
            if (ImGui.Button("确认取消勾选")) { acts.UnpickAll(targets); untickTargets = null; }
            ImGui.SameLine();
            if (ImGui.Button("返回")) untickTargets = null;
        }
        if (acts.IsScanning)
        {
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            Theme.MutedWrapped("正在读取模组…");
        }
        if (newCount > 0)
        {
            ImGui.SameLine();
            Theme.Pill($"{newCount} 个新模组尚未选择", Theme.Warning);
            ImGui.SameLine();
            if (ImGui.Button("全部标为已读")) acts.MarkAllSeen();
        }

        ImGui.BeginChild("##mods", Vector2.Zero);
        for (var index = 0; index < rows.Count; index++)
        {
            ImGui.PushID(rows[index].Directory);
            DrawMod(rows[index]);
            ImGui.PopID();
        }
        if (rows.Count == 0) Theme.MutedText(acts.File.Folders.Count == 0 ? "请先勾选上方文件夹以查看模组。" : "这里没有动画模组。");
        ImGui.EndChild();
    }

    private static string CountsOf(ModRow mod)
        => mod.Countable == 1 ? "1 个动画" : $"{mod.Countable} 个动画";

    /// The next item on a mod's row, or on the next line lined up under the mod's name when it wouldn't fit.
    private static void WrapAfterName(float width)
        => Theme.SameLineOrWrap(width, ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X);

    private void DrawMod(ModRow mod)
    {
        if (mod.Countable == 0)
        {
            ImGui.BeginDisabled();
            var off = false;
            ImGui.Checkbox($"{mod.Name}##mod", ref off);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("此模组没有循环动作，无法计入。");
            return;
        }

        var pick = acts.File.Find(mod.Directory);
        if (pick is null)
        {
            var picked = false;
            if (ImGui.Checkbox($"{mod.Name}##mod", ref picked)) acts.Pick(mod);
            WrapAfterName(Theme.PillWidth(CountsOf(mod)));
            Theme.Pill(CountsOf(mod), Theme.Violet);
            if (acts.IsNew(mod))
            {
                WrapAfterName(Theme.PillWidth("新"));
                Theme.Pill("新", Theme.Warning);
            }
            return;
        }

        var on = acts.File.FindTicked(mod.Directory) is not null;
        if (ImGui.Checkbox($"{mod.Name}##mod", ref on))
        {
            if (on) acts.Pick(mod);
            else acts.Unpick(pick);
        }
        if (acts.File.IsAuto(mod.Directory))
        {
            WrapAfterName(Theme.PillWidth("自动计入"));
            Theme.Pill("自动计入", Theme.Good);
        }
        WrapAfterName(Theme.PillWidth(CountsOf(mod)));
        Theme.Pill(CountsOf(mod), Theme.Pink);
        if (mod.NotLooping > 0)
        {
            WrapAfterName(Theme.PillWidth($"{mod.NotLooping} 个无法计入"));
            Theme.Pill($"{mod.NotLooping} 个无法计入", Theme.Faint);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("这些动作不循环，无法计入。");
        }
        WrapAfterName(Theme.CheckboxWidth("单人时计入"));
        var solo = pick.Solo;
        if (ImGui.Checkbox("单人时计入##solo", ref solo)) acts.SetSolo(mod.Directory, solo);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("无人陪伴时也能获得一半经验，每日最多 45 分钟。有伴侣时正常计算。开启后会保留手动勾选。");
        DrawExclusionToggle(mod);
    }
}
