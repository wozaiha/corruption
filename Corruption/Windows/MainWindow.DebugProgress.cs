#if DEBUG
using System;
using Corruption.Core;
using Dalamud.Bindings.ImGui;

namespace Corruption.Windows;

public sealed partial class MainWindow
{
    // Only one popup is open at a time. Never apply a draft to a different character.
    private CharacterSave? debugEditOwner;
    private double debugEditValue;

    private void DrawDebugProgress(SceneEngine engine)
    {
        var save = engine.Save;
        var now = DateTime.UtcNow;
        ImGui.TextColored(Theme.Warning, "应用后会写入当前角色的真实存档。");
        if (save.Setup is null)
        {
            Theme.MutedText("请先完成角色资料设置。");
            return;
        }

        DebugNumber(save, "等级", save.Level, balance.LevelCap, v => engine.DebugSetLevel((int)v), min: 1);
        var required = Progression.XpToNext(save.Level, balance);
        if (required > 0)
        {
            DebugNumber(save, "当前经验", save.Xp, required, engine.DebugSetXp, fractional: true, percent: true);
            Theme.MutedText($"升至下一级需要 {required} XP，设为 100% 将升一级。");
        }
        else Theme.MutedText("已满级，当前经验为 0。");
        DebugNumber(save, "兴奋度", save.Arousal, 100, v => engine.DebugSetArousal(v, DateTime.UtcNow), fractional: true);
        var charge = (float)engine.EdgeFraction * 100;
        ImGui.SetNextItemWidth(200 * Scale);
        if (ImGui.SliderFloat("蓄力", ref charge, 0, 100, "%.0f%%")) engine.ForceEdge(charge / 100d);
        ImGui.SameLine();
        var state = save.Setup?.AutoClimax != false ? "自动模式" : engine.EdgeDraining ? "消退中"
            : engine.EdgeFraction >= 1 ? "已蓄满" : engine.IsVerified && save.Arousal >= balance.EdgeArousal
              && !Arousal.InRefractory(save, now) ? "蓄力中" : engine.EdgeFraction > 0 ? "保持中" : "未蓄力";
        Theme.MutedText($"{state} · 整场同步{(engine.EdgeLocked ? "已锁定" : "未锁定")}");
        DebugNumber(save, "转生次数", save.Prestige, 9999, v => { save.Prestige = (int)v; engine.Flush(); });
        DebugNumber(save, "罪币余额", save.Wallet.Sins, (1L << 53) - 1, v => { save.Wallet.Sins = (long)v; engine.Flush(); });
        DebugNumber(save, "放纵等级", save.IndulgenceRank, int.MaxValue - 1, v => { save.IndulgenceRank = (int)v; engine.Flush(); });
        DebugNumber(save, "连续活跃天数", save.StreakDays, int.MaxValue - 1, v => engine.DebugSetStreak((int)v, DateTime.UtcNow));

        ImGui.Separator();
        var seconds = Math.Max(0, Math.Ceiling((save.RefractoryUntilUtc - now).TotalSeconds));
        DebugNumber(save, "不应期（秒）", seconds, int.MaxValue, v =>
        {
            save.RefractoryUntilUtc = DateTime.UtcNow.AddSeconds(v);
            engine.Flush();
        });
        if (ImGui.Button("立即结束不应期"))
        {
            save.RefractoryUntilUtc = default;
            engine.Flush();
        }
        if (ImGui.Button("清除动画疲劳")) engine.DebugClearFatigue();
        ImGui.SameLine();
        Theme.MutedText($"当前倍率 ×{engine.Status.Fatigue:0.##}");
        if (ImGui.Button("重置今日单人时长")) engine.DebugResetSolo(now);
        ImGui.SameLine();
        Theme.MutedText($"剩余 {SceneSummaries.Length(engine.SoloSecondsLeft(now))}");
        Theme.MutedWrapped($"旁观额度剩余 {SceneSummaries.Length(AudienceBook.SecondsLeft(save, now, balance))} · {DailyResetText(now)}");

        ImGui.Separator();
        ImGui.TextUnformatted("已缔结的羁绊（仅修改本机进度）");
        if (!engine.Bonds.HasFormedBond) Theme.MutedText("暂无已缔结的羁绊。");
        foreach (var bond in engine.Bonds.Entries)
        {
            if (!bond.Formed) continue;
            ImGui.PushID(bond.Key);
            ImGui.TextUnformatted(bond.Key);
            DebugNumber(save, "羁绊等级", bond.Level, BondLevels.Max, v =>
            {
                bond.Seconds = BondLevels.Thresholds[(int)v - 1];
                engine.Flush();
            }, min: 1);
            Theme.MutedText($"累计 {bond.Seconds / 60:0.#} 分钟，设置等级会将进度调整到该级起点。");
            ImGui.PopID();
        }
    }

    private void DebugNumber(CharacterSave save, string label, double current, double max, Action<double> apply,
        double min = 0, bool fractional = false, bool percent = false)
    {
        ImGui.PushID(label);
        if (ImGui.SmallButton("修改"))
        {
            debugEditOwner = save;
            debugEditValue = current;
            ImGui.OpenPopup("edit");
        }
        ImGui.SameLine();
        ImGui.TextUnformatted($"{label}　{current:0.##}" + (percent ? $" / {max}（{current / max:P1}）" : ""));
        if (ImGui.BeginPopup("edit"))
        {
            if (debugEditOwner != save) ImGui.CloseCurrentPopup();
            else
            {
                ImGui.TextUnformatted(label);
                ImGui.InputDouble("##value", ref debugEditValue, 1, 100, fractional ? "%.2f" : "%.0f");
                if (percent)
                {
                    var progress = (float)(debugEditValue / max * 100);
                    if (ImGui.SliderFloat("##percent", ref progress, 0, 100, "%.1f%%"))
                        debugEditValue = Math.Clamp(progress, 0, 100) / 100.0 * max;
                }
                var valid = debugEditValue >= min && debugEditValue <= max && (fractional || double.IsInteger(debugEditValue));
                if (!valid) Theme.MutedText($"请输入 {min:0} 到 {max:0} 之间的{(fractional ? "数值" : "整数")}。");
                ImGui.BeginDisabled(!valid);
                if (ImGui.Button("应用并保存"))
                {
                    apply(debugEditValue);
                    ImGui.CloseCurrentPopup();
                }
                ImGui.EndDisabled();
                ImGui.SameLine();
                if (ImGui.Button("取消")) ImGui.CloseCurrentPopup();
            }
            ImGui.EndPopup();
        }
        ImGui.PopID();
    }
}
#endif
