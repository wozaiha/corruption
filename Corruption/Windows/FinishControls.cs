using System;
using System.Numerics;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;

namespace Corruption.Windows;

/// Close, and finishing together, on the scene card and the HUD.
public static class FinishControls
{
    public static void Edge(SceneEngine engine, float width)
    {
        var charge = engine.EdgeFraction;
        var locked = engine.EdgeLocked;
        var showLock = locked || engine.CanLockEdge;
        if (charge <= 0 && !showLock) return;
        var icon = locked ? FontAwesomeIcon.Lock : FontAwesomeIcon.Unlock;
        if (showLock) width -= Theme.IconOnlyButtonWidth(icon) + ImGui.GetStyle().ItemSpacing.X;
        var fading = engine.EdgeDraining;
        var label = charge <= 0 ? locked ? "已锁定 · 等待蓄力" : "兴奋度 90 开始蓄力"
            : $"蓄力 {Math.Floor(charge * 100)}% {EdgeCharge.Multiplier(charge)}{(fading ? " · 消退中" : "")}";
        Theme.GradientBar((float)charge, fading ? Theme.Alpha(Theme.Violet, 0.45f) : Theme.Violet,
            fading ? Theme.Alpha(Theme.VioletSoft, 0.45f) : Theme.VioletSoft, label, width: width);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("手动模式下，有效场景中兴奋度达到 90 即可蓄力，恢复期除外。\n持续 5 分钟后高潮经验翻倍，额外获得 10 罪币。中断超过 30 秒后以两倍速度消退。");
        if (!showLock) return;
        ImGui.SameLine();
        if (ImGuiComponents.IconButton(icon)) engine.ToggleEdgeLock();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(locked
            ? "点击解锁，恢复整场同步。满蓄力或本次高潮后自动解锁。"
            : "锁定后，整场同步将等你蓄满再开始倒计时。手动高潮和单次同步不受影响。");
    }

    /// Draws nothing without a partner in a verified scene. <paramref name="width"/> is the countdown bar's.
    public static void Draw(SceneEngine engine, Settings settings, float width, bool compact)
    {
        var now = DateTime.UtcNow;
        var plan = engine.Finish;
        var status = engine.Status;
        if (!compact) Edge(engine, ImGui.GetContentRegionAvail().X);
        if (engine.CanCum(now) && Theme.PrimaryButton(FontAwesomeIcon.Tint, "高潮"))
            Tell(engine.TryManualClimax(now));
        if (status.Partner is not { } partner || status.Solo) return;
        if (plan.Phase == FinishPhase.Idle && status.State != SceneState.Earning) return;

        if (plan.PartnerIsClose)
        {
            Theme.Icon(FontAwesomeIcon.Heartbeat, Theme.Pink);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Pink, $"{partner.Name} 即将高潮");
        }

        switch (plan.Phase)
        {
            case FinishPhase.Asking:
                Theme.MutedWrapped(plan.Continuous ? "已发送整场同步邀请，等待搭档接受。" : $"已发送单次同步邀请，接受后倒计时 {plan.Seconds} 秒。");
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Undo, "撤回邀请")) engine.CallOffFinish(now);
                break;

            case FinishPhase.Asked:
                if (plan.Continuous)
                {
                    Theme.MutedWrapped($"{partner.Name} 邀请你整场同步高潮。");
                    Theme.MutedWrapped("现在就可以接受。双方就绪且任一方预计在 14 秒内达到 100 时，开始 14 秒倒计时。");
                }
                else
                {
                    ImGui.TextColored(Theme.PinkSoft, $"{partner.Name} 希望在 {plan.Seconds} 秒后同时高潮");
                    Readiness(engine, now);
                }
                if (Theme.PrimaryButton(FontAwesomeIcon.Check, compact ? "接受" : plan.Continuous ? "接受整场同步" : "接受单次同步")) Tell(engine.AcceptFinish(now));
                ImGui.SameLine();
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Times, compact ? "拒绝" : "拒绝邀请")) engine.RefuseFinish(now);
                break;

            case FinishPhase.Waiting:
                Theme.MutedWrapped(engine.EdgeLocked
                    ? "蓄力已锁定，满蓄力或解锁后恢复整场同步。"
                    : plan.WaitingForPartner
                    ? "你已接近或达到 100，正在等待搭档就绪。"
                    : plan.PartnerDue ? "搭档已接近或达到 100，正在等你就绪。"
                    : "整场同步中，等待双方就绪且任一方预计在 14 秒内达到 100。");
                if (Theme.DangerButton(FontAwesomeIcon.Times, "结束整场同步")) engine.CallOffFinish(now);
                Close(engine, now, newLine: compact);
                break;

            case FinishPhase.Counting:
                var left = plan.SecondsLeft(now);
                Theme.GradientBar((float)(left / plan.Seconds), Theme.PinkDeep, Theme.Pink, $"同时高潮倒计时：{Math.Ceiling(left):0}", width: width);
                if (Theme.DangerButton(FontAwesomeIcon.Times, plan.Continuous ? "结束整场同步" : "取消倒计时")) engine.CallOffFinish(now);
                Close(engine, now, newLine: compact);
                break;

            default:
                var refusal = engine.ClimaxRefusal(now);
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Heart, compact ? $"同时高潮（{settings.FinishSeconds} 秒）" : $"单次同步（{settings.FinishSeconds} 秒）"))
                    Tell(engine.AskToFinish(now, settings.FinishSeconds));
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip($"邀请 {partner.Name} 在倒计时结束时与你同时高潮。对方同意后才会开始。\n{ReadinessText(refusal)}");
                if (!compact)
                {
                    ImGui.SameLine();
                    Seconds(settings);
                }
                ImGui.SameLine();
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Sync, "整场同步"))
                    Tell(engine.AskToFinish(now, FinishPlan.RepeatSeconds, continuous: true));
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip("邀请当前搭档整场同步高潮。双方都可在兴奋度为 0 时接受。\n双方需更新至 0.4.2.9。双方就绪且任一方预计在 14 秒内达到 100 时，开始 14 秒倒计时。\n等待不限时。场景或信号中断可保留 15 秒。可随时取消，暂停、更换搭档或结束场景时自动解除。");
                Close(engine, now, newLine: true);
                if (!compact) { ImGui.SameLine(); Theme.MutedWrapped(ReadinessText(refusal)); }
                break;
        }
    }

    /// The countdown's length, for the scene card and Settings.
    public static void Seconds(Settings settings)
    {
        ImGui.SetNextItemWidth(ImGui.CalcTextSize("30 秒").X + ImGui.GetFrameHeight() * 2);
        if (!ImGui.BeginCombo("##finishSeconds", $"{settings.FinishSeconds} 秒")) return;
        foreach (var seconds in FinishPlan.Lengths)
        {
            if (!ImGui.Selectable($"{seconds} 秒", seconds == settings.FinishSeconds)) continue;
            settings.FinishSeconds = seconds;
            settings.Save();
        }
        ImGui.EndCombo();
    }

    private static void Close(SceneEngine engine, DateTime now, bool newLine = false)
    {
        if (!newLine) ImGui.SameLine();
        var on = engine.Finish.IsClose(now);
        var pressed = on ? Theme.PrimaryButton(FontAwesomeIcon.Heartbeat, "撤回预告") : ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Heartbeat, "即将高潮");
        if (pressed) Tell(engine.ToggleClose(now));
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(on ? "伴侣可以看到你即将高潮，点击撤回。" : "告知伴侣你即将高潮，持续一分钟。");
    }

    private static void Readiness(SceneEngine engine, DateTime now)
    {
        var refusal = engine.ClimaxRefusal(now);
        ImGui.TextColored(refusal is null ? Theme.Good : Theme.Warning, ReadinessText(refusal));
    }

    private static string ReadinessText(string? refusal) => refusal is null ? "现在可以高潮了。" : $"暂时无法高潮。{refusal}";

    private static void Tell(string? refusal)
    {
        if (refusal is not null) Notifier.Info(refusal);
    }
}
