using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;

namespace Corruption.Windows;

/// Everything this character has done, as tiles on the Profile page.
public sealed partial class MainWindow
{
    private bool storyOpen = true;

    private void DrawStory(SceneEngine engine)
    {
        var save = engine.Save;
        var now = DateTime.UtcNow;
        long Stat(GoalKind kind) => save.Goals.Stats.GetValueOrDefault(kind.ToString());

        Theme.CardBox("story", () =>
        {
            ImGui.SetNextItemOpen(storyOpen, ImGuiCond.Once);
            storyOpen = ImGui.CollapsingHeader("你的故事");
            if (!storyOpen) return;

            var current = engine.Status.SceneStartedUtc is { } started ? (now - started).TotalSeconds : 0;
            Section(FontAwesomeIcon.Fire, "场景", Theme.Pink,
                (Duration(Stat(GoalKind.SceneSeconds)), "场景总时长"),
                (Duration(Math.Max(save.LongestSceneSeconds, current)), "最长场景"),
                (Stat(GoalKind.ActiveDays).ToString(), "参与场景天数"),
                (save.SeenPartners.Count.ToString(), "遇到的伴侣"),
                (save.SeenActs.Count.ToString(), "尝试的动画"));

            if (save.PeakGroup > 0 || save.SharedMoments > 0)
                Section(FontAwesomeIcon.Users, "多人互动", Theme.VioletSoft,
                    (Duration(Stat(GoalKind.GroupSeconds)), "多人场景时长"),
                    (save.PeakGroup.ToString(), "最多参与人数"),
                    (save.SharedMoments.ToString(), "共同高潮次数"),
                    (save.PeakShared.ToString(), "共同高潮最多同伴数"));

            if (save.AudienceSeconds > 0)
                Section(FontAwesomeIcon.TheaterMasks, "舞台", Theme.VioletSoft,
                    (Duration(save.AudienceSeconds), "观看时长"),
                    (save.Performers.Count.ToString(), "观看过的表演者"));

            Section(FontAwesomeIcon.Heart, "高潮次数", Theme.PinkSoft,
                (Stat(GoalKind.Climaxes).ToString(), "高潮次数"),
                (Stat(GoalKind.PartnerClimaxes).ToString(), "伴侣高潮次数"),
                (Stat(GoalKind.ClimaxesTogether).ToString(), "同时高潮"),
                (Duration(Stat(GoalKind.EdgedSeconds)), "兴奋度维持在 100 的时长"),
                (save.ChargedClimaxes.ToString(), "蓄力高潮"),
                (save.FullChargeClimaxes.ToString(), "满蓄力高潮"),
                ($"{save.BestCharge * 100:0}%", "最高释放蓄力"));

            Section(FontAwesomeIcon.Tint, "射精次数", Theme.VioletSoft,
                (Stat(GoalKind.LayersReceived).ToString(), "承受次数"),
                (Stat(GoalKind.Climaxes).ToString(), "给予次数"),
                engine.SlappyOnly ? (engine.SlappyFluidStatus, "Slappy 体液状态") : (engine.LayersWorn.ToString(), "当前覆盖层数"));
            DrawLayeredNow();

            Section(FontAwesomeIcon.Eye, "旁观", Theme.Violet,
                (Duration(Stat(GoalKind.WatchedSeconds)), "被旁观时长"),
                (Duration(Stat(GoalKind.CrowdSeconds)), "至少 3 人旁观"));

            var p = save.Pregnancy;
            if (p.Enabled || p.Births > 0 || p.Fathered > 0 || p.KicksFelt > 0 || p.KicksTotal > 0 || p.Milkings > 0 || p.MilkingsGiven > 0)
            {
                Section(FontAwesomeIcon.Baby, "家庭", Theme.Pink,
                    (p.Conceptions.ToString(), "受孕次数"),
                    (p.Births.ToString(), "分娩次数"),
                    (p.ChildrenBorn.ToString(), "生育子女数"),
                    (p.Fathered.ToString(), "作为父亲的子女数"),
                    (p.Milkings.ToString(), "排乳次数"),
                    (p.MilkingsGiven.ToString(), "协助排乳次数"),
                    (p.KicksTotal.ToString(), "累计胎动"),
                    (p.KicksFelt.ToString(), "感受到他人胎动"),
                    (Stat(GoalKind.CravingsSatisfied).ToString(), "满足渴求次数"));
                DrawBirthLog(engine, p);
            }

            Section(FontAwesomeIcon.Gem, "罪币", Theme.PinkSoft,
                (save.Wallet.Sins.ToString(), "当前持有"),
                (save.Wallet.EarnedTotal.ToString(), "累计获得"),
                (save.Wallet.SpentTotal.ToString(), "累计消费"),
                (Stat(GoalKind.ItemsUsed).ToString(), "物品使用次数"),
                (save.Wallet.CheckInStreak.ToString(), "连续签到"));

            var earned = GoalCatalog.Achievements.Count(a => save.Goals.Achievements.Contains(a.Id));
            Section(FontAwesomeIcon.Trophy, "进度", Theme.Warning,
                (save.Level.ToString(), Progression.TierOf(save.Level).ToString()),
                (save.Prestige == 0 ? "0" : PrestigeRules.Label(save.Prestige, balance.StarsWithBonus), "星级"),
                ($"{earned}/{GoalCatalog.Achievements.Count}", "成就"),
                (save.StreakDays.ToString(), "连续天数"),
                (engine.Bonds.Level == 0 ? "-" : engine.Bonds.Level.ToString(), "羁绊等级"));
        });
    }

    /// Every birth, newest first, with the father and how long it took.
    private static void DrawBirthLog(SceneEngine engine, PregnancyState p)
    {
        if (p.BirthLog.Count == 0) return;
        for (var i = p.BirthLog.Count - 1; i >= 0; i--)
        {
            var birth = p.BirthLog[i];
            Theme.Icon(FontAwesomeIcon.Baby, Theme.Pink);
            ImGui.SameLine();
            var father = birth.FatherKey.Length > 0 ? birth.FatherKey.Split('@')[0] : "未知";
            ImGui.TextUnformatted($"{birth.BornUtc.ToLocalTime():yyyy-MM-dd}");
            ImGui.SameLine();
            Theme.MutedWrapped($"{(birth.ChildCount == 2 ? "双胞胎 · " : "")}父亲：{father}，孕期 {(birth.BornUtc - birth.ConceivedUtc).TotalDays:0} 天");
            if (birth.Pushes > 0 || birth.Missed > 0)
                Theme.MutedText($"用力 {birth.Pushes} 次 · 错过 {birth.Missed} 次宫缩 · {(birth.PushedOut ? "主动完成" : "自动完成")}");
            if (birth.Nurture > 0)
                Theme.MutedText($"照护 {birth.Nurture:0} · 分娩罪币 ×{Nurture.SinsFactor(birth.Outcome):0.##} {Nurture.Name(birth.Outcome)}");
            if (birth.Children.Count == 0 && ImGui.SmallButton($"为孩子起名##legacy{i}")) birth.Children.Add(new ChildRecord());
            DrawChildren(engine, birth.Children, $"birth{i}", born: true);
        }
        ImGuiHelpers.ScaledDummy(4f);
    }

    private static void DrawChildren(SceneEngine engine, IReadOnlyList<ChildRecord> children, string id, bool born)
    {
        for (var i = 0; i < children.Count; i++)
        {
            var child = children[i];
            var name = child.Name;
            ImGui.SetNextItemWidth(170 * Scale);
            var hint = children.Count > 1 ? $"孩子 {i + 1} 的名字" : "孩子的名字";
            if (ImGui.InputTextWithHint($"##{id}_{i}", hint, ref name, ChildRecord.MaxNameLength * 4 + 1)) child.Name = name;
            if (ImGui.IsItemDeactivatedAfterEdit()) engine.NameChild(child, name);
            if (child.Traits.Count == 0) continue;
            ImGui.SameLine();
            var known = born ? child.Traits.Count : child.Known;
            Theme.MutedWrapped(known == 0 ? "产检或出生后揭晓特征"
                : string.Join(" · ", child.Traits.Take(known)) + (known < child.Traits.Count ? " · ？" : ""));
        }
    }

    /// A heading and a row of tiles that wraps to the window.
    private static void Section(FontAwesomeIcon icon, string title, Vector4 color, params (string Value, string Label)[] tiles)
    {
        ImGuiHelpers.ScaledDummy(2f);
        Theme.Icon(icon, color);
        ImGui.SameLine();
        ImGui.TextColored(color, title);

        // Every tile in a section is as wide as its widest label or value needs, so a long label like "partners'
        // climaxes" fits and the row still lines up. Never wider than the window.
        var available = ImGui.GetContentRegionAvail().X;
        var width = MathF.Min(available, MathF.Max(104f * Scale, tiles.Max(t => TileContentWidth(t.Value, t.Label)) + 16f * Scale));
        var height = 46f * Scale;
        var gap = 6f * Scale;
        var startX = ImGui.GetCursorPosX();
        for (var i = 0; i < tiles.Length; i++)
        {
            if (i > 0)
            {
                var nextX = ImGui.GetItemRectMax().X - ImGui.GetWindowPos().X + gap;
                if (nextX + width <= startX + available) ImGui.SameLine(nextX);
            }
            Tile(tiles[i].Value, tiles[i].Label, color, new Vector2(width, height));
        }
    }

    /// The width a tile's text needs: its label, or its value at the value's larger size.
    private static float TileContentWidth(string value, string label)
    {
        ImGui.SetWindowFontScale(1.25f);
        var valueWidth = ImGui.CalcTextSize(value).X;
        ImGui.SetWindowFontScale(1f);
        return MathF.Max(valueWidth, ImGui.CalcTextSize(label).X);
    }

    private static void Tile(string value, string label, Vector4 color, Vector2 size)
    {
        var dl = ImGui.GetWindowDrawList();
        var at = ImGui.GetCursorScreenPos();
        dl.AddRectFilled(at, at + size, ImGui.GetColorU32(Theme.Alpha(color, 0.12f)), 8f * Scale);
        dl.AddRect(at, at + size, ImGui.GetColorU32(Theme.Alpha(color, 0.35f)), 8f * Scale);

        ImGui.SetWindowFontScale(1.25f);
        var valueSize = ImGui.CalcTextSize(value);
        dl.AddText(ImGui.GetFont(), ImGui.GetFontSize(), at + new Vector2((size.X - valueSize.X) / 2f, 5f * Scale), ImGui.GetColorU32(Theme.Text), value);
        ImGui.SetWindowFontScale(1f);
        var labelSize = ImGui.CalcTextSize(label);
        dl.AddText(at + new Vector2((size.X - labelSize.X) / 2f, size.Y - labelSize.Y - 5f * Scale), ImGui.GetColorU32(Theme.Muted), label);
        ImGui.Dummy(size);
    }

    /// Like 3h 12m, or 0m.
    private static string Duration(double seconds)
    {
        var span = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return span.TotalHours >= 1 ? $"{(int)span.TotalHours}小时{span.Minutes}分" : $"{span.Minutes}分";
    }
}
