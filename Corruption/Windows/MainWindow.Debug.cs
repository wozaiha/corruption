using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Core;
using Corruption.Game;
using Dalamud.Bindings.ImGui;
// using Dalamud.Game;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Interface;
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
        DrawSlappyDps(engine);
        ImGuiHelpers.ScaledDummy(4f);
        DrawLockedProfile(engine);
        DrawDebugProgress(engine);
        ImGuiHelpers.ScaledDummy(4f);
        DrawDetectionSpike();
        ImGuiHelpers.ScaledDummy(4f);
        DrawSimulator(engine);
        ImGuiHelpers.ScaledDummy(4f);
        DrawPregnancyDebug(engine);
        ImGuiHelpers.ScaledDummy(4f);
        DrawStatusIconBrowser();
        ImGuiHelpers.ScaledDummy(4f);
        DrawApiSelfTest();
    }

    private ProfileSetup? debugProfileSource;
    private int debugDifficulty, debugDecay;
    private string? debugPersonality;
    private readonly string?[] debugTraits = new string?[PersonaCatalog.MaxTraits];

    private void DrawLockedProfile(SceneEngine engine)
    {
        if (!ImGui.CollapsingHeader("修改已锁定的角色资料")) return;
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
            Theme.MutedWrapped($"{selected.Upside}。{selected.Downside}。");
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
        scene.DebugSlappyRequested = true;
        Theme.Heading(FontAwesomeIcon.Plug, "Slappy DPS");
        Theme.MutedWrapped($"互动状态：{scene.DebugSlappyStatus}");
        var now = DateTime.UtcNow;
        if (scene.DebugHeartState is { } mask)
            Theme.MutedWrapped($"Heart.State = {mask}　大爱心：{((mask & 1) != 0 ? "可用" : "不可用")}　自身释放：{((mask & 2) != 0 ? "可用" : "不可用")}");
        if (engine.VerificationSecondsLeft(now) is { } wait)
            Theme.MutedWrapped($"连续动作验证中，距首次结算 {wait:0.0} 秒");
        else if (engine.IsVerified)
            Theme.MutedWrapped($"最近一次基础及倍率经验 {engine.LastRewardXp:0.###} XP　当前兴奋度 {engine.Save.Arousal:0.###}");
        var eta = engine.SecondsToFull(now);
        var until = engine.SlappySecondsLeft(now);
        var current = !settings.SlappyCumOnClimax ? "联动关闭"
            : scene.DebugWarmupSent ? "已提交预热"
            : engine.Finish.Phase == FinishPhase.Waiting ? "等待双方就绪及满值预测"
            : scene.DebugSlappyPartner is null ? "无匹配的 DPS 连接"
            : until is > 0 ? $"距预计结算 {until:0.0} 秒" : "无预热计划";
        Theme.MutedWrapped($"本机预计满值：{(eta is null ? "未知" : $"{eta:0.0} 秒")}　Slappy：{current}");
        Theme.MutedWrapped($"上次请求：{scene.DebugSlappyPress}");
        var dps = scene.DebugSlappyPartner;
        if (dps?.Partner is { } peer)
            Theme.MutedWrapped($"匹配搭档：{peer.Player.Key}（距离 {peer.Distance:0.00} 星码，等级 {peer.Tag.Level}）");
        var result = !acts.File.CountSlappyDps ? "计数选项已关闭"
            : dps is null ? $"未匹配到自身连接或 {balance.SceneRangeYalms:0.#} 星码内的有效搭档"
            : dps is { Partner: null, PositiveSpeed: false } ? "单人 DPS 速度为 0 或无效，DPS 不计时"
            : !engine.IsVerified ? SceneCheck.Describe(engine.Status.Failure)
            : !engine.CountingSlappyDps ? "普通动作计时中，DPS 不重复结算"
            : engine.IsSolo ? "单人 DPS · 50%"
            : dps.Value.PositiveSpeed ? "双人 DPS · 100%" : "双人 DPS · 50%";
        Theme.MutedWrapped($"DPS 计数：{result}");
        if (dps is null && !engine.IsVerified) Theme.MutedWrapped(PlappySoloHint);
        var left = (int)engine.SoloSecondsLeft(DateTime.UtcNow);
        Theme.MutedWrapped($"今日单人额度剩余 {left / 60}:{left % 60:00}（{(engine.IsSolo ? "使用中" : "未使用")}）　上个完整周期经验 {engine.Status.LastTickXp:0.##}");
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
        Theme.Heading(FontAwesomeIcon.Plug, "插件 API 自检");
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
    private void DrawStatusIconBrowser()
    {
        Theme.Heading(FontAwesomeIcon.Icons, "状态图标");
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
            if (ImGui.Button("预览体表层数状态"))
                bridges.Moodles.Preview(MoodleKind.Marked, 3, (int)pickedIcon, "Corruption");
            ImGui.SameLine();
            if (ImGui.Button("预览内射状态"))
                bridges.Moodles.Preview(MoodleKind.Dripping, MoodlesPlan.DrippingPussy, (int)pickedIcon, "Corruption");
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
        Theme.Heading(FontAwesomeIcon.Search, "动作检测");
        var me = Plugin.ObjectTable.LocalPlayer;
        var pose = PoseReader.Read(me);
        var race = PoseReader.RaceCode(me);
        Theme.MutedText($"自己：{PoseReader.Describe(me)}；姿势 {pose?.ToString() ?? "无"}；种族 {race ?? "?"}; {DescribeRace(me)}");
        var target = Plugin.TargetManager.Target as IPlayerCharacter;
        Theme.MutedText($"目标：{(target is null ? "无" : $"{PoseReader.Describe(target)}；姿势 {PoseReader.Read(target)?.ToString() ?? "无"}; {DescribeRace(target)}")}");
        var contact = scene.Contact;
        Theme.MutedText($"接触：{(contact.Contact is { } c ? $"{(c.Entering ? "正在进入" : "已进入")} {Zh.Part(c.Opening)} {c.Depth:P0}" : "无")}; "
                        + $"{contact.Strokes:0} 次/分钟，速度 {contact.Speed:0.00}，可读取 {(contact.Readable ? "是" : "否")}, {scene.ContactCost:0.000} 毫秒/次");
        Theme.MutedText($"同步信号：{scene.DebugOwnSignal?.Format() ?? "无"}；倒计时状态 {(scene.Engine?.Finish.Phase switch { FinishPhase.Asking => "已邀请", FinishPhase.Asked => "收到邀请", FinishPhase.Counting => "倒计时中", FinishPhase.Waiting => "等待就绪", _ => "空闲" })}");
        Theme.MutedText($"落点标签：{scene.DebugOwnLanding?.Format() ?? "无"}；选择器 {(scene.Engine?.Picker is { } pick ? $"已打开，{pick.Spots.Count} 个落点" : "已关闭")}");
        var nonLooping = acts.Candidates.Count(c => c.Pose is null);
        Theme.MutedWrapped($"名牌：{plateRenderer.Diagnostics}");
        Theme.MutedText($"候选动作：{acts.Candidates.Count}，其中 {nonLooping} 个非循环。已选模组：{acts.File.Mods.Count}.");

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
        Theme.Heading(FontAwesomeIcon.Robot, "搭档模拟器");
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
