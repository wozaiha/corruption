using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Core;
using Corruption.Scene;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;

namespace Corruption.Windows;

/// Status and timers, prestige, bonds and the bridges.
public sealed partial class MainWindow
{
    private static readonly string[] VisualKindNames = ["无", "Glamourer 设计", "Penumbra 模组"];
    private static readonly Tier[] VisualTiers = Enum.GetValues<Tier>().Where(t => t != Tier.Pure).ToArray();

    private bool confirmingPrestige;
    private int visualTier;
    private int visualKind;
    private string visualFilter = "";
    private Dictionary<string, string>? modList;
    private DateTime modListRead = DateTime.MinValue;

    // ── Profile: status and timers ───────────────────────────────────────────

    private void DrawStatusCard(SceneEngine engine)
    {
        var save = engine.Save;
        var now = DateTime.UtcNow;
        var status = ProfileTimers.StatusOf(save, engine.Status.State, now);
        var times = ProfileTimers.Compute(save, now);
        var (name, color) = status switch
        {
            ProfileStatus.Earning => ("收益中", Theme.Good),
            ProfileStatus.Waiting => ("等待中", Theme.Warning),
            ProfileStatus.Paused => ("已暂停", Theme.Danger),
            ProfileStatus.Hidden => ("已隐藏", Theme.Muted),
            ProfileStatus.Fading => ("衰减中", Theme.Warning),
            ProfileStatus.NeedsSetup => ("待设置", Theme.Muted),
            _ => ("空闲", Theme.VioletSoft),
        };

        Theme.CardBox("status", () =>
        {
            Theme.Heading(FontAwesomeIcon.Clock, "状态");
            ImGui.SameLine();
            Theme.StatusPill(name, color);

            Theme.Icon(FontAwesomeIcon.Heart, Theme.PinkSoft);
            ImGui.SameLine();
            if (ProfileTimers.SceneTime(now, engine.Status.SceneStartedUtc, save.LastScene?.EndedUtc, times.SinceLastScene) is { } sceneTime)
                ImGui.TextUnformatted(sceneTime);
            else Theme.MutedText("设置后尚未开始过场景");

            Theme.Icon(FontAwesomeIcon.HourglassHalf, times.Fading ? Theme.Warning : Theme.Violet);
            ImGui.SameLine();
            if (times.DecayOff) Theme.MutedText("已关闭衰减：堕落进度不会减少");
            else if (times.Fading && times.UntilNextFade is { } next)
                ImGui.TextColored(Theme.Warning, $"正在衰减，{ProfileTimers.Describe(next)}后再次扣减。参与场景即可停止。");
            else if (times.UntilDecay is { } until) ImGui.TextUnformatted($"{ProfileTimers.Describe(until)}后开始衰减");
            else Theme.MutedText("首次场景后才会开始衰减");
            if (times.AbsolvedFor is { } absolved)
            {
                Theme.Icon(FontAwesomeIcon.Dove, Theme.Good);
                ImGui.SameLine();
                ImGui.TextColored(Theme.Good, $"赦免剩余 {ProfileTimers.Describe(absolved)}，期间不会衰减");
            }

            var wallet = save.Wallet;
            Theme.Icon(FontAwesomeIcon.Gem, Theme.PinkSoft);
            ImGui.SameLine();
            ImGui.TextUnformatted($"{wallet.Sins} 枚罪币");
            ImGui.SameLine();
            Theme.MutedWrapped(wallet.CheckInStreak > 1
                ? $"已连续签到 {wallet.CheckInStreak} 天。场景每分钟获得 1 枚罪币。"
                : "场景每分钟获得 1 枚罪币。");
        }, stripe: color);
    }

    // ── Profile: prestige ────────────────────────────────────────────────────

    private void DrawPrestigeCard(SceneEngine engine)
    {
        var save = engine.Save;
        var atCap = save.Level >= balance.LevelCap;
        if (save.Prestige == 0 && !atCap) return;

        Theme.CardBox("prestige", () =>
        {
            Theme.Heading(FontAwesomeIcon.Star, "转生");
            if (save.Prestige > 0)
            {
                Theme.Pill(PrestigeRules.Label(save.Prestige, balance.StarsWithBonus), Theme.Warning);
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                var bonus = PrestigeRules.Factor(save.Prestige, balance) - 1;
                Theme.MutedText(save.Prestige > balance.StarsWithBonus
                    ? $"经验 +{bonus:P0}，已达到星级加成上限，更多星星仅供展示。"
                    : $"每次结算经验永久增加 {bonus:P0}。");
            }
            if (!atCap) return;

            Theme.MutedWrapped("等级重置为 1，经验和兴奋度清零，获得一颗星及永久 5% 经验加成。统计、成就、连续记录、设置和羁绊均保留。");
            if (!confirmingPrestige)
            {
                if (Theme.PrimaryButton(FontAwesomeIcon.Star, "转生")) confirmingPrestige = true;
                return;
            }
            ImGui.TextColored(Theme.Warning, "现在重回 1 级？");
            if (Theme.DangerButton(FontAwesomeIcon.Star, "确认转生"))
            {
                if (engine.Prestige(DateTime.UtcNow) is { } refusal) Notifier.Info(refusal);
                confirmingPrestige = false;
            }
            ImGui.SameLine();
            if (ImGui.Button("取消##prestige")) confirmingPrestige = false;
        }, stripe: Theme.Warning);
    }

    // ── Nearby: bonds ────────────────────────────────────────────────────────

    private static string NameOf(string key) => key.Split('@')[0];

    /// Every bond and request, even when they aren't nearby. Each levels on its own.
    private void DrawBondCard(SceneEngine engine)
    {
        var entries = engine.Bonds.Entries;
        if (entries.Count == 0) return;

        Theme.CardBox("bond", () =>
        {
            Theme.Heading(FontAwesomeIcon.Link, $"羁绊（{entries.Count}/{BondBook.MaxBonds}）");
            foreach (var bond in entries.ToList())
            {
                ImGui.PushID(bond.Key);
                ImGui.AlignTextToFramePadding();
                if (bond.Formed)
                {
                    ImGui.TextColored(Theme.PinkSoft, NameOf(bond.Key));
                    ImGui.SameLine();
                    Theme.Pill($"羁绊等级 {bond.Level}", Theme.Pink);
                }
                else ImGui.TextUnformatted($"等待 {NameOf(bond.Key)} 回应羁绊申请");
                var label = bond.Formed ? "解除羁绊" : "撤回";
                Theme.AlignRight(Theme.IconButtonWidth(FontAwesomeIcon.Unlink, label));
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Unlink, label)) engine.Unbond(bond.Key);
                if (bond.Formed)
                {
                    for (var unlocked = 1; unlocked <= bond.Level; unlocked++)
                    {
                        Theme.Icon(FontAwesomeIcon.Heart, Theme.Pink);
                        ImGui.SameLine();
                        ImGui.TextUnformatted(BondLevels.QuirkOf(unlocked));
                    }
                    if (BondLevels.UntilNext(bond.Seconds) is { } next)
                    {
                        Theme.Icon(FontAwesomeIcon.Lock, Theme.Faint);
                        ImGui.SameLine();
                        Theme.MutedWrapped($"升至 {bond.Level + 1} 级还需共同互动 {ProfileTimers.Describe(next)}：{BondLevels.QuirkOf(bond.Level + 1)}");
                    }
                }
                ImGui.PopID();
            }
            Theme.MutedWrapped("共同互动可提升羁绊等级，羁绊效果仅对相应伴侣生效。");
        }, stripe: Theme.Pink);
    }

    private void DrawBondRow(SceneEngine engine, VisiblePlayer nearby)
    {
        var key = nearby.Player.Key;
        var bonds = engine.Bonds;
        if (bonds.IsBondedWith(key))
        {
            Theme.Pill(nearby.Extra is null ? "已缔结羁绊（对方的版本无法显示羁绊）" : "已缔结羁绊", Theme.Pink);
            return;
        }
        if (bonds.IsRequesting(key))
        {
            Theme.Pill("已申请，等待回应", Theme.PinkSoft);
            return;
        }
        if (nearby.Extra is null) return;

        var wants = bonds.WantsToBond.Contains(key);
        if (wants)
        {
            ImGui.TextColored(Theme.PinkSoft, "希望与你缔结羁绊");
            ImGui.SameLine();
        }
        if (bonds.IsFull)
        {
            Theme.MutedText($"羁绊和申请已达上限 {BondBook.MaxBonds} 个");
            return;
        }
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Link, wants ? $"接受羁绊##{key}" : $"缔结羁绊##{key}")
            && engine.RequestBond(nearby.Player) is { } refusal)
            Notifier.Info(refusal);
    }

    // ── Settings: bridges ────────────────────────────────────────────────────

    // Display only. IPC names and return values remain unchanged.
    private static string CallText(string value) => value switch
    {
        "Climax" => "触发高潮", "AddArousal" => "调整兴奋度",
        "ForceCreampie on" => "开启强制内射", "ForceCreampie off" => "关闭强制内射",
        "wrong-thread" => "线程错误", "error" => "错误", "not-allowed" => "未授权",
        "not-set-up" => "未完成设置", "no-character" => "未登录", "paused" => "已暂停",
        "excluded" => "已排除", "bred" => "已判定", "pregnancy-off" => "怀孕功能已关闭",
        "cant-carry" => "无法怀孕", "pregnant" => "已怀孕", "recovering" => "恢复中",
        "protected" => "避孕中", "hidden" => "已隐藏", "not-a-breeder" => "未开启使人受孕",
        "too-soon" => "间隔过短", "ok" => "成功", "limited" => "受限",
        "refractory" => "不应期", "climaxed" => "已高潮", "too-low" => "兴奋度不足",
        "no-scene" => "不在场景中", _ => value.Replace("Breed ×", "使人受孕 ×"),
    };

    /// What other plugins may do through Corruption's plugin API, per character, and who has tried this session.
    private void DrawOtherPlugins(SceneEngine engine)
    {
        var consent = engine.Save.PluginConsent;
        Theme.CardBox("otherPlugins", () =>
        {
            Theme.Heading(FontAwesomeIcon.Plug, "其他插件");
            Theme.MutedWrapped("其他插件始终可以通过 API 读取你的等级、兴奋度、场景、周期和怀孕状态。开启后还可主动操作当前角色。此权限默认关闭，仅对当前角色生效。");
            var allowed = consent.Allowed;
            if (ImGui.Checkbox("允许其他插件控制 Corruption", ref allowed))
            {
                consent.Allowed = allowed;
                scene.SaveProgress();
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("其他插件可以指定玩家使你受孕、让伴侣高潮时总是阴道内射、改变你的兴奋度（每个插件每次最多 25 点，每分钟最多 60 点），或按 /corr climax 的规则触发高潮。怀孕设置、物品和当前联动的部位限制仍然生效。");

            if (engine.ForcesCreampies)
                ImGui.TextColored(Theme.Warning, $"已启用必定内射，来源：{string.Join(", ", engine.CreampieForcers)}。你在场景中高潮时会在伴侣阴道内射，可能导致受孕。");

            var calls = engine.PluginCalls;
            if (calls.Count == 0)
            {
                Theme.MutedText("本次登录尚无插件尝试操作。");
                return;
            }
            Theme.MutedText("本次登录：");
            foreach (var call in calls)
                Theme.MutedText($"{call.AtUtc.ToLocalTime():HH:mm:ss}  {call.Plugin}：{CallText(call.Call)}，{CallText(call.Outcome)}");
        });
    }

    private void DrawTierVisuals(SceneEngine engine)
    {
        var save = engine.Save;
        Theme.CardBox("visuals", () =>
        {
            Theme.Heading(FontAwesomeIcon.Magic, "阶段外观");
            var enabled = settings.TierVisualsEnabled;
            if (ImGui.Checkbox("随阶段改变我的外观", ref enabled)) bridges.SetTierVisualsEnabled(enabled);
            ImGui.SameLine();
            var paused = settings.RemoveVisualWhilePaused;
            if (ImGui.Checkbox("暂停期间移除", ref paused))
            {
                settings.RemoveVisualWhilePaused = paused;
                settings.Save();
            }
            Theme.MutedWrapped("每个阶段可组合一个设计和多个模组，再点一次即可取消。与你同步的玩家也能看到这些变化。");

            var visuals = bridges.Visuals;
            if (visuals.Problem is { } problem) ImGui.TextColored(Theme.Warning, problem);
            else if (visuals.Applied is not null)
                Theme.MutedText(visuals.Superseded
                    ? $"当前应用：{visuals.AppliedText}。外观随后被其他来源修改，本插件不会撤销。"
                    : $"当前应用：{visuals.AppliedText}");

            var slots = VisualSlots(save);
            foreach (var slot in slots)
            {
                slot.Store.TryGetValue(slot.Key, out var choice);
                ImGui.TextColored(slot.Color, slot.Label);
                ImGui.SameLine(150 * Scale);
                Theme.MutedWrapped(VisualSet.Describe(choice));
            }
            if (save.Pregnancy.Enabled && save.Pregnancy.CanCarry)
                Theme.MutedWrapped("孕期外观会在对应孕期覆盖当前阶段外观，取代怀孕设置中的孕肚，分娩后移除。");

            ImGuiHelpers.ScaledDummy(2f);
            var names = slots.Select(slot => slot.Label).ToArray();
            ImGui.SetNextItemWidth(160 * Scale);
            if (ImGui.Combo("要更换的外观", ref visualTier, names, names.Length)) visualFilter = "";
            var editing = slots[Math.Clamp(visualTier, 0, slots.Count - 1)];
            if (Theme.Choice("visualKind", VisualKindNames, ref visualKind)) visualFilter = "";

            switch (visualKind)
            {
                case 0:
                    if (editing.Store.ContainsKey(editing.Key) && ImGui.Button($"清除「{editing.Label}」的外观"))
                        SetVisual(editing, null);
                    break;
                case 1:
                    DrawDesignPicker(editing, ref visualFilter);
                    break;
                default:
                    DrawModPicker(editing, ref visualFilter);
                    break;
            }
        });
    }

    private sealed record VisualSlot(Dictionary<string, TierVisual> Store, string Key, string Label, Vector4 Color);

    private static List<VisualSlot> VisualSlots(CharacterSave save)
    {
        var slots = VisualTiers.Select(t => new VisualSlot(save.TierVisuals, t.ToString(), Zh.Stage(t), Theme.TierColor(t))).ToList();
        if (save.Pregnancy.Enabled && save.Pregnancy.CanCarry)
            foreach (var trimester in PregnancyVisualPlan.Keys)
                slots.Add(new VisualSlot(save.Pregnancy.Visuals, trimester, trimester switch { "First" => "孕早期", "Second" => "孕中期", _ => "孕晚期" }, Theme.Pink));
        return slots;
    }

    private void SetVisual(VisualSlot slot, TierVisual? visual)
    {
        if (visual is null) slot.Store.Remove(slot.Key);
        else slot.Store[slot.Key] = visual;
        scene.SaveProgress();
    }

    private void DrawDesignPicker(VisualSlot slot, ref string filter)
    {
        if (!bridges.Glamourer.IsAvailable)
        {
            ImGui.TextColored(Theme.Warning, "Glamourer 不可用。已保留所选设计，恢复后生效。");
            return;
        }
        ImGui.SetNextItemWidth(220 * Scale);
        ImGui.InputTextWithHint("##designFilter", "搜索设计", ref filter, 64);
        slot.Store.TryGetValue(slot.Key, out var current);
        if (!ImGui.BeginListBox("##designs", new Vector2(-1, 140 * Scale))) return;
        foreach (var design in bridges.Glamourer.Designs())
        {
            if (filter.Length > 0 && !design.Path.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            var selected = VisualSet.Design(current)?.DesignId == design.Id;
            if (ImGui.Selectable($"{design.Path}##{design.Id}", selected))
                SetVisual(slot, VisualSet.WithDesign(current, selected ? null : new TierVisual { Kind = VisualKind.Glamourer, DesignId = design.Id, Name = design.Name }));
        }
        ImGui.EndListBox();
    }

    private void DrawModPicker(VisualSlot slot, ref string filter)
    {
        if (!penumbra.IsAvailable)
        {
            ImGui.TextColored(Theme.Warning, "Penumbra 不可用。已保留所选模组，恢复后生效。");
            return;
        }
        if (modList is null || DateTime.UtcNow - modListRead > TimeSpan.FromSeconds(30))
        {
            modList = penumbra.TryGetModList() ?? [];
            modListRead = DateTime.UtcNow;
        }

        slot.Store.TryGetValue(slot.Key, out var current);
        ImGui.SetNextItemWidth(220 * Scale);
        ImGui.InputTextWithHint("##modFilter", "搜索模组", ref filter, 64);
        var mods = VisualSet.Mods(current);
        if (ImGui.BeginListBox("##mods", new Vector2(-1, 140 * Scale)))
        {
            foreach (var (directory, name) in modList.OrderBy(m => m.Value, StringComparer.OrdinalIgnoreCase))
            {
                if (filter.Length > 0 && !name.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
                var selected = mods.Any(mod => mod.ModDirectory == directory);
                if (ImGui.Selectable($"{name}##{directory}", selected))
                    SetVisual(slot, selected ? VisualSet.WithoutMod(current, directory)
                        : VisualSet.WithMod(current, new TierVisual { Kind = VisualKind.Penumbra, ModDirectory = directory, Name = name }));
            }
            ImGui.EndListBox();
        }

        foreach (var chosen in mods)
        {
            ImGui.PushID(chosen.ModDirectory);
            if (ImGui.CollapsingHeader(chosen.Name)) DrawModOptions(slot, current!, chosen);
            ImGui.PopID();
        }
    }

    private void DrawModOptions(VisualSlot slot, TierVisual current, TierVisual chosen)
    {
        if (penumbra.TryGetGroups(chosen.ModDirectory) is not { } groups) return;
        if (groups.Count == 0) Theme.MutedText("此模组没有选项，直接启用即可。");
        foreach (var (group, options) in groups)
        {
            if (options.Length == 0) continue;
            chosen.Options.TryGetValue(group, out var picked);
            ImGui.SetNextItemWidth(220 * Scale);
            if (!ImGui.BeginCombo(group, picked ?? "（保持现状）")) continue;
            if (ImGui.Selectable("（保持现状）", picked is null))
            {
                var copy = VisualSet.Alone(chosen);
                copy.Options.Remove(group);
                SetVisual(slot, VisualSet.WithMod(current, copy));
            }
            foreach (var option in options)
            {
                if (!ImGui.Selectable(option, option == picked)) continue;
                var copy = VisualSet.Alone(chosen);
                copy.Options[group] = option;
                SetVisual(slot, VisualSet.WithMod(current, copy));
            }
            ImGui.EndCombo();
        }
    }

    internal static readonly string[] AnatomyNames = ["自动识别", "仅男性器官", "仅女性器官", "两者均有"];

    internal static string AnatomyResult(CharacterSave save, Anatomy selected, Anatomy? current)
    {
        var seen = current ?? save.DetectedAnatomy;
        var source = current.HasValue ? "当前模型" : "上次识别";
        var result = seen == Anatomy.NotSet ? "暂未识别" : $"{source} · {AnatomyNames[(int)seen]}";
        var use = selected != Anatomy.NotSet ? $"手动指定 · {AnatomyNames[(int)selected]}"
            : seen == Anatomy.NotSet ? "按骨骼推断" : AnatomyNames[(int)seen];
        return $"{result}　生效 · {use}";
    }

    internal const string AnatomyHint = "手动选择优先。自动识别会记住上次结果。搭档按生效值判断高潮起点，两者均有时采用阴茎。公开身份标签单独设置。";

    private void DrawCummySettings(SceneEngine engine)
    {
        Theme.CardBox("cummy", () =>
        {
            Theme.Heading(FontAwesomeIcon.Tint, "高潮效果与联动");
            Theme.MutedWrapped("自动联动 · " + scene.IntegrationStatus);
            if (scene.UseSlappy)
            {
                Theme.MutedWrapped("体表按覆盖程度加成 3%～15%，前后穴各按储量加成 9%～18%，合计默认上限 30%。称号和特质可提高加成。读不到体表数量时按覆盖标记计算。");
                var start = settings.StartSlappyLinks;
                if (ImGui.Checkbox("在双人动作中自动发起 DPS", ref start)) { settings.StartSlappyLinks = start; settings.Save(); }
                Theme.MutedWrapped("攻方连续 2 秒确认部位后请求连接，遵循搭档的 Slappy 权限。手动连接优先。");
            }
            if (!scene.UseCummy)
            {
                var front = settings.TakePussyCreampies;
                var rear = settings.TakeAssCreampies;
                var pick = settings.ChooseClimaxLanding;
                if (ImGui.Checkbox("允许前穴内射", ref front)) { settings.TakePussyCreampies = front; settings.Save(); }
                if (ImGui.Checkbox("允许后穴内射", ref rear)) { settings.TakeAssCreampies = rear; settings.Save(); }
                if (ImGui.Checkbox("选择体内落点", ref pick)) { settings.ChooseClimaxLanding = pick; settings.Save(); }
            }
            if (scene.UseCummy) DrawCummyOptions();

            ImGuiHelpers.ScaledDummy(2f);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("身体特征");
            Theme.NewBadge();
            var anatomy = (int)engine.Save.Anatomy;
            if (Theme.Choice("anatomy", AnatomyNames, ref anatomy)) engine.SetAnatomy((Anatomy)anatomy);
            Theme.MutedWrapped(AnatomyResult(engine.Save, (Anatomy)anatomy, scene.Worn.Current));
            Theme.MutedWrapped(AnatomyHint);
        });
    }

    private void DrawCummyOptions()
    {
        var layer = settings.LayerOnPartnerClimax;
        if (ImGui.Checkbox("伴侣高潮时为我添加覆盖效果", ref layer))
        {
            settings.LayerOnPartnerClimax = layer;
            settings.Save();
        }
        Theme.MutedWrapped("伴侣高潮生效时，本机 Cummy 会为离对方生殖器最近的身体部位添加覆盖效果。无需配对，已屏蔽的部位会跳过。怀孕功能需要开启此项。使用 Cummy API 5 时，高潮后还可为伴侣舔净。");
        var choose = settings.ChooseClimaxLanding;
        if (ImGui.Checkbox("选择高潮落点", ref choose))
        {
            settings.ChooseClimaxLanding = choose;
            settings.Save();
        }
        Theme.MutedWrapped("高潮后有 10 秒选择伴侣身上或体内的落点。由对方的 Cummy 应用，仍遵守对方的屏蔽设置。未选择或对方版本较旧时，按双方身体位置决定。");
        var self = settings.LayerSelfWhenAlone;
        if (ImGui.Checkbox("单人高潮时为自己添加覆盖效果", ref self))
        {
            settings.LayerSelfWhenAlone = self;
            settings.Save();
        }
        Theme.MutedWrapped("单人场景高潮时，效果落在自己身上。有阴道时落在下身，否则落在最靠近生殖器的部位，通常是手。");
        if (!cummy.CanLayerSelf) ImGui.TextColored(Theme.Warning, cummy.Status);
    }

    private void DrawToys()
    {
        var toys = bridges.Toys;
        Theme.CardBox("toys", () =>
        {
            Theme.Heading(FontAwesomeIcon.Heartbeat, "玩具");
            var enabled = settings.ToysEnabled;
            if (ImGui.Checkbox("场景期间启用振动", ref enabled)) bridges.SetToysEnabled(enabled);
            Theme.MutedWrapped("通过 Intiface Central 连接。场景中每件玩具可跟随兴奋度、双方动作或两者变化。高潮时切换至高潮强度 3 秒。安全键会立即停止所有玩具。");

            var address = settings.IntifaceAddress;
            ImGui.SetNextItemWidth(220 * Scale);
            if (ImGui.InputText("Intiface 地址", ref address, 128))
            {
                settings.IntifaceAddress = address.Trim();
                settings.Save();
            }

            var max = settings.ToyMaxIntensity * 100f;
            ImGui.SetNextItemWidth(220 * Scale);
            if (ImGui.SliderFloat("最大强度", ref max, 5f, 100f, "%.0f%%"))
            {
                settings.ToyMaxIntensity = max / 100f;
                settings.Save();
            }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("所有玩具均受此强度上限约束。");

            ImGui.AlignTextToFramePadding();
            Theme.MutedText("高潮");
            ImGui.SameLine(110 * Scale);
            var climax = (int)settings.ToyClimax;
            if (Theme.Choice("toyClimax", ToyClimaxNames, ref climax))
            {
                settings.ToyClimax = (ToyClimax)climax;
                settings.Save();
            }
            var combat = settings.ToysPauseInCombat;
            if (ImGui.Checkbox("战斗中停止玩具", ref combat))
            {
                settings.ToysPauseInCombat = combat;
                settings.Save();
            }

            if (!settings.ToysEnabled) return;
            if (toys.IsConnected)
            {
                Theme.StatusPill("已连接", Theme.Good);
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                Theme.MutedWrapped($"{(toys.Toys.Count == 0 ? "未发现振动玩具。请打开设备并在 Intiface Central 中扫描。" : toys.Toys.Count == 1 ? "1 件玩具" : $"{toys.Toys.Count} 件玩具")}");
                foreach (var (name, _) in toys.Toys) DrawToy(name);
            }
            else if (toys.IsConnecting)
            {
                Theme.StatusPill("连接中", Theme.Warning);
            }
            else
            {
                Theme.StatusPill("无法连接", Theme.Danger);
                ImGui.SameLine();
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Redo, "重试")) toys.Connect(settings.IntifaceAddress);
                Theme.MutedWrapped(toys.LastError is { } error
                    ? $"请检查 Intiface Central 和服务器是否已启动。（{error}）"
                    : "请检查 Intiface Central 和服务器是否已启动。");
            }
        });
    }

    private static readonly string[] ToyClimaxNames = ["持续", "脉冲"];
    private static readonly string[] ToySourceNames = ["兴奋度", "动作幅度", "两者都有"];
    private static readonly string[] ToyDirectionNames = ["不限", "被插入", "插入"];
    private static readonly string[] ToyCurveNames = ["轻柔", "均匀", "强烈"];

    /// One toy: what it does now, and its own settings, saved under its name the first time one changes.
    private void DrawToy(string name)
    {
        var toy = bridges.SettingsOf(name);
        var changed = false;
        ImGui.PushID(name);

        var enabled = toy.Enabled;
        if (ImGui.Checkbox(name, ref enabled)) (toy.Enabled, changed) = (enabled, true);
        ImGui.SameLine();
        Theme.MutedText($"当前强度 {bridges.ToyIntensity(name):P0}");
        ImGui.SameLine();
        if (ImGui.SmallButton("测试")) bridges.TestToy(name);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("仅让此玩具以自身最大强度运行一秒。");

        if (toy.Enabled)
        {
            ImGui.Indent();
            var source = (int)toy.Source;
            ImGui.SetNextItemWidth(110 * Scale);
            if (ImGui.Combo("跟随", ref source, ToySourceNames, ToySourceNames.Length)) (toy.Source, changed) = ((ToySource)source, true);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("动作指双方互动的深度和速度，双方都需要 IVCS 骨骼。\n同时跟随两者时取较强值。");
            if (toy.Source != ToySource.Arousal)
            {
                ImGui.SameLine();
                var direction = (int)toy.Direction;
                ImGui.SetNextItemWidth(130 * Scale);
                if (ImGui.Combo("##direction", ref direction, ToyDirectionNames, ToyDirectionNames.Length)) (toy.Direction, changed) = ((ToyDirection)direction, true);
                if (bridges.ToyFallsBack(name))
                    ImGui.TextColored(Theme.Warning, "一方缺少 IVCS 骨骼，暂时仅跟随兴奋度。");
            }
            var curve = (int)toy.Curve;
            ImGui.SetNextItemWidth(110 * Scale);
            if (ImGui.Combo("响应", ref curve, ToyCurveNames, ToyCurveNames.Length)) (toy.Curve, changed) = ((ToyCurve)curve, true);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("轻柔模式在接近结束时才增强，强烈模式会提早增强。");
            ImGui.SameLine();
            var (low, high) = (toy.Min * 100f, toy.Max * 100f);
            ImGui.SetNextItemWidth(170 * Scale);
            if (ImGui.DragFloatRange2("范围", ref low, ref high, 1f, 0f, 100f, "%.0f%%", "%.0f%%", ImGuiSliderFlags.AlwaysClamp))
                (toy.Min, toy.Max, changed) = (low / 100f, high / 100f, true);
            ImGui.Unindent();
        }

        ImGui.PopID();
        if (!changed) return;
        settings.Toys[name] = toy;
        settings.Save();
    }

    private void DrawMoodles()
    {
        var moodles = bridges.Moodles;
        Theme.CardBox("moodles", () =>
        {
            Theme.Heading(FontAwesomeIcon.Smile, "Moodles");
            var enabled = settings.MoodlesEnabled;
            if (ImGui.Checkbox("在角色身上显示状态", ref enabled)) bridges.SetMoodlesEnabled(enabled);
            Theme.MutedWrapped("根据实际情况显示兴奋、标记、被旁观、羁绊、蓄力、表演、不应期和衰减。Slappy 体表标记会显示覆盖程度和可识别的部位。开启怀孕后还会显示易孕、怀孕、孕吐、渴求、未满足、分娩、恢复、泌乳及胀痛。同步且安装 Moodles 的玩家可见，怀孕状态会显示父亲名字。不影响其他 Moodles 状态。");
            if (!settings.MoodlesEnabled) return;
            var showEffects = settings.MoodlesShowEffects;
            if (ImGui.Checkbox("显示道具效果、赦免和疲劳", ref showEffects))
            {
                settings.MoodlesShowEffects = showEffects;
                settings.Save();
            }
            Theme.MutedWrapped("开启后，同步玩家也能看到生效中的道具（包括助孕和避孕）、剩余时间或次数。");
            if (!moodles.IsAvailable) ImGui.TextColored(Theme.Warning, "Moodles 不可用。");
            else if (moodles.Problem is { } problem) ImGui.TextColored(Theme.Warning, problem);
            else Theme.MutedText(moodles.AppliedCount == 1 ? "当前 1 个状态" : $"当前 {moodles.AppliedCount} 个状态");
        });
    }

#if DEBUG
    // ── Debug: the simulated player's extra tag ──────────────────────────────

    private int debugStars;

    private int debugPersona;

    private void DrawSimulatedExtra(SceneEngine engine)
    {
        // The simulated player's personality, for chemistry and the Nearby card. "无" is a client without personas.
        var names = PersonaCatalog.Personalities.Select(p => p.Name).Prepend("无").ToArray();
        ImGui.SetNextItemWidth(160 * Scale);
        if (ImGui.Combo("对方性格", ref debugPersona, names, names.Length))
            scene.DebugPersona = debugPersona == 0 ? null : new PersonaTag(PersonaCatalog.Personalities[debugPersona - 1].Id, [PersonaIds.Sensitive]);
        var extra = scene.DebugExtra;
        var has = extra is not null;
        if (ImGui.Checkbox("含额外标签", ref has)) extra = has ? new ExtraTag(0, null) : null;
        if (extra is { } tag)
        {
            ImGui.SameLine();
            ImGui.SetNextItemWidth(100 * Scale);
            debugStars = tag.Stars;
            if (ImGui.SliderInt("星级", ref debugStars, 0, 15)) tag = tag with { Stars = debugStars };
            ImGui.SameLine();
            var namesMe = tag.BondHash is not null;
            if (ImGui.Checkbox("提到我", ref namesMe) && Plugin.ObjectTable.LocalPlayer is { } me)
                tag = tag with { BondHash = namesMe ? BondHashes.Of($"{me.Name.TextValue}@{me.HomeWorld.Value.Name.ExtractText()}") : null };
            extra = tag;
        }
        scene.DebugExtra = extra;
        var bondList = string.Join(", ", engine.Bonds.Entries.Select(b => $"{b.Key}{(b.Formed ? $"（等级 {b.Level}）" : "（已申请）")}"));
        var fluid = engine.SlappyOnly ? engine.SlappyFluidStatus : $"覆盖 {engine.LayersWorn} 层";
        Theme.MutedText($"羁绊：{(bondList.Length == 0 ? "无" : bondList)}　{fluid}");

        var breeds = scene.DebugBody is { CanBreed: true };
        if (ImGui.Checkbox("模拟玩家可使人受孕", ref breeds))
            scene.DebugBody = new BodyTag(breeds ? BodyFlags.CanBreed : BodyFlags.None, PregnancyStage.None, null);

        if (ImGui.Button("+100 罪币")) engine.Save.Wallet.Sins += 100;
    }
#endif
}
