#if DEBUG
using System;
using System.Globalization;
using System.Linq;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.SubKinds;

namespace Corruption.Windows;

public sealed partial class MainWindow
{
    private SceneEngine? debugSession;
    private string itemResult = "", simulationResult = "", familyFather = "", birthDate = "", conceptionDate = "";
    private int offlineDays = 7, selectedTitle;
    private BirthRecord? editingBirth;
    private const string DateFormat = "yyyy-MM-dd HH:mm:ss";

    private void DrawSandbox(SceneEngine engine)
    {
        if (debugSession != engine)
        {
            debugSession = engine;
            debugReadings.Clear();
            debugPlugins.Clear();
            debugDump = "";
            editingBirth = null;
            offlineResult = itemResult = simulationResult = familyFather = birthDate = conceptionDate = "";
            debugEditOwner = null;
            tagSnapshot = peerSnapshot = pluginSnapshot = "";
            nextPluginRead = nextPeerRead = default;
            nextTagRead = default;
        }
        var on = scene.Sandbox;
        if (ImGui.Checkbox("进度沙盒##debug", ref on)) scene.SwitchSandbox(on);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("每次开启复制当前角色进度。退出、切换角色或重载会丢弃测试进度。切换模式将中断当前场景。");
        ImGui.SameLine();
        if (scene.Sandbox)
        {
            if (ImGui.SmallButton("重新读取真实进度")) scene.SwitchSandbox(true);
            if (ImGui.GetContentRegionAvail().X > 535 * Scale) ImGui.SameLine();
            ImGui.TextColored(Theme.VioletSoft, "临时进度 · 停止外发 · 全局设置仍保存");
        }
        else ImGui.TextColored(Theme.Warning, "当前使用真实进度，修改会保存");
    }

    private void DrawInventory(SceneEngine engine)
    {
        var s = engine.Save;
        Theme.MutedWrapped(itemResult.Length == 0 ? "修改数量可直接发放或清空。使用会执行正常物品逻辑。" : itemResult);
        if (BeginLivePanel("##inventoryDebug", 12))
        foreach (var item in ItemCatalog.All)
        {
            ImGui.PushID(item.Id);
            if (ImGui.SmallButton("使用")) itemResult = engine.UseItem(item.Id, DateTime.UtcNow) ?? $"已使用 {item.Name}";
            ImGui.SameLine();
            if (ImGui.SmallButton("+1") && ItemBook.Owned(s, item.Id) < 99999)
            {
                s.Inventory[item.Id] = ItemBook.Owned(s, item.Id) + 1;
                engine.Flush();
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("移除")) { s.Inventory.Remove(item.Id); engine.Flush(); }
            ImGui.SameLine();
            DebugNumber(s, item.Name, ItemBook.Owned(s, item.Id), 99999, v =>
            {
                if (v == 0) s.Inventory.Remove(item.Id);
                else s.Inventory[item.Id] = (int)v;
                engine.Flush();
            });
            ImGui.PopID();
        }
        ImGui.EndChild();
    }

    private void DrawEffects(SceneEngine engine)
    {
        var s = engine.Save;
        var now = DateTime.UtcNow;
        Theme.MutedWrapped($"经验 ×{ItemBook.TickXpFactor(s, now)} · 兴奋度 ×{ItemBook.ArousalFactor(s, now)} · 受孕 ×{ItemBook.ConceptionFactor(s, now)} · 不应期 ×{ItemBook.RefractoryFactor(s, now)}");
        var fluid = scene.UseCummy ? $"体液 {engine.LayersWorn} 层" : engine.SlappyFluidStatus;
        Theme.MutedText($"当前旁观 {engine.Status.Watchers} 人 · {fluid} · 内射 {engine.DrippingHoles.Count} 处");
        if (scene.Sandbox)
        {
            Override("旁观人数", ref engine.DebugWatchers, engine.Status.Watchers, 50);
            Override("Cummy 体液层数", ref engine.DebugLayers, engine.LayersWorn, 100);
            var holes = (engine.DebugDripping ?? -1) + 1;
            if (ImGui.Combo("内射", ref holes, ["实时", "无", "前穴", "后穴", "两处"], 5))
                engine.DebugDripping = holes == 0 ? null : holes - 1;
            if (ImGui.SmallButton("恢复实时检测")) engine.DebugWatchers = engine.DebugLayers = engine.DebugDripping = null;
        }
        else Theme.MutedText("开启沙盒可覆盖旁观人数、体液和内射状态。");

        static void Override(string label, ref int? value, int current, int max)
        {
            var enabled = value.HasValue;
            if (ImGui.Checkbox($"模拟{label}", ref enabled)) value = enabled ? Math.Clamp(current, 0, max) : null;
            if (value is not { } count) return;
            ImGui.SameLine();
            if (ImGui.SliderInt($"##{label}", ref count, 0, max, "%d", ImGuiSliderFlags.AlwaysClamp)) value = count;
        }

        Theme.MutedWrapped("单独模拟不消耗物品，互斥效果会被移除。输入 0 可取消。");
        if (BeginLivePanel("##effectsDebug", 12))
        foreach (var item in ItemCatalog.All.Where(i => i.Kind != ItemKind.Instant))
        {
            ImGui.PushID(item.Id);
            var timed = item.Kind == ItemKind.Timed;
            s.Effects.TryGetValue(item.Id, out var effect);
            var value = timed ? Math.Max(0, ((effect?.UntilUtc ?? now) - now).TotalSeconds) : effect?.UsesLeft ?? 0;
            if (ImGui.SmallButton(value > 0 ? "取消" : "模拟"))
                Apply(value > 0 ? 0 : item.Duration?.TotalSeconds ?? item.Uses);
            ImGui.SameLine();
            DebugNumber(s, item.Name + (timed ? "（秒）" : "（次）"), Math.Ceiling(value), timed ? 2592000 : 9999, Apply);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(item.EffectFor(scene.UseSlappy));
            ImGui.PopID();

            void Apply(double amount)
            {
                if (amount == 0) s.Effects.Remove(item.Id);
                else
                {
                    if (item.Opposite != null) s.Effects.Remove(item.Opposite);
                    s.Effects[item.Id] = timed ? new ActiveEffect { UntilUtc = now.AddSeconds(amount) } : new ActiveEffect { UsesLeft = (int)amount };
                }
                engine.Flush();
            }
        }
        ImGui.EndChild();
    }

    private void DrawGoalEditor(SceneEngine engine)
    {
        var s = engine.Save;
        Theme.MutedText("直接修改完成状态不补发奖励。设到目标前一步可测试正常结算。");
        foreach (var weekly in new[] { false, true })
        {
            ImGui.PushID(weekly ? 1 : 0);
            if (ImGui.SmallButton(weekly ? "重抽每周" : "重抽每日")) engine.DebugReroll(weekly, DateTime.UtcNow);
            foreach (var goal in weekly ? s.Goals.Weekly : s.Goals.Daily)
            {
                if (GoalCatalog.Find(goal.Id) is not { } def) continue;
                ImGui.PushID(goal.Id);
                DebugNumber(s, $"{def.Text} / {def.Target}", goal.Progress, def.Target, v =>
                {
                    goal.Progress = (long)v;
                    goal.Done = goal.Progress >= def.Target;
                    engine.Flush();
                });
                ImGui.PopID();
            }
            ImGui.PopID();
        }
    }

    private void DrawTitleEditor(SceneEngine engine)
    {
        var s = engine.Save;
        var titles = TitleCatalog.All;
        var title = titles[selectedTitle];
        if (ImGui.BeginCombo("称号##edit", title.Name))
        {
            for (int i = 0; i < titles.Count; i++)
                if (ImGui.Selectable($"{(TitleBook.IsUnlocked(s, titles[i].Id) ? "已拥有" : "未解锁")} · {titles[i].Name}", i == selectedTitle))
                    selectedTitle = i;
            ImGui.EndCombo();
        }
        title = titles[selectedTitle];
        Theme.MutedWrapped($"{TitleCatalog.HowTo(title, !scene.UseCummy)}  {title.EffectFor(!scene.UseCummy)}");
        var unlocked = TitleBook.IsUnlocked(s, title.Id);
        if (ImGui.SmallButton(unlocked ? "收回" : "解锁"))
        {
            if (unlocked)
            {
                if (scene.Sandbox) s.Titles.DebugRevoked.Add(title.Id);
                s.Titles.Unlocked.Remove(title.Id);
                if (s.Titles.Equipped == title.Id) s.Titles.Equipped = null;
            }
            else { s.Titles.DebugRevoked.Remove(title.Id); s.Titles.Unlocked.Add(title.Id); }
            engine.Flush();
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("解锁并试戴"))
        {
            s.Titles.DebugRevoked.Remove(title.Id);
            s.Titles.Unlocked.Add(title.Id);
            s.Titles.Equipped = title.Id;
            engine.Flush();
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("摘下")) { s.Titles.Equipped = null; engine.Flush(); }
        Theme.MutedWrapped($"当前 {TitleBook.Equipped(s)?.Name ?? "无"}。沙盒内收回后暂停自动解锁，真实进度仍遵循正常解锁条件。");
    }

    private void DrawMoonTest(SceneEngine engine)
    {
        var phase = engine.MoonAt(DateTime.UtcNow).Phase;
        if (ImGui.BeginCombo("月相", (engine.DebugMoon == null ? "实时 · " : "模拟 · ") + EorzeaMoon.Name(phase)))
        {
            if (ImGui.Selectable("恢复实时月相")) engine.DebugMoon = null;
            for (var m = MoonPhase.NewMoon; m <= MoonPhase.WaningCrescent; m++)
                if (ImGui.Selectable(EorzeaMoon.Name(m), engine.DebugMoon == m)) engine.DebugMoon = m;
            ImGui.EndCombo();
        }
        Theme.MutedText(EorzeaMoon.IsEvent(phase) ? EorzeaMoon.Effect(phase, balance) : "当前无月相加成");
    }

    private void DrawPrestigeTest(SceneEngine engine)
    {
        var s = engine.Save;
        Theme.MutedWrapped($"当前经验 ×{PrestigeRules.Factor(s.Prestige, balance)} · 下次 ×{PrestigeRules.Factor(s.Prestige + 1, balance)} · 加成上限 {balance.StarsWithBonus} 星");
        if (!scene.Sandbox) { Theme.MutedText("请开启沙盒测试转生重置。"); return; }
        DebugNumber(s, "模拟星级", s.Prestige, 999, v => s.Prestige = (int)v);
        if (ImGui.SmallButton("升至满级并转生"))
        {
            engine.DebugSetLevel(balance.LevelCap);
            simulationResult = engine.Prestige(DateTime.UtcNow) ?? $"已重置至 Lv.{s.Level}，经验 {s.Xp}，兴奋度 {s.Arousal}，放纵 {s.IndulgenceRank}";
        }
        Theme.MutedWrapped(simulationResult);
    }

    private string offlineResult = "";
    private void DrawOfflineTest(SceneEngine engine)
    {
        ImGui.SliderInt("离线天数", ref offlineDays, 1, 3650, "%d", ImGuiSliderFlags.AlwaysClamp);
        if (ImGui.SmallButton("计算衰减（不写入）"))
        {
            var s = engine.Save;
            var after = engine.DebugOffline(offlineDays, DateTime.UtcNow);
            offlineResult = $"离线 {offlineDays} 天 · {s.Setup?.Decay} · 等级 {s.Level} → {after.Level} · 经验 {s.Xp:0.##} → {after.Xp:0.##} · 兴奋度 {s.Arousal:0.##} → {after.Arousal:0.##}";
        }
        Theme.MutedWrapped(offlineResult);
    }

    private void DrawFamilyEditor(SceneEngine engine)
    {
        var s = engine.Save;
        var p = s.Pregnancy;
        DebugNumber(s, "受孕次数", p.Conceptions, 99999, v => { p.Conceptions = (int)v; engine.Flush(); });
        DebugNumber(s, "分娩次数", p.Births, 99999, v => { p.Births = (int)v; engine.Flush(); });
        DebugNumber(s, "作为父亲的子女数", p.Fathered, 99999, v => { p.Fathered = (int)v; engine.Flush(); });
        Theme.MutedWrapped("编辑记录不会触发分娩奖励。增删记录会同步增减分娩数，其他统计独立。");
        if (ImGui.SmallButton("新增记录")) Load(null);
        ImGui.SameLine();
        if (ImGui.SmallButton("填入当前目标") && Plugin.TargetManager.Target is IPlayerCharacter pc)
            familyFather = $"{pc.Name.TextValue}@{pc.HomeWorld.Value.Name.ExtractText()}";
        ImGui.InputText("父亲（名字@世界）", ref familyFather, 100);
        var parts = familyFather.Split('@');
        var valid = parts.Length == 2 && parts.All(x => !string.IsNullOrWhiteSpace(x) && !x.Contains('|'));
        if (p.ConceivedUtc != null)
        {
            ImGui.BeginDisabled(!valid);
            if (ImGui.SmallButton("更新本次妊娠父亲")) { p.FatherKey = familyFather.Trim(); engine.Flush(); }
            ImGui.EndDisabled();
            ImGui.SameLine();
            Theme.MutedText(p.FatherKey ?? "未知");
        }
        ImGui.InputText("受孕 UTC", ref conceptionDate, 24);
        ImGui.InputText("分娩 UTC", ref birthDate, 24);
        var startOk = Parse(conceptionDate, out var start);
        var endOk = Parse(birthDate, out var end);
        ImGui.BeginDisabled(!valid || !startOk || !endOk || end < start || end > DateTime.UtcNow ||
            (editingBirth != null && !p.BirthLog.Contains(editingBirth)));
        if (ImGui.SmallButton(editingBirth == null ? "添加到家庭" : "保存记录"))
        {
            var entry = editingBirth ?? new BirthRecord();
            entry.FatherKey = familyFather.Trim();
            entry.ConceivedUtc = start;
            entry.BornUtc = end;
            if (editingBirth == null) { p.BirthLog.Add(entry); p.Births++; }
            p.BirthLog.Sort((a, b) => a.BornUtc.CompareTo(b.BornUtc));
            Load(null);
            engine.Flush();
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        Theme.MutedText($"时间格式 {DateFormat} · 共 {p.BirthLog.Count} 条，{p.ChildrenBorn} 名子女");
        for (int i = p.BirthLog.Count - 1; i >= 0; i--)
        {
            var entry = p.BirthLog[i];
            ImGui.PushID(i);
            if (ImGui.SmallButton("编辑")) Load(entry);
            ImGui.SameLine();
            if (ImGui.SmallButton("删除")) ImGui.OpenPopup("deleteBirth");
            if (ImGui.BeginPopup("deleteBirth"))
            {
                if (ImGui.Button("确认删除这条记录"))
                {
                    p.BirthLog.RemoveAt(i);
                    p.Births = Math.Max(0, p.Births - 1);
                    if (editingBirth == entry) Load(null);
                    engine.Flush();
                    ImGui.CloseCurrentPopup();
                }
                ImGui.EndPopup();
            }
            ImGui.SameLine();
            Theme.MutedText($"{entry.FatherKey} · {entry.BornUtc:yyyy-MM-dd HH:mm} UTC · {entry.ChildCount} 名子女");
            if (editingBirth == entry) DrawChildren(engine, entry.Children, "editBirth", born: true);
            ImGui.PopID();
        }

        void Load(BirthRecord? entry)
        {
            editingBirth = entry;
            familyFather = entry?.FatherKey ?? p.FatherKey ?? "";
            var endTime = entry?.BornUtc ?? DateTime.UtcNow;
            birthDate = endTime.ToString(DateFormat, CultureInfo.InvariantCulture);
            conceptionDate = (entry?.ConceivedUtc ?? endTime.AddDays(-PregnancyBook.DaysLong)).ToString(DateFormat, CultureInfo.InvariantCulture);
        }
        static bool Parse(string text, out DateTime time) => DateTime.TryParseExact(text, DateFormat,
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out time);
    }
}
#endif
