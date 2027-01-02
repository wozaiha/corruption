using System;
using System.Linq;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace Corruption.Windows;

/// Roles, status tags and pings: the Profile card, the Nearby row and the Settings card.
public sealed partial class MainWindow
{
    private static readonly string[] RoleNames = ["未设置", "攻", "受", "双向"];
    private static readonly string[] PingConsentNames = ["无人", "羁绊伴侣", "附近的 Corr 玩家"];

    private string? statusTagNotice;

    /// What this character shows others about what they're looking for. Free to change, and nothing is earned from it.
    private void DrawInterestCard(SceneEngine engine)
    {
        var save = engine.Save;
        if (save.Setup is null) return;
        Theme.CardBox("interest", () =>
        {
            Theme.Heading(FontAwesomeIcon.Tags, "公开身份与偏好");
            Theme.NewBadge();
            var line = engine.OwnPlate.Interest;
            if (line.Length > 0) ImGui.TextColored(new System.Numerics.Vector4(PlateComposer.InterestColor, 1f), line);

            else Theme.MutedText("尚未设置公开信息。");

            ImGui.AlignTextToFramePadding();
            Theme.MutedText("身份");
            ImGui.SameLine(110 * Scale);
            var shown = InterestBook.BodiesOf(save);
            if (DrawBodyLabels(shown, "interestBody") is { } changed)
                engine.SetBodyLabel(changed, !shown.Contains(changed));
            Theme.MutedWrapped("身份可多选，仅用于公开展示，不影响身体判定。全部取消即可隐藏身份。");

            ImGui.AlignTextToFramePadding();
            Theme.MutedText("角色偏好");
            ImGui.SameLine(110 * Scale);
            var role = (int)save.Role;
            if (Theme.Choice("interestRole", RoleNames, ref role)) engine.SetRole((Role)role);

            ImGui.AlignTextToFramePadding();
            Theme.MutedText("状态标签");
            ImGui.SameLine(110 * Scale);
            ImGui.BeginGroup();
            var first = true;
            foreach (var tag in InterestCatalog.StatusTags)
            {
                var on = save.StatusTags.Contains(tag.Id);
                // The buttons wrap onto another line when the card is narrow.
                var width = ImGui.CalcTextSize(tag.Name).X + ImGui.GetStyle().FramePadding.X * 2;
                if (!first && ImGui.GetItemRectMax().X + 4f * Scale + width < ImGui.GetWindowPos().X + ImGui.GetWindowContentRegionMax().X)
                    ImGui.SameLine(0, 4f * Scale);
                first = false;
                using (ImRaii.PushColor(ImGuiCol.Button, on ? Theme.PinkDeep : Theme.Field).Push(ImGuiCol.ButtonHovered, on ? Theme.Pink : Theme.FieldHover))
                {
                    if (ImGui.Button($"{tag.Name}##status{tag.Id}")) statusTagNotice = engine.SetStatusTag(tag.Id, !on);
                }
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(tag.Hint);
            }
            ImGui.EndGroup();
            if (statusTagNotice is { } notice) ImGui.TextColored(Theme.Warning, notice);
            Theme.MutedWrapped($"最多选择 {InterestCatalog.MaxStatusTags} 个状态标签。仅对与你同步的 Corr 玩家可见，不影响收益。");
        });
    }

    private static BodyLabel? DrawBodyLabels(System.Collections.Generic.List<BodyLabel> shown, string id)
    {
        BodyLabel? changed = null;
        foreach (var label in InterestCatalog.BodyLabels)
        {
            if (label == BodyLabel.NotSet) continue;
            if (label != BodyLabel.Female) ImGui.SameLine();
            var on = shown.Contains(label);
            if (ImGui.Checkbox($"{InterestCatalog.BodyName(label)}##{id}{(int)label}", ref on)) changed = label;
            if (label == BodyLabel.FemalePlus && ImGui.IsItemHovered())
                ImGui.SetTooltip("扶她对应英文版 F+，表示拥有阴茎的女性身体。");
        }
        return changed;
    }

    /// A nearby player's labels, and the ping button for one who can be pinged.
    private void DrawNearbyInterest(SceneEngine engine, PeerRecord player)
    {
        var body = engine.BodyLabelOf(player);
        var interest = engine.InterestOf(player);
        var drew = false;
        void Next()
        {
            if (drew) ImGui.SameLine();
            drew = true;
        }
        if (body.Length > 0)
        {
            Next();
            Theme.Pill(body, Theme.Muted);
        }
        if (interest is { } tag)
        {
            if (tag.Role != Role.NotSet)
            {
                Next();
                Theme.Pill(InterestCatalog.RoleName(tag.Role), Theme.Violet);
            }
            foreach (var status in tag.KnownStatusTags)
            {
                Next();
                Theme.Pill(status.Name, Theme.PinkSoft);
                if (ImGui.IsItemHovered()) ImGui.SetTooltip(status.Hint);
            }
        }
        if (interest is null) return;

        Next();
        var popup = $"ping##{player.Key}";
        using (ImRaii.Disabled(!engine.CanPing(player)))
        {
            if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Bell, $"发出邀请##{player.Key}")) ImGui.OpenPopup(popup);
        }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip("向对方发送邀请，只有对方回应时才会通知你。");
        if (!ImGui.BeginPopup(popup)) return;
        foreach (var intent in InterestCatalog.Intents)
        {
            if (!ImGui.Selectable(intent.Name)) continue;
            if (engine.Ping(DateTime.UtcNow, player, intent.Id) is { } refusal) Notifier.Info(refusal);
        }
        ImGui.EndPopup();
    }

    /// Who may ping this character, the right-click entry, and the players whose pings are muted.
    private void DrawPingSettings(SceneEngine engine)
    {
        var save = engine.Save;
        Theme.CardBox("pings", () =>
        {
            Theme.Heading(FontAwesomeIcon.Bell, "互动邀请");
            Theme.NewBadge();
            var consent = (int)save.PingsFrom;
            ImGui.SetNextItemWidth(280 * Scale);
            if (ImGui.Combo("允许邀请我的玩家", ref consent, PingConsentNames, PingConsentNames.Length)) engine.SetPingsFrom((PingConsent)consent);
            Theme.MutedWrapped("附近同步玩家发出的邀请会弹窗显示。忽略邀请不会通知对方。");

            var menu = settings.PingContextMenu;
            if (ImGui.Checkbox("在右键菜单显示「发出邀请」", ref menu))
            {
                settings.PingContextMenu = menu;
                settings.Save();
            }

            if (save.MutedPings.Count == 0) return;
            ImGuiHelpers.ScaledDummy(2f);
            ImGui.TextColored(Theme.Pink, "已屏蔽");
            foreach (var key in save.MutedPings.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList())
            {
                if (ImGuiComponents.IconButton($"unmute{key}", FontAwesomeIcon.Times)) engine.Unmute(key);
                if (ImGui.IsItemHovered()) ImGui.SetTooltip("解除邀请屏蔽");
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(key);
            }
        });
    }

#if DEBUG
    private int simulatedPing;
    private int simulatedRole;

    /// What the simulated player shows and pings, as their interest and ping tags would.
    private void DrawSimulatedInterest(SceneEngine engine)
    {
        if (engine.SelfKey is not { } key) return;
        var pingable = scene.DebugInterest is not null;
        if (ImGui.Checkbox("已同步意向标签##simulated", ref pingable)) scene.DebugInterest = pingable ? InterestTag.Empty : null;
        if (scene.DebugInterest is { } interest)
        {
            ImGui.SameLine();
            ImGui.SetNextItemWidth(100 * Scale);
            if (ImGui.Combo("角色偏好##simulated", ref simulatedRole, RoleNames, RoleNames.Length))
                interest = interest with { Role = (Role)simulatedRole };
            ImGui.SameLine();
            if (ImGui.Button("求欢中 · 自由使用##simulated")) interest = interest with { StatusTags = ["dtf", "free"] };
            var shown = interest.Bodies.ToList();
            if (DrawBodyLabels(shown, "simulatedBody") is { } changed)
            {
                if (!shown.Remove(changed)) shown.Add(changed);
                shown.Sort();
                interest = interest with { Body = shown.FirstOrDefault(), MoreBodies = [.. shown.Skip(1)] };
            }
            scene.DebugInterest = interest;
        }
        var mine = BondHashes.Of(key);
        if (ImGui.Button("模拟邀请 · 对方做攻方")) scene.DebugPing = new PingTag(mine, ++simulatedPing, "top");
        ImGui.SameLine();
        if (ImGui.Button("模拟未知邀请")) scene.DebugPing = new PingTag(mine, ++simulatedPing, "somethingnew");
        ImGui.SameLine();
        if (ImGui.Button("模拟回应")) scene.DebugPing = new PingTag(mine, ++simulatedPing, InterestCatalog.Yes);
        ImGui.SameLine();
        if (ImGui.Button("清除邀请")) scene.DebugPing = null;
    }
#endif
}
