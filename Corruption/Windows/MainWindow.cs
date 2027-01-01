using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Bridges;
using Corruption.Core;
using Corruption.Game;
using Corruption.Ipc;
using Corruption.Mods;
using Corruption.Plate;
using Corruption.Scene;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace Corruption.Windows;

public sealed partial class MainWindow : Window
{
    private enum Page { Profile, Goals, Shop, Nearby, Acts, Nameplate, Settings, Debug }

    private static readonly string[] HudSizes = ["小", "中", "大"];

    /// What the scene needs, in the order the check tests it.
    private static readonly (SceneFailure Failure, string Text)[] Conditions =
    [
        (SceneFailure.NoKnownAct, "你正在播放已识别的动作"),
        (SceneFailure.NoPartner, "附近有人使用 Corruption"),
        (SceneFailure.PartnerTooFar, "双方距离不超过 3 星码"),
        (SceneFailure.NoPartnerDeclaration, "对方正在播放已识别的动作"),
        (SceneFailure.PartnerEmoteMismatch, "你能看到对方播放该动作"),
    ];


    private readonly Settings settings;
    private readonly Balance balance;
    private readonly SceneService scene;
    private readonly ActsService acts;
    private readonly PenumbraIpc penumbra;
    private readonly SimpleHeelsIpc heels;
    private readonly CummyBridge cummy;
    private readonly BridgeHub bridges;
    private readonly PlateRenderer plateRenderer;
    private readonly ActDetector detector;
    private readonly RewardPopup popup;

    private Page page = Page.Profile;
    internal Vector2 LastPosition { get; private set; }
    internal Vector2 LastSize { get; private set; }

    internal void ShowPage(string name, string? anchor)
    {
        if (!Enum.TryParse<Page>(name, out var target)) return;
        page = target;
        if (page == Page.Settings)
            settingsTab = anchor switch
            {
                "card:cummy" => SettingsTab.Integration,
                "card:pregnancy" => SettingsTab.Pregnancy,
                "card:visuals" => SettingsTab.Visuals,
                _ => SettingsTab.General,
            };
    }

    private string filter = "";
    private bool confirmingReset;
    private int rowsVersion = -1;
    private string rowsFilter = "";
    private List<ModRow> rows = [];
    private int newCount;

    public MainWindow(Settings settings, Balance balance, SceneService scene, ActsService acts, PenumbraIpc penumbra,
        SimpleHeelsIpc heels, CummyBridge cummy, BridgeHub bridges, PlateRenderer plateRenderer, ActDetector detector, RewardPopup popup)
        : base("Corruption · 堕落###CorruptionMain")
    {
        this.bridges = bridges;
        this.settings = settings;
        this.balance = balance;
        this.scene = scene;
        this.acts = acts;
        this.penumbra = penumbra;
        this.heels = heels;
        this.cummy = cummy;
        this.plateRenderer = plateRenderer;
        this.detector = detector;
        this.popup = popup;
        Size = new Vector2(660, 640);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(520, 420), MaximumSize = new Vector2(1400, 1600) };
        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.QuestionCircle,
            Click = _ => HelpLinks.RequestOpen(),
            ShowTooltip = () => ImGui.SetTooltip("帮助与问题反馈"),
        });
        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.Scroll,
            Click = _ => OpenChangelog?.Invoke(),
            ShowTooltip = () => ImGui.SetTooltip("更新内容"),
        });
    }

    private static float Scale => ImGuiHelpers.GlobalScale;

    private bool helpDrawn;
    private bool newbornControlsDrawn;
    public override void PostDraw()
    {
        if (!helpDrawn)
        {
            using var content = Theme.Content();
            HelpLinks.Draw();
        }
        helpDrawn = false;
        if (!bellyControlsDrawn) scene.Belly.SettingsPreview = false;
        bellyControlsDrawn = false;
        if (!newbornControlsDrawn) scene.Belly.Newborn.Preview = null;
        newbornControlsDrawn = false;
    }

    public override void Draw()
    {
        using var content = Theme.Content();
        LastPosition = ImGui.GetWindowPos();
        LastSize = ImGui.GetWindowSize();
        fileDialog.Draw();
        HelpLinks.Draw();
        helpDrawn = true;
        if (scene.Store.Error != null)
        {
            DrawRecovery(scene.Store);
            return;
        }
        if (scene.Engine is not { } engine)
        {
            Theme.MutedText("请先登录角色。");
            return;
        }

#if DEBUG
        if (scene.Sandbox)
        {
            Theme.Pill("沙盒 · 进度不保存", Theme.Warning);
            ImGui.SameLine();
            if (ImGui.SmallButton("退出并丢弃测试进度")) scene.SwitchSandbox(false);
        }
#endif
        if (engine.IsExcluded)
        {
            DrawExcluded(engine);
            return;
        }

        var headerTop = ImGui.GetCursorScreenPos();
        var headerWidth = ImGui.GetContentRegionAvail().X;
        DrawHeader(engine);
        TourService.AnchorRect(TourAnchors.Header, headerTop,
            new Vector2(headerTop.X + headerWidth, ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().ItemSpacing.Y));
        if (engine.Save.Setup is null)
        {
            ImGui.BeginChild("##setup", Vector2.Zero);
            DrawSetup();
            DrawBackup(engine, beforeSetup: true);
            ImGui.EndChild();
            return;
        }
        DrawNav();

        // The page leaves room for the integrations footer below it.
        var integrations = Integrations();
        var footer = FooterLines(integrations) * ImGui.GetFrameHeightWithSpacing() + ImGui.GetStyle().ItemSpacing.Y;
        ImGui.BeginChild("##page", new Vector2(0, -footer));
        switch (page)
        {
            case Page.Profile: DrawProfile(engine); break;
            case Page.Goals: DrawGoals(engine); break;
            case Page.Shop: DrawShop(engine); break;
            case Page.Nearby: DrawNearby(); break;
            case Page.Acts: DrawActs(); break;
            case Page.Nameplate: DrawNameplate(engine); break;
            case Page.Settings: DrawSettings(engine); break;
#if DEBUG
            case Page.Debug: DrawDebug(engine); break;
#endif
        }
        ImGui.EndChild();
        var footerTop = ImGui.GetCursorScreenPos();
        DrawFooter(integrations);
        TourService.AnchorRect(TourAnchors.Footer, footerTop, LastPosition + LastSize - ImGui.GetStyle().WindowPadding);
    }

    /// What a Lalafell sees instead of everything else. Their progress is kept, so they can still back it up.
    private void DrawExcluded(SceneEngine engine)
    {
        Theme.CardBox("excluded", () => Theme.MutedWrapped(ExcludedNotice), stripe: Theme.Muted);
        DrawBackup(engine, beforeSetup: engine.Save.Setup is null);
    }

    public const string ExcludedNotice = "Corruption 仅限成年人使用，不适用于拉拉菲尔族。"
        + "角色进度会保留，更改种族后即可恢复。";

    /// Every integration: its name, whether it's there, whether Corruption needs it, and what that means.
    private (string Name, bool Ok, bool Required, string Detail)[] Integrations() =>
    [
        ("Penumbra", penumbra.IsAvailable, true, penumbra.IsAvailable ? "已连接" : "不可用。检测动作需要此插件。"),
        ("SimpleHeels", heels.IsAvailable, true, heels.IsAvailable ? "已连接" : "不可用。查找其他玩家需要此插件。"),
        .. scene.UseCummy ? new[] { ("Cummy", cummy.IsAvailable, false, cummy.Status) } : [],
        .. scene.UseSlappy ? new[] { ("Slappy", scene.SlappyAvailable, false, scene.SlappyAvailable ? "已连接" : "未连接或已关闭") } : [],
        ("Glamourer", bridges.Glamourer.IsAvailable, false, bridges.Glamourer.IsAvailable ? "已连接，用于阶段外观" : "未安装，仅阶段外观需要。"),
        ("Moodles", bridges.Moodles.IsAvailable, false, bridges.Moodles.IsAvailable ? "已连接，用于状态显示" : "未安装，仅状态显示需要。"),
        ("名牌", plateRenderer.IsAvailable, false, plateRenderer.IsAvailable ? "名牌叠加层运行中" : "叠加层启动失败，本次登录已停用。"),
    ];

    private static float PillWidth(string name) => ImGui.CalcTextSize(name).X + 30f * Scale;

    private static float FooterGap => 6f * Scale;

    /// The support buttons sit at the right of the footer's first line, so pills there wrap short of them.
    private static float FooterSupportReserve => SupportLinks.Width + ImGui.GetStyle().ItemSpacing.X;

    /// Lines the footer takes at the current width, so the page above leaves room for all of them.
    private int FooterLines((string Name, bool Ok, bool Required, string Detail)[] items)
    {
        var avail = ImGui.GetContentRegionAvail().X;
        var lines = 1;
        var used = 0f;
        foreach (var item in items)
        {
            var width = PillWidth(item.Name);
            var limit = lines == 1 ? avail - FooterSupportReserve : avail;
            if (used > 0 && used + FooterGap + width > limit)
            {
                lines++;
                used = 0;
            }
            used += (used > 0 ? FooterGap : 0) + width;
        }
        return lines;
    }

    /// Every integration at a glance, on every page. Required ones are red when missing, optional ones just grey.
    private void DrawFooter((string Name, bool Ok, bool Required, string Detail)[] items)
    {
        ImGui.Separator();
        var start = ImGui.GetCursorPos();
        ImGui.SetCursorPosX(ImGui.GetContentRegionMax().X - SupportLinks.Width);
        SupportLinks.Draw();
        ImGui.SetCursorPos(start);

        var first = true;
        var firstLine = true;
        foreach (var (name, ok, required, detail) in items)
        {
            if (!first)
            {
                ImGui.SameLine(0, FooterGap);
                var room = ImGui.GetContentRegionAvail().X - (firstLine ? FooterSupportReserve : 0);
                if (room < PillWidth(name))
                {
                    ImGui.NewLine();
                    firstLine = false;
                }
            }
            first = false;
            Theme.StatusPill(name, ok ? Theme.Good : required ? Theme.Danger : Theme.Faint);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(detail);
        }
    }

    // ── Header and navigation ────────────────────────────────────────────────

    private void DrawHeader(SceneEngine engine)
    {
        var save = engine.Save;
        var tier = Progression.TierOf(save.Level);
        var status = engine.Status;

        var start = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var pad = new Vector2(14f, 11f) * Scale;
        var dl = ImGui.GetWindowDrawList();

        dl.ChannelsSplit(2);
        dl.ChannelsSetCurrent(1);
        ImGui.SetCursorScreenPos(start + pad);
        ImGui.BeginGroup();

        var inner = width - pad.X * 2f;
        ImGui.SetWindowFontScale(1.35f);
        ImGui.TextColored(Theme.TierColor(tier), Zh.Stage(tier));
        ImGui.SetWindowFontScale(1f);
        ImGui.SameLine();
        Theme.Pill($"等级 {save.Level}", Theme.Violet);
        if (save.Prestige > 0)
        {
            ImGui.SameLine();
            Theme.Pill(PrestigeRules.Label(save.Prestige, balance.StarsWithBonus), Theme.Warning);
        }
        if (save.Setup is not null)
        {
            ImGui.SameLine();
            Theme.Pill($"♦ {save.Wallet.Sins} 罪币", Theme.PinkSoft);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("可在商店消费。通过每日签到、场景、升级、目标和成就获取。");
        }

        var moon = engine.MoonAt(DateTime.UtcNow);
        ImGui.SameLine();
        Theme.Pill(EorzeaMoon.Name(moon.Phase), moon.IsEvent ? Theme.VioletSoft : Theme.Muted);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(moon.IsEvent
                ? $"{EorzeaMoon.Effect(moon.Phase, balance)}。剩余 {Left(moon.PhaseEndsUtc - DateTime.UtcNow)}。"
                : $"{EorzeaMoon.Name(moon.NextEvent)} 将于 {Left(moon.NextEventUtc - DateTime.UtcNow)} 后开始：{EorzeaMoon.Effect(moon.NextEvent, balance)}。");

        var stateName = Theme.StateName(status.State);
        ImGui.SameLine(MathF.Max(inner - Theme.StatusPillWidth(stateName), ImGui.GetCursorPosX() - start.X) + 0f);
        Theme.StatusPill(stateName, Theme.StateColor(status.State));

        Theme.XpBar(save.Xp, Progression.XpToNext(save.Level, balance), width: inner);
        Theme.GradientBar((float)(save.Arousal / 100), Theme.PinkDeep, Theme.Pink,
            $"兴奋度 {PlateComposer.ArousalNumber(save.Arousal)}", width: inner - Theme.HeartsWidth() - 10f * Scale);
        ImGui.SameLine(0, 10f * Scale);
        ImGui.AlignTextToFramePadding();
        Theme.Hearts(save.Arousal);
        DrawHeaderCycle(save, inner);

        ImGui.EndGroup();
        var end = new Vector2(start.X + width, ImGui.GetItemRectMax().Y + pad.Y);

        dl.ChannelsSetCurrent(0);
        Theme.GradientRect(start, end, Theme.Alpha(Theme.VioletDeep, 0.55f), Theme.Alpha(Theme.PinkDeep, 0.40f), 10f * Scale);
        dl.ChannelsMerge();

        ImGui.SetCursorScreenPos(start);
        ImGui.Dummy(end - start);
    }

    /// A time left, like "2h 10m" or "45m".
    public static string Left(TimeSpan span)
        => ProfileTimers.Countdown(span);

    private void DrawNav()
    {
        Nav(FontAwesomeIcon.Heart, "个人资料", Page.Profile);
        Nav(FontAwesomeIcon.Trophy, "目标", Page.Goals);
        Nav(FontAwesomeIcon.Store, "商店", Page.Shop);
        Nav(FontAwesomeIcon.UserFriends, "附近", Page.Nearby);
        Nav(FontAwesomeIcon.Fire, "动作", Page.Acts);
        Nav(FontAwesomeIcon.Tag, "名牌", Page.Nameplate);
        Nav(FontAwesomeIcon.Cog, "设置", Page.Settings);
#if DEBUG
        Nav(FontAwesomeIcon.Bug, "调试", Page.Debug);
#endif
        ImGui.NewLine();
        ImGuiHelpers.ScaledDummy(1f);
    }

    /// One nav button, wrapping to the next line when it wouldn't fit on this one.
    private void Nav(FontAwesomeIcon icon, string text, Page target)
    {
        if (ImGui.GetContentRegionAvail().X < Theme.NavButtonWidth(icon, text)) ImGui.NewLine();
        if (Theme.NavButton(icon, text, page == target)) page = target;
        if (TourService.Wanted != null) TourService.Anchor(TourAnchors.Nav(target.ToString()));
        ImGui.SameLine(0, 4f * Scale);
    }

    // ── First-time setup ─────────────────────────────────────────────────────

    /// Opens the welcome window. Set by the plugin once both windows exist.
    public Action? OpenWelcome { get; set; }
    public Action? OpenChangelog { get; set; }

    /// Before setup, the main window only points to the welcome window, which holds the setup.
    private void DrawSetup()
    {
        Theme.CardBox("intro", () =>
        {
            Theme.Heading(FontAwesomeIcon.Star, "设置个人资料");
            Theme.MutedWrapped("请设置难度、衰减、高潮、兴奋度增长倍率、身体特征、怀孕与显示方式。完成前场景不会产生收益。");
            if (Theme.PrimaryButton(FontAwesomeIcon.ArrowRight, "继续设置")) OpenWelcome?.Invoke();
        }, stripe: Theme.Pink);
    }

    /// Minutes from 0 to 100 arousal at Pure with nobody watching.
    private double ClimaxMinutes(double gain) => 100 / (balance.ArousalPerTick * gain) * balance.TickSeconds / 60;
}
