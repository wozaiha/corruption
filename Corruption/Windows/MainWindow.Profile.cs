using System;
using System.Collections.Generic;
using System.Numerics;
using Corruption.Core;
using Corruption.Game;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;

namespace Corruption.Windows;

/// The Profile page: the scene card, your profile and safeword name.
public sealed partial class MainWindow
{
    private void DrawProfile(SceneEngine engine)
    {
        DrawSceneCard(engine);
        DrawLastSceneCard(engine);
        DrawTitleCard(engine);
        DrawStatusCard(engine);
        DrawPregnancyCard(engine);
        DrawOtherRub(engine, scene);
        DrawProfileCard(engine);
        DrawInterestCard(engine);
        DrawPrestigeCard(engine);
        DrawStory(engine);
    }

    /// One glance: what's happening, and only what's worth saying about it.
    private void DrawSceneCard(SceneEngine engine)
    {
        var save = engine.Save;
        var status = engine.Status;
        var color = Theme.StateColor(status.State);

        Theme.CardBox("scene", () =>
        {
            var button = engine.IsPaused ? "继续" : "停止";
            var icon = engine.IsPaused ? FontAwesomeIcon.Play : FontAwesomeIcon.HandPaper;

            ImGui.AlignTextToFramePadding();
            Theme.Icon(status.State == SceneState.Earning ? FontAwesomeIcon.Fire : status.State == SceneState.Paused ? FontAwesomeIcon.HandPaper : FontAwesomeIcon.Heart, color);
            ImGui.SameLine();
            ImGui.TextColored(color, status.State switch
            {
                SceneState.Earning => status.Solo ? "单人场景中" : status.Partner is { } with ? $"正在与 {with.Name} 互动" : "场景中",
                SceneState.Paused => "已暂停",
                SceneState.Waiting => SceneCheck.Describe(status.Failure),
                _ => "当前没有场景",
            });

            Theme.AlignRight(Theme.IconButtonWidth(icon, button));
            if (engine.IsPaused)
            {
                if (Theme.PrimaryButton(icon, button)) engine.Resume();
            }
            else if (Theme.DangerButton(icon, button))
            {
                scene.Pause();
            }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(engine.IsPaused ? "继续吧。" : $"安全键：立即暂停经验与兴奋度增长。{SafewordName()}。");

            if (status.State == SceneState.Idle)
                Theme.MutedText("靠近同样在播放动作的玩家，并播放已勾选模组的动画。");
            if (!penumbra.IsAvailable)
                ImGui.TextColored(Theme.Warning, "Penumbra 不可用，无法检测动作。");

            if (status.Act is { } act)
            {
                Theme.Pill(scene.DpsLabel ?? act.DisplayName, Theme.Violet);
                if (status.SceneStartedUtc is { } started)
                {
                    var elapsed = DateTime.UtcNow - started;
                    Theme.NextPill($"{(int)elapsed.TotalMinutes}:{elapsed.Seconds:00}", Theme.Muted);
                }
                if (status.Fatigue < 1)
                {
                    Theme.NextPill($"疲劳度 {status.Fatigue:P0}", Theme.Warning);
                }
                if (Arousal.InRefractory(save, DateTime.UtcNow))
                {
                    Theme.NextPill("恢复中", Theme.PinkSoft);
                }
                if (act.Solo)
                {
                    var left = engine.SoloSecondsLeft(DateTime.UtcNow);
                    Theme.NextPill(left > 0 ? $"今日单人时长剩余 {SceneSummaries.Length(left)}" : "今日单人时长已用完",
                        left > 0 ? Theme.VioletSoft : Theme.Warning);
                    if (ImGui.IsItemHovered())
                        ImGui.SetTooltip($"此模组允许单人收益：经验减半，每日有时长限制。与伴侣互动时正常计算。\n{DailyResetText(DateTime.UtcNow)}");
                }
            }

            if (scene.DpsAnimation is { } animation) ImGui.TextWrapped(animation);
            DrawExcludeCurrent(engine);
            if (status.Act is null && status.Excluded is null && detector.NotServed is { } notServed)
            {
                ImGui.TextColored(Theme.Warning, "未检测到你的动画。");
                Theme.MutedWrapped(notServed);
            }
            if (status.State != SceneState.Earning)
            {
                if (ImGui.SmallButton("复制详情"))
                {
                    ImGui.SetClipboardText(detector.Details(PoseReader.Describe(Plugin.ObjectTable.LocalPlayer)));
                    Notifier.Info("已复制，请随问题报告一并发送。");
                }
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip("未计入？播放动画时复制检测详情，用于反馈问题。");
            }
            DrawLickClean(engine, null);
            if (settings.ShowContact && !engine.IsPaused && !save.Hidden && engine.Exclusion == Exclusion.None)
                DrawContact(status);
            FinishControls.Draw(engine, settings, -1, compact: false);
            if (status.State == SceneState.Earning) DrawBonuses(engine);
            if (status.State == SceneState.Waiting && status.Failure == SceneFailure.SoloBudgetSpent)
                Theme.MutedWrapped("如果使用 Corruption 的伴侣正在进行动作，仍可建立场景并获得完整收益。");
            if (status.State == SceneState.Waiting && status.Failure != SceneFailure.Reconnecting && ImGui.TreeNode("场景条件"))
            {
                DrawConditions(status);
                ImGui.TreePop();
            }
        }, stripe: color);
    }

    private void DrawContact(SceneStatus status)
    {
        var state = scene.Contact;
        var showBones = status.State == SceneState.Earning && !status.Solo;
        var linkedPartner = false;
        foreach (var link in scene.DisplayLinks)
        {
            var (id, direction, target, _) = link;
            var samePartner = showBones && id == scene.ContactPartnerId;
            linkedPartner |= samePartner;
            Theme.Pill("SLP", Theme.VioletSoft);
            Theme.SameLineOrWrap(ImGui.CalcTextSize(direction).X);
            var matched = samePartner && state.Contact is { } hit && target.Matches(hit);
            if (scene.DepthCm(link) is { } cm)
            {
                ImGui.TextWrapped(direction + (matched && state.Strokes >= 1 ? $"，每分钟 {state.Strokes:0} 次" : ""));
                Theme.GradientBar(Math.Min(cm / 25f, 1f), Theme.VioletDeep, Theme.Pink, $"SLP 深度 {cm:0.0} cm");
            }
            else if (matched && state.Contact is { } measured)
                DrawMeasuredContact(direction, measured, state.Strokes);
            else
                ImGui.TextWrapped($"{direction}　深度未知");
        }
        if (!linkedPartner && showBones && state.Contact is { } contact)
            DrawMeasuredContact(ContactText.Describe(contact, status.Partner?.Name), contact, state.Strokes);
    }

    private static void DrawMeasuredContact(string direction, Contact contact, double strokes)
    {
        var rhythm = strokes >= 1 ? $"，每分钟 {strokes:0} 次" : "，保持静止";
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.PinkSoft);
        ImGui.TextWrapped(direction + rhythm);
        ImGui.PopStyleColor();
        var label = contact.BorrowedFrom is null && !contact.Estimated ? "深度" : "估算深度";
        Theme.GradientBar((float)contact.Depth, Theme.VioletDeep, Theme.Pink, $"{label} {contact.Depth:P0}");
    }

    /// Only the bonuses in effect, so a plain scene stays plain.
    private void DrawBonuses(SceneEngine engine)
    {
        var save = engine.Save;
        var status = engine.Status;
        // The last tick's factors, which include the bond, layers and prestige.
        var factors = status.Factors;

        var perTick = balance.TickXp * factors.Total * (save.Setup?.XpMultiplier ?? 1);
        Theme.Pill($"每次结算 {perTick:0.#} 经验", Theme.Pink);
        if (factors.SlappyDps < 1) Theme.NextPill("Slappy DPS ×0.5", Theme.Warning);
        Bonus("你的阶段", factors.Level, Theme.Violet);
        Bonus("伴侣的阶段", factors.Partner, Theme.PinkSoft);
        Bonus("多人参与", factors.Group, Theme.PinkSoft);
        if (PregnancyBook.IsConfirmed(save.Pregnancy))
        {
            Bonus("怀孕", factors.Pregnancy, Theme.PinkSoft);
            Bonus(PregnancyBook.StageOf(save.Pregnancy, DateTime.UtcNow) == PregnancyStage.Third ? "孕晚期陪伴" : "孕中期瞩目", factors.Trimester, Theme.Pink);
        }
        Bonus(status.Watchers == 1 ? "1 人旁观" : $"{status.Watchers} 人旁观", factors.Watchers, Theme.Pink);
        Bonus($"连续 {save.StreakDays} 天", factors.Streak, Theme.Good);
        Bonus("已缔结羁绊", factors.Bonded, Theme.Pink);
        var layers = engine.LayersWorn == 1 ? "1 层" : $"{engine.LayersWorn} 层";
        if (engine.SlappyOnly)
        {
            Bonus(engine.SlappyFluidStatus, factors.Marked, Theme.PinkSoft);
            if (factors.Marked > 1 && ImGui.IsItemHovered()) ImGui.SetTooltip(FluidDetails(engine.FluidBonus));
        }
        else Bonus(engine.DrippingHoles.Count > 0 ? $"{layers}，滴漏中" : layers, factors.Marked, Theme.PinkSoft);
        Bonus(PrestigeRules.Label(save.Prestige, balance.StarsWithBonus), factors.Prestige, Theme.Warning);
        Bonus($"放纵 {save.IndulgenceRank}", factors.Indulgence, Theme.Pink);
        Bonus(TitleBook.Equipped(save)?.Name ?? "称号", factors.Title, Theme.Warning);
        // A title whose bonus isn't scene XP still shows, so the player can see it's working.
        if (TitleBook.Equipped(save) is { IsCosmetic: false } title && factors.Title <= 1)
        {
            Theme.NextPill(title.Name, Theme.Warning);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(title.EffectFor(!scene.UseCummy));
        }
        if (status.Partner is { } partner && engine.HasChemistryWith(partner))
        {
            Theme.NextPill($"契合度 ×{PersonaCatalog.ChemistryXp:0.##}", Theme.Pink);
        }
        if (engine.IsPentUp)
        {
            Theme.NextPill($"压抑，剩余 {SceneSummaries.Length(save.PentUpSecondsLeft)}", Theme.Warning);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"一天没有参与场景：经验 ×{PersonaCatalog.PentUpXp:0.##}，继续参与一段时间后恢复。");
        }
        if (engine.LastRhythmFactor > 1)
        {
            Theme.NextPill($"节奏：兴奋度 +{engine.LastRhythmFactor - 1:P0}", Theme.Pink);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"每分钟达到 {balance.RhythmFrom:0} 次时兴奋度增长加快，达到 {balance.RhythmFull:0} 次时最快。");
        }
        var moon = engine.MoonAt(DateTime.UtcNow);
        if (moon.IsEvent)
        {
            Theme.NextPill(EorzeaMoon.Name(moon.Phase), Theme.VioletSoft);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(EorzeaMoon.Effect(moon.Phase, balance));
        }
    }

    /// The last scene's totals, kept until the next one ends.
    private void DrawLastSceneCard(SceneEngine engine)
    {
        if (engine.Save.LastScene is not { } last || engine.Status.SceneStartedUtc is not null) return;
        Theme.CardBox("lastScene", () =>
        {
            Theme.Heading(FontAwesomeIcon.History, "上次场景");
            foreach (var line in SceneSummaries.Lines(last)) ImGui.TextUnformatted(line);
            Theme.MutedText($"结束于 {Ago(DateTime.UtcNow - last.EndedUtc)}");
        });
    }

    private static string Ago(TimeSpan span)
        => span.TotalMinutes < 1 ? "刚刚"
            : span.TotalHours < 1 ? $"{(int)span.TotalMinutes} 分钟前"
            : span.TotalDays < 1 ? $"{(int)span.TotalHours} 小时前"
            : $"{(int)span.TotalDays} 天前";

    private static string FluidDetails(SlappyFluidBonus bonus) => bonus.Legacy.HasValue
        ? "兼容模式下，体表或体内有体液时固定 +9%，不叠加。"
        : $"体表 +{bonus.Surface:0.##%}　前穴 +{bonus.Front:0.##%}　后穴 +{bonus.Rear:0.##%}　上限 +{bonus.Cap:0.##%}";

    private static void Bonus(string label, double factor, Vector4 color)
    {
        if (factor <= 1) return;
        Theme.NextPill($"{label} x{factor:0.##}", color);
    }

    private void DrawProfileCard(SceneEngine engine)
    {
        var save = engine.Save;
        if (save.Setup is not { } setup) return;

        Theme.CardBox("profile", () =>
        {
            Theme.Heading(FontAwesomeIcon.Star, "你的资料");

            Theme.Pill(WelcomeWindow.DifficultyNames[(int)setup.Difficulty], Theme.Pink);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            Theme.MutedWrapped(ProfileSetup.Describe(setup.Difficulty));

            Theme.Pill($"衰减：{WelcomeWindow.DecayNames[(int)setup.Decay]}", Theme.Violet);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            Theme.MutedWrapped(ProfileSetup.Describe(setup.Decay));

            DrawPersona(save);

            ImGuiHelpers.ScaledDummy(2f);
            Theme.Icon(FontAwesomeIcon.Lock, Theme.Faint);
            ImGui.SameLine();
            Theme.MutedWrapped("这些选项已锁定，在设置中重置资料后才能修改。");

            // Climax mode and arousal gain aren't locked: change them whenever.
            ImGuiHelpers.ScaledDummy(4f);
            Theme.Icon(FontAwesomeIcon.SlidersH, Theme.PinkSoft);
            ImGui.SameLine();
            ImGui.TextColored(Theme.PinkSoft, "可随时修改");

            ImGui.AlignTextToFramePadding();
            Theme.MutedText("高潮");
            ImGui.SameLine(110 * Scale);
            var climax = setup.AutoClimax ? 0 : 1;
            if (Theme.Choice("profileClimax", ["达到 100 时自动触发", "仅手动"], ref climax)) engine.SetAutoClimax(climax == 0);
            if (!setup.AutoClimax) Theme.NewBadge();
            Theme.MutedWrapped(setup.AutoClimax
                ? "兴奋度达到 100 时自动高潮，也可输入 /corr climax 提前触发。"
                : "默认兴奋度达到 70 可用 /corr climax，达到 100 显示高潮按钮。维持 90 以上蓄力 5 分钟，高潮经验翻倍。");

            ImGui.AlignTextToFramePadding();
            Theme.MutedText("兴奋度增长倍率");
            ImGui.SameLine(110 * Scale);
            var gain = (float)setup.ArousalGain;
            ImGui.SetNextItemWidth(200 * Scale);
            ImGui.SliderFloat("##profileGain", ref gain, (float)ProfileSetup.MinArousalGain, (float)ProfileSetup.MaxArousalGain, "%.2fx");
            if (ImGui.IsItemDeactivatedAfterEdit()) engine.SetArousalGain(gain);
            else if (ImGui.IsItemActive()) setup.ArousalGain = Math.Round(gain, 2);
            Theme.MutedWrapped($"平稳场景中约需 {ClimaxMinutes(setup.ArousalGain):0.#} 分钟达到高潮。");

            ImGuiHelpers.ScaledDummy(2f);
            Theme.Pill($"遇到 {save.SeenPartners.Count} 名伴侣", Theme.PinkSoft);
            Theme.NextPill($"尝试 {save.SeenActs.Count} 种动画", Theme.Violet);
            Theme.NextPill(save.StreakDays == 1 ? "连续 1 天" : $"连续 {save.StreakDays} 天", Theme.Good);
        });
    }

    /// The personality and traits, each with what it does. A trait missing its pregnancy role says so.
    private void DrawPersona(CharacterSave save)
    {
        ImGuiHelpers.ScaledDummy(2f);
        var personality = PersonaBook.Personality(save);
        Theme.Pill(save.Setup?.Personality is null ? "性格：尚未选择" : $"性格：{personality.Name}", Theme.Violet);
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        Theme.MutedWrapped(personality.Upside.Length == 0
            ? save.Setup?.Personality is null ? "在欢迎向导中选择性格前，默认使用“随和”。" : "无加成，无惩罚"
            : $"{personality.Upside}。{personality.Downside}。");
        foreach (var trait in PersonaBook.Traits(save))
        {
            var active = PersonaBook.IsActive(save, trait);
            Theme.Pill(trait.Name, active ? Theme.PinkSoft : Theme.Faint);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            Theme.MutedWrapped(active ? $"{trait.UpsideFor(!scene.UseCummy)}。{trait.Downside}。"
                : trait.Role == ItemRole.Carry ? "需要可怀孕角色，请在设置中开启。"
                : "需要可使人受孕角色，请在设置中开启。");
        }
    }

    /// Each condition passes until the check's first failure, which is the one to fix. Later ones aren't known yet.
    private static void DrawConditions(SceneStatus status)
    {
        if (status.Failure == SceneFailure.Paused)
        {
            Theme.Icon(FontAwesomeIcon.HandPaper, Theme.Danger);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Danger, "已暂停");
            return;
        }

        var failedAt = Array.FindIndex(Conditions, c => c.Failure == status.Failure);
        for (var i = 0; i < Conditions.Length; i++)
        {
            var passed = failedAt < 0 || i < failedAt;
            var failed = i == failedAt;
            Theme.Icon(passed ? FontAwesomeIcon.CheckCircle : failed ? FontAwesomeIcon.TimesCircle : FontAwesomeIcon.Circle,
                passed ? Theme.Good : failed ? Theme.Warning : Theme.Faint);
            ImGui.SameLine();
            ImGui.TextColored(passed ? Theme.Text : failed ? Theme.Warning : Theme.Faint, Conditions[i].Text);
        }

        // A solo act can also earn without the partner conditions, while there's solo time left today.
        if (status.Act?.Solo != true) return;
        var spent = status.Failure == SceneFailure.SoloBudgetSpent;
        Theme.Icon(spent ? FontAwesomeIcon.TimesCircle : FontAwesomeIcon.CheckCircle, spent ? Theme.Warning : Theme.Good);
        ImGui.SameLine();
        ImGui.TextColored(spent ? Theme.Warning : Theme.Text, "或单人且今日仍有可用时长");
    }

    private string SafewordName()
    {
        var parts = new List<string>();
        if (settings.SafewordCtrl) parts.Add("Ctrl");
        if (settings.SafewordShift) parts.Add("Shift");
        if (settings.SafewordAlt) parts.Add("Alt");
        parts.Add(settings.SafewordKey.ToString());
        return string.Join("+", parts);
    }
}
