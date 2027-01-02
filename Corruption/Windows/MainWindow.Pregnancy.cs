using System;
using System.Numerics;
using Corruption.Core;
using Corruption.Scene;
using Corruption.Bridges;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;

namespace Corruption.Windows;

/// The cycle and pregnancy on Profile, and the Pregnancy section in Settings.
public sealed partial class MainWindow
{
    private static readonly MilkConsent[] CarePermissionValues =
        [MilkConsent.Nobody, MilkConsent.FatherOnly, MilkConsent.FatherAndBonds, MilkConsent.Partners, MilkConsent.Anyone];
    private static readonly string[] CarePermissions = ["禁止", "仅父亲", "父亲和羁绊", "伴侣", "所有人"];
    private bool draftCarry = true;
    private bool draftBreed;
    private int draftCycleDay = PregnancyBook.DefaultStartDay;
    private bool confirmingPregnancyOff;
    private static readonly string[] BellyKinds = ["无", "Glamourer 设计", "Penumbra 模组", "骨骼（试用）", "Customize+"];
    private bool bellyControlsDrawn;
    private List<CustomizeProfile>? customizeProfiles;
    private PregnancyState? editingBelly;
    private int bellyKind;
    private string bellyFilter = "";

    private static readonly string[] TrimesterNames = ["未怀孕", "孕早期", "孕中期", "孕晚期", "产后恢复期"];

    private static Vector4 PhaseColor(CyclePhase phase) => phase switch
    {
        CyclePhase.Period => Theme.Danger,
        CyclePhase.Fertile => Theme.Pink,
        CyclePhase.Ovulation => Theme.Warning,
        _ => Theme.VioletSoft,
    };

    // ── Profile ──────────────────────────────────────────────────────────────

    internal static void DrawSelfRub(SceneEngine engine, DateTime now)
    {
        var done = engine.Save.Pregnancy.SelfRubDay == ResetClock.DayKey(now);
        ImGui.BeginDisabled(done || engine.Save.Paused);
        if (ImGui.SmallButton(done ? "今日已抚摸" : "抚摸自己的孕腹") && engine.RubOwnBelly(now) is { } why)
            Notifier.Info(why);
        ImGui.EndDisabled();
    }

    internal static void DrawOtherMilk(SceneEngine engine, SceneService scene)
    {
        var who = scene.TargetPeer() ?? engine.Status.Partner;
        if (who is null || !engine.CanMilk(who)) return;
        if (ImGui.SmallButton($"帮 {who.Name} 排乳") && engine.MilkOther(DateTime.UtcNow, who) is { } why)
            Notifier.Info(why);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("向对方发送排乳请求。对方的权限和储量决定是否生效。");
    }

    internal static void DrawOtherRub(SceneEngine engine, SceneService scene)
    {
        var who = scene.TargetPeer() is { } target && engine.CanRub(target) ? target
            : engine.Status.Partner is { } partner && engine.CanRub(partner) ? partner : null;
        if (who == null) return;
        if (ImGui.SmallButton($"抚摸 {who.Name} 的孕腹") && engine.RubOther(DateTime.UtcNow, who) is { } why)
            Notifier.Info(why);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("向对方发送请求。是否生效取决于对方的权限和今日剩余额度。");
    }

    private void DrawPregnancyCard(SceneEngine engine)
    {
        var save = engine.Save;
        var p = save.Pregnancy;
        if (!p.Enabled) return;
        var now = DateTime.UtcNow;

        if (engine.IsLactating(now))
            Theme.CardBox("lactating", () =>
            {
                Theme.Heading(FontAwesomeIcon.Tint, "泌乳期");
                DrawMilk(engine, now);
                Theme.MutedWrapped($"剩余 {ProfileTimers.Describe(p.LactatingUntilUtc - now)}。每日首次排乳延长 1 天，最长 {Lactation.MaxDays} 天。");
            }, stripe: Theme.PinkSoft);

        // A secret pregnancy shows nothing here; the header cycle carries on as if it weren't there.
        if (PregnancyBook.IsConfirmed(p)) DrawPregnant(engine, now);
        else if (PregnancyBook.IsRecovering(p, now))
            Theme.CardBox("recovering", () =>
            {
                Theme.Heading(FontAwesomeIcon.Heart, "恢复中");
                Theme.MutedText($"{ProfileTimers.Describe(p.RecoveryUntilUtc - now)}后恢复周期，在此之前兴奋度增长稍慢。");
            }, stripe: Theme.PinkSoft);
        else if (!PregnancyBook.ShowsCycle(p, now))
            Theme.CardBox("breeder", () =>
            {
                Theme.Heading(FontAwesomeIcon.Seedling, "怀孕");
                Theme.MutedWrapped(ItemBook.Virile(save, now)
                    ? "活力补剂生效中：你的高潮更容易使可怀孕的伴侣受孕。"
                    : "你可以使人受孕：场景中有效的高潮可能使可怀孕的伴侣受孕。");
            }, stripe: Theme.Violet);
    }

    internal static void DrawMilk(SceneEngine engine, DateTime now, float width = -1)
    {
        if (!engine.IsLactating(now)) return;
        var p = engine.Save.Pregnancy;
        var amount = engine.MilkLevel(now);
        Theme.GradientBar((float)(amount / Lactation.Full), Theme.VioletDeep, p.Aching ? Theme.Warning : Theme.PinkSoft,
            $"乳汁 {Math.Floor(amount):0}% · {(p.Aching ? "胀痛 · 兴奋" : "兴奋")} ×{Lactation.ArousalFactor(p, now):0.#}", width: width);
        ImGui.BeginDisabled(amount < Lactation.MilkFrom || engine.Save.Paused || engine.Save.Hidden);
        if (ImGui.SmallButton("排乳") && engine.MilkByHand(now) is { } reason) Notifier.Info(reason);
        ImGui.EndDisabled();
        ImGui.SameLine();
        Theme.MutedText(amount < Lactation.MilkFrom ? $"需 {Lactation.MilkFrom}%" : $"+{Lactation.SinsFor(amount)} 罪币");
    }

    internal static void DrawLabour(SceneEngine engine)
    {
        if (engine.LabourDue)
        {
            if (ImGui.SmallButton("开始分娩") && engine.StartLabour(DateTime.UtcNow) is { } reason)
                Notifier.Info(reason);
            if (engine.Busy) Theme.MutedWrapped("请离开副本和战斗，停止动作并站好。");
            return;
        }
        if (!engine.InLabour) return;
        var p = engine.Save.Pregnancy;
        var elapsed = Labour.Elapsed(p);
        var pushed = p.LabourPushedContraction == Labour.ContractionAt(elapsed);
        var open = Labour.IsOpenAt(elapsed);
        var remaining = Labour.Every - elapsed % Labour.Every;
        var seconds = Math.Ceiling(!open ? Labour.UntilOpen(elapsed)
            : pushed ? remaining + Labour.Every - Labour.Open : remaining);
        var company = engine.LabourCompany switch
        {
            Labour.Close => "亲密陪伴",
            Labour.Someone => "有人陪伴",
            _ => "独自分娩",
        };
        Theme.MutedWrapped($"{company} · {p.LabourPushes}/{engine.PushesNeeded} 次 · 剩余 {Math.Ceiling(p.LabourSecondsLeft ?? 0):0} 秒");
        ImGui.BeginDisabled(!open || pushed);
        var push = ImGui.SmallButton("用力");
        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.TextColored(open && !pushed ? Theme.Good : Theme.Muted,
            open && !pushed ? $"宫缩中 · 剩 {seconds:0} 秒" : $"下次宫缩 {seconds:0} 秒");
        if (push && engine.Push(DateTime.UtcNow) is { } reasonPush) Notifier.Info(reasonPush);
    }

    private void DrawPregnant(SceneEngine engine, DateTime now)
    {
        var p = engine.Save.Pregnancy;
        var days = PregnancyBook.DaysPregnant(p, now);
        var stage = PregnancyBook.StageOf(p, now);
        var left = (p.DueUtc!.Value - now).TotalDays;

        Theme.CardBox("pregnant", () =>
        {
            BabyIllustration.Draw(150 * Scale, days / PregnancyBook.DaysLong);
            ImGui.SameLine(0, 14 * Scale);
            ImGui.BeginGroup();
            ImGui.SetWindowFontScale(1.2f);
            ImGui.TextColored(Theme.PinkSoft, TrimesterNames[(int)stage] + (PregnancyBook.ExpectsTwins(p) ? " · 双胞胎" : ""));
            ImGui.SetWindowFontScale(1f);
            Theme.Pill(engine.InLabour ? "分娩中" : left <= 0 ? "已到预产期" : left >= 1 ? $"剩余 {Math.Ceiling(left):0} 天" : $"距离预产期 {ProfileTimers.Describe(p.DueUtc.Value - now)}", Theme.Pink);
            Theme.MutedText($"大小约为{BabyIllustration.SizeOn(days)}");
            if (p.FatherKey is { } father) Theme.MutedText($"父亲：{NameOf(father)}");

            ImGuiHelpers.ScaledDummy(4f);
            if (p.Craving is { } craving)
            {
                Theme.Icon(p.CravingMet ? FontAwesomeIcon.CheckCircle : FontAwesomeIcon.Cookie, p.CravingMet ? Theme.Good : Theme.Warning);
                ImGui.SameLine();
                ImGui.TextUnformatted(p.CravingMet ? $"渴求已满足：{CravingBook.Describe(craving)}" : $"渴求：{CravingBook.Describe(craving)}");
            }
            Theme.MutedWrapped($"每日渴求 · {DailyResetText(now)}");
            if (p.Unsatisfied) ImGui.TextColored(Theme.Warning, "渴求未满足：在满足之前，兴奋度增长减慢。");
            Theme.MutedText($"兴奋度增长 ×{PregnancyBook.ArousalFactor(p, now):0.####} · 场景经验 ×{PregnancyBook.PregnantTickXp}");
            ImGui.EndGroup();
            if (p.MilkComingTold && p.LactationEnabled) Theme.MutedText($"即将泌乳 · 分娩时储量 {PregnancyBook.MilkAtBirth}%");
            DrawLabour(engine);
            if (!PregnancyBook.IsConfirmed(p)) return;
            Theme.MutedWrapped(stage switch
            {
                PregnancyStage.First when Nurture.IsQueasy(p, now) =>
                    $"孕吐中 · 今日有效互动 {Nurture.SceneSecondsToday(p, now) / 60:0.#}/5 分钟，或满足渴求即可缓解。缓解后照护 +2，今日兴奋度增长额外 ×1.1。",
                PregnancyStage.First => "孕吐已缓解 · 今日兴奋度增长额外 ×1.1。",
                PregnancyStage.Second => "有旁观者或参与多人场景时，场景经验额外 ×1.1。",
                _ => "与孩子的父亲或羁绊伴侣互动时，场景经验额外 ×1.15。",
            });
            DrawSelfRub(engine, now);
            ImGui.SameLine();
            Theme.MutedText($"今日接受抚摸 {p.RubsToday}/{Nurture.RubsADay}");
            if (days >= PregnancyBook.KickDay)
            {
                Theme.MutedText($"今日胎动 {p.KicksToday}/{balance.KicksADay} · 本次孕期共 {p.Kicks} 次");
                if (ImGui.IsItemHovered()) ImGui.SetTooltip($"有效互动时可能发生胎动，每次照护 +{Nurture.Kick}。附近 {SceneEngine.BellyReachYalms} 星码内的玩家也能感受到。");
            }
            var outcome = Nurture.Outcome(p.Nurture);
            Theme.GradientBar((float)(p.Nurture / Nurture.Max), Theme.VioletDeep, Theme.Pink,
                $"照护 {p.Nurture:0}/{Nurture.Max} · 分娩罪币 ×{Nurture.SinsFactor(outcome):0.##}");
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"满足渴求 +{Nurture.Craving}。与孩子的父亲或羁绊伴侣互动每 5 分钟 +1，其他场景（含单人）每 10 分钟 +1。\n每日场景上限 +{Nurture.SceneADay}，{DailyResetText(now)}。照护满值时每个孩子额外获得一个特征。");
            var next = Nurture.Next(p.Nurture);
            var milestone = next is { } n ? $"{n.From} 点达到「{Nurture.Name(n.Outcome)}」" : "万般呵护 · 每个孩子额外获得一个特征";
            Theme.MutedWrapped($"今日场景照护 {p.SceneNurtureToday}/{Nurture.SceneADay} · {milestone}");
            Theme.MutedText(p.CheckUps.Contains(stage.ToString()) ? "本阶段已产检" : "本阶段未产检 · 可在商店购买「产检」");
            if (p.Expecting is { } children) DrawChildren(engine, children, "expecting", born: false);
        }, stripe: Theme.Pink);
    }

    /// The cycle in the header, under arousal, in its own section: the week as seven dots, today's phase and chance.
    private void DrawHeaderCycle(CharacterSave save, float width)
    {
        var p = save.Pregnancy;
        var now = DateTime.UtcNow;
        if (!PregnancyBook.ShowsCycle(p, now)) return;

        var day = CycleClock.DayAt(p.CycleStartUtc, now);
        var phase = CycleClock.PhaseOf(day);
        var chance = PregnancyBook.ShownConceptionChance(save, now, false, 0, false);

        ImGuiHelpers.ScaledDummy(2f);
        var y = ImGui.GetCursorScreenPos().Y;
        var x = ImGui.GetCursorScreenPos().X;
        ImGui.GetWindowDrawList().AddLine(new Vector2(x, y), new Vector2(x + width, y), ImGui.GetColorU32(Theme.Alpha(Theme.Violet, 0.35f)), 1f);
        ImGuiHelpers.ScaledDummy(4f);

        DrawCycleStrip(day);
        ImGui.SameLine(0, 10f * Scale);
        ImGui.BeginGroup();
        ImGui.TextColored(PhaseColor(phase.Phase), $"第 {day} 天 · {Zh.Phase(phase.Phase)}");
        Theme.MutedText(ItemBook.PreventsConception(save, now)
            ? "避孕生效中"
            : $"受孕概率 {chance:P0} · {ProfileTimers.Describe(CycleClock.NextPhaseAt(p.CycleStartUtc, now) - now)}后进入下一阶段");
        ImGui.EndGroup();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip($"今日兴奋度增长倍率 ×{phase.ArousalFactor:0.##}。只有可使人受孕的伴侣在阴道内射才可能导致怀孕。");
    }

    /// Seven dots, one per day, coloured by phase, with today ringed.
    private static void DrawCycleStrip(int today)
    {
        var dl = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        var radius = 7f * Scale;
        var gap = 22f * Scale;
        for (var day = 1; day <= CycleClock.Length; day++)
        {
            var at = start + new Vector2(radius + (day - 1) * gap, radius + 2 * Scale);
            var color = PhaseColor(CycleClock.PhaseOf(day).Phase);
            dl.AddCircleFilled(at, radius, ImGui.GetColorU32(day == today ? color : Theme.Alpha(color, 0.35f)), 20);
            if (day == today) dl.AddCircle(at, radius + 3 * Scale, ImGui.GetColorU32(Theme.Text), 20, 1.5f);
        }
        ImGui.Dummy(new Vector2(CycleClock.Length * gap, radius * 2 + 6 * Scale));
    }

#if DEBUG
    // ── Debug ────────────────────────────────────────────────────────────────

    private int debugCycleDay = 4;

    private enum PregnancyPanel { Status, Cycle, Conception, Progress, Care, Craving, Labour, Milk }

    private void DrawMilkFx(SceneEngine engine)
    {
        var canTest = engine.CanShowPush && scene.SlappyAvailable && !scene.Sandbox && !Plugin.ClientState.IsGPosing;
        ImGui.BeginDisabled(!canTest);
        if (ImGui.SmallButton("测试 Slappy 用力特效")) scene.SlappyPush();
        ImGui.EndDisabled();
        Theme.MutedWrapped(canTest
            ? "直接播放一次，其他 Slappy 玩家可见。无需怀孕或开启特效，不计入分娩进度。"
            : "需要启用 Slappy 模式并配置前穴。隐藏、沙盒和 GPose 中无法测试。");
        ImGui.BeginDisabled(!engine.CanShowMilk || !scene.SlappyAvailable || scene.Sandbox || Plugin.ClientState.IsGPosing);
        if (ImGui.SmallButton("测试 Slappy 排乳特效")) scene.SlappyMilk();
        ImGui.EndDisabled();
        Theme.MutedWrapped("仅播放一次，不消耗储量。其他 Slappy 玩家可见，会结束正在运行的泌乳循环。");
        ImGui.BeginDisabled(!engine.CanGropeOnMilk || scene.Sandbox || Plugin.ClientState.IsGPosing);
        if (ImGui.SmallButton("测试自身挤压动作（4 秒）")) scene.SlappyGrope(null);
        ImGui.EndDisabled();
        Theme.MutedWrapped($"Slappy 手部状态（只读反射） · {scene.MilkGrabStatus}");
    }

    private void DrawPregnancyDebug(SceneEngine engine, PregnancyPanel panel)
    {
        if (panel == PregnancyPanel.Conception)
        {
            Theme.MutedWrapped(engine.DebugChance(DateTime.UtcNow));
            ImGui.Separator();
            Theme.MutedWrapped(engine.DebugRoll);
        }
        var save = engine.Save;
        var p = save.Pregnancy;
        var now = DateTime.UtcNow;
        if (!p.Enabled)
        {
            if (panel != PregnancyPanel.Status)
            {
                if (ImGui.SmallButton("前往怀孕状态")) JumpDebug("debugPregnancy");
                return;
            }
            Theme.MutedText("未开启。可前往设置开启，或：");
            ImGui.SameLine();
            if (ImGui.SmallButton("立即启用双方角色")) engine.EnablePregnancy(true, true, 4, now);
            return;
        }

        var stage = PregnancyBook.StageOf(p, now);
        if (panel == PregnancyPanel.Status)
        {
            Theme.MutedWrapped($"角色：{(p.CanCarry ?  "可怀孕 " : "")}{(p.CanBreed ? "可使人受孕" : "")}  阶段：{TrimesterNames[(int)stage]}  分娩：{p.Births}  受孕：{p.Conceptions}  作为父亲的子女数：{p.Fathered}");
            Theme.MutedWrapped($"家庭标签　{engine.OwnKin()?.Format() ?? "无"}");
            if (PregnancyBook.IsSecret(p))
            {
                Theme.MutedWrapped($"隐性怀孕（来源：{(p.ConceivedSource == "scene" ? "场景" : p.ConceivedSource ?? "?")}）：验孕或第 {PregnancyBook.RevealDay:0} 天后才会显示。");
                ImGui.SameLine();
                if (ImGui.SmallButton("立即确认")) PregnancyBook.Confirm(p, now);
            }
            if (PregnancyBook.IsRecovering(p, now))
            {
                Theme.MutedText($"恢复至 {p.RecoveryUntilUtc:g} UTC");
                ImGui.SameLine();
                if (ImGui.SmallButton("结束恢复期")) p.RecoveryUntilUtc = now;
            }
            if (ImGui.SmallButton("孕腹预览")) JumpDebug("debugBelly");
            ImGui.SameLine();
            if (ImGui.SmallButton("动作与特效")) JumpDebug("debugMilkFx");
        }
        else if (panel == PregnancyPanel.Milk)
        {
            if (!p.LactationEnabled) { Theme.MutedText("请先在设置中开启产后泌乳。"); return; }
            Theme.MutedText($"储量 {engine.MilkLevel(now):0.0}% · 累计排乳 {p.Milkings} 次 · 胀痛 {(p.Aching ? "是" : "否")}");
            Theme.MutedText($"泌乳对应父亲 {p.LactationFatherKey ?? "无"} · 协助排乳 {p.MilkingsGiven} 次");
            if (ImGui.SmallButton("模拟产后泌乳"))
                Lactation.Start(p, now, startLevel: PregnancyBook.MilkAtBirth, fatherKey: $"{SceneService.DebugName}@{SceneService.DebugWorld}");
            if (engine.IsLactating(now))
            {
                ImGui.SameLine();
                if (ImGui.SmallButton("填满乳汁")) p.MilkEmptiedUtc = now.AddHours(-Lactation.HoursToFull);
                ImGui.SameLine();
                if (ImGui.SmallButton("模拟胀痛")) p.Aching = true;
                ImGui.SameLine();
                if (ImGui.SmallButton("结束泌乳")) Lactation.Clear(p);
                DrawMilk(engine, now);
            }
        }
        else if (panel is PregnancyPanel.Cycle or PregnancyPanel.Conception)
        {
            if (!PregnancyBook.HasCycle(p, now)) { Theme.MutedText("当前没有生理周期。"); return; }
            if (panel == PregnancyPanel.Cycle)
            {
                var day = CycleClock.DayAt(p.CycleStartUtc, now);
                var chance = PregnancyBook.ConceptionChance(save, now, false, 0, false);
                Theme.MutedWrapped($"周期第 {day} 天（{Zh.Phase(CycleClock.PhaseOf(day).Phase)}），当前概率 {chance:P0}，倍率 ×{p.ChanceFactor:0.##}，兴奋度 ×{PregnancyBook.ArousalFactor(p, now):0.##}");
                ImGui.SetNextItemWidth(120 * Scale);
                ImGui.SliderInt("##debugCycleDay", ref debugCycleDay, 1, CycleClock.Length, "第 %d 天");
                ImGui.SameLine();
                if (ImGui.Button("设置周期日")) p.CycleStartUtc = now.Date.AddDays(-(debugCycleDay - 1));
                if (ImGui.SmallButton("受孕与双胞胎")) JumpDebug("debugConception");
            }
            else
            {
                var force = engine.ForceTwins;
                if (ImGui.Checkbox("下次成功受孕时强制双胞胎（仅一次）", ref force)) engine.ForceTwins = force;
                if (ImGui.Button("立即受孕")) engine.DebugConceive(now, new PeerRecord { Name = SceneService.DebugName, World = SceneService.DebugWorld });
            }
        }
        else if (!PregnancyBook.IsPregnant(p)) Theme.MutedText("当前未怀孕。");
        else if (panel == PregnancyPanel.Care)
        {
            if (!PregnancyBook.IsConfirmed(p)) { Theme.MutedText("请先确认怀孕。"); return; }
            Theme.MutedText($"今天接受抚摸 {p.RubsToday}/{Nurture.RubsADay} · 累计接受 {p.RubsReceived} · 累计抚摸他人 {p.RubsGiven}");
            if (ImGui.SmallButton("重置本阶段产检次数"))
            {
                p.CheckUps.Remove(stage.ToString());
                engine.Flush();
            }
            var care = (int)p.Nurture;
            if (ImGui.SliderInt("照护值", ref care, 0, (int)Nurture.Max, "%d", ImGuiSliderFlags.AlwaysClamp)) p.Nurture = care;
            if (ImGui.IsItemDeactivatedAfterEdit()) engine.Flush();
            Theme.MutedWrapped($"今日场景照护 {p.SceneNurtureToday}/{Nurture.SceneADay} · 父亲或羁绊伴侣 {p.CloseSceneSecondsToday:0} 秒 · 其他 {p.OtherSceneSecondsToday:0} 秒");
        }
        else if (panel == PregnancyPanel.Progress)
        {
            var days = PregnancyBook.DaysPregnant(p, now);
            if (PregnancyBook.IsConfirmed(p))
            {
                if (ImGui.SmallButton("强制胎动")) engine.DebugKick(now);
                if (ImGui.IsItemHovered()) ImGui.SetTooltip("跳过天数、概率、间隔和次数限制。会增加照护和统计，并重置胎动间隔。");
                ImGui.SameLine();
                var gap = balance.KickGapSeconds - (now - p.LastKickUtc).TotalSeconds;
                Theme.MutedText($"今日 {p.KicksToday}/{balance.KicksADay} · 本次孕期 {p.Kicks} · 间隔剩余 {Math.Max(0, Math.Ceiling(gap)):0} 秒");
            }
            Theme.MutedWrapped($"本次怀孕 {PregnancyBook.ChildrenExpected(p)} 胎 · 已生育 {p.ChildrenBorn} 名子女");
            Theme.MutedWrapped($"第 {days:0.0} 天，共 {PregnancyBook.DaysLong:0} 天，预产期 {p.DueUtc:g} UTC，父亲 {p.FatherKey}");
            ImGui.BeginDisabled(engine.InLabour);
            if (ImGui.Button("-1 天")) Shift(p, 1);
            ImGui.SameLine();
            if (ImGui.Button("+1 天")) Shift(p, -1);
            ImGui.SameLine();
            if (ImGui.Button("下一孕期")) Shift(p, -(stage == PregnancyStage.First ? 5 - days : stage == PregnancyStage.Second ? 10 - days : 0));
            ImGui.EndDisabled();
            ImGuiHelpers.ScaledDummy(2f);
            var size = Math.Min(70 * Scale, (ImGui.GetContentRegionAvail().X - 4 * ImGui.GetStyle().ItemSpacing.X) / 5);
            for (var preview = 0; preview <= 4; preview++)
            {
                if (preview > 0) ImGui.SameLine();
                BabyIllustration.Draw(size, preview / 4.0);
            }
            Theme.MutedText("第 0、3.5、7、10.5、14 天的发育情况。");
        }
        else if (panel == PregnancyPanel.Craving)
        {
            Theme.MutedWrapped($"渴求：{(p.Craving is { } desire ? CravingBook.Describe(desire) : "无")}（第 {p.CravingDay} 天），今日已满足：{(p.CravingMet ? "是" : "否")}，欲求不满：{(p.Unsatisfied ? "是" : "否")}，场景秒数 {p.CravingSeconds:0}");
            if (ImGui.Button("更换渴求")) p.CravingDay = "";
            ImGui.SameLine();
            if (ImGui.Button("设为未满足")) p.Unsatisfied = true;
        }
        else if (panel == PregnancyPanel.Labour)
        {
            ImGui.BeginDisabled(engine.InLabour);
            if (ImGui.Button("模拟临产")) Shift(p, (now - p.DueUtc!.Value).TotalDays);
            ImGui.EndDisabled();
            ImGui.SameLine();
            if (ImGui.Button("立即分娩"))
            {
                p.DueUtc = now;
                Labour.Finish(p, false);
            }
            if (engine.InLabour)
                Theme.MutedText($"已用力 {p.LabourPushes}/{engine.PushesNeeded} · 错过 {p.LabourMissed} 次 · 剩余 {p.LabourSecondsLeft:0.#} 秒");
            if (ImGui.Button("结束妊娠（不分娩）")) PregnancyBook.MorningAfter(p, p.ConceivedUtc!.Value);
        }
        if (ImGui.Button("保存怀孕设置")) scene.SaveProgress();
    }

    /// Moves the pregnancy as if <paramref name="days"/> fewer had passed; negative moves it forward.
    private static void Shift(PregnancyState p, double days)
    {
        p.ConceivedUtc = p.ConceivedUtc!.Value.AddDays(days);
        p.DueUtc = p.DueUtc!.Value.AddDays(days);
    }
#endif

    private static bool DrawBellySliders(ref BellyTuning tuning, out bool finished)
    {
        var (size, pitch, yaw) = tuning.Clamped();
        size *= 100;
        ImGui.SetNextItemWidth(220 * Scale);
        var changed = ImGui.SliderFloat("最大尺寸", ref size, 0, 150, "%.0f%%", ImGuiSliderFlags.AlwaysClamp);
        finished = ImGui.IsItemDeactivatedAfterEdit();
        ImGui.SetNextItemWidth(220 * Scale);
        changed |= ImGui.SliderFloat("上下方向", ref pitch, -45, 45, "%+.0f°", ImGuiSliderFlags.AlwaysClamp);
        finished |= ImGui.IsItemDeactivatedAfterEdit();
        ImGui.SetNextItemWidth(220 * Scale);
        changed |= ImGui.SliderFloat("左右方向", ref yaw, -45, 45, "%+.0f°", ImGuiSliderFlags.AlwaysClamp);
        finished |= ImGui.IsItemDeactivatedAfterEdit();
        if (changed) tuning = new(size / 100, pitch, yaw);
        return changed;
    }

    // ── Settings ─────────────────────────────────────────────────────────────

    /// The whole-pregnancy belly, which goes on once a pregnancy is confirmed whether or not tier visuals are on.
    private void DrawBellyPicker(PregnancyState p)
    {
        ImGuiHelpers.ScaledDummy(2f);
        var slot = new VisualSlot(p.Visuals, PregnancyVisualPlan.BellyKey, "腹部", Theme.Pink);
        p.Visuals.TryGetValue(slot.Key, out var choice);
        if (editingBelly != p)
        {
            editingBelly = p;
            customizeProfiles = null;
            bellyKind = choice == null ? 0 : (int)choice.Kind + 1;
            bellyFilter = "";
        }
        ImGui.TextColored(Theme.Pink, "孕肚");
        ImGui.SameLine();
        Theme.MutedWrapped(choice switch
        {
            null => "无",
            { Kind: VisualKind.CustomizePlus } => "Customize+ 分孕期预设",
            { Kind: VisualKind.BoneBelly } => "骨骼孕腹（试用）",
            _ => VisualSet.Describe(choice),
        });
        Theme.MutedWrapped("确认怀孕后启用，分娩时移除。孕肚只能选一种。启用阶段外观后，对应孕期的外观会优先替换孕肚。");
        ImGui.PushID("belly");
        if (Theme.Choice("bellyKind", BellyKinds, ref bellyKind))
        {
            bellyFilter = "";
            if (bellyKind == 3 && choice?.Kind != VisualKind.BoneBelly)
                SetVisual(slot, PregnancyVisualPlan.Bone());
            else if (bellyKind == 4 && choice?.Kind != VisualKind.CustomizePlus)
                SetVisual(slot, new TierVisual { Kind = VisualKind.CustomizePlus, Name = "Customize+" });
            else if (bellyKind == 0 && choice != null) SetVisual(slot, null);
        }
        if (bridges.ProfileProblem is { } problem) ImGui.TextColored(Theme.Warning, problem);
        if (bellyKind is 1 or 2 && (choice == null || bellyKind != (int)choice.Kind + 1))
            Theme.MutedWrapped("可组合一个设计和多个模组。选择骨骼孕腹会替换整组外观。");
        if (bellyKind == 1) DrawDesignPicker(slot, ref bellyFilter);
        else if (bellyKind == 2) DrawModPicker(slot, ref bellyFilter);
        else if (bellyKind == 4)
        {
            Theme.NewBadge(false);
            Theme.MutedWrapped("每个孕期可选择一个 Customize+ 预设。未选的孕期不自动启用预设。手动开启的预设不会由 Corr 关闭。");
            if (bridges.Customize.Problem is { } missing) Theme.MutedWrapped(missing);
            else
            {
                if (ImGui.SmallButton("刷新预设") || customizeProfiles == null) customizeProfiles = bridges.Customize.Profiles() ?? [];
                if (customizeProfiles.Count == 0) Theme.MutedText("没有可用预设。");
            }
            for (int i = 0; i < PregnancyVisualPlan.Keys.Count; i++)
            {
                var key = PregnancyVisualPlan.Keys[i];
                p.BellyProfiles.TryGetValue(key, out var saved);
                ImGui.SetNextItemWidth(240 * Scale);
                if (!ImGui.BeginCombo(TrimesterNames[i + 1], saved?.Name ?? "无")) continue;
                if (ImGui.Selectable("无", saved == null) && p.BellyProfiles.Remove(key)) scene.SaveProgress();
                foreach (var profile in customizeProfiles ?? [])
                {
                    if (!ImGui.Selectable($"{profile.Name}##{profile.Id}", saved?.DesignId == profile.Id)) continue;
                    p.BellyProfiles[key] = new TierVisual { Kind = VisualKind.CustomizePlus, DesignId = profile.Id, Name = profile.Name };
                    scene.SaveProgress();
                }
                ImGui.EndCombo();
            }
        }
        else if (bellyKind == 3)
        {
            bellyControlsDrawn = true;
            if (ImGui.SmallButton(scene.Belly.SettingsPreview ? "结束孕腹预览" : "预览足月孕腹"))
                scene.Belly.SettingsPreview = !scene.Belly.SettingsPreview;
            Theme.NewBadge();
            DrawBellyCompatibility();
            Theme.MutedWrapped("默认仅自己可见，随孕期增长，拍照模式暂停。");
            ImGui.PushID("bellySettings");
            var share = settings.ShareBoneBelly;
            if (ImGui.Checkbox("向同步玩家分享我的骨骼孕腹", ref share))
            {
                settings.ShareBoneBelly = share;
                settings.Save();
            }
            Theme.MutedWrapped("通过 SimpleHeels 的 G1 标签仅分享当前隆起幅度，方向和调试预览仅自己可见。暂停或隐藏时停止分享。双胞胎隆起为同期的 1.25 倍，不超过设定的最大尺寸。");
            var tuning = settings.BoneBellyTuning;
            if (DrawBellySliders(ref tuning, out var finished)) settings.BoneBellyTuning = tuning;
            if (ImGui.SmallButton("恢复默认尺寸和方向"))
            {
                settings.BoneBellyTuning = BellyTuning.Default;
                finished = true;
            }
            if (finished) settings.Save();
            Theme.MutedWrapped("根据皮肤与衣物选择腹骨或骨盆，配合下脊柱。普通骨架的方向变化较小，实际尺寸受腰背和臀部保护限制。识别到 Slappy 受方腹部膨起时，随孕期逐渐减弱，足月目标保留 30%。");
            ImGui.PopID();
        }
        ImGui.PopID();
    }

    private void DrawBellyCompatibility()
    {
        var belly = scene.Belly;
        if (belly.SettingsPreview)
            Theme.MutedWrapped(belly.Applied.HasValue ? "仅本地预览，离开本页自动结束。"
                : $"仅本地预览 · {belly.Status} · 离开本页自动结束。");
        if (belly.Applied is not { } applied || belly.Outfit.Result is not { } outfit) return;
        if (!applied)
        {
            ImGui.TextColored(Theme.Danger, $"无法应用骨骼孕腹 · {belly.Status}");
            return;
        }

        var rig = belly.Rig;
        if (rig.UsesDedicated || rig.UsesLower)
            ImGui.TextColored(Theme.Good, rig.UsesLower ? "下腹骨正常" : "专用腹骨正常");
        else
            ImGui.TextColored(Theme.Warning, "已使用普通骨架，隆起幅度受限。");

        var risk = rig.UsesLower ? outfit.LowerCoverage.ClothingRisk
            : outfit.Coverage.ClothingRisk || (!rig.UsesDedicated && outfit.LowerCoverage.ClothingRisk);
        if (risk) ImGui.TextColored(new Vector4(1f, .55f, .25f, 1f), "当前衣物可能出现穿模。");
    }

    private string newbornFilter = "";

    private void DrawNewbornSettings()
    {
        var show = settings.ShowNewborn;
        if (ImGui.Checkbox("分娩时显示新生儿", ref show))
        {
            settings.ShowNewborn = show;
            settings.Save();
        }
        Theme.NewBadge();
        if (!show) return;
        newbornControlsDrawn = true;
        Theme.MutedWrapped("仅自己可见。完全躺下后随用力进度出现，出生后保留 4 秒。襁褓需要 Penumbra，也可直接选用游戏宠物模型。");
        if (!settings.LieInLabour) Theme.MutedWrapped("请开启“分娩时自动躺下”，新生儿才会在分娩时显示。");
        var newborn = scene.Belly.Newborn;
        var current = newborn.ModelFor(settings.NewbornMinion).Name;
        ImGui.SetNextItemWidth(260 * Scale);
        if (ImGui.BeginCombo("新生儿模型", current.Length > 0 ? current : "未找到模型"))
        {
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##newbornFilter", "搜索宠物", ref newbornFilter, 64);
            if (ImGui.Selectable(Game.NewbornProp.SwaddledName, string.IsNullOrEmpty(settings.NewbornMinion)))
            {
                settings.NewbornMinion = "";
                settings.Save();
            }
            foreach (var (name, model) in newborn.Minions)
            {
                if (!name.Contains(newbornFilter, StringComparison.OrdinalIgnoreCase)) continue;
                if (!ImGui.Selectable($"{name}##{model}", name == settings.NewbornMinion)) continue;
                settings.NewbornMinion = name;
                settings.Save();
            }
            ImGui.EndCombo();
        }
        var size = settings.NewbornSize;
        ImGui.SetNextItemWidth(260 * Scale);
        if (ImGui.SliderFloat("新生儿尺寸", ref size, .2f, 3f, "%.2f 倍", ImGuiSliderFlags.AlwaysClamp))
        {
            settings.NewbornSize = size;
            settings.Save();
        }
        var previewing = newborn.Preview.HasValue;
        var blocked = !newborn.CanPreview || scene.Engine is not { IsPaused: false, InLabour: false } engine
            || engine.Save.Hidden || Plugin.ClientState.IsGPosing;
        ImGui.BeginDisabled(!previewing && blocked);
        if (ImGui.Button(previewing ? "结束预览" : "预览新生儿模型"))
            newborn.Preview = previewing ? null : 1f;
        ImGui.EndDisabled();
        Theme.NewBadge();
        if (blocked) Theme.MutedWrapped("暂停、隐藏、合影或分娩演出期间无法预览。");
        else if (newborn.Preview.HasValue)
            Theme.MutedWrapped("正在角色前方预览，可切换模型和调整尺寸。离开页面或关闭窗口后自动回收。");
        else Theme.MutedWrapped("可站立预览，仅自己可见，不改变分娩进度。");
        if (newborn.Problem is { } problem) Theme.MutedWrapped(problem);
    }

    private void DrawPregnancySettings(SceneEngine engine)
    {
        var p = engine.Save.Pregnancy;
        Theme.CardBox("pregnancy", () =>
        {
            Theme.Heading(FontAwesomeIcon.Seedling, "怀孕");
            var showLabour = settings.ShowOthersLabour;
            if (ImGui.Checkbox("显示其他玩家的分娩姿势", ref showLabour))
            {
                settings.ShowOthersLabour = showLabour;
                settings.Save();
            }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("显示 50 星码内最近的 8 名分娩玩家。移动或播放其他动作时暂停。Slappy 仅能识别涉及本人的 DPS 连接。");
            Theme.NewBadge();
            var showOthers = settings.ShowPeerBellies;
            if (ImGui.Checkbox("显示同步玩家分享的骨骼孕腹", ref showOthers))
            {
                settings.ShowPeerBellies = showOthers;
                settings.Save();
            }
            if (showOthers) Theme.MutedWrapped("优先读取上游 G1，兼容旧版中文 B1。G1 尺寸最高按 150% 显示。");
            if (scene.UseSlappy)
            {
                var grab = p.GropeOnMilk;
                if (ImGui.Checkbox("手动排乳时播放 Slappy 挤压动作", ref grab)) engine.SetGropeOnMilk(grab);
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip("自己排乳或请求协助后检测到对方排乳时，临时切换目标并尝试播放 4 秒。需开启 DPS，对方需允许 Touch。\n有 DPS 连接、手部被占用或无法通过只读反射确认状态时跳过。不会影响排乳结算。");
                Theme.NewBadge();
            }
            if (!p.Enabled)
            {
                Theme.MutedWrapped("当前关闭。开启后周期为 7 天，可在场景中受孕，孕期为 14 天，期间会有渴求，商店也会出现相关物品。除同步的 Corruption 玩家外，其他人只有在你启用 Moodles 显示时才可能看到。");
                ImGui.Checkbox("我可以怀孕", ref draftCarry);
                ImGui.SameLine();
                ImGui.Checkbox("我可以使人受孕", ref draftBreed);
                if (draftCarry)
                {
                    ImGui.SetNextItemWidth(160 * Scale);
                    ImGui.SliderInt("今天是周期第几天", ref draftCycleDay, 1, CycleClock.Length);
                    ImGui.SameLine();
                    Theme.MutedWrapped(Zh.Phase(CycleClock.PhaseOf(draftCycleDay).Phase));
                }
                if (Theme.PrimaryButton(FontAwesomeIcon.Check, "开启")
                    && engine.EnablePregnancy(draftCarry, draftBreed, draftCycleDay, DateTime.UtcNow) is { } refusal)
                    Notifier.Info(refusal);
                return;
            }

            Theme.Pill(p.CanCarry && p.CanBreed ? "可怀孕和使人受孕" : p.CanCarry ? "可怀孕" : "可使人受孕", Theme.Pink);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            Theme.MutedWrapped($"已分娩 {p.Births} 次");
            if (p.CanCarry)
            {
                var lactation = p.LactationEnabled;
                if (ImGui.Checkbox("产后泌乳", ref lactation)) engine.SetLactation(lactation);
                Theme.NewBadge();
                Theme.MutedWrapped($"分娩后泌乳 {Lactation.Days} 天，照护达到 70 / 100 点额外延长 1 / 2 天。初始储量 {PregnancyBook.MilkAtBirth}%，{Lactation.HoursToFull} 小时从空到满。满 {Lactation.MilkFrom}% 后可在主页、HUD 或用 /corr milk 排乳，场景中高潮也会自动排乳。满量奖励 {Lactation.SinsWhenFull} 罪币。");
                Theme.MutedWrapped($"泌乳时兴奋增长 ×{Lactation.ArousalWhile}。北京时间 23 点结算时若满量且当日未排乳，胀痛期间改为 ×{Lactation.ArousalAching}，排乳后恢复。关闭会立即结束当前泌乳期。");
                if (p.LactationEnabled)
                {
                    if (scene.UseSlappy)
                    {
                        var showMilk = p.ShowMilk;
                        if (ImGui.Checkbox("排乳时播放 Slappy 特效", ref showMilk)) engine.SetShowMilk(showMilk);
                        if (ImGui.IsItemHovered())
                            ImGui.SetTooltip("成功排乳时执行一次 /slappy milk，需在 Slappy 开启 Cum。其他 Slappy 玩家可见。\n这会结束正在运行的泌乳循环。关闭此项不影响 Slappy 自身的自动泌乳设置。");
                        Theme.NewBadge();
                    }
                    var milkPermission = Math.Max(0, Array.IndexOf(CarePermissionValues, p.MilkedBy));
                    ImGui.SetNextItemWidth(150 * Scale);
                    if (ImGui.Combo("允许谁协助排乳", ref milkPermission, CarePermissions, CarePermissions.Length))
                        engine.SetMilkedBy(CarePermissionValues[milkPermission]);
                    Theme.NewBadge();
                    Theme.MutedWrapped("父亲指本次泌乳对应的孩子父亲。「伴侣」还包括羁绊伴侣和当前有效场景的主搭档。距离限 5 星码。选中泌乳中的玩家后，/corr milk 会向对方发出请求。");
                }
                var lie = settings.LieInLabour;
                if (ImGui.Checkbox("分娩时自动躺下", ref lie))
                {
                    settings.LieInLabour = lie;
                    settings.Save();
                }
                if (ImGui.IsItemHovered()) ImGui.SetTooltip("仅改变本机看到的姿势。移动、其他动作或 DPS 互动时暂停。");
                Theme.NewBadge();
                DrawNewbornSettings();
                var rubHand = settings.ShowBellyRub;
                if (ImGui.Checkbox("抚摸自己孕腹时播放右手动作", ref rubHand))
                {
                    settings.ShowBellyRub = rubHand;
                    settings.Save();
                }
                if (ImGui.IsItemHovered()) ImGui.SetTooltip("持续 4.5 秒。手部占用或动作冲突时跳过，不影响照护结算。");
                Theme.NewBadge();
                var labour = p.LabourEnabled;
                if (ImGui.Checkbox("互动分娩", ref labour)) engine.SetLabour(labour);
                Theme.NewBadge();
                Theme.MutedWrapped($"到期后在主页、HUD 或用 /corr labour 开始。每 {Labour.Every} 秒宫缩一次，后 {Labour.Open} 秒可点击用力或输入 /corr push，每次照护 +{Nurture.Push}。独自需 {Labour.Pushes} 次，{Labour.ReachYalms} 星码内有玩家陪伴时需 {Labour.PushesWithCompany} 次。陪伴照护 +{Nurture.Companion}，父亲或羁绊伴侣共 +{Nurture.CloseCompanion}。在线 {balance.LabourSeconds / 60:0.#} 分钟后自动完成，离线暂停。关闭后到期自动分娩，进行中的分娩会立即完成。");
                if (scene.UseSlappy)
                {
                    ImGui.BeginDisabled(!p.LabourEnabled);
                    var showPush = p.ShowPush;
                    if (ImGui.Checkbox("用力时播放 Slappy 特效", ref showPush)) engine.SetShowPush(showPush);
                    ImGui.EndDisabled();
                    Theme.NewBadge();
                    Theme.MutedWrapped("每次有效用力时触发 Squirt，其他 Slappy 玩家可见。需在 Slappy 配置前穴并开启 Cum。");
                }
                var permission = Math.Max(0, Array.IndexOf(CarePermissionValues, p.RubbedBy));
                ImGui.SetNextItemWidth(150 * Scale);
                if (ImGui.Combo("允许谁抚摸孕腹", ref permission, CarePermissions, CarePermissions.Length))
                    engine.SetRubbedBy(CarePermissionValues[permission]);
                Theme.NewBadge();
                Theme.MutedWrapped("「父亲和羁绊」允许孩子的父亲或已建立羁绊的玩家。「伴侣」还包括当前有效场景的主搭档。距离限 5 星码，每人每天一次，每天最多接受三次。");
                var factor = (float)p.ChanceFactor;
                ImGui.SetNextItemWidth(200 * Scale);
                if (ImGui.SliderFloat("受孕概率", ref factor, (float)PregnancyBook.MinChanceFactor, (float)PregnancyBook.MaxChanceFactor, "×%.2f",
                        ImGuiSliderFlags.Logarithmic))
                {
                    p.ChanceFactor = Math.Round(factor, 2);
                    scene.SaveProgress();
                }
                if (ImGui.IsItemDeactivatedAfterEdit()) scene.SaveProgress();
                var untagged = p.AllowUntaggedBreeders;
                var anal = p.AnalCanConceive;
                if (ImGui.Checkbox("允许没有 Corr 标签的搭档使我受孕", ref untagged))
                {
                    p.AllowUntaggedBreeders = untagged;
                    scene.SaveProgress();
                }
                if (ImGui.Checkbox("允许后穴受孕（与前穴同概率）", ref anal))
                {
                    p.AnalCanConceive = anal;
                    scene.SaveProgress();
                }
                Theme.MutedWrapped($"×1 为默认值，排卵日受孕率最高为 {CycleClock.PhaseOf(5).ConceptionChance:P0}。Slappy 需允许对应部位。Cummy 需 API 6 并开启伴侣高潮覆盖效果。标签同步中断也可能被视为无标签。");
                DrawBellyPicker(p);
            }
            // Breeding can change any time. Carrying is locked during a confirmed pregnancy, since turning it off would
            // end it; a secret pregnancy can't lock it, or the lock would give it away.
            {
                var pregnant = PregnancyBook.IsConfirmed(p);
                var carry = p.CanCarry;
                var breed = p.CanBreed;
                ImGui.BeginDisabled(pregnant);
                var carryChanged = ImGui.Checkbox("我可以怀孕##now", ref carry);
                ImGui.EndDisabled();
                if (pregnant && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    ImGui.SetTooltip("怀孕期间无法修改。关闭怀孕功能会终止当前妊娠。");
                if (carryChanged | ImGui.Checkbox("我可以使人受孕##now", ref breed))
                {
                    if (engine.EnablePregnancy(carry, breed, carry && !p.CanCarry ? PregnancyBook.DefaultStartDay
                            : CycleClock.DayAt(p.CycleStartUtc, DateTime.UtcNow), DateTime.UtcNow) is { } refusal)
                        Notifier.Info(refusal);
                }
            }

            if (!confirmingPregnancyOff)
            {
                if (ImGui.Button("关闭怀孕功能")) confirmingPregnancyOff = true;
                return;
            }
            ImGui.TextColored(Theme.Warning, PregnancyBook.IsConfirmed(p)
                ? "将终止妊娠，不会分娩，同时停止周期。"
                : "周期和渴求也会停止。");
            if (Theme.DangerButton(FontAwesomeIcon.Ban, "确认关闭"))
            {
                engine.DisablePregnancy();
                confirmingPregnancyOff = false;
            }
            ImGui.SameLine();
            if (ImGui.Button("取消##pregnancyOff")) confirmingPregnancyOff = false;
        }, stripe: p.Enabled ? Theme.Pink : null);
    }
}
