using System;
using System.IO;
using System.Linq;
using Corruption.Bridges;
using Corruption.Core;
using Corruption.Ipc;
using Corruption.Mods;
using Corruption.Plate;
using Corruption.Scene;
using Corruption.Windows;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace Corruption;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IContextMenu ContextMenu { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IGameInteropProvider Interop { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static ITargetManager TargetManager { get; private set; } = null!;
    [PluginService] internal static IKeyState KeyState { get; private set; } = null!;
    [PluginService] internal static IDtrBar DtrBar { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private const string CommandName = "/corr";

    private const string Usage = "/corr, /corr hud, /corr climax, /corr close, /corr together, /corr stage, /corr rub, /corr labour, /corr push, /corr milk, /corr ping, /corr plate, /corr hide, /corr clear, /corr pause, /corr resume, /corr prestige, /corr changelog, /corr tour";

    private readonly WindowSystem windows = new("Corruption");
    private readonly Settings settings;
    private readonly PenumbraIpc penumbra;
    private readonly SimpleHeelsIpc heels;
    private readonly CummyBridge cummy;
    private readonly BridgeHub bridges;
    private readonly PlateRenderer plateRenderer;
    private readonly SceneService scene;
    private readonly CorruptionApi api;
    private readonly MainWindow mainWindow;
    private readonly TourService tour;
    private readonly ChangelogWindow changelog;
    private readonly RewardPopup popup;
    private readonly InfoBar infoBar;
    private readonly PingMenu pingMenu;

    public Plugin()
    {
        var saved = PluginInterface.GetPluginConfig() as Settings;
        settings = saved ?? new Settings();
        if (settings.Migrate()) settings.Save();
        settings.PlateTemplate = PlateComposer.LocalizedDefault(settings.PlateTemplate);
        settings.PlateClimaxTemplate = PlateComposer.LocalizedDefault(settings.PlateClimaxTemplate);
        // A fresh install gets the welcome instead of notes about changes it never saw.
        if (saved is null)
        {
            settings.LastSeenChangelog = Changelog.Latest;
            settings.Save();
        }
        ApplyUiHide(settings);

        var configDirectory = PluginInterface.GetPluginConfigDirectory();
        Directory.CreateDirectory(configDirectory);

        var balance = Balance.Load(Path.Combine(PluginInterface.AssemblyLocation.DirectoryName!, "balance.json"), out var warning);
        if (warning is not null) Log.Warning(warning);

        penumbra = new PenumbraIpc();
        var emotes = new EmoteIndex();
        var acts = new ActsService(penumbra, new ModScanner(emotes), configDirectory);
        var detector = new ActDetector(penumbra, acts, emotes);
        heels = new SimpleHeelsIpc();
        cummy = new CummyBridge(false);
        bridges = new BridgeHub(settings, penumbra);
        var plates = new PlateLabels();
        plateRenderer = new PlateRenderer(settings, plates);
        popup = new RewardPopup(settings);
        windows.AddWindow(popup);
        scene = new SceneService(settings, balance, penumbra, acts, detector, heels, cummy, plates, bridges, popup.Show, configDirectory);
        popup.IsCleared = () => scene.ScreenCleared;
        scene.KeyPressed += OnKey;
        api = new CorruptionApi(scene);

        mainWindow = new MainWindow(settings, balance, scene, acts, penumbra, heels, cummy, bridges, plateRenderer, detector, popup);
        windows.AddWindow(mainWindow);
        if (scene.Store.Error != null) mainWindow.IsOpen = true;
        var welcome = new WelcomeWindow(settings, scene, balance, cummy, bridges, acts, () => mainWindow.IsOpen = true);
        windows.AddWindow(welcome);
        tour = new TourService(mainWindow, () => !welcome.IsOpen && scene.Engine is { IsExcluded: false, Save.Setup: not null });
        mainWindow.OpenWelcome = welcome.Show;
        changelog = new ChangelogWindow(settings);
        windows.AddWindow(changelog);
        mainWindow.OpenChangelog = changelog.ShowAll;
        windows.AddWindow(new HudWindow(settings, scene, balance, ToggleMainWindow));
        windows.AddWindow(new ClimaxPickerWindow(scene, cummy));
        windows.AddWindow(new InterestPopup(settings, scene));
        pingMenu = new PingMenu(settings, scene);
        infoBar = new InfoBar(settings, scene, ToggleMainWindow, ToggleHud);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand) { HelpMessage = $"Corruption 可用命令：{Usage}" });
        PluginInterface.UiBuilder.Draw += DrawUi;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainWindow;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleMainWindow;
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= DrawUi;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainWindow;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleMainWindow;
        CommandManager.RemoveHandler(CommandName);
        tour.Dispose();
        windows.RemoveAllWindows();
#if DEBUG
        mainWindow.DisposeDebug();
#endif

        infoBar.Dispose();
        pingMenu.Dispose();
        scene.KeyPressed -= OnKey;
        api.Dispose();
        scene.Dispose();
        bridges.Dispose();
        plateRenderer.Dispose();
        cummy.Dispose();
        heels.Dispose();
        penumbra.Dispose();
    }

    /// The theme goes around everything at once, so its pushes and pops always match.
    private void DrawUi()
    {
        if (scene.ScreenCleared)
        {
            popup.DropAll();
            scene.Engine?.Inbox.Clear();
            return;
        }
        using var theme = Theme.Push();
        windows.Draw();
        tour.Draw();
    }

    internal static void ApplyUiHide(Settings settings)
    {
        PluginInterface.UiBuilder.DisableCutsceneUiHide = settings.ShowInCutscenesAndGpose;
        PluginInterface.UiBuilder.DisableGposeUiHide = settings.ShowInCutscenesAndGpose;
    }

    /// Asks first: `/corr prestige` says what will happen, and `/corr prestige confirm` does it.
    private void Prestige(string rest)
    {
        if (scene.Engine is not { } engine) return;
        if (engine.IsExcluded)
        {
            Notifier.Info(SceneCheck.Describe(SceneFailure.Lalafell) + ".");
            return;
        }
        if (PrestigeRules.Refusal(engine.Save, engine.Balance) is { } refusal)
        {
            Notifier.Info(refusal);
            return;
        }
        if (!rest.Equals("confirm", StringComparison.OrdinalIgnoreCase))
        {
            Notifier.Info("转生后回到 1 级，清空经验和兴奋度，获得一颗星及永久 5% 经验加成，其他内容保留。输入 /corr prestige confirm 确认。");
            return;
        }
        if (engine.Prestige(DateTime.UtcNow) is { } failed) Notifier.Info(failed);
    }

    private void OnKey(QuickAction action)
    {
        switch (action)
        {
            case QuickAction.Climax: Climax(); break;
            case QuickAction.Close: ToggleClose(); break;
            case QuickAction.Hud: ToggleHud(); break;
            case QuickAction.MainWindow: ToggleMainWindow(); break;
            case QuickAction.ClearScreen: scene.ScreenCleared = !scene.ScreenCleared; break;
        }
    }

    private void ToggleMainWindow()
    {
        if (!SaysCleared()) mainWindow.Toggle();
    }

    private void ToggleHud()
    {
        if (SaysCleared()) return;
        settings.ShowHud = !settings.ShowHud;
        settings.Save();
    }

    /// Opening something on a cleared screen would look broken, so it says why nothing shows instead.
    private bool SaysCleared()
    {
        if (scene.ScreenCleared) Notifier.Info("已清屏。输入 /corr clear 恢复。");
        return scene.ScreenCleared;
    }

    private void Climax()
    {
        if (scene.Engine?.TryManualClimax(DateTime.UtcNow) is { } refusal) Notifier.Info(refusal);
    }

    private void ToggleClose()
    {
        if (scene.Engine is not { } engine) return;
        var now = DateTime.UtcNow;
        Notifier.Info(engine.ToggleClose(now) ?? (engine.Finish.IsClose(now) ? "伴侣可看到你即将高潮。" : "已取消即将高潮提示。"));
    }

    /// `/corr together`, with 10, 20 or 30 after it for another length than the usual one.
    private void Together(string rest)
    {
        if (scene.Engine is not { } engine) return;
        var seconds = rest.Length == 0 ? settings.FinishSeconds : int.TryParse(rest, out var chosen) ? chosen : 0;
        var refusal = engine.Together(DateTime.UtcNow, seconds);
        Notifier.Info(refusal ?? engine.Finish.Phase switch
        {
            FinishPhase.Asking => $"已请求 {seconds} 秒后同时高潮，输入 /corr together 撤回。",
            FinishPhase.Waiting => "已同意本场同步，任一方达到 100 且双方就绪后开始倒计时。输入 /corr together 取消。",
            FinishPhase.Counting => $"还剩 {engine.Finish.Seconds} 秒。输入 /corr together 取消。",
            _ => "已取消。",
        });
    }

    /// `/corr ping <intent>` on the player targeted: play, top, bottom, watch, show or cuddle.
    private void Ping(string rest)
    {
        if (scene.Engine is not { } engine) return;
        var choices = string.Join(", ", InterestCatalog.Intents.Select(i => i.Id));
        if (scene.TargetPeer() is not { } target)
        {
            Notifier.Info("请先选中玩家，再输入 /corr ping 和以下意向之一 " + choices + ".");
            return;
        }
        if (InterestCatalog.MatchIntent(rest) is not { } intent)
        {
            Notifier.Info(rest.Length == 0 ? $"请使用 /corr ping 加上以下意向之一 {choices}." : $"无法识别「{rest}」，可用意向 {choices}.");
            return;
        }
        if (engine.Ping(DateTime.UtcNow, target, intent.Id) is { } refusal) Notifier.Info(refusal);
    }

    private void OnCommand(string command, string args)
    {
        var words = args.Trim();
        var space = words.IndexOf(' ');
        var verb = (space < 0 ? words : words[..space]).ToLowerInvariant();

        switch (verb)
        {
            case "":
                ToggleMainWindow();
                break;
            case "hud":
                ToggleHud();
                break;
            case "climax":
                Climax();
                break;
            case "close":
                ToggleClose();
                break;
            case "stage":
                if (scene.Engine is { } onStage) Notifier.Info(onStage.ToggleStage());
                break;
            case "together":
                Together(space < 0 ? "" : words[(space + 1)..].Trim());
                break;
            case "labour":
            case "labor":
                if (scene.Engine?.StartLabour(DateTime.UtcNow) is { } reason) Notifier.Info(reason);
                break;
            case "milk":
                if (scene.Engine is { } milked
                    && (scene.TargetPeer() is { } milkTarget && milked.KinOf(milkTarget) is { Milk: > KinTag.MilkNone }
                        ? milked.MilkOther(DateTime.UtcNow, milkTarget)
                        : milked.MilkByHand(DateTime.UtcNow)) is { } milkReason)
                    Notifier.Info(milkReason);
                break;
            case "push":
                if (scene.Engine?.Push(DateTime.UtcNow) is { } refusal) Notifier.Info(refusal);
                break;
            case "rub":
                if (scene.Engine is { } rubbing
                    && (scene.TargetPeer() is { } carrier && rubbing.BumpOf(carrier) is not null
                        ? rubbing.RubOther(DateTime.UtcNow, carrier)
                        : rubbing.RubOwnBelly(DateTime.UtcNow)) is { } whyNot)
                    Notifier.Info(whyNot);
                break;
            case "ping":
                Ping(space < 0 ? "" : words[(space + 1)..].Trim());
                break;
            case "clear":
                scene.ScreenCleared = !scene.ScreenCleared;
                break;
            case "plate":
                settings.PlateShowOwn = !settings.PlateShowOwn;
                settings.Save();
                Notifier.Info(settings.PlateShowOwn ? "已开启名牌文字。" : "已关闭名牌文字。");
                break;
            case "hide":
                if (scene.Engine is { } engine) scene.SetHidden(!engine.Save.Hidden);
                break;
            case "pause":
                scene.Pause();
                break;
            case "prestige":
                Prestige(space < 0 ? "" : words[(space + 1)..].Trim());
                break;
            case "resume":
                scene.Engine?.Resume();
                break;
            case "tour":
                tour.Start();
                break;
            case "changelog":
                changelog.ShowAll();
                break;
            default:
                Notifier.Error($"未知命令「{verb}」。可用命令：{Usage}");
                break;
        }
    }

}
