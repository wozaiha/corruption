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
    /// Draws nothing without a partner in a verified scene. <paramref name="width"/> is the countdown bar's.
    public static void Draw(SceneEngine engine, Settings settings, float width, bool compact)
    {
        var now = DateTime.UtcNow;
        var plan = engine.Finish;
        var status = engine.Status;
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
                Theme.MutedWrapped(plan.Continuous ? $"已邀请本场持续同步，首次倒计时 {plan.Seconds} 秒" : $"已请求 {plan.Seconds} 秒后同时高潮");
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Undo, "收回")) engine.CallOffFinish(now);
                break;

            case FinishPhase.Asked:
                if (plan.Continuous)
                {
                    Theme.MutedWrapped($"{partner.Name} 邀请你本场持续同步。首次倒计时 {plan.Seconds} 秒。");
                    Theme.MutedWrapped("之后任一方达到 100 且双方就绪时，自动倒计时 3 秒。可随时结束同步。");
                }
                else ImGui.TextColored(Theme.PinkSoft, $"{partner.Name} 希望在 {plan.Seconds} 秒后同时高潮");
                Readiness(engine, now);
                if (Theme.PrimaryButton(FontAwesomeIcon.Check, plan.Continuous ? "同意本场同步" : "是")) Tell(engine.AcceptFinish(now));
                ImGui.SameLine();
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Times, "暂不")) engine.RefuseFinish(now);
                break;

            case FinishPhase.Waiting:
                Theme.MutedWrapped(plan.WaitingForPartner
                    ? "兴奋度保持在 100，正在等待搭档就绪。"
                    : plan.PartnerAtFull ? "搭档已达到 100，正在等你就绪。"
                    : "本场持续同步中，等待任一方兴奋度达到 100。");
                if (Theme.DangerButton(FontAwesomeIcon.Times, "结束本场同步")) engine.CallOffFinish(now);
                Close(engine, now, newLine: compact);
                break;

            case FinishPhase.Counting:
                var left = plan.SecondsLeft(now);
                Theme.GradientBar((float)(left / plan.Seconds), Theme.PinkDeep, Theme.Pink, $"同时高潮倒计时：{Math.Ceiling(left):0}", width: width);
                if (Theme.DangerButton(FontAwesomeIcon.Times, plan.Continuous ? "结束本场同步" : "取消请求")) engine.CallOffFinish(now);
                Close(engine, now, newLine: compact);
                break;

            default:
                var refusal = engine.ClimaxRefusal(now);
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Heart, $"同时高潮（{settings.FinishSeconds} 秒）"))
                    Tell(engine.AskToFinish(now, settings.FinishSeconds));
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip($"邀请 {partner.Name} 在倒计时结束时与你同时高潮。对方同意后才会开始。\n{ReadinessText(refusal)}");
                ImGui.SameLine();
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Sync, compact ? "持续" : "本场持续同步"))
                    Tell(engine.AskToFinish(now, settings.FinishSeconds, continuous: true));
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip("双方使用支持此功能的版本并同意后，本场与当前搭档持续同步。\n首次按所选时长倒计时。之后任一方达到 100 且双方就绪时自动倒计时 3 秒。\n等待不限时。可随时取消，暂停、更换搭档或结束场景时自动解除。");
                if (!compact)
                {
                    ImGui.SameLine();
                    Seconds(settings);
                }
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
        var pressed = on ? Theme.PrimaryButton(FontAwesomeIcon.Heartbeat, "即将高潮") : ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Heartbeat, "即将高潮");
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
