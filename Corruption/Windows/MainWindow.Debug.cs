using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Core;
using Corruption.Game;
using Corruption.Scene;
using Dalamud.Bindings.ImGui;
// using Dalamud.Game;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Lumina.Excel.Sheets;

namespace Corruption.Windows;

/// The Debug page, in dev builds only.
public sealed partial class MainWindow
{
#if DEBUG
    // ── Debug (dev builds only) ──────────────────────────────────────────────

    private string debugDump = "";
    private int debugMode = 50;
    private int debugVariant;

    private void DrawDebug(SceneEngine engine)
    {
        DrawSandbox(engine);
        DrawDebugFocus();
        ImGui.Separator();
        int group = (int)debugGroup;
        if (Theme.Choice("debugGroup", DebugGroups, ref group)) debugGroup = (DebugGroup)group;
        ImGui.BeginChild($"##debugSections{debugGroup}", Vector2.Zero);
        bool? expand = null;
        if (ImGui.SmallButton("展开本组")) expand = true;
        ImGui.SameLine();
        if (ImGui.SmallButton("收起本组")) expand = false;

        bool Open(string title)
        {
            ImGuiHelpers.ScaledDummy(3f);
            var jump = debugJump != null && title.EndsWith("###" + debugJump, StringComparison.Ordinal);
            if (jump || expand.HasValue) ImGui.SetNextItemOpen(jump || expand == true, ImGuiCond.Always);
            var open = ImGui.CollapsingHeader(title);
            if (jump)
            {
                ImGui.SetScrollHereY(0);
                debugJump = null;
            }
            return open;
        }

        switch (debugGroup)
        {
            case DebugGroup.Scene:
                if (Open("Slappy DPS###debugSlappy"))
                {
                    scene.DebugSlappyRequested = true;
                    if (BeginLivePanel("##slappyReadings", 17)) DrawSlappyDps(engine);
                    ImGui.EndChild();
                }
                if (Open("动作检测###debugDetection"))
                {
                    scene.DebugSlappyRequested = true;
                    if (BeginLivePanel("##detectionReadings", 13)) DrawDetectionSpike();
                    ImGui.EndChild();
                }
                if (Open("场景时间线###debugTimeline")) DrawTimeline(engine);
                if (Open(scene.DebugPartnerActive ? "搭档模拟器 · 运行中###debugSimulator" : "搭档模拟器###debugSimulator"))
                    DrawSimulator(engine);
                break;
            case DebugGroup.Rewards:
                if (Open("Slappy 事后护理###debugClean")) DrawCleanDiagnostics(engine);
                if (Open("经验结算明细###debugXp"))
                {
                    Theme.MutedText($"当前参与 {(engine.IsSolo ? 1 : engine.GroupSize)} 人 · 旁观 {engine.Status.Watchers} 人");
                    Theme.MutedWrapped(engine.DebugXp);
                }
                break;
            case DebugGroup.Character:
                if (Open("角色进度与计时器###debugProgress")) DrawDebugProgress(engine);
                if (Open("修改已锁定的角色资料###debugProfile")) DrawLockedProfile(engine);
                if (Open("物品管理###debugItems")) DrawInventory(engine);
                if (Open("增益管理###debugEffects")) DrawEffects(engine);
                if (Open("每日与每周目标###debugGoals")) DrawGoalEditor(engine);
                if (Open("称号管理###debugTitles")) DrawTitleEditor(engine);
                if (Open("月相模拟###debugMoon")) DrawMoonTest(engine);
                if (Open("转生模拟###debugPrestige")) DrawPrestigeTest(engine);
                if (Open("离线衰减模拟###debugOffline")) DrawOfflineTest(engine);
                break;
            case DebugGroup.Family:
                if (Open("怀孕###debugPregnancy")) DrawPregnancyDebug(engine);
                break;
            case DebugGroup.Visuals:
                if (Open(scene.Belly.Preview.HasValue ? "骨骼孕腹（试用） · 预览中###debugBelly" : "骨骼孕腹（试用）###debugBelly"))
                    DrawBellyDebug();
                if (Open("目标孕腹与本地预览###debugPeerBelly")) DrawPeerPreview();
                if (Open("Moodles 特效预览###debugMoodlesVfx")) DrawMoodlePreview(engine);
                if (Open("候选特效测试 · NEW###debugVfxCandidates")) DrawVfxCandidates(engine);
                if (Open("分娩音效测试###debugLabourAudio")) DrawLabourAudio();
                if (Open("状态图标###debugIcons")) DrawStatusIconBrowser(engine);
                break;
            case DebugGroup.Plugins:
                if (Open("插件连接与耗时###debugPlugins")) DrawPluginChecks();
                if (Open("SimpleHeels 标签 · 自己与目标###debugTags")) DrawDebugTags();
                if (Open("插件 API 自检###debugApi")) DrawApiSelfTest();
                break;
        }
        ImGui.EndChild();
    }

    // A changing pair count or a long action name must not move the controls in the next section.
    private static bool BeginLivePanel(string id, int lines)
        => ImGui.BeginChild(id, new Vector2(0, ImGui.GetTextLineHeightWithSpacing() * lines),
            true, ImGuiWindowFlags.AlwaysVerticalScrollbar | ImGuiWindowFlags.HorizontalScrollbar);

    private int audioClip = 1;

    private void DrawLabourAudio()
    {
        var audio = scene.AudioPreview;
        Theme.MutedWrapped("仅本机试听，不触发分娩。需要 Penumbra，映射不可用时跳过播放。音量受游戏音效设置影响。");
        ImGui.SetNextItemWidth(220 * Scale);
        ImGui.Combo("音效", ref audioClip, DebugLabourAudio.Names, DebugLabourAudio.Names.Length);
        ImGui.SetNextItemWidth(220 * Scale);
        ImGui.SliderFloat("试听音量", ref audio.Volume, 0, 100, "%.0f%%", ImGuiSliderFlags.AlwaysClamp);
        ImGui.Checkbox("跟随分娩事件播放", ref audio.Follow);
        Theme.MutedWrapped("开启后自动播放本机宫缩、用力和出生音效，沙盒同样生效。重载后关闭。");
        ImGui.BeginDisabled(audio.Busy || audio.Volume <= 0);
        if (ImGui.Button("Penumbra 映射播放")) audio.Queue(audioClip, audio.Volume / 100);
        ImGui.EndDisabled();
        Theme.MutedWrapped($"映射路径 · {audio.MappedResult}");
        Theme.MutedWrapped($"临时映射 · {audio.MappingState}");
    }

    private static readonly string[] BellyModes = ["自动（按骨架与衣物）", "特殊 · 腹骨＋下脊柱", "普通 · 骨盆＋下脊柱"];

    private void DrawBellyDebug()
    {
        var belly = scene.Belly;
        var rig = belly.Rig;
        var poses = belly.Poses;
        if (ImGui.SmallButton(poses.PreviewLie ? "测试起身" : "测试躺下")) poses.PreviewLie = !poses.PreviewLie;
        ImGui.SameLine();
        if (ImGui.SmallButton("测试抚摸（4.5 秒）")) poses.PreviewRub = true;
        Theme.MutedWrapped($"姿势 · {poses.Status} · 其他玩家躺下 {poses.Others} 人。仅本机预览，不计照护。");
        if (ImGui.TreeNode("新生儿模型测试"))
        {
            var newborn = belly.Newborn;
            DrawNewbornSettings();
            ImGui.BeginDisabled(!settings.ShowNewborn || !newborn.CanPreview || scene.Engine?.InLabour == true);
            var amount = newborn.Preview ?? 0;
            ImGui.SetNextItemWidth(260 * Scale);
            if (ImGui.SliderFloat("预览进度", ref amount, 0, 1, "%.2f", ImGuiSliderFlags.AlwaysClamp))
                newborn.Preview = amount > 0 ? amount : null;
            ImGui.EndDisabled();
            ImGui.SameLine();
            if (ImGui.SmallButton("停止并回收")) newborn.StopRequested = true;
            Theme.MutedWrapped(newborn.Diagnostics);
            Theme.MutedWrapped("站立时也可单独预览模型。建议先测试躺下。模型和尺寸设置会保存，预览不修改分娩进度。");
            ImGui.TreePop();
        }
        var mode = (int)rig.Mode;
        ImGui.SetNextItemWidth(220 * Scale);
        if (ImGui.Combo("骨骼模式", ref mode, BellyModes, BellyModes.Length)) rig.Mode = (BellyMode)mode;
        Theme.MutedWrapped("拖动即可预览，无需开启怀孕。关闭主窗口结束预览并恢复自动选择。特殊模式需通过衣物检测，普通模式限制腰背和臀部位移。");
        if (ImGui.SmallButton("早期##belly")) belly.Preview = .25f;
        ImGui.SameLine();
        if (ImGui.SmallButton("中期##belly")) belly.Preview = .60f;
        ImGui.SameLine();
        if (ImGui.SmallButton("晚期##belly")) belly.Preview = .85f;
        ImGui.SameLine();
        if (ImGui.SmallButton("足月##belly")) belly.Preview = 1;
        ImGui.SameLine();
        if (ImGui.SmallButton("结束预览")) belly.EndPreview();
        var preview = (belly.Preview ?? 1) * 100;
        ImGui.SetNextItemWidth(220 * Scale);
        if (ImGui.SliderFloat("孕期进度", ref preview, 0, 100, "%.0f%%", ImGuiSliderFlags.AlwaysClamp))
            belly.Preview = preview / 100;
        if (ImGui.Checkbox("双胞胎预览（隆起 ×1.25，受最大尺寸限制）", ref belly.PreviewTwins))
            belly.Preview ??= .60f;
        var tuning = belly.PreviewTuning ?? settings.BoneBellyTuning;
        if (DrawBellySliders(ref tuning, out _))
        {
            belly.PreviewTuning = tuning;
            belly.Preview ??= 1;
        }
        if (ImGui.SmallButton("重置预览参数"))
        {
            belly.PreviewTwins = false;
            belly.PreviewTuning = BellyTuning.Default;
            belly.Preview = 1;
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("保存尺寸和方向"))
        {
            settings.BoneBellyTuning = (belly.PreviewTuning ?? settings.BoneBellyTuning).Clamped();
            settings.Save();
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("重新检测衣物"))
        {
            belly.Outfit.Reset();
            belly.Preview ??= 1;
        }
        var bypass = rig.BypassRue;
        if (ImGui.Checkbox("Rue 对照 · 关闭 70% 原生腹型补偿", ref bypass))
        {
            rig.BypassRue = bypass;
            belly.Preview ??= .6f;
        }
        if (ImGui.Checkbox("预览对照 · 保留 SLP 原强度", ref belly.BypassPulse)) belly.Preview ??= 1;
        if (ImGui.Checkbox("测试玩具 · 预览时允许无受方连接", ref belly.TestToy)) belly.Preview ??= 1;
        Theme.MutedWrapped("仅预览生效。测试玩具仍需开启 Slappy 并检测到膨起。结束预览清除对照选项。");
        Theme.MutedText($"孕腹分享 · {scene.PublishedBelly ?? "未发布"}    其他角色已应用 {belly.Peers.Applied} / {belly.Peers.Count}");
        var trace = belly.Trace;
        if (ImGui.SmallButton("重新校准膨起##belly")) rig.Pulses.Reset("手动重新校准");
        if (trace.Running)
        {
            if (ImGui.SmallButton("停止并保存##bellyTrace")) trace.Stop();
            ImGui.SameLine();
            Theme.MutedText($"采集中 {trace.Elapsed:0.0} / 15 秒    {trace.Count} 条");
        }
        else if (trace.Saving) Theme.MutedText("正在打包骨骼采样…");
        else
        {
            if (ImGui.SmallButton("采集 15 秒##bellyTrace")) belly.StartTrace();
            if (trace.FilePath is { } file)
            {
                ImGui.SameLine();
                if (ImGui.SmallButton("复制 ZIP 路径")) ImGui.SetClipboardText(file);
                Theme.MutedWrapped(file);
            }
            else if (trace.Message.Length > 0) Theme.MutedWrapped(trace.Message);
        }
        Theme.MutedWrapped("仅保存本机骨骼、补偿和连接状态，不含角色名。文件保存在插件配置目录的 Diagnostics 文件夹，不会上传。");
        if (BeginLivePanel("##bellyReadings", 24)) DrawBellyReadings(belly, rig);
        ImGui.EndChild();
    }

    private static void DrawBellyReadings(BellyRenderer belly, BellyRig rig)
    {
        var profile = rig.Fit?.Profile;
        var label = profile switch
        {
            BellyProfile.Belly04 => "Belly 04", BellyProfile.Yab => "YAB", BellyProfile.Neo => "Neo",
            BellyProfile.Rue => "Rue", BellyProfile.Eve => "Eve",
            BellyProfile.Generic => "通用自适应", _ => "等待检测"
        };
        Theme.MutedText($"采用曲线  {label}    腹骨检测  {belly.Outfit.Status}");
        if (rig.Analysis?.LowerCoverage is { Following: > 0 } lower)
            Theme.MutedText($"YAS 下腹 · {lower.Reason}    跟随 {lower.Following}    遮挡 {lower.Covered}    接缝风险 {lower.Split}");
        if (profile == BellyProfile.Rue)
        {
            var adj = rig.Adjustment;
            Theme.MutedText($"原生腹型补偿 {(rig.BypassRue ? "关闭" : "70%")}    当前保留 {adj.Retained:P1}    下腹骨前移 {adj.Lower*1000:0.00} mm");
            Theme.MutedText("44% 前保持原形，90% 起与无补偿一致。建议在 50%～70% 对照。");
        }
        if (belly.Outfit.Coverage is { } fit)
            Theme.MutedText($"跟随区域 {fit.Following}    衣物不跟随 {fit.Covered}    皮肤接缝风险 {fit.Split}");
        Theme.MutedText($"{(belly.Preview.HasValue ? "预览" : "跟随存档")} · 曲线进度 {belly.Progress:P0}   {belly.Status}");
        Theme.MutedText($"SLP 膨起 · {belly.PulseGate}    目标保留 {rig.Keep:P0}");
        Theme.MutedText($"SLP 采样 · {rig.Pulses.Status}    连续补偿 {rig.Pulses.Consecutive} 帧    累计 {rig.Pulses.Total} 帧");
        if (rig.Pulses.Sample is { Forward: > 0 } detected && rig.Sample is { } frame)
        {
            var net = Vector3.Distance(frame.Applied.Position, frame.Final.Position) * 1000;
            Theme.MutedText($"腹骨 · 缩放推算前移 {detected.Forward * 1000:0.00} mm    渲染阶段总位移长度 {net:0.00} mm");
        }
        if (rig.Fit?.Special == true)
        {
            var fixedScale = rig.Pulses.BellyBaseline;
            Theme.MutedText(fixedScale == default
                ? $"腹骨校准 · {rig.Pulses.BellyCalibration}"
                : $"腹骨已校准 · 固定缩放 XYZ {fixedScale.X:0.000} / {fixedScale.Y:0.000} / {fixedScale.Z:0.000}");
        }
        var basis = rig.Pulses.SpineBaseline;
        if (basis != default)
            Theme.MutedText($"下脊柱 · 固定缩放 XYZ {basis.X:0.000} / {basis.Y:0.000} / {basis.Z:0.000}");
        var pulse = rig.Compensation;
        Theme.MutedText(rig.ObserveOnly ? "预览对照 · 保留原强度" : pulse == default || !rig.Pending ? "未补偿 · 等待可识别的膨起"
            : $"上一帧估算 · {(pulse.Spine ? "下脊柱" : "腹骨")}    缩放增量峰值 {Math.Max(pulse.Gain.X, Math.Max(pulse.Gain.Y, pulse.Gain.Z)):P1}    抵消前移 {pulse.Forward * (1 - rig.Keep) * 1000:0.0} mm");
        Theme.MutedText($"Hook ×{belly.Hooks}   {belly.Order}");
        Theme.MutedText($"采用 {rig.Name}（{rig.Count} 根）   应用 {rig.Frames}   恢复 {rig.Recoveries}   跳过 {rig.Skips}");
        if (rig.Bound)
            Theme.MutedText($"腹骨 {(rig.HasBulge ? "有" : "无")}    骨盆 {(rig.HasHip ? "有" : "无")}    脊柱 {(rig.HasSpine ? "有" : "无")}");
        if (rig.Sample is { } sample)
        {
            var adj = rig.Adjustment;
            var e = adj.Estimate;
            Theme.MutedText($"基础模型预估上界（mm）  后背 {e.Back:0.00}   腰臀交界 {e.Waist:0.00}   臀部 {e.Seat:0.00}");
            if (rig.Fit is { Profile: BellyProfile.Generic, Special: false, Sparse: false })
                Theme.MutedText("普通骨架 · 满期默认目标为特殊骨架中腹的 80%    后背 / 腰 / 臀上限 7 / 7 / 9 mm");
            var limited = rig.Fit is { Profile: BellyProfile.Generic, Special: true, MainWeights: var weights } && weights == default ? "下脊柱" : "整体";
            Theme.MutedText($"大腿 {e.Leg:0.00}   胸部 {e.Chest:0.00}   {limited}保留 {adj.Limit:P0}   不含 SLP / C+");
            Theme.MutedText($"{(rig.Fit?.Special == true ? "腹骨" : "骨盆")}前后缩放 +{adj.Main.Gain.Z:P1}   前移 {adj.Main.Offset.Z * 1000:0.00} mm");
            Theme.MutedText($"下脊柱横向 +{adj.Spine.Gain.X:P1}   前后 +{adj.Spine.Gain.Z:P1}   前移 {adj.Spine.Offset.Z * 1000:0.00} mm");
            if (rig.Fit?.Sparse == true) Theme.MutedText("模型采样不足，采用保守参数，普通模式不移动骨盆");
            static string V(Vector3 v) => $"{v.X:0.000} / {v.Y:0.000} / {v.Z:0.000}";
            Theme.MutedText($"缩放 XYZ   读取 {V(rig.Current.Scale)}   恢复 {rig.Restored} 项");
            Theme.MutedText($"基础 {V(sample.Original.Scale)}    Corr {V(sample.Applied.Scale)}");
            Theme.MutedText($"渲染返回 {V(sample.Final.Scale)}    写入位移 {Vector3.Distance(sample.Applied.Position, sample.Original.Position)*1000:0.0} mm");
        }
    }

#endif
    public override void OnClose()
    {
        HelpLinks.DropRequest();
        TourService.Current?.End();
        scene.Belly.Newborn.Preview = null;
#if DEBUG
        scene.PreviewPeer = null;
        scene.Belly.EndPreview();
        scene.Belly.Rig.Mode = BellyMode.Auto;
#endif
        base.OnClose();
    }

#if DEBUG
    private ProfileSetup? debugProfileSource;
    private int debugDifficulty, debugDecay;
    private string? debugPersonality;
    private readonly string?[] debugTraits = new string?[PersonaCatalog.MaxTraits];

    private void DrawLockedProfile(SceneEngine engine)
    {
        var save = engine.Save;
        if (save.Setup is not { } setup)
        {
            Theme.MutedText("请先完成角色资料设置。");
            return;
        }

        // Keep edits separate from the save, and never carry them across characters or resets.
        if (debugProfileSource != setup)
        {
            debugProfileSource = setup;
            debugDifficulty = (int)setup.Difficulty;
            debugDecay = (int)setup.Decay;
            debugPersonality = setup.Personality;
            for (var i = 0; i < debugTraits.Length; i++) debugTraits[i] = setup.Traits.ElementAtOrDefault(i);
        }

        ImGui.TextUnformatted("难度");
        Theme.Choice("debugDifficulty", WelcomeWindow.DifficultyNames, ref debugDifficulty);
        Theme.MutedText(ProfileSetup.Describe((Difficulty)debugDifficulty));
        ImGui.TextUnformatted("衰减");
        Theme.Choice("debugDecay", WelcomeWindow.DecayNames, ref debugDecay);
        Theme.MutedWrapped(ProfileSetup.Describe((DecayMode)debugDecay));

        if (ImGui.BeginCombo("性格##debug", PersonaCatalog.FindPersonality(debugPersonality)?.Name ?? "请选择"))
        {
            foreach (var p in PersonaCatalog.Personalities)
                if (ImGui.Selectable(p.Name, p.Id == debugPersonality)) debugPersonality = p.Id;
            ImGui.EndCombo();
        }
        if (PersonaCatalog.FindPersonality(debugPersonality) is { } personality)
            Theme.MutedWrapped(personality.Upside.Length == 0 ? "无加成，无惩罚" : $"{personality.Upside}。{personality.Downside}。");

        for (var i = 0; i < PersonaCatalog.MaxTraits; i++)
        {
            var selected = PersonaCatalog.FindTrait(debugTraits[i]);
            if (ImGui.BeginCombo($"特质 {i + 1}##debug", selected?.Name ?? "无"))
            {
                if (ImGui.Selectable("无", selected is null)) debugTraits[i] = null;
                foreach (var t in PersonaCatalog.Traits)
                {
                    if (t.Id != selected?.Id && debugTraits.Contains(t.Id)) continue;
                    if (ImGui.Selectable(t.Name, t.Id == selected?.Id)) debugTraits[i] = t.Id;
                }
                ImGui.EndCombo();
            }
            if (selected is null) continue;
            Theme.MutedWrapped($"{selected.UpsideFor(!scene.UseCummy)}。{selected.Downside}。");
            if (!PersonaBook.IsActive(save, selected))
                ImGui.TextColored(Theme.Warning, selected.Role == ItemRole.Carry ? "需开启可怀孕角色" : "需开启可使人受孕角色");
        }

        var traits = debugTraits.OfType<string>().ToList();
        var changed = debugDifficulty != (int)setup.Difficulty || debugDecay != (int)setup.Decay
            || debugPersonality != setup.Personality || !traits.SequenceEqual(setup.Traits);
        var refusal = PersonaBook.Refusal(debugPersonality, traits);
        if (refusal != null) ImGui.TextColored(Theme.Warning, refusal);
        ImGui.BeginDisabled(!changed || refusal != null);
        if (ImGui.Button("应用并保存##debugProfile"))
        {
            // A shorter grace period must not retroactively charge days under the old rule.
            if (setup.Decay != (DecayMode)debugDecay) save.FadedThroughUtc = DateTime.UtcNow;
            setup.Difficulty = (Difficulty)debugDifficulty;
            setup.Decay = (DecayMode)debugDecay;
            setup.Personality = debugPersonality;
            setup.Traits = traits;
            engine.Flush();
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("撤销修改##debugProfile")) debugProfileSource = null;
    }

    private void DrawSlappyDps(SceneEngine engine)
    {
        var now = DateTime.UtcNow;
        var links = scene.DebugSlappyLinks;
        var dps = scene.DebugSlappyPartner;
        var counting = engine.CountingSlappyDps;
        Theme.MutedWrapped("自动联动 · " + scene.IntegrationStatus);
        var result = !scene.UseSlappy ? scene.IntegrationName : !acts.File.CountSlappyDps ? "DPS 计数关闭"
            : links is null ? "无 DPS 连接"
            : dps is null ? "未匹配搭档"
            : counting ? engine.IsSolo ? "单人 DPS · 50%" : dps.Value.PositiveSpeed ? "双人 DPS · 100%" : "双人 DPS · 50%"
            : engine.IsVerified ? "普通动作计时中"
            : dps is { Partner: null, PositiveSpeed: false } ? "单人速度无效或为零"
            : SceneCheck.Describe(engine.Status.Failure);
        Theme.Pill(result, counting ? Theme.Good : Theme.Warning);
        Theme.NextPill(scene.UseSlappy && settings.SlappyCumOnClimax ? "高潮联动开启" : "高潮联动关闭", Theme.VioletSoft);
        var retryReason = engine.Retrying switch
        {
            SignalLoss.EmptyPairs => "Live.Pairs 为空",
            SignalLoss.SlappyError => "Slappy IPC 异常",
            SignalLoss.PartnerTag => "搭档 Corr 标签缺失",
            _ => null,
        };
        var retry = retryReason is null ? $"最近重试　{engine.LastRetry}"
            : $"重试中　{retryReason}　{engine.TrackedPartner ?? "单人"}　连续 {engine.RetrySamples} 次　剩余 {engine.RetrySecondsLeft(now):0.0} 秒　收益暂停，不补发";
        Theme.MutedWrapped(retry);
        Theme.MutedWrapped(scene.DebugSlappyStatus);
        var ipc = scene.DebugSlappyIpc;
        Theme.MutedWrapped(ipc.Report);
        var surface = engine.Coverage is { } skin
            ? $"体表快照（只读反射）　液滴 {skin.Blobs} ＋ 液丝 {skin.Strands} × 4 ＝ {skin.Score} · {skin.Label}"
            : "体表快照不可用，回退到 Heart.State";
        if (ImGui.SmallButton("复制 SLP 诊断"))
            ImGui.SetClipboardText($"{scene.IntegrationStatus}\n{surface}\n{scene.DebugSlappyStatus}\n{retry}\n{ipc.Report}\n最近连接变化\n{ipc.History}");
        ImGui.SameLine();
        if (ImGui.TreeNode("最近连接变化"))
        {
            Theme.MutedWrapped(ipc.History);
            ImGui.TreePop();
        }
        DrawSlappyLinks(showMatch: true);
        if (dps?.Partner is { } peer)
            Theme.MutedWrapped($"DPS 匹配　{peer.Player.Key}　" + (dps.Value.Untagged ? "无 Corr 标签" : $"等级 {peer.Tag.Level}"));
        Theme.MutedWrapped("自动 DPS　" + (!scene.UseSlappy || !settings.StartSlappyLinks ? "关闭" : scene.AutoLinkStatus));
        if (scene.UseSlappy)
        {
            Theme.MutedWrapped($"SLP 射精事件（只读反射）　{scene.DebugShotStatus}");
            Theme.MutedWrapped($"填充检测　{engine.SlappyFillStatus}");
            Theme.MutedWrapped($"上次判定　{engine.SlappyEventStatus}");
            Theme.MutedWrapped(surface);
            if (ImGui.TreeNode("覆盖成就与接触计时"))
            {
                Theme.MutedWrapped($"{scene.DebugSurfaceStatus}　{engine.SurfaceStatus}　60 秒内 {engine.RecentCoats}/3 次");
                if (engine.Status.Partner is { } partner)
                    Theme.MutedWrapped($"当前搭档覆盖经验冷却 {engine.SurfaceCooldown(partner.Key, DateTime.UtcNow):0} 秒");
                if (engine.Coverage is { Regions: { } regions } mapped)
                {
                    Theme.MutedWrapped($"面部 {mapped.Face}/15 分　经验档位 {mapped.BonusTier(ModifierBook.For(engine.Save))}/5");
                    string Mark(SkinRegion part, string label) => (regions.HasFlag(part) ? "✓ " : "· ") + label;
                    Theme.MutedWrapped(string.Join("　", Mark(SkinRegion.Face, "面部"), Mark(SkinRegion.Torso, "躯干"),
                        Mark(SkinRegion.LeftArm, "左臂"), Mark(SkinRegion.RightArm, "右臂"),
                        Mark(SkinRegion.LeftLeg, "左腿"), Mark(SkinRegion.RightLeg, "右腿")));
                }
                else Theme.MutedWrapped("无体表快照或未能定位附着区域");
                Theme.MutedWrapped($"深度门槛 {SlappyDepth.DeepCm:0} cm，缺少读数时按骨骼 80%　{scene.DebugGoalDepth}");
                ImGui.TreePop();
            }
            Theme.MutedWrapped($"体液状态　{engine.SlappyFluidStatus}　经验加成 +{engine.FluidBonus.Factor - 1:0.##%}");
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("体表覆盖值 1 / 10 / 25 / 50 / 100 分别对应 3% / 6% / 9% / 12% / 15%。体内按 Heart.Fill 各部位余量计算。0～50 单位线性增长，默认前穴 0～12%、后穴 0～10.5%。排出中仍有余量就算填充。缺少有效读数时回退到 Heart.State 的标志值 8。旧版只有标记时固定 +9%。");
            if (engine.SlappyMarked) Theme.MutedWrapped(FluidDetails(engine.FluidBonus));
        }

        DrawSlappyContact(engine);
        var act = scene.DebugDetectedAct ?? (acts.IsScanning ? "正在扫描模组" :
            detector.Excluded is not null ? "动作已排除" : "未匹配已勾选的动作");
        if (counting) Theme.MutedWrapped($"DPS 动作显示　{scene.DpsAnimation ?? "未识别"}");
        Theme.MutedWrapped($"普通动作　{act}");
        if (scene.DebugDetectedAct is null && detector.NotServed is { } reason && ImGui.TreeNode("动作匹配详情"))
        {
            Theme.MutedWrapped(reason);
            ImGui.TreePop();
        }
        if (engine.VerificationSecondsLeft(now) is { } wait)
            Theme.MutedWrapped($"连续动作验证中，距首次结算 {wait:0.0} 秒");
        else if (engine.IsVerified)
            Theme.MutedWrapped($"最近结算 {engine.LastRewardXp:0.###} XP　上个完整周期 {engine.Status.LastTickXp:0.##} XP　兴奋度 {engine.Save.Arousal:0.###}");
        if (engine.IsSolo || links?.SelfLinked == true)
        {
            var left = (int)engine.SoloSecondsLeft(now);
            Theme.MutedWrapped($"今日单人额度剩余 {left / 60}:{left % 60:00}（{(engine.IsSolo ? "使用中" : "未使用")}）");
        }
        if (!settings.SlappyCumOnClimax) return;
        var eta = engine.SecondsToFull(now);
        var until = engine.SlappySecondsLeft(now);
        var current = scene.DebugWarmupSent ? "已提交预热"
            : engine.Finish.Phase == FinishPhase.Waiting ? "等待双方就绪及满值预测"
            : dps is null ? "无匹配的 DPS 连接"
            : until is > 0 ? $"距预计结算 {until:0.0} 秒" : "无预热计划";
        Theme.MutedWrapped($"预计满值 {(eta is null ? "未知" : $"{eta:0.0} 秒")}　预热　{current}");
        if (scene.DebugHeartState is { } mask)
            Theme.MutedWrapped($"Heart.State = {mask}　大爱心 {((mask & 1) != 0 ? "可用" : "不可用")}　自身释放 {((mask & 2) != 0 ? "可用" : "不可用")}");
        Theme.MutedWrapped($"上次请求　{scene.DebugSlappyPress}");
    }

    private void DrawSlappyLinks(bool showMatch)
    {
        foreach (var link in scene.DisplayLinks)
            if (link.Target.Opening != null)
                Theme.MutedWrapped($"SLP 深度（只读反射）　{link.Direction}　" +
                    (scene.DepthCm(link) is { } cm ? $"{cm:0.0} cm" : "无唯一读数，尝试骨骼检测"));
        if (scene.DebugSlappyLinks is { } links)
        {
            foreach (var spot in links.SelfSpots)
                DrawSlappyLink("自己 → 自己", spot);
            foreach (var index in links.Partners.Order())
            {
                if (links.ForPartner(index) is not { } targets) continue;
                if (showMatch)
                {
                    var label = scene.DebugSlappyMatches.GetValueOrDefault(index, "未在附近找到该玩家角色");
                    Theme.MutedWrapped($"#{index}　{label}");
                }
                foreach (var link in targets.Links)
                    DrawSlappyLink(link.Entering ? $"自己 → #{index}" : $"#{index} → 自己", link.Spot);
            }
        }
    }

    private static void DrawSlappyLink(string direction, int spot)
    {
        var part = SlappyTarget.PartName(spot);
        ImGui.TextColored(Theme.PinkSoft, $"Live.Pairs　{direction}　{part}（Spot {spot}）");
    }

    private void DrawSlappyContact(SceneEngine engine)
    {
        if (!engine.IsVerified || engine.IsSolo)
        {
            Theme.MutedWrapped(engine.IsSolo ? "骨骼检测　单人场景不测深度" : "骨骼检测　等待双人场景验证");
            return;
        }
        Theme.MutedWrapped($"入口定位　{scene.FitStatus}");
        var targets = scene.DebugContactTargets;
        var filtered = targets is { HasOpening: true };
        var state = scene.Contact;
        var partner = engine.Status.Partner?.Name;
        if (filtered && scene.DebugRawContact is { } raw)
        {
            var matches = targets!.Links.Any(x => x.Matches(raw));
            Theme.Pill(matches ? "方向和部位一致" : "骨骼与 IPC 不一致", matches ? Theme.Good : Theme.Warning);
            Theme.MutedWrapped($"骨骼独立检测　{ContactText.Describe(raw, partner)}　深度 {raw.Depth:P0}");
        }
        var reading = state.Contact is { } hit
            ? $"{ContactText.Describe(hit, partner)}　深度 {hit.Depth:P0}　{state.Strokes:0.#} 次/分钟"
            : (state.Readable ? "未测到接触" : "骨骼不可读") + "，深度和频率未知";
        var source = state.Contact?.BorrowedFrom is { } other ? $"SLP 纠正部位，借用{Zh.Part(other)}骨骼估算"
            : state.Contact?.Estimated == true ? "SLP 指定部位，骨盆或备用骨骼估算"
            : filtered ? "SLP 指定部位" : "骨骼";
        Theme.MutedWrapped($"采用结果（{source}）　{reading}");
    }

    // ── 插件 API 自检 ────────────────────────────────────────────────

    /// Corruption's own client file, used as another plugin would, so the gates and the client are checked together.
    private CorruptionIpcClient.CorruptionIpc? apiClient;
    private readonly List<string> apiEvents = [];
    private string apiLastWrite = "";
    private float apiBreedFactor = 1;

    /// Drops the self-test's client, so its event subscriptions end with the plugin.
    public void DisposeDebug() => apiClient?.Dispose();

    private void LogApiEvent(string line)
    {
        apiEvents.Add($"{DateTime.Now:HH:mm:ss} {line}");
        if (apiEvents.Count > 14) apiEvents.RemoveAt(0);
    }

    private CorruptionIpcClient.CorruptionIpc ApiClient()
    {
        if (apiClient is not null) return apiClient;
        var c = new CorruptionIpcClient.CorruptionIpc(Plugin.PluginInterface);
        c.Ready += () => LogApiEvent("Ready");
        c.Climax += () => LogApiEvent("Climax");
        c.PartnerClimax += (n, w) => LogApiEvent($"PartnerClimax {n}@{w}");
        c.SceneStarted += (n, w, solo) => LogApiEvent($"SceneStarted {n}@{w} solo={solo}");
        c.SceneEnded += (sec, xp) => LogApiEvent($"SceneEnded {sec:0}s {xp:0} XP");
        c.LevelUp += l => LogApiEvent($"LevelUp {l}");
        c.CyclePhaseChanged += p => LogApiEvent($"CyclePhaseChanged {p}");
        c.Conceived += (n, w, src) => LogApiEvent($"Conceived {n}@{w} via {src}");
        c.TrimesterChanged += t => LogApiEvent($"TrimesterChanged {t}");
        c.Birth += (n, w) => LogApiEvent($"Birth {n}@{w}");
        c.RecoveryEnded += () => LogApiEvent("RecoveryEnded");
        c.ArousalChanged += a => LogApiEvent($"ArousalChanged {a}");
        c.StateChanged += () => LogApiEvent("StateChanged");
        return apiClient = c;
    }

    private void DrawApiSelfTest()
    {
        var c = ApiClient();
        Theme.MutedText($"API 版本 {c.ApiVersion()}，可用状态 {(c.IsAvailable ? "是" : "否")}");
        Theme.MutedWrapped(c.GetProfile().ToString());
        Theme.MutedWrapped(c.GetArousal().ToString());
        Theme.MutedWrapped(c.GetScene().ToString());
        Theme.MutedWrapped(c.GetBond().ToString());
        Theme.MutedWrapped(c.GetCycle().ToString());
        Theme.MutedWrapped(c.GetPregnancy().ToString());
        Theme.MutedText($"分娩次数：{c.GetBirths().Count}");
        foreach (var n in c.GetNearby()) Theme.MutedWrapped(n.ToString());

        var target = Plugin.TargetManager.Target as IPlayerCharacter;
        var (name, world) = target is null ? ("", "") : (target.Name.TextValue, target.HomeWorld.Value.Name.ExtractText());
        ImGui.SetNextItemWidth(120 * ImGuiHelpers.GlobalScale);
        ImGui.SliderFloat("概率倍率##apiFactor", ref apiBreedFactor, 0.25f, 3f, "×%.2f");
        if (target is not null) Theme.MutedText($"与 {name} 的受孕概率：{c.BreedChance(name, world, apiBreedFactor):P1}");
        if (ImGui.Button("让目标使我受孕") && target is not null) apiLastWrite = $"Breed: {c.Breed(name, world, "Self-test", apiBreedFactor)}";
        ImGui.SameLine();
        if (ImGui.Button("兴奋度 +10")) apiLastWrite = $"AddArousal: {c.AddArousal(10, "Self-test")}";
        ImGui.SameLine();
        if (ImGui.Button("兴奋度 -10")) apiLastWrite = $"AddArousal: {c.AddArousal(-10, "Self-test")}";
        ImGui.SameLine();
        if (ImGui.Button("高潮")) apiLastWrite = $"Climax: {c.RequestClimax("Self-test")}";
        var forced = c.GetForceCreampie();
        if (ImGui.Checkbox("我高潮时总是内射##apiForce", ref forced))
            apiLastWrite = $"SetForceCreampie: {c.SetForceCreampie("Self-test", forced)}";
        if (apiLastWrite.Length > 0) Theme.MutedText(apiLastWrite);
        Theme.MutedText("事件记录：");
        foreach (var line in apiEvents) Theme.MutedText(line);
    }

    // ── Status icon browser ─────────────────────────────────────────────────

    /// Every game status with an icon, one entry per icon: (icon, name). Read once.
    private List<(uint Icon, string Name)>? statusIcons;
    private string iconSearch = "";
    private string? lastIconPrefix;
    private List<(uint Icon, string Name)> iconMatches = [];
    private uint pickedIcon;

    // Finds game status icons by name, for pinning the Moodles icons of the cum statuses. Click one to copy its id.
    /// Search by icon ID prefix. Localized names are only used for tooltips.
    private void DrawStatusIconBrowser(SceneEngine engine)
    {
        // statusIcons ??= Plugin.DataManager.GetExcelSheet<Status>(ClientLanguage.English)
        // .Where(r => r.Icon != 0 && !r.Name.IsEmpty)
        // .Select(r => (r.Icon, Name: r.Name.ExtractText()))
        // .DistinctBy(r => r.Icon)
        // .ToList();
        statusIcons ??= Plugin.DataManager.GetExcelSheet<Status>()
            .Where(r => r.Icon != 0)
            .DistinctBy(r => r.Icon)
            .OrderBy(r => r.Icon)
            .Select(r => (r.Icon, Name: r.Name.ExtractText()))
            .ToList();
        ImGui.SetNextItemWidth(220 * Scale);
        // ImGui.InputTextWithHint("##iconSearch", "Search by status name", ref iconSearch, 64);
        ImGui.InputTextWithHint("##iconSearch", "按图标 ID 搜索", ref iconSearch, 10);
        ImGui.SameLine();
        Theme.MutedText(pickedIcon == 0 ? "点击图标选择并复制 ID。" : $"已选择 {pickedIcon}，ID 已复制。");
        if (pickedIcon != 0)
        {
            ImGui.BeginDisabled(PreviewBlocked(engine) != null);
            if (ImGui.Button(scene.UseSlappy ? "预览体表覆盖状态" : "预览体表层数状态"))
                PreviewMoodle(MoodleKind.Marked, 3, (int)pickedIcon);
            ImGui.SameLine();
            if (ImGui.Button("预览内射状态"))
                PreviewMoodle(MoodleKind.Dripping, MoodlesPlan.DrippingPussy, (int)pickedIcon);
            ImGui.EndDisabled();
            Theme.MutedWrapped(PreviewBlocked(engine) ?? previewMessage ?? "临时状态持续 4 秒，同步玩家可能看到。");
        }
        // if (iconSearch.Trim().Length < 2)
        // {
        // Theme.MutedText("Type at least two letters.");
        // return;
        // }
        // var matches = statusIcons.Where(s => s.Name.Contains(iconSearch.Trim(), StringComparison.OrdinalIgnoreCase)).Take(200).ToList();
        var prefix = iconSearch.Trim();
        if (prefix.Length < 2 || !prefix.All(char.IsAsciiDigit))
        {
            Theme.MutedText("请至少输入两位数字。");
            return;
        }
        if (prefix != lastIconPrefix)
        {
            lastIconPrefix = prefix;
            iconMatches = statusIcons.Where(s => s.Icon.ToString().StartsWith(prefix, StringComparison.Ordinal))
                .Take(200).ToList();
        }
        var matches = iconMatches;
        Theme.MutedText(matches.Count == 200 ? "仅显示前 200 条匹配结果。" : $"{matches.Count} 条匹配结果。");
        var size = new Vector2(32 * Scale, 42 * Scale);
        var perRow = Math.Max(1, (int)(ImGui.GetContentRegionAvail().X / (size.X + ImGui.GetStyle().ItemSpacing.X)));
        for (var i = 0; i < matches.Count; i++)
        {
            var (icon, name) = matches[i];
            if (i % perRow != 0) ImGui.SameLine();
            var wrap = Plugin.TextureProvider.GetFromGameIcon(new GameIconLookup(icon)).GetWrapOrEmpty();
            ImGui.PushID((int)icon);
            if (ImGui.ImageButton(wrap.Handle, size with { Y = size.X * wrap.Height / Math.Max(1, wrap.Width) }))
            {
                pickedIcon = icon;
                ImGui.SetClipboardText(icon.ToString());
            }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"{name}\n图标 ID：{icon}");
            ImGui.PopID();
        }
    }

    /// What the in-game spike needs: raw pose state, and what Penumbra serves for the current pose.
    private void DrawDetectionSpike()
    {
        var me = Plugin.ObjectTable.LocalPlayer;
        var pose = PoseReader.Read(me);
        var race = PoseReader.RaceCode(me);
        Theme.MutedText($"自己：{PoseReader.Describe(me)}；姿势 {pose?.ToString() ?? "无"}；种族 {race ?? "?"}; {DescribeRace(me)}");
        var target = Plugin.TargetManager.Target as IPlayerCharacter;
        Theme.MutedText($"目标：{(target is null ? "无" : $"{PoseReader.Describe(target)}；姿势 {PoseReader.Read(target)?.ToString() ?? "无"}; {DescribeRace(target)}")}");
        var foundTarget = false;
        foreach (var view in scene.Nearby)
        {
            var selected = target is not null && view.Player.Matches(target.Name.TextValue, target.HomeWorld.Value.Name.ExtractText());
            var partner = scene.Engine?.Status.Partner?.Key == view.Player.Key;
            if (!selected && !partner) continue;
            foundTarget |= selected;
            var observed = view.AnimLocked ? "AnimLock" : view.Pose?.ToString() ?? "无";
            var result = !partner ? "未选为双人搭档"
                : scene.Engine!.CountingSlappyDps ? "DPS 独立判定"
                : scene.Engine.Status.SkippedPartnerPose ? "AnimLock，已跳过姿势校验"
                : view.Tag.Paused ? "对方已暂停"
                : view.Tag.Pose is null ? "未上报有效动作"
                : SceneCheck.Describe(scene.Engine.Status.Failure);
            Theme.MutedWrapped($"{(partner ? "搭档" : "目标")} {view.Player.Name}　上报 {view.Tag.Pose?.ToString() ?? "无"}　本机 {observed}　{result}");
        }
        if (target is not null && !foundTarget) Theme.MutedText("目标未进入附近搭档列表，无法核对动作上报。");
        if (scene.DebugSlappyLinks is null) Theme.MutedWrapped($"Slappy　{scene.DebugSlappyStatus}");
        else DrawSlappyLinks(showMatch: false);
        if (scene.Engine is { } engine) DrawSlappyContact(engine);
        if (scene.Contact.Contact is not null)
            Theme.MutedText($"骨骼速度 {scene.Contact.Speed:0.00}　检测耗时 {scene.ContactCost:0.000} 毫秒/次");
        Theme.MutedText($"同步信号：{scene.DebugOwnSignal?.Format() ?? "无"}；倒计时状态 {(scene.Engine?.Finish.Phase switch { FinishPhase.Asking => "已邀请", FinishPhase.Asked => "收到邀请", FinishPhase.Counting => "倒计时中", FinishPhase.Waiting => "等待就绪", _ => "空闲" })}");
        Theme.MutedText($"落点标签：{scene.DebugOwnLanding?.Format() ?? "无"}；选择器 {(scene.Engine?.Picker is { } pick ? $"已打开，{pick.Spots.Count} 个落点" : "已关闭")}");
        var nonLooping = acts.Candidates.Count(c => c.Pose is null);
        Theme.MutedWrapped($"名牌：{plateRenderer.Diagnostics}");
        Theme.MutedText($"候选动作：{acts.Candidates.Count}，其中 {nonLooping} 个非循环。手动勾选：{acts.File.Mods.Count}，自动计入文件夹：{acts.File.AutoFolders.Count}。");

        if (ImGui.Button("分析当前姿势") && pose is { } current)
        {
            debugDump = string.Join("\n", detector.Explain(current, race).DefaultIfEmpty("当前姿势没有候选动作。"));
            Plugin.Log.Information($"Corruption 检测详情：\n{debugDump}");
        }
        ImGui.SameLine();
        if (ImGui.Button("记录非循环候选动作"))
        {
            foreach (var candidate in acts.Candidates.Where(c => c.Pose is null))
                Plugin.Log.Information($"非循环：{candidate.ModName} / {candidate.Group} / {candidate.Option}: {candidate.Trigger}");
        }
        if (debugDump.Length > 0)
        {
            ImGui.BeginChild("##dump", new Vector2(0, 120 * Scale), true, ImGuiWindowFlags.HorizontalScrollbar);
            ImGui.TextUnformatted(debugDump);
            ImGui.EndChild();
        }
    }

    private static string DescribeRace(IPlayerCharacter? player)
        => player is null ? "" : $"显示种族 {PoseReader.DrawnRace(player)?.ToString() ?? "?"}，原始种族 {PoseReader.OwnRace(player)}: {(PoseReader.ExclusionOf(player) switch { Exclusion.Lalafell => "拉拉菲尔族", Exclusion.Unreadable => "无法读取", _ => "允许" })}";

    private void DrawSimulator(SceneEngine engine)
    {
        var active = scene.DebugPartnerActive;
        if (ImGui.Checkbox("模拟玩家在场", ref active)) scene.DebugPartnerActive = active;
        if (!active) return;

        var distance = scene.DebugDistance;
        ImGui.SetNextItemWidth(160 * Scale);
        if (ImGui.SliderFloat("距离", ref distance, 0, 15, "%.1f y")) scene.DebugDistance = distance;

        var tag = scene.DebugTag;
        var playing = tag.Pose is not null;
        if (ImGui.Checkbox("正在播放动作", ref playing)) tag = tag with { Pose = playing ? new PoseKey(50, 0) : null };
        ImGui.SameLine();
        var paused = tag.Paused;
        if (ImGui.Checkbox("已暂停", ref paused)) tag = tag with { Paused = paused };
        var bump = scene.DebugBump.HasValue;
        if (ImGui.Checkbox("模拟搭档已确认怀孕", ref bump)) scene.DebugBump = bump ? new BumpTag(0, 0, false) : null;
        if (engine.SelfKey is { } self && ImGui.SmallButton("模拟搭档请求抚摸我的孕腹"))
            scene.DebugRub = new RubTag(BondHashes.Of(self), (scene.DebugRub?.Count ?? 0) % RubTag.MaxCount + 1);
        if (engine.SelfKey is { } recipient && ImGui.SmallButton("模拟搭档请求帮我排乳"))
            scene.DebugMilk = new MilkTag(BondHashes.Of(recipient), (scene.DebugMilk?.Count ?? 0) % MilkTag.MaxCount + 1);
        var milkReady = scene.DebugKin.HasValue;
        if (ImGui.Checkbox("模拟搭档乳汁已满", ref milkReady)) scene.DebugKin = milkReady ? KinTag.Of(1, 0, 0, 0, KinTag.MilkFull) : null;
        if (scene.DebugKin is { } kin)
        {
            if (ImGui.SmallButton("请求帮模拟搭档排乳") && engine.MilkOther(DateTime.UtcNow,
                new PeerRecord { Name = SceneService.DebugName, World = SceneService.DebugWorld }) is { } milkReason) Notifier.Info(milkReason);
            ImGui.SameLine();
            if (ImGui.SmallButton("模拟搭档排乳")) scene.DebugKin = kin with { Milkings = kin.Milkings + 1 };
        }
        if (scene.DebugBump is { } current)
        {
            if (ImGui.SmallButton("模拟搭档胎动")) scene.DebugBump = current with { Kicks = current.Kicks + 1 };
            if (ImGui.SmallButton("请求抚摸模拟搭档") && engine.RubOther(DateTime.UtcNow,
                new PeerRecord { Name = SceneService.DebugName, World = SceneService.DebugWorld }) is { } reason) Notifier.Info(reason);
            ImGui.SameLine();
            if (ImGui.SmallButton("模拟对方接受")) scene.DebugBump = current with { Rubs = current.Rubs + 1 };
        }
        var staged = scene.DebugOnStage;
        if (ImGui.Checkbox("模拟观看搭档表演", ref staged)) scene.DebugOnStage = staged;
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("勾选正在播放动作，距离不超过 15 星码，本人未参与有效场景时可测试旁观收益。");
        var locked = scene.DebugPartnerAnimLocked;
        if (ImGui.Checkbox("本机看到搭档为 AnimLock", ref locked)) scene.DebugPartnerAnimLocked = locked;
        ImGui.SetNextItemWidth(160 * Scale);
        var level = tag.Level;
        if (ImGui.SliderInt("等级", ref level, 1, 100)) tag = tag with { Level = level };
        if (ImGui.Button("高潮##simulator")) tag = tag with { ClimaxCount = tag.ClimaxCount + 1, Arousal = 20 };
        ImGui.SameLine();
        if (ImGui.Button("通过 Cummy 给自己添加一层")) scene.DebugLayerMe();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("通过 Cummy API 3 在随机部位实际添加一层，不获得经验。要测试经验收益，请点击模拟搭档的“高潮”按钮。");
        ImGui.SameLine();
        if (ImGui.Button("从目标位置测试落点")) scene.DebugAimFromTarget();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("显示自己身上离目标生殖器最近的部位，预测对方高潮时的落点。仅预览，不添加涂层。");
        scene.DebugTag = tag;
        DrawSimulatedSignal(engine);
        DrawSimulatedLanding(engine);

        if (ImGui.Button("兴奋度 +10##simulator")) engine.DebugSetArousal(Math.Min(99, engine.Save.Arousal + 10), DateTime.UtcNow);
        ImGui.SameLine();
        if (ImGui.Button($"升至 {balance.LevelCap} 级")) engine.DebugSetLevel(balance.LevelCap);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("用于测试转生，会修改真实存档。");
        DrawSimulatedExtra(engine);

        Theme.MutedText($"状态：{SceneCheck.Describe(engine.Status.Failure)}；上个完整周期 {engine.Status.LastTickXp:0.##} XP");
        foreach (var line in scene.DebugMessages) Theme.MutedText(line);
    }

    /// The simulated player climaxes with their picker, and picks a moment later, as their landing tag would say.
    private void DrawSimulatedLanding(SceneEngine engine)
    {
        if (engine.SelfKey is not { } key) return;
        ImGui.TextUnformatted("高潮并选择落点：");
        foreach (var spot in new[] { "mo", "ch", "bt", CreampieAim.Pussy, CreampieAim.Ass, LandingTag.ByItself })
        {
            ImGui.SameLine();
            if (!ImGui.SmallButton(spot)) continue;
            var count = scene.DebugTag.ClimaxCount + 1;
            scene.DebugTag = scene.DebugTag with { ClimaxCount = count, Arousal = 20 };
            scene.DebugLanding = new LandingTag(BondHashes.Of(key), count, spot);
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("旧版客户端"))
        {
            scene.DebugTag = scene.DebugTag with { ClimaxCount = scene.DebugTag.ClimaxCount + 1, Arousal = 20 };
            scene.DebugLanding = null;
        }
    }

    private int simulatedAsk;

    /// What the simulated player says about finishing together, as their signal tag would.
    private void DrawSimulatedSignal(SceneEngine engine)
    {
        if (engine.SelfKey is not { } key) return;
        var signal = scene.DebugSignal ?? new SignalTag(BondHashes.Of(key), false, SignalState.None, 0, 0);
        var now = DateTime.UtcNow;
        var close = signal.Close;
        if (ImGui.Checkbox("即将高潮##simulated", ref close)) signal = signal with { Close = close };
        ImGui.SameLine();
        if (ImGui.Button("邀请 20 秒后同步高潮")) signal = signal with { State = SignalState.Ask, Ask = ++simulatedAsk, Seconds = 20 };
        ImGui.SameLine();
        // Answers the own ask when there is one, otherwise goes on with the simulated player's.
        var own = engine.Finish.Tag(now) is { State: SignalState.Ask or SignalState.Run } mine ? mine : signal;
        var length = own.Seconds == 0 ? 20 : own.Seconds;
        if (ImGui.Button("接受")) signal = signal with { State = SignalState.Run, Ask = own.Ask, Seconds = length };
        ImGui.SameLine();
        if (ImGui.Button("拒绝")) signal = signal with { State = SignalState.No, Ask = own.Ask, Seconds = length };
        ImGui.SameLine();
        if (ImGui.Button("取消")) signal = signal with { State = SignalState.Off, Ask = own.Ask, Seconds = length };
        ImGui.SameLine();
        if (ImGui.Button("清除信号")) signal = signal with { State = SignalState.None, Ask = 0, Seconds = 0 };
        scene.DebugSignal = signal;
    }
#endif
}
