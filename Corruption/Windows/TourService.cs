using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace Corruption.Windows;

/// One step of the tour: it outlines the control reported under <see cref="Anchor"/>, after bringing its page up. With
/// no anchor it's text alone, in the middle of the main window.
internal sealed record TourStep(string Title, string Text, string? Anchor = null, string? Page = null, string? MissingText = null);

/// The keys controls report themselves under. Every card reports as `card:id` and every nav button as `nav:Name`, so
/// most steps need nothing added where the control is drawn.
internal static class TourAnchors
{
    public const string Header = "main:header";
    public const string Footer = "main:footer";
    public const string Hud = "hud";
    public const string ActFolders = "acts:folders";
    public const string ActMods = "acts:mods";

    public static string Card(string id) => "card:" + id;
    public static string Nav(string name) => "nav:" + name;
}

/// The guided tour: one control outlined per step, with a bubble beside it saying what it's for. Draw code reports a
/// control with <see cref="Anchor"/> or <see cref="AnchorRect"/> right after drawing it, and <see cref="Draw"/> runs
/// after every window, so the rectangle is from this frame. The tour only opens the main window and turns its pages:
/// it never changes a setting or does anything for the player. The idea and the shape follow Oathbound's tour.
internal sealed class TourService : IDisposable
{
    /// Frames to wait for a control to show up before the bubble goes to the middle and says it isn't there.
    private const int MissingAfterFrames = 10;
    private const float BubbleWidth = 340f;
    private const float Gap = 12f;

    public static TourService? Current { get; private set; }

    private readonly MainWindow mainWindow;
    private readonly Func<bool> isSetUp;

    private IReadOnlyList<TourStep>? steps;
    private int stepIndex;
    private int stepStartFrame;
    private bool scrolled;
    private int anchorFrame = -1;
    private Vector2 anchorMin;
    private Vector2 anchorMax;
    private Vector2 lastBubbleSize = new(BubbleWidth, 160f);

    /// <param name="isSetUp">A character is logged in and has finished setup, so the pages the tour shows exist.</param>
    public TourService(MainWindow mainWindow, Func<bool> isSetUp)
    {
        this.mainWindow = mainWindow;
        this.isSetUp = isSetUp;
        Current = this;
    }

    private TourStep? Step => steps is { } s && stepIndex < s.Count ? s[stepIndex] : null;

    /// The control the running tour's step is about, so a page with tabs can bring the right one up. Null for none.
    public static string? Wanted => Current?.Step?.Anchor;

    /// Reports the item just drawn. It's kept only when it's the control the current step is about, and the first
    /// report in a frame wins.
    public static void Anchor(string key)
    {
        if (Current is { Step.Anchor: { } wanted } tour && wanted == key)
            tour.Report(ImGui.GetItemRectMin(), ImGui.GetItemRectMax(), scroll: true);
    }

    /// For an area that isn't one item, like the header. Screen coordinates.
    public static void AnchorRect(string key, Vector2 min, Vector2 max)
    {
        if (Current is { Step.Anchor: { } wanted } tour && wanted == key) tour.Report(min, max, scroll: false);
    }

    private void Report(Vector2 min, Vector2 max, bool scroll)
    {
        var frame = ImGui.GetFrameCount();
        if (anchorFrame == frame) return;
        anchorFrame = frame;
        anchorMin = min;
        anchorMax = max;
        if (scroll && !scrolled)
        {
            scrolled = true;
            ImGuiP.ScrollToItem(ImGuiScrollFlags.KeepVisibleCenterY);
        }
    }

    public void Start()
    {
        if (!isSetUp())
        {
            Notifier.Info("请先登录角色并完成欢迎向导。");
            return;
        }
        steps = TourCatalog.Overview;
        GoTo(0);
    }

    private void GoTo(int index)
    {
        stepIndex = index;
        stepStartFrame = -1;
        scrolled = false;
        anchorFrame = -1;
        if (Step is not { } step) return;
        mainWindow.IsOpen = true;
        mainWindow.Collapsed = false;
        if (step.Page is { } page) mainWindow.ShowPage(page, step.Anchor);
    }

    private void Move(int by)
    {
        if (steps is not { } s) return;
        var next = stepIndex + by;
        if (next < 0) return;
        if (next < s.Count) GoTo(next);
        else End();
    }

    public void End()
    {
        if (steps is null) return;
        steps = null;
        mainWindow.Collapsed = null;
    }

    /// After every window, each frame.
    public void Draw()
    {
        if (Step is not { } step || steps is not { } all) return;
        if (!mainWindow.IsOpen || !isSetUp())
        {
            End();
            return;
        }
        if (stepStartFrame < 0) stepStartFrame = ImGui.GetFrameCount();
        // The window is only forced open on the frame a step starts, so the player can still collapse or move it.
        if (mainWindow.Collapsed is not null && ImGui.GetFrameCount() - stepStartFrame > 1) mainWindow.Collapsed = null;
        try
        {
            var frame = ImGui.GetFrameCount();
            var anchored = step.Anchor is not null && anchorFrame == frame;
            if (anchored) DrawOutline();
            var waiting = step.Anchor is not null && !anchored && frame - stepStartFrame < MissingAfterFrames;
            if (!waiting) DrawBubble(all, step, anchored);
        }
        catch (Exception e)
        {
            // A problem in the tour must never take the windows down with it.
            Plugin.Log.Warning(e, "The tour couldn't be drawn, so it ended.");
            End();
        }
    }

    private void DrawOutline()
    {
        var pulse = 0.65f + 0.35f * MathF.Sin((float)ImGui.GetTime() * 5f);
        var pad = new Vector2(4f, 3f) * ImGuiHelpers.GlobalScale;
        ImGui.GetForegroundDrawList().AddRect(anchorMin - pad, anchorMax + pad, ImGui.GetColorU32(Theme.Alpha(Theme.Pink, pulse)),
            6f * ImGuiHelpers.GlobalScale, ImDrawFlags.RoundCornersAll, 3f * ImGuiHelpers.GlobalScale);
    }

    private void DrawBubble(IReadOnlyList<TourStep> all, TourStep step, bool anchored)
    {
        var width = BubbleWidth * ImGuiHelpers.GlobalScale;
        ImGui.SetNextWindowPos(BubblePosition(anchored, width), ImGuiCond.Always);
        ImGui.SetNextWindowSizeConstraints(new Vector2(width, 0), new Vector2(width, float.MaxValue));

        using var colors = ImRaii.PushColor(ImGuiCol.Border, Theme.Pink).Push(ImGuiCol.WindowBg, Theme.Card);
        using var style = ImRaii.PushStyle(ImGuiStyleVar.WindowBorderSize, 2f).Push(ImGuiStyleVar.WindowRounding, 8f * ImGuiHelpers.GlobalScale);
        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoSavedSettings
            | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoMove;
        var visible = ImGui.Begin("##corruptionTour", flags);
        try
        {
            if (visible) DrawBubbleContents(all, step, anchored, width);
        }
        finally { ImGui.End(); }
    }

    private void DrawBubbleContents(IReadOnlyList<TourStep> all, TourStep step, bool anchored, float width)
    {
        // Above the other windows, without taking focus from the control being explained.
        ImGuiP.BringWindowToDisplayFront(ImGuiP.GetCurrentWindow());

        ImGui.TextColored(Theme.PinkSoft, step.Title);
        ImGui.SameLine();
        var counter = $"{stepIndex + 1} / {all.Count}";
        ImGui.SetCursorPosX(ImGui.GetWindowContentRegionMax().X - ImGui.CalcTextSize(counter).X);
        ImGui.TextDisabled(counter);
        ImGui.Separator();

        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width - 2 * ImGui.GetStyle().WindowPadding.X);
        ImGui.TextUnformatted(step.Text);
        if (step.Anchor is not null && !anchored)
        {
            ImGui.Spacing();
            ImGui.TextColored(Theme.Warning, step.MissingText ?? "当前未显示此项，可点击“下一步”继续。");
        }
        ImGui.PopTextWrapPos();

        ImGui.Spacing();
        if (stepIndex > 0)
        {
            if (ImGui.Button("上一步")) Move(-1);
            ImGui.SameLine();
        }
        var last = stepIndex + 1 >= all.Count;
        if (ImGui.Button(last ? "完成" : "下一步")) Move(1);
        if (!last)
        {
            ImGui.SameLine();
            if (ImGui.Button("跳过教学")) End();
        }
        lastBubbleSize = ImGui.GetWindowSize();
    }

    /// Right of the control, else left, else below it, and always on screen. In the middle of the main window when
    /// there's nothing to point at.
    private Vector2 BubblePosition(bool anchored, float width)
    {
        var viewport = ImGui.GetMainViewport();
        var screenMin = viewport.WorkPos;
        var screenMax = viewport.WorkPos + viewport.WorkSize;
        var gap = Gap * ImGuiHelpers.GlobalScale;
        Vector2 pos;
        if (!anchored)
        {
            var center = mainWindow.IsOpen && mainWindow.LastSize.X > 0
                ? mainWindow.LastPosition + mainWindow.LastSize / 2f
                : screenMin + viewport.WorkSize / 2f;
            pos = center - lastBubbleSize / 2f;
        }
        else if (anchorMax.X + gap + width <= screenMax.X) pos = new Vector2(anchorMax.X + gap, anchorMin.Y);
        else if (anchorMin.X - gap - width >= screenMin.X) pos = new Vector2(anchorMin.X - gap - width, anchorMin.Y);
        else pos = new Vector2(anchorMin.X, anchorMax.Y + gap);
        return Vector2.Clamp(pos, screenMin, Vector2.Max(screenMin, screenMax - lastBubbleSize));
    }

    public void Dispose()
    {
        if (Current == this) Current = null;
    }
}

/// What the tour says. Keep it in step with the windows: when a page's cards change, change its steps here.
internal static class TourCatalog
{
    public static readonly IReadOnlyList<TourStep> Overview =
    [
        new("欢迎使用 Corruption", "接下来会依次介绍主窗口和 HUD。教学只切换页面并标出控件，不会替你修改设置。随时可以返回上一步或跳过。"),
        new("角色概览", "这里显示阶段、等级、升级所需经验和兴奋度。参与有效场景可以获得经验并提高兴奋度。",
            TourAnchors.Header, "Profile"),
        new("先设置动作", "在“动作”页选择需要识别的 Penumbra 动画模组。",
            TourAnchors.Nav("Acts"), "Acts"),
        new("第一步 · 选择文件夹", "可选择多个 Penumbra 文件夹。开启“自动计入”后，子文件夹和以后新增的动画模组也会计入。",
            TourAnchors.ActFolders, "Acts", "Penumbra 当前不可用，连接后可在此选择文件夹。"),
        new("第二步 · 选择模组", "标有“自动计入”的模组无需再勾选。独自播放动画时，还要勾选模组旁的“单人时计入”才能获得部分经验。",
            TourAnchors.ActMods, "Acts", "请先连接 Penumbra，再选择要计入的模组。"),
        new("场景状态", "这里显示搭档、多人加成和未计入的原因。点击“停止”可立即暂停收益。",
            TourAnchors.Card("scene"), "Profile"),
        new("个人资料", "在这里查看初始设置和可调整的选项。已经锁定的项目无法直接修改。",
            TourAnchors.Card("profile"), "Profile"),
        new("你的故事", "在这里回顾多人场景、登台、旁观和家庭记录。折叠后点击标题即可展开。",
            TourAnchors.Card("story"), "Profile"),
        new("目标与成就", "完成每日、每周目标可获得奖励。下方的成就只需完成一次，部分成就还会解锁称号。",
            TourAnchors.Card("daily"), "Goals"),
        new("商店", "用罪币购买物品。这里也可以查看已拥有的物品和正在生效的效果。",
            TourAnchors.Card("wallet"), "Shop"),
        new("附近", "查看附近已同步的玩家和羁绊。隐藏自己后，其他玩家的列表中不会显示你，场景也会停止产生收益。",
            TourAnchors.Card("hide"), "Nearby"),
        new("名牌", "设置角色名牌上显示的文字，并选择是否查看其他玩家的名牌文字。",
            TourAnchors.Nav("Nameplate"), "Nameplate"),
        new("常规 · 安全词", "设置一个方便使用的暂停快捷键。也可输入 /corr pause 暂停，输入 /corr resume 继续。",
            TourAnchors.Card("safeword"), "Settings"),
        new("同步与蓄力", "手动模式下，场景中兴奋度达到 90 可开始蓄力。点击蓄力条旁的锁，整场同步就会等你蓄满再倒计时。单次同步不受影响。",
            TourAnchors.Card("finish"), "Settings"),
        new("插件联动", "Slappy 开启时优先使用它，关闭或不可用时尝试 Cummy。两者都没有也能用普通动作获得经验。",
            TourAnchors.Card("cummy"), "Settings"),
        new("怀孕与照护", "怀孕玩法可选。确认怀孕后，满足渴求、抚摸孕腹和产检都能增加照护值。关闭“互动分娩”后，到期自动分娩。",
            TourAnchors.Card("pregnancy"), "Settings"),
        new("阶段外观", "每个阶段可同时应用一个 Glamourer 设计和多个 Penumbra 模组。再次点击已选的模组即可移除。",
            TourAnchors.Card("visuals"), "Settings"),
        new("HUD 与舞台", "点击“登台”或输入 /corr stage，让其他玩家观看你的动作获得旁观收益。再次输入即可离开舞台。",
            TourAnchors.Hud, MissingText: "HUD 当前未显示。输入 /corr hud 可切换显示。"),
        new("插件连接状态", "底栏显示各插件的连接状态。将鼠标悬停在插件名称上查看用途。",
            TourAnchors.Footer, "Profile"),
        new("教学完成", "需要再看一遍时，点击主窗口的问号，或输入 /corr tour。"),
    ];
}
