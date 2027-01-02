using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Corruption.Bridges;
using Corruption.Core;
using Corruption.Game;
using Corruption.Ipc;
using Corruption.Mods;
using Corruption.Plate;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using Dalamud.Bindings.ImGui;

namespace Corruption.Scene;

/// The plugin's one running loop: finds the logged-in character, samples the game once a second, and connects the
/// engine to the tag, Cummy and the nameplate text. Framework thread.
public sealed partial class SceneService : IDisposable, IEngineHost
{
    private static readonly TimeSpan SampleInterval = TimeSpan.FromSeconds(1);

    /// How long a climax keeps showing on the nameplate.
    private const double PlateClimaxSeconds = 15;

    /// How far away tags are read, for nameplates. Scenes need far less.
    private const float TagReadRangeYalms = 50;

    private readonly Settings settings;
    private readonly Balance balance;
    private readonly PenumbraIpc penumbra;
    private readonly ActsService acts;
    private readonly ActDetector detector;
    private readonly SimpleHeelsIpc heels;
    private readonly CummyBridge cummy;
    private readonly PlateLabels plates;
    private readonly BridgeHub bridges;
    private readonly Action<GoalReward> celebrate;
    /// What this client has seen of other players' levels, to doubt one that rises faster than it can be earned.
    private readonly string seenPath;
    private readonly SeenFile seen;
    private DateTime seenSavedUtc = DateTime.UtcNow;
    private bool seenChanged;
    private const double SeenSaveSeconds = 300;
    private readonly string progressPath;
    private readonly string backupDirectory;
    internal ProgressStore Store { get; }
    internal string ProgressPath => progressPath;

#if DEBUG
    internal DebugLabourAudio AudioPreview { get; } = new();
    internal bool Sandbox { get; private set; }
    private bool? requestedSandbox;
    internal void SwitchSandbox(bool enabled)
    {
        requestedSandbox = enabled;
        nextSample = DateTime.MinValue;
    }
    internal double SlappyMs { get; private set; }
#else
    internal bool Sandbox => false;
#endif
    private readonly SlappyPriority priority = new();
    private SkinCoverage? coverage;
    internal bool UseSlappy => priority.Selected;
    internal bool UseCummy => !UseSlappy && cummy.IsAvailable;
    private FluidSource Source => UseSlappy ? FluidSource.Slappy : UseCummy ? FluidSource.Cummy : FluidSource.Basic;
    internal string IntegrationName => UseSlappy ? "Slappy" : UseCummy ? "Cummy" : "基础模式";
    internal string IntegrationStatus => priority.Waiting ? "Slappy 暂时失联，等待恢复（3 秒）"
        : UseSlappy ? "Slappy 已开启，优先使用"
        : $"{(slappy.Enabled == false ? "Slappy 已关闭" : "Slappy 不可用")}，{(UseCummy ? "使用 Cummy" : "Cummy 不可用，使用基础模式")}";
    internal bool SlappyAvailable => slappy.Available;
    private ulong contentId;
    private DateTime nextSample = DateTime.MinValue;
    private readonly KeyWatcher keys = new();
    private string? startupError;

    /// Null while no character is logged in.
    public SceneEngine? Engine
    {
        get => currentEngine;
        private set
        {
            if (currentEngine == value) return;
            ResetCleaning();
            FinishMilkGrab();
            Belly.SettingsPreview = false;
            Belly.Poses.Reset();
            Belly.Newborn.Reset();
            nextPoseCheck = 0;
            if (currentEngine != null) currentEngine.Climaxed -= OnOwnClimax;
            warmup = new();
            currentEngine = value;
            if (currentEngine != null) currentEngine.Climaxed += OnOwnClimax;
            EngineChanged?.Invoke(value);
        }
    }

    private SceneEngine? currentEngine;

    /// The engine changed, such as on a character change or logout (null). For the plugin API's event forwarding.
    public event Action<SceneEngine?>? EngineChanged;

    /// The engine was sampled, once a second on the framework thread. For the plugin API's change detection.
    public event Action<DateTime>? Sampled;

    /// Whether the climax picker would be seen: not on a cleared screen, nor in a cutscene or GPose unless windows show there.
    public bool PickerCanShow => !ScreenCleared
        && (settings.ShowInCutscenesAndGpose || !(Plugin.PluginInterface.UiBuilder.CutsceneActive || Plugin.ClientState.IsGPosing));

    /// One of the optional keys was pressed. The safeword isn't one: it's handled here.
    public event Action<QuickAction>? KeyPressed;

    /// `/corr clear`: nothing of Corruption is drawn on this client, while everything goes on as before. Only in memory,
    /// so a reload always brings it back.
    public bool ScreenCleared
    {
        get => plates.Hidden;
        set => plates.Hidden = value;
    }

    internal WornBodyCheck Worn { get; } = new();
    internal BellyRenderer Belly { get; } = new();

    private readonly ContactService contact = new();
    private readonly SlappyLandings landings = new();
    private readonly SlappyRegions regions = new();
    private readonly Dictionary<string, int> landed = new();
    private readonly List<SlappyDepth> depths = [];
    private bool listening;
    private readonly SlappyShotReflection shotReader = new();
    private readonly List<SlappyShot> shots = [];
    private readonly List<SlappyCame> cames = [];
    private readonly List<(int Giver, int Receiver, int Spot)> reports = [];

    internal string FitStatus => contact.FitStatus;
    /// What labour never starts in the middle of.
    private static readonly Dalamud.Game.ClientState.Conditions.ConditionFlag[] BusyFlags =
    [
        Dalamud.Game.ClientState.Conditions.ConditionFlag.BoundByDuty, Dalamud.Game.ClientState.Conditions.ConditionFlag.BoundByDuty56,
        Dalamud.Game.ClientState.Conditions.ConditionFlag.BoundByDuty95, Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat,
        Dalamud.Game.ClientState.Conditions.ConditionFlag.BetweenAreas, Dalamud.Game.ClientState.Conditions.ConditionFlag.BetweenAreas51,
        Dalamud.Game.ClientState.Conditions.ConditionFlag.OccupiedInCutSceneEvent, Dalamud.Game.ClientState.Conditions.ConditionFlag.WatchingCutscene,
        Dalamud.Game.ClientState.Conditions.ConditionFlag.WatchingCutscene78, Dalamud.Game.ClientState.Conditions.ConditionFlag.Occupied,
        Dalamud.Game.ClientState.Conditions.ConditionFlag.OccupiedInQuestEvent, Dalamud.Game.ClientState.Conditions.ConditionFlag.OccupiedInEvent,
        Dalamud.Game.ClientState.Conditions.ConditionFlag.Crafting, Dalamud.Game.ClientState.Conditions.ConditionFlag.Gathering,
        Dalamud.Game.ClientState.Conditions.ConditionFlag.Fishing, Dalamud.Game.ClientState.Conditions.ConditionFlag.Mounted,
        Dalamud.Game.ClientState.Conditions.ConditionFlag.Casting, Dalamud.Game.ClientState.Conditions.ConditionFlag.Performing,
        Dalamud.Game.ClientState.Conditions.ConditionFlag.Unconscious,
    ];

    /// What this character and their scene partner are doing with each other right now.
    public ContactState Contact => contact.State;
    private readonly List<SlappyDisplayLink> displayLinks = [];
    internal IReadOnlyList<SlappyDisplayLink> DisplayLinks => displayLinks;
    internal float? DepthCm(SlappyDisplayLink link) =>
        slappy.Available && Plugin.ObjectTable.LocalPlayer is { } me && Plugin.CommandManager.Commands.TryGetValue("/slappy", out var command)
            ? SlappyDepthReflection.Centimetres(command.Handler.Target, me.Address, link, displayLinks) : null;
    public uint ContactPartnerId => contact.PartnerId;

    /// What a contact reading costs, in milliseconds, for the Debug page.
    public double ContactCost => contact.AverageMilliseconds;

    public string? DpsAnimation { get; private set; }
    public string? DpsLabel => Engine is { CountingSlappyDps: true } engine
        ? engine.IsSolo ? "Slappy DPS（单人）" : "Slappy DPS"
        : null;

    /// Who's nearby with Corruption, as of the last sample.
    public IReadOnlyList<VisiblePlayer> Nearby { get; private set; } = [];

    public SceneService(Settings settings, Balance balance, PenumbraIpc penumbra, ActsService acts, ActDetector detector,
        SimpleHeelsIpc heels, CummyBridge cummy, PlateLabels plates, BridgeHub bridges, Action<GoalReward> celebrate, string configDirectory)
    {
        this.bridges = bridges;
        this.settings = settings;
        this.balance = balance;
        this.penumbra = penumbra;
        this.acts = acts;
        this.detector = detector;
        this.heels = heels;
        this.cummy = cummy;
        this.plates = plates;
        this.celebrate = celebrate;

        progressPath = Path.Combine(configDirectory, "progress.json");
        backupDirectory = Path.Combine(configDirectory, "backups");
        Store = new(progressPath, backupDirectory);
        seenPath = Path.Combine(configDirectory, "seen.json");
        seen = JsonStore.Load<SeenFile>(seenPath, out var seenError);
        if (seenError is not null) Plugin.Log.Warning(seenError);
        startupError = acts.LoadError;
        LoadProgress();

        heels.BecameAvailable += OnHeelsAvailable;
        cummy.LickResult += OnLickResult;
        cummy.PartChanged += OnPartChanged;
        cummy.CreampieChanged += OnCreampieChanged;
        Plugin.Framework.Update += OnUpdate;
    }

    internal void LoadProgress(ProgressStore.Backup? backup = null)
    {
        if (Store.Current != null) return;
        if (backup == null) Store.Open(settings.ProgressSealed);
        else if (Store.Restore(backup))
        {
            RememberSeal();
            Notifier.Info($"已恢复 {backup.Name}。" + (Store.PreservedPath is { } original
                ? $" 原存档已保留为 {Path.GetFileName(original)}。" : ""));
        }
        if (Store.Current is { } progress && settings.BoneBellyEnabled)
        {
            bool changed = false;
            foreach (var saved in progress.Characters.Values)
                changed |= PregnancyVisualPlan.MigrateBoneChoice(saved.Pregnancy);
            if (!changed || TrySaveProgress())
            {
                settings.BoneBellyEnabled = false;
                settings.Save();
            }
        }
    }

    private void RememberSeal()
    {
        if (settings.ProgressSealed) return;
        settings.ProgressSealed = true;
        try { settings.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            settings.ProgressSealed = false;
            Plugin.Log.Warning(ex, "存档已写入，未能保存校验状态，下次保存时重试。");
        }
    }

    public void Dispose()
    {
        slappy.Dispose();
        Plugin.Framework.Update -= OnUpdate;
        ResetCleaning();
        landings.Dispose();
#if DEBUG
        AudioPreview.ClearMapping();
#endif
        StopAutoLink();
        if (Belly.Newborn.IsOut || Belly.Newborn.Look.HasCollection)
        {
            if (Plugin.Framework.IsInFrameworkUpdateThread) Belly.Newborn.Dispose();
            else Plugin.Framework.RunOnFrameworkThread(Belly.Newborn.Dispose).GetAwaiter().GetResult();
        }
        Belly.Dispose();
        heels.BecameAvailable -= OnHeelsAvailable;
        cummy.LickResult -= OnLickResult;
        cummy.PartChanged -= OnPartChanged;
        cummy.CreampieChanged -= OnCreampieChanged;
        Engine?.Flush();
        Engine = null;
        bridges.EndSession();
        SaveSeen();
    }

    private void SaveSeen()
    {
        if (!seenChanged) return;
        seenChanged = false;
        seenSavedUtc = DateTime.UtcNow;
        LevelWatch.Prune(seen);
        try { JsonStore.Save(seenPath, seen); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Plugin.Log.Warning(ex, "无法保存 seen.json。"); }
    }


    public void BellyRubbed()
    {
        if (!Sandbox && settings.ShowBellyRub) Belly.Poses.Rub();
    }

    private readonly HashSet<int> poseLinks = [];
    private long nextPoseCheck;
    private string? handBlock;
    private bool checkingHands;

    private void UpdateFamilyPoses()
    {
        var poses = Belly.Poses;
        if (!poses.NeedsCheck(Engine, settings)) return;
        var hands = poses.NeedsRubCheck;
        var now = Environment.TickCount64;
        if (now >= nextPoseCheck || hands && !checkingHands || !poses.Active)
        {
            nextPoseCheck = now + 100;
            checkingHands = hands;
            poseLinks.Clear();
            handBlock = null;
            try
            {
                // IPC has no hand ownership gate. Reuse the marked read-only fallback for rubs only.
                if (slappy.ReadPoseLinks(poseLinks) && hands)
                    handBlock = ReadMilkGrab() switch
                    {
                        null => "无法确认 Slappy 手部状态（反射）",
                        { HandsBusy: true } or { Target: not 0 } => "Slappy 手部占用",
                        _ => null,
                    };
            }
            catch
            {
                handBlock = "Slappy 状态读取失败";
                if (Plugin.ObjectTable.LocalPlayer is { } local) poseLinks.Add(local.ObjectIndex);
            }
        }
        poses.Update(Engine, settings, ScreenCleared, BusyFlags.Any(flag => Plugin.Condition[flag]),
            poseLinks, handBlock);
    }

    private void OnUpdate(IFramework framework)
    {
#if DEBUG
        AudioPreview.Update(Engine);
        if (PreviewPeer is { } preview && (Plugin.TargetManager.Target?.Address != preview.Address ||
            Plugin.TargetManager.Target?.EntityId != preview.Id)) PreviewPeer = null;
#endif
        if (milkGrab != null && (Environment.TickCount64 >= milkGrabUntil || Engine?.CanGropeOnMilk != true
            || Sandbox || !UseSlappy || Plugin.ClientState.IsGPosing)) FinishMilkGrab();
        CheckKeys();
        UpdateFamilyPoses();
        Belly.Update(Engine, settings, ScreenCleared, bridges.Visuals.PregnancyApplied);
        var newborn = Belly.Newborn;
        if (newborn.NeedsUpdate || Engine?.InLabour == true)
        {
            var blocked = !Belly.CanDrawProp || Engine == null || Engine.IsExcluded || Engine.Save.Hidden || Engine.IsPaused ||
                ScreenCleared || Plugin.ClientState.IsGPosing || Plugin.PluginInterface.UiBuilder.CutsceneActive ||
                BusyFlags.Any(flag => Plugin.Condition[flag]) || Plugin.PlayerState.ContentId != contentId ||
                Plugin.ObjectTable.LocalPlayer is not { } player || PoseReader.ExclusionOf(player) != Exclusion.None;
            newborn.Update(Engine, settings, blocked, Belly.Poses.Lying, penumbra);
        }

        var now = DateTime.UtcNow;
        if (Engine is { } current)
        {
            contact.Update(now, current, slappyTargets.GetValueOrDefault(contact.PartnerId));
            if (!Sandbox) bridges.UpdateToys(now, current, contact.State);
        }
        if (now < nextSample) return;
        nextSample = now + SampleInterval;

        penumbra.Refresh();
        acts.Update();
        UpdateSession(now);
        Belly.Peers.BeginSample();
        DpsAnimation = null;

        if (Engine is { } engine && Plugin.ObjectTable.LocalPlayer is { } me)
        {
            Worn.Update(me);
            engine.NoteDetectedAnatomy(Worn.Current);
            var pose = PoseReader.Read(me);
            var act = detector.Update(now, pose, PoseReader.RaceCode(me));
#if DEBUG
            DebugDetectedAct = act?.DisplayName;
#endif
            // Freeze the callback result before reading Heart.Fill. A later callback belongs to the next sample.
            var cleaned = executing == default ? null : cleaner.Result;
            if (cleaned == CleanResult.Done && received is { } completed && completed.Tag.Inside)
                engine.NoteCleanedFill(completed.Tag.Part, cleaner.Remaining);
            var labelled = ReadNearby(now, me, engine, out var slappyPartner, out var loss, out var performer);
            engine.Busy = act is not null || slappyPartner is not null || !PoseReader.IsPlain(me)
                || BusyFlags.Any(flag => Plugin.Condition[flag]);
            Nearby = labelled.Select(l => l.Player).ToList();
            var self = $"{me.Name.TextValue}@{me.HomeWorld.Value.Name.ExtractText()}";
            engine.SelectFluidSource(Source);
            engine.TakePussyCreampies = settings.TakePussyCreampies;
            engine.TakeAssCreampies = settings.TakeAssCreampies;
            engine.LayerOnPartnerClimax = settings.LayerOnPartnerClimax;
            engine.LayerSelfWhenAlone = settings.LayerSelfWhenAlone;
            engine.AllowFinishAsks = settings.AllowFinishAsks;
            engine.ChooseLanding = settings.ChooseClimaxLanding && PickerCanShow;
            engine.Sample(now, new SceneSample(act, pose, me.Position, Nearby, 0,
                cummy.LayerCount, self, detector.Excluded,
                cummy.HasV5 ? cummy.Stages : null, cummy.HasV5 ? cummy.Blocked : null, cummy.HasV5 ? cummy.PartSizes : null,
                cummy.HasV6 ? cummy.Creampies : null, PoseReader.ExclusionOf(me), contact.State, acts.File.CountSlappyDps ? slappyPartner : null, loss, slappy.HeartState, slappy.Levels, performer, shots, coverage, listening ? landed : null, depths, cames),
                partner => CountWatchers(me, partner, engine));
            UpdateCleaning(now, engine, me, cleaned);
            UpdateBellyTag(Sandbox ? null : engine, now);
            if (engine.CountingSlappyDps) DpsAnimation = detector.DpsAnimation(now);
            if (!Sandbox && UseSlappy && settings.SlappyCumOnClimax && !settings.SlappyPlainCum && slappyPartner is { } link && engine.IsVerified
                && (engine.IsSolo ? link.Partner is null : link.Partner is { } target && target.Player.Key == engine.Status.Partner?.Key && !target.Tag.Paused))
            {
                warmup.TryStart(now, engine.SlappySecondsLeft(now), engine.IsSolo,
                    () => slappy.TryPress(me.ObjectIndex, warmup: true, soloSequence: engine.IsSolo));
            }
            contact.PartnerId = engine.IsVerified && engine.Status.Partner is { } partner
                ? Find(partner, me)?.EntityId ?? 0 : 0;
            UpdateAutoLink(now, me, engine);
            UpdatePlates(engine, me, labelled);
            if (!Sandbox) bridges.Update(now, engine, self, Belly.Rig.Pending);
            if (!Sandbox) Sampled?.Invoke(now);
        }
        else
        {
            UpdateBellyTag(null, now);
            if (plates.Current.Count > 0) plates.Current = new Dictionary<uint, RenderedPlate>();
            Nearby = [];
        }
        Belly.Poses.Sample();
    }

    private BellyTag? publishedBelly;
    private bool refreshBelly = true;
#if DEBUG
    internal string? PublishedBelly => heels.IsAvailable ? publishedBelly?.Format() : null;
#endif

    private void UpdateBellyTag(SceneEngine? engine, DateTime now)
    {
        BellyTag? wanted = engine != null && engine.Save.Pregnancy.AppliedBellyProfile == null && settings.ShareBoneBelly && !bridges.Visuals.PregnancyApplied &&
            PregnancyVisualPlan.UsesBones(engine.Save, now, settings.RemoveVisualWhilePaused, settings.TierVisualsEnabled) &&
            engine.Save.Setup != null && !engine.Save.Hidden && !engine.Save.Paused && !engine.IsExcluded
            ? BellyTag.From(engine.Save.Pregnancy, now, settings.BoneBellyTuning) : null;
        if (!refreshBelly && publishedBelly == wanted) return;
        if (refreshBelly) heels.ClearLegacyBelly();
        if (!heels.PublishBelly(wanted)) return;
        publishedBelly = wanted;
        refreshBelly = false;
    }

    private void OnHeelsAvailable()
    {
        refreshBelly = true;
        Engine?.RepublishTag();
    }

    /// Cummy's answer to a lick sent from Lick clean.
    private void OnLickResult(string name, string world, string part, string result) { if (UseCummy) Engine?.LickAnswered(name, world, result); }

    /// A part of the wearer changed. Only a lick or kiss that cleaned it, by someone named, matters to Corruption.
    private void OnPartChanged(string part, int from, int to, string cause, string name, string world)
    {
        if (!UseCummy || to >= from || name.Length == 0 || cause is not (CummyIpcClient.CummyStrings.CauseLick or CummyIpcClient.CummyStrings.CauseKiss)) return;
        Engine?.CleanedBy(new PeerRecord { Name = name, World = world }, DateTime.UtcNow);
    }

    /// A creampie on the wearer started or ended. A new one can lead to conception; one licked away by someone named is
    /// being licked out.
    private void OnCreampieChanged(string hole, bool active, int secondsLeft, string cause, string name, string world)
    {
        if (name.Length == 0) return;
        var who = new PeerRecord { Name = name, World = world };
        if (!UseCummy) return;
        if (active && cause == CummyIpcClient.CummyStrings.CauseCreampie) Engine?.CreampieFromCummy(who, hole, DateTime.UtcNow);
        else if (!active && cause == CummyIpcClient.CummyStrings.CauseLick) Engine?.LickedOut(who, DateTime.UtcNow);
    }

    /// Who gets nameplate text: this character, and nearby players whose tag this client can read.
    private void UpdatePlates(SceneEngine engine, IPlayerCharacter me, List<(uint EntityId, VisiblePlayer Player)> nearby)
    {
        var now = DateTime.UtcNow;
        var texts = new PlateTexts(settings.PlateTemplate, settings.PlateActTemplate, settings.PlateClimaxTemplate,
            settings.PlateCycleSeconds, PlateClimaxSeconds);
        var labels = new Dictionary<uint, RenderedPlate>();
        var titles = settings.TitlePosition != TitlePosition.Off;

        // With the text turned off, the title and the interest line can still show on their own.
        RenderedPlate? Label(bool showText, PlateValues values, PlateScene scene)
        {
            var interest = settings.ShowInterestLine ? values.Interest : "";
            var label = showText ? PlateComposer.ComposeNow(now, texts, values, scene) : titles ? PlateComposer.TitleOnly(values) : null;
            if (label is null) return interest.Length > 0 ? new RenderedPlate("", Vector3.One, null, null, interest) : null;
            return label with { Title = titles ? label.Title : null, Interest = interest };
        }

        if (!engine.IsExcluded && Label(settings.PlateShowOwn, engine.OwnPlate, engine.OwnPlateScene) is { } own) labels[me.EntityId] = own;
        foreach (var (entityId, player) in nearby)
        {
            if (entityId == 0 || engine.PlateOf(player.Player) is not { } values) continue;
            // Remembered whether or not their plate is drawn, so turning plates off doesn't lose track of anyone.
            if (!Sandbox)
            {
                values = values with { Doubted = !LevelWatch.Believe(seen, player.Player.Key, values.Level, values.Prestige, now, balance) };
                seenChanged = true;
            }
            if (Label(settings.PlateShowPartners, values, engine.PlateSceneOf(player.Player)) is { } label) labels[entityId] = label;
        }
        plates.Current = labels;
        if ((now - seenSavedUtc).TotalSeconds >= SeenSaveSeconds) SaveSeen();

    }

    private void UpdateSession(DateTime now)
    {
        if (Store.Current is not { } progress) return;
        var id = Plugin.PlayerState.ContentId;
#if DEBUG
        if (id == contentId && requestedSandbox == null) return;
#else
        if (id == contentId) return;
#endif

        StopAutoLink();
        Engine?.Flush();
        bridges.EndSession();
#if DEBUG
        // A sandbox belongs only to the character that explicitly opened it.
        Sandbox = id != 0 && id == contentId && requestedSandbox == true;
        requestedSandbox = null;
        DebugPartnerActive = false;
        DebugOnStage = false;
        DebugBump = null;
        DebugRub = null;
        DebugInterest = InterestTag.Empty;
        DebugPing = null;
        DebugMilk = null;
        DebugKin = null;
        PreviewPeer = null;
        Belly.EndPreview();
        slappy.ResetDiagnostics();
        DebugCame = "尚未收到";
#endif
        slappy.Drain(reports);
        landings.Dispose();
        Worn.Reset();
        contentId = id;
        Engine = null;
        ScreenCleared = false;
        contact.PartnerId = 0;
        slappyTargets.Clear();
        displayLinks.Clear();
        heels.Publish(null);
        heels.PublishExtra(null);
        heels.PublishBody(null);
        refreshBelly = true;
        UpdateBellyTag(null, now);
        heels.PublishTitle(null);
        heels.PublishPersona(null);
        heels.PublishSignal(null);
        heels.PublishLanding(null);
        heels.PublishBonds(null);
        heels.PublishStage(null);
        heels.PublishKin(null);
        heels.PublishBump(null);
        heels.PublishRub(null);
        heels.PublishInterest(null);
        heels.PublishPing(null);
        heels.PublishMilk(null);
        if (id == 0) return;
        cummy.ReadLayerCount();

        var save = progress.ForCharacter(id, now);
#if DEBUG
        if (Sandbox) save = SceneEngine.DebugCopy(save);
#endif
        Engine = new SceneEngine(save, balance, this);

        if (startupError is { } error)
        {
            Notifier.Error(error);
            startupError = null;
        }
        if (save.Paused) Notifier.Info("仍处于暂停状态，输入 /corr resume 继续。");
    }

    private readonly SlappyIpc slappy = new();
    private readonly SlappyAutoLink autoLink = new();
    private PeerRecord? autoPartner;
    internal string AutoLinkStatus => autoLink.Status;

    private void StopAutoLink()
    {
        if (autoPartner is not { } peer) return;
        autoLink.Stop(spot => Plugin.ObjectTable.LocalPlayer is { } me && Find(peer, me) is { } target
            && slappy.End(me.ObjectIndex, target.ObjectIndex, spot));
        autoPartner = null;
    }

    private void UpdateAutoLink(DateTime now, IPlayerCharacter me, SceneEngine engine)
    {
        var peer = engine.AnimationPartner;
        if (Sandbox || !UseSlappy || !settings.StartSlappyLinks || Plugin.ClientState.IsGPosing
            || engine.IsPaused || engine.Save.Hidden)
        {
            StopAutoLink();
            return;
        }
        if (engine.Retrying != SignalLoss.None) return;
        if (autoPartner?.Key != peer?.Key) StopAutoLink();
        if (peer == null || peer.Key != engine.Status.Partner?.Key || Find(peer, me) is not { } target
            || target.EntityId != contact.PartnerId || slappy.Live is not { } live) return;
        autoPartner = peer;
        int? local = null;
        var other = false;
        foreach (var (giver, receiver, spot, mine) in live)
        {
            if (giver == me.ObjectIndex && receiver == target.ObjectIndex && mine && local == null) local = spot;
            else if (giver == me.ObjectIndex || receiver == me.ObjectIndex) other = true;
        }
        autoLink.Update(now, contact.Outgoing.Ready(now), local, other,
            spot => slappy.Start(me.ObjectIndex, target.ObjectIndex, spot),
            spot => slappy.End(me.ObjectIndex, target.ObjectIndex, spot));
    }

    // Resolve the IPC object indices during this sample, before they can be reused.
    private readonly Dictionary<uint, SlappyTargets> slappyTargets = new();
    private SlappyWarmup warmup = new();

    private SlappyGrabReflection.Run? milkGrab;
    private long milkGrabUntil;
    internal string MilkGrabStatus { get; private set; } = "尚未尝试";

    private static SlappyGrabReflection? ReadMilkGrab()
        => Plugin.CommandManager.Commands.TryGetValue("/slappy", out var command)
            ? SlappyGrabReflection.FromHandler(command.Handler.Target) : null;

    public void SlappyGrope(PeerRecord? target)
    {
        var owner = Engine;
        if (owner?.CanGropeOnMilk != true || Sandbox || !UseSlappy) return;
        if (Plugin.Framework.IsInFrameworkUpdateThread) StartMilkGrab(target);
        else Plugin.Framework.RunOnFrameworkThread(() =>
        {
            if (Engine == owner) StartMilkGrab(target);
        });
    }

    private void StartMilkGrab(PeerRecord? target)
    {
        if (Sandbox || !UseSlappy || Plugin.ClientState.IsGPosing || Engine?.CanGropeOnMilk != true) return;

        void Skip(string reason)
        {
            MilkGrabStatus = reason;
            Notify($"{reason}，已跳过排乳挤压动作。");
        }

        try
        {
            if (Plugin.ObjectTable.LocalPlayer is not { } me || PoseReader.ExclusionOf(me) != Exclusion.None) return;
            if (slappy.GrabBlocked() is { } reason) { Skip(reason); return; }
            if (ReadMilkGrab() is not { } before) { Skip("无法读取 Slappy 挤压状态（反射）"); return; }
            if (before.Target != 0 || before.HandsBusy) { Skip("Slappy 手部动作进行中"); return; }
            var who = target == null ? me : Find(target, me);
            if (who == null || PoseReader.ExclusionOf(who) != Exclusion.None ||
                Vector3.Distance(me.Position, who.Position) > SceneEngine.MilkReachYalms)
            {
                Skip("目标不可用或距离过远");
                return;
            }

            var expected = who.Address;
            var previous = Plugin.TargetManager.Target;
            try
            {
                Plugin.TargetManager.Target = target == null ? null : who;
                if ((Plugin.TargetManager.Target?.Address ?? me.Address) != expected) { Skip("无法选中目标"); return; }
                Plugin.CommandManager.ProcessCommand("/slappy grabtits");
                if (ReadMilkGrab() is not { } after || !ReferenceEquals(before.Controller, after.Controller)
                    || after.Target != expected || after.Started == before.Started)
                {
                    MilkGrabStatus = "未确认启动，不会再次切换";
                    return;
                }
                milkGrab = new SlappyGrabReflection.Run(after);
                milkGrabUntil = Environment.TickCount64 + 4000;
                MilkGrabStatus = "已确认启动，4 秒后复查";
            }
            finally { Plugin.TargetManager.Target = previous; }
        }
        catch (Exception ex)
        {
            MilkGrabStatus = "Slappy 状态检查或动作调用失败";
            Plugin.Log.Warning(ex, "Slappy milk grab failed");
            Notify(MilkGrabStatus);
        }
    }

    private void FinishMilkGrab()
    {
        if (milkGrab is not { } run) return;
        milkGrab = null;
        try
        {
            if (!Plugin.Framework.IsInFrameworkUpdateThread || !run.Matches(ReadMilkGrab()))
            {
                MilkGrabStatus = "动作已结束、改变或无法确认，未再次切换";
                return;
            }
            Plugin.CommandManager.ProcessCommand("/slappy grabtits");
            MilkGrabStatus = "已请求结束本次动作";
        }
        catch (Exception ex)
        {
            MilkGrabStatus = "结束动作失败，请手动检查 Slappy";
            Plugin.Log.Warning(ex, "Slappy milk grab cleanup failed");
        }
    }

    public void SlappyPush()
    {
        if (Engine?.CanShowPush == true) RunSlappyEffect("squirt");
    }

    public void SlappyMilk()
    {
        if (Engine?.CanShowMilk == true) RunSlappyEffect("milk");
    }

    // Slappy exposes these standalone effects only through chat commands.
    private void RunSlappyEffect(string effect)
    {
        if (Sandbox || !SlappyAvailable || Plugin.ClientState.IsGPosing) return;
        try
        {
            if (Plugin.CommandManager.Commands.ContainsKey("/slappy"))
                Plugin.CommandManager.ProcessCommand($"/slappy {effect}");
        }
        catch (Exception ex) { Plugin.Log.Debug($"Slappy {effect} command failed: {ex.Message}"); }
    }

    private void OnOwnClimax()
    {
        if (warmup.Consume(DateTime.UtcNow)) return;
        if (!Sandbox && UseSlappy && settings.SlappyCumOnClimax && !Plugin.ClientState.IsGPosing && Plugin.ObjectTable.LocalPlayer is { } me)
            slappy.TryPress(me.ObjectIndex, warmup: false, soloSequence: true, plain: settings.SlappyPlainCum);
    }

    /// Every nearby player with a Corruption tag. Untagged DPS partners are returned separately. Everything that looks at who's
    /// nearby starts here, so nothing further on has to check again. Reading a tag only touches this client's SimpleHeels, so it costs no
    /// traffic. Tags are limited to what's close enough to matter.
    private List<(uint EntityId, VisiblePlayer Player)> ReadNearby(DateTime now, IPlayerCharacter me, SceneEngine engine,
        out SlappyScene? slappyPartner, out SignalLoss loss, out PeerRecord? performer)
    {
        performer = null;
        var performerDistance = double.MaxValue;
        slappyPartner = null;
        slappyTargets.Clear();
        displayLinks.Clear();
        var linkedPlayers = new List<PeerRecord>();
        var incoming = new List<(PeerRecord Giver, string Hole)>();
#if DEBUG
        DebugSlappyMatches.Clear();
        contact.CompareBones = DebugSlappyRequested;
        DebugSlappyRequested = false;
        var probeStart = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
        var links = slappy.Read(me.ObjectIndex, out var speed, out var status);
#if DEBUG
        SlappyMs = System.Diagnostics.Stopwatch.GetElapsedTime(probeStart).TotalMilliseconds;
#endif
        var useSlappy = priority.Observe(now, slappy.Enabled);
        cummy.SetEnabled(!useSlappy);
        shots.Clear();
        cames.Clear();
        slappy.Drain(reports);
#if DEBUG
        foreach (var report in reports)
            DebugCame = $"{DateTime.Now:HH:mm:ss}  #{report.Giver} → #{report.Receiver}  Spot={report.Spot}";
#endif
        if (!useSlappy || Sandbox || Plugin.ClientState.IsGPosing || engine.IsPaused || engine.Save.Hidden)
            reports.Clear();
        var handler = slappy.Available && Plugin.CommandManager.Commands.TryGetValue("/slappy", out var command)
            ? command.Handler.Target : null;
        var starts = shotReader.Sample(handler);
        var zone = Plugin.ClientState.TerritoryType;
        var hits = landings.Sample(SlappyShotReflection.Fluid(handler), me.EntityId, me.Address, zone);
        listening = hits != null;
        landed.Clear();
        depths.Clear();
        coverage = SlappyShotReflection.ReadCoverage(handler, zone, regions, me.Address);
        Belly.ObserveSlappy(links?.ReceivingBelly == true, slappy.Available);
        var dpsLoss = !engine.TrackingDps || !acts.File.CountSlappyDps ? SignalLoss.None
            : priority.Waiting ? SignalLoss.SlappyError : slappy.ReadLoss;
        loss = engine.TrackedPartner is null ? dpsLoss : SignalLoss.None;
        // Display links independently of Corr's tag, range and reward checks.
        if (useSlappy && links is { SelfLinked: true })
            foreach (var spot in links.SelfSpots)
                displayLinks.Add(new(me.EntityId, $"自己 → 自己的{SlappyTarget.PartName(spot)}", new(true, spot), me.Address));
        var nearby = new List<(uint EntityId, VisiblePlayer Player)>();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IPlayerCharacter pc || pc.Address == me.Address) continue;
            var distance = Vector3.Distance(me.Position, pc.Position);
            var targets = links?.ForPartner(pc.ObjectIndex);
            if (useSlappy && targets != null && PoseReader.ExclusionOf(pc) == Exclusion.None)
                foreach (var link in targets.Links)
                    displayLinks.Add(new(pc.EntityId, link.Direction(pc.Name.TextValue), link, pc.Address));
            if (distance > TagReadRangeYalms) continue;
#if DEBUG
            bool previewing = false;
            if (PreviewPeer is { } preview && preview.Id == pc.EntityId && preview.Address == pc.Address &&
                Plugin.TargetManager.Target?.Address == pc.Address && PoseReader.ExclusionOf(pc) == Exclusion.None)
            {
                Belly.Peers.See(pc, preview.Tag, false);
                previewing = true;
            }
#endif
            var presence = heels.Read(pc.ObjectIndex);
            // Only tolerate a missing read for the same character still present and in range.
            if (engine.TrackedPartner is { } expected && distance <= balance.SceneRangeYalms
                && presence?.Paused != true && PoseReader.ExclusionOf(pc) == Exclusion.None
                && expected == $"{pc.Name.TextValue}@{pc.HomeWorld.Value.Name.ExtractText()}")
            {
                loss = dpsLoss;
                if (presence is null && !engine.TrackingDps)
                    loss = SignalLoss.PartnerTag;
            }
#if DEBUG
            if (targets is not null)
            {
                var reason = distance > balance.SceneRangeYalms ? $"超出 {balance.SceneRangeYalms:0.#} 星码"
                    : PoseReader.ExclusionOf(pc) switch
                    {
                        Exclusion.Unreadable => "角色模型尚未加载",
                        Exclusion.None => presence is null ? "无 Corr 标签，仅 DPS" : presence.Value.Paused ? "搭档已暂停" : "标签有效",
                        _ => "不符合场景条件",
                    };
                DebugSlappyMatches[pc.ObjectIndex] = $"{pc.Name.TextValue}　{distance:0.00} 星码　{reason}";
            }
#endif
            var linked = useSlappy && distance <= balance.SceneRangeYalms && targets != null;
            if ((presence is null && !linked) || PoseReader.ExclusionOf(pc) != Exclusion.None) continue;
            var player = new PeerRecord { Name = pc.Name.TextValue, World = pc.HomeWorld.Value.Name.ExtractText() };
            if (reports.Count != 0 && distance <= balance.SceneRangeYalms && presence?.Paused != true)
                foreach (var (giver, receiver, spot) in reports)
                {
                    if (giver == me.ObjectIndex && receiver == pc.ObjectIndex) cames.Add(new(player, true, spot));
                    if (receiver == me.ObjectIndex && giver == pc.ObjectIndex) cames.Add(new(player, false, spot));
                }
            if (hits != null && distance <= balance.SceneRangeYalms && presence?.Paused != true
                && hits.TryGetValue(pc.Address, out var points)) landed[player.Key] = points;
            if (starts != null && distance <= balance.SceneRangeYalms && presence?.Paused != true
                && starts.TryGetValue(pc.Address, out var inside))
                shots.Add(new(player, inside));
            if (targets != null && linked && presence?.Paused != true)
            {
                linkedPlayers.Add(player);
                slappyTargets[pc.EntityId] = targets;
                foreach (var link in targets.Links)
                    if (!link.Entering && link.Spot is 0 or 1) incoming.Add((player, link.Opening!));
            }
            // Keep untagged actors out of Nearby and all Corr presence/sync features.
            if (presence is not { } tag)
            {
                if (slappyPartner?.Partner is not { } prior || distance < prior.Distance)
                    slappyPartner = new SlappyScene(new VisiblePlayer(player, distance, null, default, Position: pc.Position), speed, Untagged: true);
                continue;
            }
            var onStage = heels.ReadStage(pc.ObjectIndex);
            if (distance < performerDistance && AudienceCheck.IsPerforming(onStage, tag)
                && AudienceCheck.IsWatching(me.Position, me.Rotation, me.TargetObjectId == pc.GameObjectId, pc.Position, balance))
            {
                performer = player;
                performerDistance = distance;
            }
            var body = heels.ReadBody(pc.ObjectIndex);
            if (settings.ShowPeerBellies &&
#if DEBUG
                !previewing &&
#endif
                !tag.Paused && body is { IsPregnant: true }
                && heels.ReadBelly(pc.ObjectIndex) is { } visual)
                Belly.Peers.See(pc, visual, links?.ForPartner(pc.ObjectIndex)?.Links
                    .Any(link => link.Entering && link.Spot is 0 or 1) == true);
            var bump = heels.ReadBump(pc.ObjectIndex);
            if (settings.ShowOthersLabour && !tag.Paused && bump is { Labour: true })
                Belly.Poses.Candidates.Add((pc, distance));
            var observed = PoseReader.Read(pc, out var animLocked);
            nearby.Add((pc.EntityId, new VisiblePlayer(player, distance, observed, tag, heels.ReadExtra(pc.ObjectIndex),
                body, heels.ReadTitle(pc.ObjectIndex), heels.ReadPersona(pc.ObjectIndex), heels.ReadSignal(pc.ObjectIndex), heels.ReadLanding(pc.ObjectIndex), heels.ReadBonds(pc.ObjectIndex), AnimLocked: animLocked, OnStage: onStage, Position: pc.Position,
                Kin: heels.ReadKin(pc.ObjectIndex), Bump: bump, Rub: heels.ReadRub(pc.ObjectIndex),
                Interest: heels.ReadInterest(pc.ObjectIndex), Ping: heels.ReadPing(pc.ObjectIndex),
                Milk: heels.ReadMilk(pc.ObjectIndex))));
            if (!linked || tag.Paused) continue;
            if (slappyPartner?.Partner is not { } best || distance < best.Distance)
                slappyPartner = new SlappyScene(nearby[^1].Player, speed);
        }
        foreach (var link in displayLinks)
        {
            if (link.EntityId == me.EntityId || link.Target.Opening == null || DepthCm(link) is not { } cm) continue;
            var peer = Plugin.ObjectTable.SearchById(link.EntityId) as IPlayerCharacter;
            if (peer == null || peer.Address != link.Partner) continue;
            depths.Add(new($"{peer.Name.TextValue}@{peer.HomeWorld.Value.Name.ExtractText()}", link.Target, cm));
        }
        if (slappyPartner is { } selected) slappyPartner = selected with { LinkedPlayers = linkedPlayers };
        if (slappyPartner is { } pair && links != null && !links.SelfSpots.Any(s => s is 0 or 1)
            && incoming.Count == links.Partners.Sum(i => links.ForPartner(i)!.Links.Count(l => !l.Entering && l.Spot is 0 or 1)))
            slappyPartner = pair with { Heart = slappy.HeartState, Incoming = incoming };
        // An unmatched remote or an empty IPC response never qualifies as a solo link.
        if (slappyPartner is null && links?.SelfLinked == true)
            slappyPartner = new SlappyScene(null, speed);
#if DEBUG
        DebugSlappyStatus = status;
        DebugSlappyLinks = links;
        DebugSlappyPartner = slappyPartner;
        if (DebugPartnerActive)
        {
            nearby.Add((0, new VisiblePlayer(new PeerRecord { Name = DebugName, World = DebugWorld }, DebugDistance,
                DebugPartnerAnimLocked ? null : DebugTag.Pose, DebugTag, DebugExtra, DebugBody, DebugTitle, DebugPersona, DebugSignal, DebugLanding, AnimLocked: DebugPartnerAnimLocked, OnStage: DebugOnStage, Bump: DebugBump, Rub: DebugRub, Interest: DebugInterest, Ping: DebugPing,
                Milk: DebugMilk, Kin: DebugKin)));
            if (performer == null && DebugDistance <= balance.WatchRadiusYalms && AudienceCheck.IsPerforming(DebugOnStage, DebugTag))
                performer = nearby[^1].Player.Player;
        }
#endif
        return nearby;
    }

    /// Other players watching this scene. The scene partner doesn't count, and only the number is kept.
    private int CountWatchers(IPlayerCharacter me, PeerRecord? partner, SceneEngine engine)
    {
        var partnerId = ulong.MaxValue;
        var others = new List<IPlayerCharacter>();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IPlayerCharacter pc || pc.Address == me.Address || PoseReader.ExclusionOf(pc) != Exclusion.None) continue;
            if (partner is not null && partner.Matches(pc.Name.TextValue, pc.HomeWorld.Value.Name.ExtractText())) partnerId = pc.GameObjectId;
            else if (!engine.IsGroupScene || !engine.IsParticipant(pc.Name.TextValue, pc.HomeWorld.Value.Name.ExtractText())) others.Add(pc);
        }

        var count = 0;
        foreach (var pc in others)
        {
            var targetsScene = pc.TargetObjectId == me.GameObjectId || pc.TargetObjectId == partnerId;
            if (WatcherCheck.IsWatching(pc.Position, pc.Rotation, targetsScene, me.Position, balance)) count++;
        }
        return count;
    }

    private void CheckKeys()
    {
        var state = Plugin.KeyState;
        var down = new KeysDown(state[VirtualKey.CONTROL], state[VirtualKey.SHIFT], state[VirtualKey.MENU],
            key => state.IsVirtualKeyValid(key) && state[key]);
        var (safeword, actions) = keys.Update(down, settings.SafewordCombo(), settings.Keys, IsTyping());
        if (safeword) Pause();
        foreach (var action in actions) KeyPressed?.Invoke(action);
    }

    /// In the game's chat or any other text field, or one in a plugin's window.
    private static unsafe bool IsTyping()
    {
        if (ImGui.GetIO().WantTextInput) return true;
        var module = RaptureAtkModule.Instance();
        return module != null && module->IsTextInputActive();
    }

    /// The safeword: toys stop on this frame, then scenes stop. A cleared screen comes back, so the player can see that
    /// it stopped and how to carry on.
    public void Pause()
    {
        bridges.StopToysNow();
        ScreenCleared = false;
        StopAutoLink();
        Engine?.Pause();
    }

    public void SetHidden(bool hidden)
    {
        if (hidden)
        {
            bridges.StopToysNow();
            StopAutoLink();
            bridges.Moodles.RemoveAll();
        }
        Engine?.SetHidden(hidden);
    }

    // ── Engine host ────────────────────────────────────────────────────────────

    public bool PublishTag(string? value) => Sandbox || heels.Publish(value);

    public bool PublishExtraTag(string? value) => Sandbox || heels.PublishExtra(value);

    public bool PublishBodyTag(string? value) => Sandbox || heels.PublishBody(value);

    public bool PublishTitleTag(string? value) => Sandbox || heels.PublishTitle(value);

    public bool PublishPersonaTag(string? value) => Sandbox || heels.PublishPersona(value);

    public bool PublishSignalTag(string? value) => Sandbox || heels.PublishSignal(value);

    public bool PublishLandingTag(string? value) => Sandbox || heels.PublishLanding(value);

    public PeerRecord? TargetPeer()
        => Plugin.TargetManager.Target is IPlayerCharacter pc && pc.Address != Plugin.ObjectTable.LocalPlayer?.Address
            ? new PeerRecord { Name = pc.Name.TextValue, World = pc.HomeWorld.Value.Name.ExtractText() }
            : null;

    public bool PublishBumpTag(string? value) => Sandbox || heels.PublishBump(value);
    public bool PublishMilkTag(string? value) => Sandbox || heels.PublishMilk(value);
    public bool PublishInterestTag(string? value) => Sandbox || heels.PublishInterest(value);
    public bool PublishPingTag(string? value) => Sandbox || heels.PublishPing(value);
    public bool PublishRubTag(string? value) => Sandbox || heels.PublishRub(value);

    public bool PublishKinTag(string? value) => Sandbox || heels.PublishKin(value);

    public bool PublishStageTag(string? value) => Sandbox || heels.PublishStage(value);

    public bool PublishBondsTag(string? value) => Sandbox || heels.PublishBonds(value);

    /// A Not set body chooses its source by what its skeleton shows, as the aim does.
    public bool HasPenisBones()
    {
        if (Plugin.ObjectTable.LocalPlayer is not { } me || BoneReader.Snapshot(me) is not { } mine) return false;
        ShotAim.BoneLookup bones = names => BoneReader.Average(mine.Bones, names);
        return ShotAim.GiverAim(bones, ShotAim.BodyFrame(bones, ShotAim.Facing(mine.Yaw)))?.Source is "penis" or "shaft";
    }

    /// A scene long enough to be worth it gets a summary popup. The Last scene card shows every scene.
    public void SceneEnded(SceneSummary summary)
    {
        if (SceneSummaries.WorthAPopup(summary)) celebrate(SceneSummaries.Reward(summary));
    }

    public string? LayerSelf(PeerRecord source, string partId)
    {
        if (Sandbox) return null;
        var outcome = cummy.LayerSelf(partId, source.Name, source.World);
        Plugin.Log.Debug($"Cummy.LayerSelf({partId}, from {source.Key}): {outcome ?? "bridge off or too old"}");
        // Worth a line in the log: these mean nothing was layered for a reason the player may want to know.
        if (outcome is CummyIpcClient.CummyStrings.Blacklisted or CummyIpcClient.CummyStrings.WrongThread or CummyIpcClient.CummyStrings.Error)
            Plugin.Log.Information($"Cummy didn't layer you on {partId} for {source.Key}: {outcome}.");
#if DEBUG
        DebugLog($"来自 {source.Name} 的涂层（{partId}）：{outcome ?? "Cummy 未启用或版本过旧"}");
#endif
        return outcome;
    }

    public IReadOnlyList<string>? AimSelf(Anatomy anatomy)
        => Plugin.ObjectTable.LocalPlayer is { } me ? AimFrom(me, me, anatomy) : null;

    public IReadOnlyList<string>? AimOnto(PeerRecord partner, Anatomy own)
        => Plugin.ObjectTable.LocalPlayer is { } me && Find(partner, me) is { } them ? AimFrom(them, me, own) : null;

    public string? SendLick(PeerRecord partner, string partId) => Sandbox ? null : cummy.SendLick(partner.Name, partner.World, partId);

    public string? InsideOf(PeerRecord giver, Anatomy giverAnatomy, Anatomy own)
        => Plugin.ObjectTable.LocalPlayer is { } me && Find(giver, me) is { } them ? InsideFrom(them, me, giverAnatomy, own, entering: false) : null;

    public string? InsideOnto(PeerRecord partner, Anatomy own, Anatomy theirs)
        => Plugin.ObjectTable.LocalPlayer is { } me && Find(partner, me) is { } them ? InsideFrom(me, them, own, theirs, entering: true) : null;

    public string? InsideByBones(PeerRecord giver, Anatomy giverAnatomy, Anatomy own)
        => Plugin.ObjectTable.LocalPlayer is { } me && Find(giver, me) is { } them
            ? InsideFrom(them, me, giverAnatomy, own, entering: false, bonesOnly: true) : null;

    // The automatic landing only. An explicit choice is handled by SceneEngine.Land.
    private string? InsideFrom(IPlayerCharacter giver, IPlayerCharacter receiver, Anatomy giverAnatomy, Anatomy receiverAnatomy, bool entering, bool bonesOnly = false)
    {
        var partner = entering ? receiver : giver;
        if (!bonesOnly && slappyTargets.TryGetValue(partner.EntityId, out var targets)
            && targets.TryInside(entering, giverAnatomy, receiverAnatomy, out var linked))
        {
#if DEBUG
            DebugLog($"自动落点（Slappy IPC，{giver.Name.TextValue} → {receiver.Name.TextValue}）：{linked ?? "外部"}");
#endif
            return linked;
        }
        if (BoneReader.Snapshot(giver) is not { } from || BoneReader.Snapshot(receiver) is not { } to) return null;
        ShotAim.BoneLookup giverBones = names => BoneReader.Average(from.Bones, names);
        ShotAim.BoneLookup receiverBones = names => BoneReader.Average(to.Bones, names);
        contact.FitSnapshot(receiver, to.Bones);
        var previous = partner.EntityId == contact.PartnerId && contact.State.Contact is { } hit && hit.Entering == entering
            ? hit.Opening : null;
        var hole = CreampieAim.Inside(giverBones, receiverBones, giverAnatomy, receiverAnatomy, previous, requireClear: bonesOnly);
#if DEBUG
        DebugLog($"自动落点（骨骼，{giver.Name.TextValue} → {receiver.Name.TextValue}）：{hole ?? "外部"}; "
                 + DescribeDistances(CreampieAim.Distances(giverBones, receiverBones)));
#endif
        return hole;
    }

    public string? CreampieSelf(PeerRecord source, string hole)
    {
        if (Sandbox) return null;
        var outcome = cummy.CreampieSelf(hole, source.Name, source.World);
        Plugin.Log.Debug($"Cummy.CreampieSelf({hole}, from {source.Key}): {outcome ?? "bridge off or too old"}");
        if (outcome is CummyIpcClient.CummyStrings.Blacklisted or CummyIpcClient.CummyStrings.WrongThread or CummyIpcClient.CummyStrings.Error)
            Plugin.Log.Information($"Cummy didn't creampie you ({hole}) for {source.Key}: {outcome}.");
#if DEBUG
        DebugLog($"来自 {source.Name} 的内射（{hole}）：{outcome ?? "Cummy 未启用或版本过旧"}");
#endif
        return outcome;
    }

    public bool IsExcluded(PeerRecord player)
        => Plugin.ObjectTable.LocalPlayer is { } me && Find(player, me) is { } them && PoseReader.ExclusionOf(them) != Exclusion.None;

    public IReadOnlyCollection<string>? PartnerBlocks(PeerRecord partner) => cummy.PartnerBlocks(partner.Name, partner.World);

    /// A drawn player other than the local one, by name and world.
    private static IPlayerCharacter? Find(PeerRecord player, IPlayerCharacter me)
    {
        foreach (var obj in Plugin.ObjectTable)
            if (obj is IPlayerCharacter pc && pc.Address != me.Address && player.Matches(pc.Name.TextValue, pc.HomeWorld.Value.Name.ExtractText()))
                return pc;
        return null;
    }

    public IReadOnlyList<string>? AimParts(PeerRecord giver, Anatomy anatomy)
    {
        if (Plugin.ObjectTable.LocalPlayer is not { } me) return null;
        IPlayerCharacter? them = null;
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is IPlayerCharacter pc && pc.Address != me.Address && giver.Matches(pc.Name.TextValue, pc.HomeWorld.Value.Name.ExtractText()))
            {
                them = pc;
                break;
            }
        }
        return them is null ? null : AimFrom(me, them, anatomy);
    }

    /// Parts on <paramref name="me"/> by distance from <paramref name="them"/>'s genitals, or null without bones.
    private IReadOnlyList<string>? AimFrom(IPlayerCharacter me, IPlayerCharacter them, Anatomy anatomy)
    {
        if (BoneReader.Snapshot(them) is not { } theirs || BoneReader.Snapshot(me) is not { } mine) return null;

        ShotAim.BoneLookup giverBones = names => BoneReader.Average(theirs.Bones, names);
        ShotAim.BoneLookup receiverBones = names => BoneReader.Average(mine.Bones, names);
        var giverFrame = ShotAim.BodyFrame(giverBones, ShotAim.Facing(theirs.Yaw));
        if (ShotAim.GiverAim(giverBones, giverFrame, anatomy) is not var (from, source)) return null;
        var frame = ShotAim.BodyFrame(receiverBones, ShotAim.Facing(mine.Yaw));
        var points = ShotAim.PartPoints(receiverBones, frame);
        var order = ShotAim.Order(from, points, CummyParts.All);
#if DEBUG
        var penis = "";
        if (anatomy == Anatomy.NotSet && ShotAim.PenisReadings(giverBones) is var (shaft, fromHips) && (shaft ?? fromHips) is not null)
            penis = $"；阴茎长度 {shaft?.ToString("0.00") ?? "-"}y，前端到髋部距离 {fromHips?.ToString("0.00") ?? "-"}y";
        DebugLog($"从 {source} 瞄准，使用{(frame.FromBones ? "身体" : "朝向")}坐标系："
                 + string.Join(", ", order.Take(4).Select(p => points.TryGetValue(p, out var at) ? $"{p} {Vector3.Distance(at, from):0.00}y" : p))
                 + penis);
#endif
        return order;
    }

    public void Notify(string text) => Notifier.Info(text);

    public void Log(string text) => Plugin.Log.Information(text);

    public void Celebrate(GoalReward reward) => celebrate(reward);

    /// Public too, for windows that change the save directly, such as tier visual choices.
    public void SaveProgress() { if (!Sandbox) TrySaveProgress(); }

    private bool TrySaveProgress()
    {
        try
        {
            if (!Store.Save()) return false;
            RememberSeal();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Plugin.Log.Error(ex, "Couldn't save progress.json.");
            return false;
        }
        // Copied from the file just written, so a damaged file never becomes a backup.
        if (SaveBackups.TryDaily(progressPath, backupDirectory, DateTime.UtcNow) is { } error) Plugin.Log.Warning(error);
        return true;
    }

    // ── Export and import ─────────────────────────────────────────────────────

    private static string PluginVersion => typeof(Plugin).Assembly.GetName().Version?.ToString() ?? "";

    /// `Name@World` of the logged-in character, or null when there's none.
    public static string? LocalCharacter
        => Plugin.ObjectTable.LocalPlayer is { } me ? $"{me.Name.TextValue}@{me.HomeWorld.Value.Name.ExtractText()}" : null;

    /// Writes the logged-in character's progress to <paramref name="path"/>. Returns an error, or null when it worked.
    public string? Export(string path, DateTime now)
    {
        if (Sandbox) return "沙盒中禁止导出进度。";
        if (Engine is not { } engine || contentId == 0) return "请先登录角色。";
        engine.Flush();
        var save = Store.Current!.ForCharacter(contentId, now);
        try
        {
            JsonStore.WriteDurably(path, ProgressExport.Create(save, LocalCharacter ?? "", PluginVersion, now).Serialize());
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Plugin.Log.Error(ex, "Couldn't export progress.");
            return $"无法导出：{ex.Message}";
        }
    }

    /// Why an import can't happen right now, or null when it can.
    public string? ImportRefusal()
        => Sandbox ? "沙盒中禁止导入进度。"
            : Engine is not { } engine || contentId == 0 ? "请先登录角色。"
            : engine.Status.State is SceneState.Earning or SceneState.Waiting ? "请先结束场景再导入。"
            : null;

    /// Replaces the logged-in character's progress with <paramref name="export"/>'s, after copying the current file
    /// aside. The session is rebuilt next frame, as on a login. Returns an error, or null when it worked.
    public string? Import(ProgressExport export, DateTime now)
    {
        if (ImportRefusal() is { } refusal) return refusal;
        if (export.Save is null) return "该文件不是 Corruption 导出的进度。";

        Engine!.Flush();
        try { SaveBackups.Safety(progressPath, backupDirectory, now); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Plugin.Log.Error(ex, "Couldn't back up before import.");
            return $"当前进度备份失败，未导入任何数据：{ex.Message}";
        }

        var key = contentId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var characters = Store.Current!.Characters;
        var previous = characters[key];
        characters[key] = ProgressExport.PrepareForImport(export.Save, now);
        if (!TrySaveProgress())
        {
            characters[key] = previous;
            return "无法保存导入的进度，已保留当前角色的原进度。";
        }
        // Next frame's UpdateSession sees a "new" character and rebuilds the engine, tags and bridges from the save.
        contentId = 0;
        return null;
    }

#if DEBUG
    internal (uint Id, nint Address, BellyTag Tag)? PreviewPeer;
    internal string DebugCame { get; private set; } = "尚未收到";
    internal SlappyIpc.Diagnostics DebugSlappyIpc => slappy.Debug;
    public string? DebugDetectedAct { get; private set; }
    public Dictionary<int, string> DebugSlappyMatches { get; } = [];
    public Contact? DebugRawContact => contact.RawContact;
    public SlappyDps? DebugSlappyLinks { get; private set; }
    public SlappyTargets? DebugContactTargets => slappyTargets.GetValueOrDefault(contact.PartnerId);
    public int? DebugHeartState => slappy.HeartState;
    public string DebugSlappyPress => slappy.LastPress;
    public bool DebugWarmupSent => warmup.Submitted(DateTime.UtcNow);
    public bool DebugSlappyRequested { private get; set; }
    public string DebugSurfaceStatus => listening ? "Landed 已连接" : "Landed 不可用，沿用首次覆盖判定";
    public string DebugGoalDepth => string.Join("、", depths.Select(d => $"{d.Partner} {SlappyTarget.PartName(d.Target.Spot)} {d.Cm:0.0} cm"));
    public string DebugShotStatus => shotReader.Status;
    public string DebugSlappyStatus { get; private set; } = "等待检测";
    public SlappyScene? DebugSlappyPartner { get; private set; }

    // ── Debug partner simulator ────────────────────────────────────────────────

    public const string DebugName = "Debug Partner";
    public const string DebugWorld = "Debug";

    public bool DebugPartnerAnimLocked { get; set; }
    public BumpTag? DebugBump { get; set; }
    public MilkTag? DebugMilk { get; set; }
    public KinTag? DebugKin { get; set; }
    public RubTag? DebugRub { get; set; }
    public bool DebugOnStage { get; set; }
    public bool DebugPartnerActive { get; set; }
    public float DebugDistance { get; set; } = 1;
    public PresenceTag DebugTag { get; set; } = new(new PoseKey(50, 0), 30, 40, 0, false);
    public ExtraTag? DebugExtra { get; set; }
    public BodyTag? DebugBody { get; set; } = BodyTag.Empty;
    public string? DebugTitle { get; set; }
    public PersonaTag? DebugPersona { get; set; }
    public SignalTag? DebugSignal { get; set; }
    public LandingTag? DebugLanding { get; set; }

    /// The simulated player can be pinged, and can ping.
    public InterestTag? DebugInterest { get; set; } = InterestTag.Empty;
    public PingTag? DebugPing { get; set; }

    /// This character's own landing tag, as SimpleHeels has it.
    public LandingTag? DebugOwnLanding => heels.ReadLanding(0);

    /// This character's own signal tag, as SimpleHeels has it.
    public SignalTag? DebugOwnSignal => heels.ReadSignal(0);

    private readonly List<string> debugLog = [];

    public IReadOnlyList<string> DebugMessages => debugLog;

    public void DebugLog(string line)
    {
        Plugin.Log.Debug(line);
        debugLog.Add($"{DateTime.Now:HH:mm:ss} {line}");
        if (debugLog.Count > 12) debugLog.RemoveAt(0);
    }

    /// Where a climax from the current target would land on this character, without layering anything.
    public void DebugAimFromTarget()
    {
        if (Plugin.ObjectTable.LocalPlayer is not { } me || Plugin.TargetManager.Target is not IPlayerCharacter target)
        {
            DebugLog("请先选中一名玩家。");
            return;
        }
        var anatomy = Engine?.BodyOf(new PeerRecord { Name = target.Name.TextValue, World = target.HomeWorld.Value.Name.ExtractText() })?.Anatomy ?? Anatomy.NotSet;
        DebugLog($"对方身体类型：{anatomy}.");
        if (AimFrom(me, target, anatomy) is null) DebugLog("无法同时读取双方的骨骼。");
        var own = Engine?.Save.OwnAnatomy ?? Anatomy.NotSet;
        InsideFrom(target, me, anatomy, own, entering: false);
        InsideFrom(me, target, own, anatomy, entering: true);
        DebugInside(target, me, "对方前端到我的各入口");
        DebugInside(me, target, "我的前端到对方各入口");
    }

    /// The tip-to-hole distances between two characters, for tuning the inside radius.
    private void DebugInside(IPlayerCharacter giver, IPlayerCharacter receiver, string label)
    {
        if (BoneReader.Snapshot(giver) is not { } from || BoneReader.Snapshot(receiver) is not { } to)
        {
            DebugLog($"{label}: 无法同时读取双方的骨骼。");
            return;
        }
        contact.FitSnapshot(receiver, to.Bones);
        var distances = CreampieAim.Distances(names => BoneReader.Average(from.Bones, names), names => BoneReader.Average(to.Bones, names));
        DebugLog($"{label}: {DescribeDistances(distances)}（进入判定半径 {ShotAim.InsideRadius:0.00}y）。");
        var readings = ContactAim.Readings(names => BoneReader.Average(from.Bones, names), names => BoneReader.Average(to.Bones, names),
            [CreampieAim.Pussy, CreampieAim.Ass, ContactAim.Mouth]);
        DebugLog($"{label}，按阴茎骨骼测量：" + (readings.Count == 0 ? "缺少阴茎或入口骨骼" : string.Join("; ", readings.Select(r =>
            $"{r.Opening} {r.Distance:0.000}y，深度 {r.Depth:P0}, {r.Angle?.ToString("0") ?? "?"}°{(r.IsInside ? "（已进入）" : "")}"))));
    }

    private static string DescribeDistances(IReadOnlyDictionary<string, float> distances)
        => distances.Count == 0 ? "缺少前端或入口骨骼" : string.Join(", ", distances.Select(d => $"{d.Key} {d.Value:0.000}y"));

    /// A real layer on this character through Cummy, as a partner's climax would give.
    public void DebugLayerMe()
    {
        if (Sandbox) { DebugLog("沙盒中不会向 Cummy 写入涂层。"); return; }
        var part = CummyParts.All[Random.Shared.Next(CummyParts.All.Count)];
        DebugLog(cummy.LayerSelf(part, DebugName, DebugWorld) is { } outcome
            ? $"Cummy 添加涂层（{part}）：{outcome}."
            : "未安装 Cummy 或其 API 版本低于 3。");
    }
#endif
}
