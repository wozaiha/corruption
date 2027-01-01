using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface;
using Dalamud.Interface.Components;

namespace Corruption.Windows;

/// The Settings page: safeword, keys, finishing together, windows, alerts, bridges, welcome, backup and reset.
public sealed partial class MainWindow
{
    private enum SettingsTab { General, Display, Integration, Pregnancy, Visuals, Extras, Profile }

    private static readonly (SettingsTab Tab, FontAwesomeIcon Icon, string Label)[] SettingsTabs =
    [
        (SettingsTab.General, FontAwesomeIcon.Cog, "常规"),
        (SettingsTab.Display, FontAwesomeIcon.Desktop, "显示"),
        (SettingsTab.Integration, FontAwesomeIcon.Plug, "插件联动"),
        (SettingsTab.Pregnancy, FontAwesomeIcon.Seedling, "怀孕"),
        (SettingsTab.Visuals, FontAwesomeIcon.Magic, "阶段外观"),
        (SettingsTab.Extras, FontAwesomeIcon.Bolt, "玩具与 Moodles"),
        (SettingsTab.Profile, FontAwesomeIcon.User, "资料与备份"),
    ];

    private SettingsTab settingsTab;

    private void DrawSettings(SceneEngine engine)
    {
        var listWidth = SettingsTabs.Max(t => Theme.NavButtonWidth(t.Icon, t.Label)) + 12 * Scale;
        var sidebar = ImGui.GetContentRegionAvail().X >= listWidth + 490 * Scale;
        if (sidebar) ImGui.BeginChild("##settingsTabs", new Vector2(listWidth, 0));
        foreach (var (tab, icon, label) in SettingsTabs)
        {
            if (!sidebar && tab != SettingsTab.General) Theme.SameLineOrWrap(Theme.NavButtonWidth(icon, label));
            if (Theme.NavButton(icon, label, settingsTab == tab)) settingsTab = tab;
        }
        if (sidebar)
        {
            ImGui.EndChild();
            ImGui.SameLine();
        }

        ImGui.BeginChild($"##settingsPage{settingsTab}", Vector2.Zero);
        switch (settingsTab)
        {
            case SettingsTab.General:
                DrawSettingsGeneral();
                DrawPingSettings(engine);
                break;
            case SettingsTab.Display: DrawSettingsDisplay(); break;
            case SettingsTab.Integration:
                DrawCummySettings(engine);
                DrawOtherPlugins(engine);
                break;
            case SettingsTab.Pregnancy: DrawPregnancySettings(engine); break;
            case SettingsTab.Visuals: DrawTierVisuals(engine); break;
            case SettingsTab.Extras:
                DrawToys();
                DrawMoodles();
                break;
            case SettingsTab.Profile: DrawSettingsProfile(engine); break;
        }
        ImGui.EndChild();
    }

    private void DrawSettingsGeneral()
    {
        Theme.CardBox("safeword", () =>
        {
            Theme.Heading(FontAwesomeIcon.HandPaper, "安全词");
            DrawSafewordKey();
            Theme.MutedWrapped("立即暂停场景经验与兴奋度增长，并告知附近玩家。输入 /corr resume 继续。");
        });

        DrawKeys();
        DrawFinish();
    }

    private void DrawSettingsDisplay()
    {
        Theme.CardBox("hud", () =>
        {
            Theme.Heading(FontAwesomeIcon.Desktop, "窗口");
            var show = settings.ShowHud;
            if (ImGui.Checkbox("显示 HUD", ref show))
            {
                settings.ShowHud = show;
                settings.Save();
            }
            ImGui.SameLine();
            var locked = settings.HudLocked;
            if (ImGui.Checkbox("锁定", ref locked))
            {
                settings.HudLocked = locked;
                settings.Save();
            }
            ImGui.SameLine();
            var size = settings.HudSize;
            ImGui.SetNextItemWidth(100 * Scale);
            if (ImGui.Combo("大小", ref size, HudSizes, HudSizes.Length))
            {
                settings.HudSize = size;
                settings.Save();
            }
            var duringScenes = settings.HudDuringScenes;
            if (ImGui.Checkbox("即使已关闭 HUD，场景中也始终显示", ref duringScenes))
            {
                settings.HudDuringScenes = duringScenes;
                settings.Save();
            }
            var contact = settings.ShowContact;
            if (ImGui.Checkbox("在场景卡片上显示互动部位和方向", ref contact))
            {
                settings.ShowContact = contact;
                settings.Save();
            }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("SLP 连接优先显示 Slappy 的深度（厘米，进度条满格为 25 厘米）。读不到时按骨骼估算百分比。前后穴可借用同方向另一部位的骨骼估算深度和频率。两处均未测到时显示深度未知。未连接时沿用骨骼检测。");
            var infoBar = settings.ShowInfoBar;
            if (ImGui.Checkbox("在服务器信息栏显示兴奋度与场景状态", ref infoBar))
            {
                settings.ShowInfoBar = infoBar;
                settings.Save();
            }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("不显示伴侣或动画名称。左键打开此窗口，右键切换 HUD。");
            var always = settings.ShowInCutscenesAndGpose;
            if (ImGui.Checkbox("过场动画及集体动作模式中显示窗口", ref always))
            {
                settings.ShowInCutscenesAndGpose = always;
                settings.Save();
                Plugin.ApplyUiHide(settings);
            }
        });

        Theme.CardBox("rewards", () =>
        {
            Theme.Heading(FontAwesomeIcon.Trophy, "提醒");
            var show = settings.ShowRewardPopup;
            if (ImGui.Checkbox("弹窗提示", ref show))
            {
                settings.ShowRewardPopup = show;
                settings.Save();
            }
            ImGui.SameLine();
            var sound = settings.PlayRewardSound;
            if (ImGui.Checkbox("播放音效", ref sound))
            {
                settings.PlayRewardSound = sound;
                settings.Save();
            }
            var scenes = settings.ShowScenePopup;
            if (ImGui.Checkbox("汇总持续至少一分钟的场景", ref scenes))
            {
                settings.ShowScenePopup = scenes;
                settings.Save();
            }
            Theme.MutedText("弹窗显示目标、成就、新阶段、称号以及场景总结。");
            ImGui.SetNextItemWidth(180 * Scale);
            var effect = settings.RewardSound;
            if (ImGui.SliderInt("音效", ref effect, 1, 16, "<se.%d>"))
            {
                settings.RewardSound = effect;
                settings.Save();
            }
            if (ImGui.IsItemDeactivatedAfterEdit()) RewardPopup.PlaySound(settings);
            ImGui.SameLine();
            if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Play, "测试"))
            {
                if (settings.ShowRewardPopup) popup.Show(new GoalReward(RewardKind.Achievement, "兴奋不已", "", 500));
                else RewardPopup.PlaySound(settings);
            }
            if (settings.ShowRewardPopup)
            {
                ImGui.SameLine();
                if (ImGui.Button("阶段")) popup.Show(new GoalReward(RewardKind.Tier, nameof(Tier.Tainted), "", 0, "40 级"));
                ImGui.SameLine();
                if (ImGui.Button("称号")) popup.Show(new GoalReward(RewardKind.Title, "欲求不满", "", 0, "不应期 ×0.75"));
                ImGui.SameLine();
                if (ImGui.Button("场景"))
                    popup.Show(SceneSummaries.Reward(new SceneSummary
                    {
                        VerifiedSeconds = 860, Xp = 412, Sins = 18, OwnClimaxes = 1, PartnerClimaxes = 1, PeakWatchers = 3, Partners = ["Someone@World"],
                    }));
            }
            Theme.MutedText("音量跟随游戏系统音量。");
        });
    }

    private void DrawSettingsProfile(SceneEngine engine)
    {
        Theme.CardBox("welcomeAgain", () =>
        {
            Theme.Heading(FontAwesomeIcon.Star, "欢迎向导");
            if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Redo, "重新查看欢迎向导")) OpenWelcome?.Invoke();
            Theme.MutedText("逐步设置身体特征、怀孕、覆盖效果及显示选项，不改变已锁定的资料。");
        });

        DrawBackup(engine);

        Theme.CardBox("progress", () =>
        {
            Theme.Heading(FontAwesomeIcon.ExclamationTriangle, "个人资料");
            if (!confirmingReset)
            {
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Undo, "重置当前角色的资料")) confirmingReset = true;
            }
            else
            {
                ImGui.TextColored(Theme.Warning, "回到 1 级，清空经验、连续记录、星级和羁绊，并重新选择初始设置。");
                Theme.MutedText("不会影响其他角色。");
                if (Theme.DangerButton(FontAwesomeIcon.Undo, "确认重置"))
                {
                    engine.ResetProgress(DateTime.UtcNow);
                    confirmingReset = false;
                    OpenWelcome?.Invoke();
                }
                ImGui.SameLine();
                if (ImGui.Button("取消")) confirmingReset = false;
            }
        });
    }

    private static readonly (QuickAction Action, string Label)[] KeyRows =
    [
        (QuickAction.Climax, "高潮"),
        (QuickAction.Close, "即将高潮"),
        (QuickAction.Hud, "HUD"),
        (QuickAction.MainWindow, "本窗口"),
        (QuickAction.ClearScreen, "清屏"),
    ];

    /// Why the last key wasn't set, or which ones the safeword took.
    private string? keyNotice;

    private void DrawSafewordKey()
    {
        if (DrawCombo("safeword", settings.SafewordCombo(), false) is not { } combo) return;
        settings.SafewordKey = (VirtualKey)combo.Key;
        settings.SafewordCtrl = combo.Ctrl;
        settings.SafewordShift = combo.Shift;
        settings.SafewordAlt = combo.Alt;
        var taken = QuickKeys.MakeRoom(settings.Keys, combo);
        keyNotice = taken.Count == 0 ? null : $"此键已设为安全键，以下操作的快捷键已停用：{string.Join(", ", taken.Select(t => KeyRows.First(r => r.Action == t).Label))}.";
        settings.Save();
    }

    private void DrawKeys()
    {
        Theme.CardBox("keys", () =>
        {
            Theme.Heading(FontAwesomeIcon.Keyboard, "按键");
            Theme.MutedWrapped("每按一次执行一次对应命令，打字时不触发。游戏也会收到按键，请避免冲突。");
            foreach (var (action, label) in KeyRows)
            {
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(label);
                ImGui.SameLine(110 * Scale);
                var current = settings.Keys.GetValueOrDefault(action) ?? new KeyCombo();
                if (DrawCombo(label, current, true) is not { } combo) continue;
                keyNotice = QuickKeys.Set(settings.Keys, settings.SafewordCombo(), action, combo);
                if (keyNotice is null) settings.Save();
            }
            if (keyNotice is not null) ImGui.TextColored(Theme.Warning, keyNotice);
            Theme.MutedWrapped("清屏（/corr clear）可暂时隐藏本插件的所有界面，方便拍照。再次按下或按安全键恢复。场景仍会继续，其他人仍能看到你。如需隐藏自己，请前往“附近”页。");
        });
    }

    private void DrawFinish()
    {
        Theme.CardBox("finish", () =>
        {
            Theme.Heading(FontAwesomeIcon.Heart, "同时高潮");
            var allow = settings.AllowFinishAsks;
            if (ImGui.Checkbox("允许伴侣提出同时高潮请求", ref allow))
            {
                settings.AllowFinishAsks = allow;
                settings.Save();
            }
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("单次同步倒计时");
            ImGui.SameLine();
            FinishControls.Seconds(settings);
            Theme.MutedWrapped("双方同意后才开始，任何一方都可取消。");

            if (!scene.UseSlappy) return;
            var slappy = settings.SlappyCumOnClimax;
            if (ImGui.Checkbox("自身高潮时同步触发 Slappy 高潮", ref slappy))
            {
                settings.SlappyCumOnClimax = slappy;
                settings.Save();
            }
            if (slappy)
            {
                var plain = settings.SlappyPlainCum;
                if (ImGui.Checkbox("仅触发 Slappy 自身释放", ref plain))
                {
                    settings.SlappyPlainCum = plain;
                    settings.Save();
                }
                Theme.NewBadge();
            }
            if (slappy && settings.SlappyPlainCum)
                Theme.MutedWrapped("仅在自身高潮时按下释放按钮，不提前预热，也不主动触发整组动画。已提交的预热无法撤回。");
            else if (slappy)
                Theme.MutedWrapped("DPS 互动时自动预热，双人提前约 14 秒，单人提前约 9 秒。双人预热会带动互动组的动画，请先和搭档确认。Slappy 开始预热后无法通过 Corr 撤回。");
            ImGui.Separator();
            var allowClean = settings.AllowCleaning;
            if (ImGui.Checkbox("允许搭档为我舔净", ref allowClean))
            {
                settings.AllowCleaning = allowClean;
                settings.Save();
            }
            Theme.NewBadge();
            if (!allowClean) return;
            var auto = settings.AutoClean;
            var surface = settings.CleanSurface;
            var inside = settings.CleanInside;
            var changed = ImGui.Combo("自动接受护理", ref auto, ["每次询问", "仅羁绊", "当前搭档", "所有人"], 4);
            changed |= ImGui.Checkbox("允许体表清理", ref surface);
            changed |= ImGui.Checkbox("允许体内清理", ref inside);
            if (changed)
            {
                settings.AutoClean = auto;
                settings.CleanSurface = surface;
                settings.CleanInside = inside;
                settings.Save();
            }
            Theme.MutedWrapped("仅限 3 星码内、最近两分钟内互动过的搭档。未自动接受时会在主页询问。体表按部位从新到旧清理，每次 50 分。液滴 1 分、液丝 4 分，跨区液丝整条移除，最多 53 分。体内每次最多减少 50 单位。两项均通过反射修改本机 Slappy 数据。");
        });
    }

    /// Modifiers and a key. The new combination when it changed, otherwise null.
    private KeyCombo? DrawCombo(string id, KeyCombo combo, bool optional)
    {
        ImGui.PushID(id);
        var (ctrl, shift, alt, key) = (combo.Ctrl, combo.Shift, combo.Alt, combo.Key);
        var changed = ImGui.Checkbox("Ctrl", ref ctrl);
        ImGui.SameLine();
        changed |= ImGui.Checkbox("Shift", ref shift);
        ImGui.SameLine();
        changed |= ImGui.Checkbox("Alt", ref alt);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(130 * Scale);
        if (ImGui.BeginCombo(optional ? "##key" : "按键", combo.IsSet ? ((VirtualKey)combo.Key).ToString() : "无"))
        {
            if (optional && ImGui.Selectable("无", !combo.IsSet)) (key, changed) = (0, true);
            foreach (var valid in Plugin.KeyState.GetValidVirtualKeys())
            {
                if (valid is VirtualKey.NO_KEY or VirtualKey.CONTROL or VirtualKey.SHIFT or VirtualKey.MENU) continue;
                if (ImGui.Selectable(valid.ToString(), (int)valid == combo.Key)) (key, changed) = ((int)valid, true);
            }
            ImGui.EndCombo();
        }
        ImGui.PopID();
        return changed ? new KeyCombo { Key = key, Ctrl = ctrl, Shift = shift, Alt = alt } : null;
    }
}
