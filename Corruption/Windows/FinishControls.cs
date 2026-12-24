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
                Theme.MutedText($"已请求 {plan.Seconds} 秒后同时高潮");
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Undo, "收回")) engine.CallOffFinish(now);
                break;

            case FinishPhase.Asked:
                ImGui.TextColored(Theme.PinkSoft, $"{partner.Name} 希望在 {plan.Seconds} 秒后同时高潮");
                Readiness(engine, now);
                if (Theme.PrimaryButton(FontAwesomeIcon.Check, "是")) Tell(engine.AcceptFinish(now));
                ImGui.SameLine();
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Times, "暂不")) engine.RefuseFinish(now);
                break;

            case FinishPhase.Counting:
                var left = plan.SecondsLeft(now);
                Theme.GradientBar((float)(left / plan.Seconds), Theme.PinkDeep, Theme.Pink, $"同时高潮倒计时：{Math.Ceiling(left):0}", width: width);
                if (Theme.DangerButton(FontAwesomeIcon.Times, "取消请求")) engine.CallOffFinish(now);
                Close(engine, now);
                break;

            default:
                var refusal = engine.ClimaxRefusal(now);
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Heart, $"同时高潮（{settings.FinishSeconds} 秒）"))
                    Tell(engine.AskToFinish(now, settings.FinishSeconds));
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip($"邀请 {partner.Name} 在倒计时结束时与你同时高潮。对方同意后才会开始。\n{ReadinessText(refusal)}");
                if (!compact)
                {
                    ImGui.SameLine();
                    Seconds(settings);
                }
                Close(engine, now, newLine: compact);
                if (!compact) Theme.MutedText(ReadinessText(refusal));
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
