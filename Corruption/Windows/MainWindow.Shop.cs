using System;
using System.Linq;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;

namespace Corruption.Windows;

/// The shop: Sins, what's for sale, what's owned and what's working.
public sealed partial class MainWindow
{
    private string? shopMessage;

    private void DrawShop(SceneEngine engine)
    {
        var save = engine.Save;
        var now = DateTime.UtcNow;

        Theme.CardBox("wallet", () =>
        {
            Theme.Icon(FontAwesomeIcon.Gem, Theme.Pink);
            ImGui.SameLine();
            ImGui.SetWindowFontScale(1.25f);
            ImGui.TextColored(Theme.PinkSoft, $"{save.Wallet.Sins} 罪币");
            ImGui.SetWindowFontScale(1f);
            Theme.MutedText("通过每日签到、场景、升级、目标和成就获得。");
            Theme.MutedWrapped($"每日签到 · {DailyResetText(now)}");
            if (shopMessage is { } message) ImGui.TextColored(Theme.Warning, message);
        }, stripe: Theme.Pink);

        DrawActiveEffects(save, now);
        DrawInventory(engine, now);

        foreach (var (category, name) in ItemCatalog.Categories)
        {
            var items = ItemBook.Offered(save).Where(i => ItemCatalog.CategoryOf(i) == category).ToList();
            if (items.Count == 0) continue;
            if (!ImGui.CollapsingHeader($"{name}###shop{category}", ImGuiTreeNodeFlags.DefaultOpen)) continue;
            foreach (var item in items) DrawShopItem(engine, item);
        }
        if (!save.Pregnancy.Enabled) Theme.MutedWrapped("在设置中启用怀孕后可购买生育和孕期物品。");

        if (ImGui.CollapsingHeader("放纵与赦免###shopSinks", ImGuiTreeNodeFlags.DefaultOpen))
        {
            DrawIndulgences(engine);
            if (Absolution.Offered(save)) DrawAbsolution(engine, now);
        }

        DrawShopTitles(engine);
    }

    /// The next Indulgence rank: what it costs and what it adds, until the next prestige.
    private void DrawIndulgences(SceneEngine engine)
    {
        var save = engine.Save;
        Theme.CardBox("indulgences", () =>
        {
            Theme.Icon(FontAwesomeIcon.Fire, Theme.Pink);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("放纵");
            ImGui.SameLine();
            Theme.Pill(save.IndulgenceRank > 0 ? $"第 {save.IndulgenceRank} 阶" : "暂无", Theme.Muted);
            var price = Indulgences.PriceFor(save);
            var label = $"{price} 枚罪币";
            Theme.AlignRight(Theme.IconButtonWidth(FontAwesomeIcon.ShoppingCart, label));
            var afford = save.Wallet.Sins >= price;
            if (!afford) ImGui.BeginDisabled();
            if (Theme.PrimaryButton(FontAwesomeIcon.ShoppingCart, $"{label}##buyIndulgence"))
                shopMessage = engine.BuyIndulgence() ?? $"当前放纵等级：{save.IndulgenceRank}。";
            if (!afford) ImGui.EndDisabled();
            if (!afford && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip($"还差 {price - save.Wallet.Sins} 枚罪币。");
            var now = Indulgences.Factor(save.IndulgenceRank);
            var next = Indulgences.Factor(save.IndulgenceRank + 1);
            Theme.MutedWrapped(save.IndulgenceRank > 0
                ? $"当前场景经验 ×{now:0.00}，下一级 ×{next:0.00}。费用逐级增加，转生后重置。"
                : $"每级增加 2% 场景经验，首级倍率 ×{next:0.00}。费用逐级增加，转生后重置。");
        }, stripe: Theme.Pink);
    }

    private void DrawShopItem(SceneEngine engine, ItemDef item)
    {
        var save = engine.Save;
        Theme.CardBox($"item{item.Id}", () =>
        {
            Theme.Icon(ItemIcons.Of(item.Id), item.Role == ItemRole.Anyone ? Theme.Violet : Theme.Pink);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(item.Name);
            if (item.Id is ItemIds.StudsDraught or ItemIds.SecondWind or ItemIds.DoubleDose or ItemIds.RutTonic)
            {
                Theme.NewBadge();
                if (ImGui.IsItemHovered()) ImGui.SetTooltip("需要 Slappy 0.2.83+ 的 Dps.Live.Came 事件。");
            }
            ImGui.SameLine();
            Theme.Pill(ItemIcons.Lasts(item), Theme.Muted);
            var price = ItemBook.PriceFor(save, item);
            var label = $"{price} 枚罪币";
            Theme.AlignRight(Theme.IconButtonWidth(FontAwesomeIcon.ShoppingCart, label));
            var afford = save.Wallet.Sins >= price;
            if (!afford) ImGui.BeginDisabled();
            if (Theme.PrimaryButton(FontAwesomeIcon.ShoppingCart, $"{label}##buy{item.Id}"))
                shopMessage = engine.BuyItem(item.Id) ?? $"已购买「{item.Name}」，物品已放入背包。";
            if (!afford) ImGui.EndDisabled();
            if (!afford && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip($"还差 {price - save.Wallet.Sins} 枚罪币。");
            if (item.Id == ItemIds.CheckUp)
            {
                Theme.NewBadge(inline: false);
                ImGui.SameLine();
            }
            Theme.MutedWrapped(item.EffectFor(scene.UseSlappy));
        });
    }

    /// Titles for sale: bought once and kept, worn from Profile.
    private void DrawShopTitles(SceneEngine engine)
    {
        var save = engine.Save;
        if (!ImGui.CollapsingHeader("称号###shopTitles", ImGuiTreeNodeFlags.DefaultOpen)) return;
        Theme.MutedWrapped("购买后永久拥有。请在个人资料页选择称号，只有佩戴中的称号提供加成。");
        foreach (var title in TitleCatalog.All.Where(t => t.Source == TitleSource.Shop).OrderBy(t => t.Price))
        {
            var color = new System.Numerics.Vector4(PlateComposer.TitleColor(title), 1f);
            Theme.CardBox($"title{title.Id}", () =>
            {
                Theme.Icon(FontAwesomeIcon.Crown, color);
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(color, title.Name);
                if (TitleBook.IsUnlocked(save, title.Id))
                {
                    var state = TitleBook.Equipped(save)?.Id == title.Id ? "佩戴中" : "已拥有";
                    Theme.AlignRight(Theme.PillWidth(state));
                    Theme.Pill(state, Theme.Good);
                }
                else
                {
                    var label = $"{title.Price} 枚罪币";
                    Theme.AlignRight(Theme.IconButtonWidth(FontAwesomeIcon.ShoppingCart, label));
                    var refusal = TitleBook.BuyRefusal(save, title);
                    if (refusal is not null) ImGui.BeginDisabled();
                    if (Theme.PrimaryButton(FontAwesomeIcon.ShoppingCart, $"{label}##buy{title.Id}"))
                        shopMessage = engine.BuyTitle(title.Id) ?? $"已购买称号「{title.Name}」，请在个人资料页佩戴。";
                    if (refusal is not null)
                    {
                        ImGui.EndDisabled();
                        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(refusal);
                    }
                }
                Theme.MutedText(title.IsCosmetic ? "仅装饰，拥有独立颜色" : title.EffectFor(!scene.UseCummy));
            }, stripe: color);
        }
    }

    /// Three more days with nothing fading, for a break away from scenes.
    private void DrawAbsolution(SceneEngine engine, DateTime now)
    {
        var save = engine.Save;
        Theme.CardBox("absolution", () =>
        {
            Theme.Icon(FontAwesomeIcon.Dove, Theme.Violet);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("赦免");
            ImGui.SameLine();
            Theme.Pill(Absolution.IsActive(save, now) ? $"剩余 {ProfileTimers.Describe(save.AbsolvedUntilUtc - now)}" : "+3 天", Theme.Muted);
            var label = $"{Absolution.Price} 枚罪币";
            Theme.AlignRight(Theme.IconButtonWidth(FontAwesomeIcon.ShoppingCart, label));
            var refusal = Absolution.Refusal(save, now);
            if (refusal is not null) ImGui.BeginDisabled();
            if (Theme.PrimaryButton(FontAwesomeIcon.ShoppingCart, $"{label}##buyAbsolution"))
                shopMessage = engine.BuyAbsolution(now) ?? $"赦免剩余 {ProfileTimers.Describe(save.AbsolvedUntilUtc - now)}。";
            if (refusal is not null)
            {
                ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(refusal);
            }
            Theme.MutedWrapped("赦免期间不会衰减，结束后重新计算衰减等待时间。可在休息前购买，每次增加 3 天，最多 14 天。");
        }, stripe: Theme.Violet);
    }

    private void DrawActiveEffects(CharacterSave save, DateTime now)
    {
        var active = save.Effects.Where(e => ItemBook.IsActive(save, e.Key, now)).ToList();
        if (active.Count == 0) return;
        Theme.CardBox("effects", () =>
        {
            Theme.Heading(FontAwesomeIcon.Magic, "生效中");
            foreach (var (id, effect) in active)
            {
                if (ItemCatalog.Find(id) is not { } item) continue;
                Theme.Icon(ItemIcons.Of(id), Theme.Pink);
                ImGui.SameLine();
                ImGui.TextUnformatted(item.Name);
            if (item.Id is ItemIds.StudsDraught or ItemIds.SecondWind or ItemIds.DoubleDose or ItemIds.RutTonic)
            {
                Theme.NewBadge();
                if (ImGui.IsItemHovered()) ImGui.SetTooltip("需要 Slappy 0.2.83+ 的 Dps.Live.Came 事件。");
            }
                ImGui.SameLine();
                Theme.MutedWrapped($"{ItemIcons.Remaining(effect, now)}：{item.EffectFor(scene.UseSlappy)}");
            }
        }, stripe: Theme.Violet);
    }

    private void DrawInventory(SceneEngine engine, DateTime now)
    {
        var owned = engine.Save.Inventory.Where(i => i.Value > 0).ToList();
        if (owned.Count == 0) return;
        Theme.CardBox("inventory", () =>
        {
            Theme.Heading(FontAwesomeIcon.Box, "你的物品");
            foreach (var (id, count) in owned)
            {
                if (ItemCatalog.Find(id) is not { } item) continue;
                Theme.Icon(ItemIcons.Of(id), Theme.Violet);
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(count > 1 ? $"{item.Name} ×{count}" : item.Name);
                Theme.AlignRight(Theme.IconButtonWidth(FontAwesomeIcon.HandSparkles, "使用"));
                if (Theme.PrimaryButton(FontAwesomeIcon.HandSparkles, $"使用##use{id}"))
                    shopMessage = engine.UseItem(id, now);
            }
        });
        ImGuiHelpers.ScaledDummy(2f);
    }
}
