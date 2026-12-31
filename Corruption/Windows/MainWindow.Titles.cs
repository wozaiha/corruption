using System;
using System.Linq;
using System.Numerics;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace Corruption.Windows;

/// The title picker on the Profile page: the equipped title and its bonus, and every title by source.
public sealed partial class MainWindow
{
    private string? titleMessage;

    private static readonly (TitleSource Source, string Heading)[] TitleGroups =
    [
        (TitleSource.Level, "等级"),
        (TitleSource.Prestige, "转生"),
        (TitleSource.Achievement, "成就"),
        (TitleSource.Hidden, "隐藏称号"),
        (TitleSource.Moon, "月相"),
        (TitleSource.Shop, "商店"),
    ];

    private void DrawTitleCard(SceneEngine engine)
    {
        var save = engine.Save;
        var now = DateTime.UtcNow;
        var equipped = TitleBook.Equipped(save);
        var locked = engine.TitleLock(now);

        Theme.CardBox("title", () =>
        {
            Theme.Heading(FontAwesomeIcon.Crown, "你的称号");
            if (equipped is null)
            {
                Theme.MutedText("未佩戴。请在下方选择，只有佩戴中的称号提供加成。");
            }
            else
            {
                ImGui.TextColored(new Vector4(PlateComposer.TitleColor(equipped), 1f), equipped.Name);
                ImGui.SameLine();
                Theme.MutedWrapped(equipped.IsCosmetic ? "仅装饰" : equipped.EffectFor(!settings.UseCummy));
            }
            if (locked is not null)
            {
                Theme.Icon(FontAwesomeIcon.Lock, Theme.Warning);
                ImGui.SameLine();
                ImGui.TextColored(Theme.Warning, locked);
            }
            if (titleMessage is not null) Theme.MutedWrapped(titleMessage);

            var unlocked = save.Titles.Unlocked.Count(id => TitleCatalog.Find(id) is not null);
            if (!ImGui.TreeNode($"选择称号（已解锁 {unlocked} / {TitleCatalog.All.Count}）###titles")) return;

            if (equipped is not null && TitleButton("摘下", "none", locked)) Equip(engine, null);
            foreach (var (source, heading) in TitleGroups)
            {
                ImGui.Spacing();
                Theme.MutedText(heading);
                foreach (var title in TitleCatalog.All.Where(t => t.Source == source))
                    DrawTitleRow(engine, title, equipped, locked);
            }
            ImGui.TreePop();
        }, stripe: equipped is null ? null : new Vector4(PlateComposer.TitleColor(equipped), 1f));
    }

    private void DrawTitleRow(SceneEngine engine, TitleDef title, TitleDef? equipped, string? locked)
    {
        var save = engine.Save;
        var owned = TitleBook.IsUnlocked(save, title.Id);
        ImGui.PushID(title.Id);

        // A hidden title stays a secret until its achievement is earned.
        if (title.Source == TitleSource.Hidden && !owned)
        {
            Theme.Icon(FontAwesomeIcon.Lock, Theme.Faint);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Faint, "???");
            ImGui.PopID();
            return;
        }

        Theme.Icon(owned ? FontAwesomeIcon.Crown : FontAwesomeIcon.Lock, owned ? new Vector4(PlateComposer.TitleColor(title), 1f) : Theme.Faint);
        ImGui.SameLine();
        if (owned) ImGui.TextColored(new Vector4(PlateComposer.TitleColor(title), 1f), title.Name);
        else ImGui.TextColored(Theme.Muted, title.Name);
        ImGui.SameLine();
        Theme.MutedWrapped(title.IsCosmetic ? "仅装饰" : title.EffectFor(!settings.UseCummy));

        if (equipped?.Id == title.Id)
        {
            Theme.AlignRight(Theme.PillWidth("佩戴中"));
            Theme.Pill("佩戴中", Theme.Good);
        }
        else if (owned)
        {
            if (TitleButton("佩戴", title.Id, locked)) Equip(engine, title.Id);
        }
        else
        {
            var how = TitleCatalog.HowTo(title, !settings.UseCummy);
            Theme.AlignRight(ImGui.CalcTextSize(how).X);
            ImGui.TextColored(Theme.Faint, how);
        }
        ImGui.PopID();
    }

    /// A right-aligned button, greyed out with the reason while titles are locked.
    private static bool TitleButton(string label, string id, string? locked)
    {
        Theme.AlignRight(ImGui.CalcTextSize(label).X + ImGui.GetStyle().FramePadding.X * 2);
        if (locked is not null) ImGui.BeginDisabled();
        var clicked = ImGui.SmallButton($"{label}##{id}");
        if (locked is not null)
        {
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(locked);
        }
        return clicked;
    }

    /// The title tag follows on the engine's next sample.
    private void Equip(SceneEngine engine, string? id) => titleMessage = engine.TryEquipTitle(id, DateTime.UtcNow);
}
