using System;
using System.Numerics;
using Corruption.Core;
using Corruption.Scene;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace Corruption.Windows;

/// The optional at-a-glance view. Hidden in cutscenes and GPose along with the rest of the UI, by Dalamud.
public sealed class HudWindow : Window
{
    private const ImGuiWindowFlags BaseFlags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.AlwaysAutoResize
        | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoSavedSettings;

    private const float BaseWidth = 230f;

    private static readonly float[] Scales = [0.85f, 1f, 1.25f];

    private readonly Settings settings;
    private readonly SceneService scene;
    private readonly Balance balance;
    private readonly Action openMainWindow;

    public HudWindow(Settings settings, SceneService scene, Balance balance, Action openMainWindow) : base("Corruption 状态栏###CorruptionHud", BaseFlags)
    {
        this.settings = settings;
        this.scene = scene;
        this.balance = balance;
        this.openMainWindow = openMainWindow;
        RespectCloseHotkey = false;
        IsOpen = true;
        Position = new Vector2(settings.HudX, settings.HudY);
        PositionCondition = ImGuiCond.Appearing;
    }

    /// Shown when turned on, and during a scene with a partner if that's chosen. A scene counts from its first verified
    /// tick until it has ended, so a brief interruption doesn't make the HUD blink.
    public override bool DrawConditions()
        => scene.Engine is { } engine
           && (settings.ShowHud || settings.HudDuringScenes && engine.Status.SceneStartedUtc is not null);

    public override void PreDraw()
        => Flags = settings.HudLocked ? BaseFlags | ImGuiWindowFlags.NoMove : BaseFlags;

    public override void Draw()
    {
        using var content = Theme.Content();
        if (TourService.Wanted == TourAnchors.Hud)
            TourService.AnchorRect(TourAnchors.Hud, ImGui.GetWindowPos(), ImGui.GetWindowPos() + ImGui.GetWindowSize());
        if (scene.Engine is not { } engine) return;
#if DEBUG
        if (scene.Sandbox) Theme.Pill("沙盒 · 进度不保存", Theme.Warning);
#endif
        if (engine.IsExcluded)
        {
            Theme.MutedText(SceneCheck.Describe(SceneFailure.Lalafell));
            return;
        }
        var size = Scales[Math.Clamp(settings.HudSize, 0, Scales.Length - 1)];
        ImGui.SetWindowFontScale(size);
        var width = BaseWidth * size * ImGuiHelpers.GlobalScale;

        var save = engine.Save;
        var status = engine.Status;
        var tier = Progression.TierOf(save.Level);
        var stateColor = Theme.StateColor(status.State);
        var spacing = ImGui.GetStyle().ItemSpacing.X;

        // Row 1: who you are on the left, the menu on the right. The HUD widens rather than letting them overlap.
        var label = $"{Zh.Stage(tier)} ♥ {save.Level} 级";
        if (save.Prestige > 0) label += $" {PrestigeRules.Label(save.Prestige, balance.StarsWithBonus)}";
        var buttonWidth = Theme.IconOnlyButtonWidth(FontAwesomeIcon.Bars);
        width = MathF.Max(width, Theme.PillWidth(label) + spacing * 2 + buttonWidth);
        var left = ImGui.GetCursorScreenPos().X;
        ImGui.Dummy(new Vector2(width, 0));

        Theme.Pill(label, Theme.TierColor(tier));
        ImGui.SameLine();
        ImGui.SetCursorScreenPos(new Vector2(left + width - buttonWidth, ImGui.GetItemRectMin().Y));
        if (ImGuiComponents.IconButton(FontAwesomeIcon.Bars)) openMainWindow();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("打开或关闭 Corruption");

        // The title, and a moon event while one is on.
        var title = TitleBook.Equipped(save);
        var moon = engine.MoonAt(DateTime.UtcNow);
        if (title is not null)
            ImGui.TextColored(new Vector4(PlateComposer.TitleColor(title), 1f), title.Name);
        if (moon.IsEvent)
        {
            if (title is not null) ImGui.SameLine();
            Theme.Icon(FontAwesomeIcon.Moon, Theme.VioletSoft);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"{EorzeaMoon.Name(moon.Phase)}：{EorzeaMoon.Effect(moon.Phase, balance)}。剩余 {MainWindow.Left(moon.PhaseEndsUtc - DateTime.UtcNow)}。");
        }

        // Row 2: the bars, exactly the HUD's width.
        Theme.XpBar(save.Xp, Progression.XpToNext(save.Level, balance), width: width);
        Theme.ArousalBar(save.Arousal, width: width);
        FinishControls.Edge(engine, width);

        // Row 3: the scene state, and why it isn't earning, wrapped to the HUD.
        // Everything below wraps at the HUD's edge, so a long name or message can't stretch it.
        ImGui.PushTextWrapPos(left + width - ImGui.GetWindowPos().X);
        Theme.StatusPill(Theme.StateName(status.State), stateColor);
        if (status.State is SceneState.Waiting or SceneState.Paused) ImGui.TextColored(stateColor, SceneCheck.Describe(status.Failure));

        if (status.Partner is { } partner) Line(FontAwesomeIcon.UserFriends, partner.Name, Theme.PinkSoft);
        else if (status.Act is { Solo: true })
        {
            var soloLeft = engine.SoloSecondsLeft(DateTime.UtcNow);
            Line(FontAwesomeIcon.User, soloLeft > 0 ? $"单人，剩余 {SceneSummaries.Length(soloLeft)}" : "单人：今日时长已用完",
                soloLeft > 0 ? Theme.VioletSoft : Theme.Warning);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(MainWindow.DailyResetText(DateTime.UtcNow));
        }
        if (status.Act is { } act)
        {
            var actLabel = scene.DpsLabel ?? act.DisplayName;
            Line(FontAwesomeIcon.Fire, scene.DpsAnimation is { } animation ? $"{actLabel} · {animation}" : actLabel, Theme.VioletSoft);
        }
        if (engine.IsPentUp)
            Line(FontAwesomeIcon.Fire, $"压抑，剩余 {SceneSummaries.Length(save.PentUpSecondsLeft)}", Theme.Warning);
        if (engine.IsGroupScene) Line(FontAwesomeIcon.Users, $"{engine.GroupSize} 人参与", Theme.PinkSoft);
        if (status.Watchers > 0) Line(FontAwesomeIcon.Eye, status.Watchers == 1 ? "1 人旁观" : $"{status.Watchers} 人旁观", Theme.Pink);
        if (status.SceneStartedUtc is { } started)
        {
            var elapsed = DateTime.UtcNow - started;
            var line = $"{(int)elapsed.TotalMinutes}:{elapsed.Seconds:00}";
            if (status.Fatigue < 1) line += $"  疲劳 {status.Fatigue:P0}";
            Line(FontAwesomeIcon.Clock, line, Theme.Muted);
        }

        FinishControls.Draw(engine, settings, width, compact: true);
        DrawStage(engine);

        ImGui.PopTextWrapPos();

        MainWindow.DrawMilk(engine, DateTime.UtcNow, width);
        DrawBaby(save, width);
        MainWindow.DrawLabour(engine);
        if (PregnancyBook.IsConfirmed(save.Pregnancy)) MainWindow.DrawSelfRub(engine, DateTime.UtcNow);
        MainWindow.DrawOtherRub(engine, scene);
        MainWindow.DrawOtherMilk(engine, scene);
        DrawEffects(save);
        SavePosition();
    }

    /// A small growing baby while pregnant, with the days to go beside it.
    private static void DrawBaby(CharacterSave save, float width)
    {
        var p = save.Pregnancy;
        if (!PregnancyBook.IsConfirmed(p)) return;
        var now = DateTime.UtcNow;
        var days = PregnancyBook.DaysPregnant(p, now);
        BabyIllustration.Draw(MathF.Min(64 * ImGuiHelpers.GlobalScale, width * 0.3f), days / PregnancyBook.DaysLong);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip($"大小约为{BabyIllustration.SizeOn(days)}");
        ImGui.SameLine();
        ImGui.BeginGroup();
        ImGui.TextColored(Theme.PinkSoft, PregnancyBook.ExpectsTwins(p) ? "已怀孕 · 双胞胎" : "已怀孕");
        var left = Math.Ceiling((p.DueUtc!.Value - now).TotalDays);
        Theme.MutedText(left <= 0 ? "已到预产期" : left <= 1 ? "今日预产" : $"剩余 {left:0} 天");
        if (p.Craving is { } craving && !p.CravingMet) Theme.MutedText($"渴求：{CravingBook.Describe(craving).ToLowerInvariant()}");
        ImGui.EndGroup();
    }

    /// One icon per item working now, with what's left on hover.
    private void DrawEffects(CharacterSave save)
    {
        var now = DateTime.UtcNow;
        var first = true;
        foreach (var (id, effect) in save.Effects)
        {
            if (!ItemBook.IsActive(save, id, now) || ItemCatalog.Find(id) is not { } item) continue;
            if (!first) ImGui.SameLine();
            first = false;
            Theme.Icon(ItemIcons.Of(id), Theme.PinkSoft);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"{item.Name}：{ItemIcons.Remaining(effect, now)}\n{item.EffectFor(scene.UseSlappy)}");
        }
    }

    private static void DrawStage(SceneEngine engine)
    {
        if (engine.Audience is { } audience)
        {
            var left = audience.SecondsLeft;
            Line(FontAwesomeIcon.TheaterMasks, left > 0
                ? $"观看 {audience.Performer.Name} · 今日剩余 {SceneSummaries.Length(left)}"
                : $"观看 {audience.Performer.Name} · 今日旁观额度已用完", left > 0 ? Theme.VioletSoft : Theme.Warning);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(MainWindow.DailyResetText(DateTime.UtcNow));
        }
        if (!engine.OnStage && engine.Status.Act is null) return;
        if (ImGui.SmallButton(engine.OnStage ? "离开舞台" : "登台")) Notifier.Info(engine.ToggleStage());
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("登台后，其他 Corruption 玩家观看你的已识别动作可获得收益，每天最多 30 分钟，北京时间 23:00 重置。\n不影响你自己的收益。也可输入 /corr stage 切换。");
        if (!engine.OnStage) Theme.NewBadge();
    }

    private static void Line(FontAwesomeIcon icon, string text, Vector4 color)
    {
        Theme.Icon(icon, color);
        ImGui.SameLine();
        ImGui.TextColored(color, text);
    }

    private void SavePosition()
    {
        if (settings.HudLocked) return;
        var pos = ImGui.GetWindowPos();
        if ((pos.X != settings.HudX || pos.Y != settings.HudY) && !ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            settings.HudX = pos.X;
            settings.HudY = pos.Y;
            settings.Save();
        }
    }
}
