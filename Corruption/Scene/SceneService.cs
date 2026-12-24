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
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using Dalamud.Bindings.ImGui;

namespace Corruption.Scene;

/// The plugin's one running loop: finds the logged-in character, samples the game once a second, and connects the
/// engine to the tag, Cummy and the nameplate text. Framework thread.
public sealed class SceneService : IDisposable, IEngineHost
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
    private readonly string progressPath;
    private readonly string backupDirectory;
    private readonly ProgressFile progress;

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
            if (currentEngine != null) currentEngine.Climaxed -= OnOwnClimax;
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

    private readonly ContactService contact = new();

    /// What this character and their scene partner are doing with each other right now.
    public ContactState Contact => contact.State;

    /// What a contact reading costs, in milliseconds, for the Debug page.
    public double ContactCost => contact.AverageMilliseconds;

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
        progress = SaveBackups.LoadWithRecovery<ProgressFile>(progressPath, backupDirectory, out var error);
        startupError = error ?? acts.LoadError;

        heels.BecameAvailable += OnHeelsAvailable;
        cummy.LickResult += OnLickResult;
        cummy.PartChanged += OnPartChanged;
        cummy.CreampieChanged += OnCreampieChanged;
        Plugin.Framework.Update += OnUpdate;
    }

    public void Dispose()
    {
        Plugin.Framework.Update -= OnUpdate;
        heels.BecameAvailable -= OnHeelsAvailable;
        cummy.LickResult -= OnLickResult;
        cummy.PartChanged -= OnPartChanged;
        cummy.CreampieChanged -= OnCreampieChanged;
        Engine?.Flush();
        Engine = null;
        bridges.EndSession();
    }

    private void OnUpdate(IFramework framework)
    {
        CheckKeys();

        var now = DateTime.UtcNow;
        if (Engine is { } current)
        {
            contact.Update(now, current);
            bridges.UpdateToys(now, current, contact.State);
        }
        if (now < nextSample)
        {
            if (slappyPending.Count > 0 && (nextSample - now).TotalMilliseconds <= 317)
                ProbeSlappy();
            return;
        }
        slappyPending.Clear();
        nextSample = now + SampleInterval;

        penumbra.Refresh();
        acts.Update();
        UpdateSession(now);

        if (Engine is { } engine && Plugin.ObjectTable.LocalPlayer is { } me)
        {
            var pose = PoseReader.Read(me);
            var act = detector.Update(now, pose, PoseReader.RaceCode(me));
            var labelled = ReadNearby(me, out var slappyPartner);
            Nearby = labelled.Select(l => l.Player).ToList();
            var self = $"{me.Name.TextValue}@{me.HomeWorld.Value.Name.ExtractText()}";
            engine.LayerOnPartnerClimax = settings.LayerOnPartnerClimax;
            engine.LayerSelfWhenAlone = settings.LayerSelfWhenAlone;
            engine.AllowFinishAsks = settings.AllowFinishAsks;
            engine.ChooseLanding = settings.ChooseClimaxLanding && PickerCanShow;
            engine.Sample(now, new SceneSample(act, pose, me.Position, Nearby, CountWatchers(me, engine.Status.Partner),
                cummy.LayerCount, self, detector.Excluded,
                cummy.HasV5 ? cummy.Stages : null, cummy.HasV5 ? cummy.Blocked : null, cummy.HasV5 ? cummy.PartSizes : null,
                cummy.HasV6 ? cummy.Creampies : null, PoseReader.ExclusionOf(me), contact.State, slappyPartner));
            contact.PartnerId = engine.IsVerified && engine.Status.Partner is { } partner
                ? labelled.FirstOrDefault(l => l.Player.Player.Key == partner.Key).EntityId : 0;
            UpdatePlates(engine, me, labelled);
            bridges.Update(now, engine, self);
            Sampled?.Invoke(now);
        }
        else if (plates.Current.Count > 0)
        {
            plates.Current = new Dictionary<uint, RenderedPlate>();
            Nearby = [];
        }
    }

    private void OnHeelsAvailable() => Engine?.RepublishTag();

    /// Cummy's answer to a lick sent from Lick clean.
    private void OnLickResult(string name, string world, string part, string result) => Engine?.LickAnswered(name, world, result);

    /// A part of the wearer changed. Only a lick or kiss that cleaned it, by someone named, matters to Corruption.
    private void OnPartChanged(string part, int from, int to, string cause, string name, string world)
    {
        if (to >= from || name.Length == 0 || cause is not (CummyIpcClient.CummyStrings.CauseLick or CummyIpcClient.CummyStrings.CauseKiss)) return;
        Engine?.CleanedBy(new PeerRecord { Name = name, World = world }, DateTime.UtcNow);
    }

    /// A creampie on the wearer started or ended. A new one can lead to conception; one licked away by someone named is
    /// being licked out.
    private void OnCreampieChanged(string hole, bool active, int secondsLeft, string cause, string name, string world)
    {
        if (name.Length == 0) return;
        var who = new PeerRecord { Name = name, World = world };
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

        // With the text turned off, the title can still show on its own.
        RenderedPlate? Label(bool showText, PlateValues values, PlateScene scene)
        {
            var label = showText ? PlateComposer.ComposeNow(now, texts, values, scene) : titles ? PlateComposer.TitleOnly(values) : null;
            return titles || label is null ? label : label with { Title = null };
        }

        if (!engine.IsExcluded && Label(settings.PlateShowOwn, engine.OwnPlate, engine.OwnPlateScene) is { } own) labels[me.EntityId] = own;
        foreach (var (entityId, player) in nearby)
        {
            if (entityId != 0 && engine.PlateOf(player.Player) is { } values
                && Label(settings.PlateShowPartners, values, engine.PlateSceneOf(player.Player)) is { } label)
                labels[entityId] = label;
        }
        plates.Current = labels;
    }

    private void UpdateSession(DateTime now)
    {
        var id = Plugin.PlayerState.ContentId;
        if (id == contentId) return;

        Engine?.Flush();
        bridges.EndSession();
        slappyFrames.Clear();
        contentId = id;
        Engine = null;
        ScreenCleared = false;
        contact.PartnerId = 0;
        heels.Publish(null);
        heels.PublishExtra(null);
        heels.PublishBody(null);
        heels.PublishTitle(null);
        heels.PublishPersona(null);
        heels.PublishSignal(null);
        heels.PublishLanding(null);
        heels.PublishBonds(null);
        if (id == 0) return;
        cummy.ReadLayerCount();

        var save = progress.ForCharacter(id, now);
        Engine = new SceneEngine(save, balance, this);

        if (startupError is { } error)
        {
            Notifier.Error(error);
            startupError = null;
        }
        if (save.Paused) Notifier.Info("仍处于暂停状态，输入 /corr resume 继续。");
    }

    private ICallGateSubscriber<bool>? slappyEnabled, dpsEnabled;

    private bool SlappyEnabled()
        => (slappyEnabled ??= Plugin.PluginInterface.GetIpcSubscriber<bool>("GrabbySlappy.IsEnabled")).InvokeFunc();

    private void OnOwnClimax()
    {
        if (!settings.SlappyCumOnClimax || Plugin.ClientState.IsGPosing) return;
        try
        {
            if (!Plugin.CommandManager.Commands.ContainsKey("/slappy") || !SlappyEnabled()) return;
            // An empty set still means a live DPS link, just no matched synced player.
            var inDps = Plugin.ObjectTable.LocalPlayer is { } me && SlappyPartners(me.Address, out _, out _) is not null;
            var command = inDps ? "/slappy dps climax" : "/slappy cum";
            if (!Plugin.CommandManager.ProcessCommand(command))
                Plugin.Log.Warning($"Could not dispatch {command}.");
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "Could not trigger Slappy climax.");
        }
    }

    // Sample between scene checks so a one-second loop cannot look frozen at every tick.
    private readonly List<(ushort Index, nint Address, uint Entity)> slappyPending = [];
    private readonly Dictionary<(nint Address, uint Entity), SlappyFrame?> slappyFrames = new();

    private static object? SlappyPlugin() =>
        Plugin.CommandManager.Commands.TryGetValue("/slappy", out var command)
        && command.Handler.Target is { } plugin && plugin.GetType().FullName == "GrabbySlappy.Plugin" ? plugin : null;

    private void ProbeSlappy()
    {
        if (!Plugin.ClientState.IsGPosing && SlappyPlugin() is { } plugin)
            foreach (var (index, address, entity) in slappyPending)
                if (Plugin.ObjectTable[index] is IPlayerCharacter pc && pc.Address == address && pc.EntityId == entity)
                    slappyFrames[(address, entity)] = SlappyFrame.Read(plugin, pc.Address);
        slappyPending.Clear();
    }

    private SlappyPlayback Playback(object plugin, IPlayerCharacter actor)
    {
        slappyPending.Add((actor.ObjectIndex, actor.Address, actor.EntityId));
        return new(slappyFrames.GetValueOrDefault((actor.Address, actor.EntityId)), SlappyFrame.Read(plugin, actor.Address));
    }

    private HashSet<nint>? SlappyPartners(nint self, out string status, out object? plugin)
    {
        plugin = null;
        status = "合影模式下暂停检测";
        if (Plugin.ClientState.IsGPosing) return null;
        status = "未找到 Slappy 插件";
        try
        {
            plugin = SlappyPlugin();
            if (plugin is null) return null;
            dpsEnabled ??= Plugin.PluginInterface.GetIpcSubscriber<bool>("GrabbySlappy.Dps.IsOn");
            status = "Slappy 已关闭";
            if (!SlappyEnabled()) return null;
            status = "Slappy 已开启，DPS 已关闭";
            if (!dpsEnabled.InvokeFunc()) return null;
            var partners = SlappyDps.Partners(plugin, self, out var readable);
            status = !readable ? "无法读取 Slappy 互动数据，请检查版本兼容性"
                : partners is null ? "DPS 已开启，当前没有参与互动"
                : partners.Count == 0 ? "检测到互动，未匹配到同步玩家"
                : "正在进行 DPS 互动";
            return partners;
        }
        catch (Exception)
        {
            status = "读取 Slappy 接口或互动数据失败";
            // Slappy is optional and its private fields can change. Keep ordinary detection working.
            return null;
        }
    }

    /// Every nearby player with a Corruption tag, except those Corruption leaves out: everything that looks at who's
    /// nearby starts here, so nothing further on has to check again. Reading a tag only touches this client's SimpleHeels, so it costs no
    /// traffic. Tags are limited to what's close enough to matter.
    private List<(uint EntityId, VisiblePlayer Player)> ReadNearby(IPlayerCharacter me, out SlappyScene? slappyPartner)
    {
        slappyPartner = null;
        var countDps = acts.File.CountSlappyDps;
        var detectDps = countDps;
#if DEBUG
        detectDps |= DebugSlappyRequested;
        DebugSlappyRequested = false;
#endif
        var status = "未检测";
        object? plugin = null;
        var partners = detectDps ? SlappyPartners(me.Address, out status, out plugin) : null;
        SlappyPlayback? ownPlayback = null;
        var nearby = new List<(uint EntityId, VisiblePlayer Player)>();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IPlayerCharacter pc || pc.Address == me.Address) continue;
            var distance = Vector3.Distance(me.Position, pc.Position);
            if (distance > TagReadRangeYalms || heels.Read(pc.ObjectIndex) is not { } tag) continue;
            if (PoseReader.ExclusionOf(pc) != Exclusion.None) continue;
            var player = new PeerRecord { Name = pc.Name.TextValue, World = pc.HomeWorld.Value.Name.ExtractText() };
            nearby.Add((pc.EntityId, new VisiblePlayer(player, distance, PoseReader.Read(pc), tag, heels.ReadExtra(pc.ObjectIndex),
                heels.ReadBody(pc.ObjectIndex), heels.ReadTitle(pc.ObjectIndex), heels.ReadPersona(pc.ObjectIndex), heels.ReadSignal(pc.ObjectIndex), heels.ReadLanding(pc.ObjectIndex), heels.ReadBonds(pc.ObjectIndex))));
            if (plugin is null || partners?.Contains(pc.Address) != true || distance > balance.SceneRangeYalms) continue;
            ownPlayback ??= Playback(plugin, me);
            var candidate = new SlappyScene(nearby[^1].Player, ownPlayback.Value, Playback(plugin, pc));
            // Prefer a playing pair, otherwise use the nearest pair for half-rate XP.
            if (slappyPartner is not { } best || (candidate.Playing != best.Playing
                    ? candidate.Playing : distance < best.Partner.Distance))
                slappyPartner = candidate;
        }
        slappyFrames.Clear();
#if DEBUG
        DebugSlappyStatus = partners is { Count: > 0 }
            ? $"{status}（同步玩家 {partners.Count} 人）" : status;
        DebugSlappyPartner = slappyPartner;
        if (DebugPartnerActive)
            nearby.Add((0, new VisiblePlayer(new PeerRecord { Name = DebugName, World = DebugWorld }, DebugDistance, DebugTag.Pose, DebugTag, DebugExtra, DebugBody, DebugTitle, DebugPersona, DebugSignal, DebugLanding)));
#endif
        // A diagnostic sample can see the partner even when DPS counting is disabled.
        if (!countDps) slappyPartner = null;
        return nearby;
    }

    /// Other players watching this scene. The scene partner doesn't count, and only the number is kept.
    private int CountWatchers(IPlayerCharacter me, PeerRecord? partner)
    {
        var partnerId = ulong.MaxValue;
        var others = new List<IPlayerCharacter>();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IPlayerCharacter pc || pc.Address == me.Address || PoseReader.ExclusionOf(pc) != Exclusion.None) continue;
            if (partner is not null && partner.Matches(pc.Name.TextValue, pc.HomeWorld.Value.Name.ExtractText())) partnerId = pc.GameObjectId;
            else others.Add(pc);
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
        Engine?.Pause();
    }

    public void SetHidden(bool hidden)
    {
        if (hidden) bridges.StopToysNow();
        Engine?.SetHidden(hidden);
    }

    // ── Engine host ────────────────────────────────────────────────────────────

    public bool PublishTag(string? value) => heels.Publish(value);

    public bool PublishExtraTag(string? value) => heels.PublishExtra(value);

    public bool PublishBodyTag(string? value) => heels.PublishBody(value);

    public bool PublishTitleTag(string? value) => heels.PublishTitle(value);

    public bool PublishPersonaTag(string? value) => heels.PublishPersona(value);

    public bool PublishSignalTag(string? value) => heels.PublishSignal(value);

    public bool PublishLandingTag(string? value) => heels.PublishLanding(value);

    public bool PublishBondsTag(string? value) => heels.PublishBonds(value);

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

    public string? SendLick(PeerRecord partner, string partId) => cummy.SendLick(partner.Name, partner.World, partId);

    public string? InsideOf(PeerRecord giver, Anatomy giverAnatomy, Anatomy own)
        => Plugin.ObjectTable.LocalPlayer is { } me && Find(giver, me) is { } them ? InsideFrom(them, me, giverAnatomy, own) : null;

    public string? InsideOnto(PeerRecord partner, Anatomy own, Anatomy theirs)
        => Plugin.ObjectTable.LocalPlayer is { } me && Find(partner, me) is { } them ? InsideFrom(me, them, own, theirs) : null;

    /// The hole on <paramref name="receiver"/> that <paramref name="giver"/>'s penis tip is inside, or null.
    private string? InsideFrom(IPlayerCharacter giver, IPlayerCharacter receiver, Anatomy giverAnatomy, Anatomy receiverAnatomy)
    {
        if (BoneReader.Snapshot(giver) is not { } from || BoneReader.Snapshot(receiver) is not { } to) return null;
        ShotAim.BoneLookup giverBones = names => BoneReader.Average(from.Bones, names);
        ShotAim.BoneLookup receiverBones = names => BoneReader.Average(to.Bones, names);
        var hole = CreampieAim.Inside(giverBones, receiverBones, giverAnatomy, receiverAnatomy);
#if DEBUG
        DebugLog($"进入检测（{giver.Name.TextValue} → {receiver.Name.TextValue}）：{hole ?? "外部"}; "
                 + DescribeDistances(CreampieAim.Distances(giverBones, receiverBones)));
#endif
        return hole;
    }

    public string? CreampieSelf(PeerRecord source, string hole)
    {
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
    public void SaveProgress()
    {
        try { JsonStore.Save(progressPath, progress); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Plugin.Log.Error(ex, "Couldn't save progress.json.");
            return;
        }
        // Copied from the file just written, so a damaged file never becomes a backup.
        if (SaveBackups.TryDaily(progressPath, backupDirectory, DateTime.UtcNow) is { } error) Plugin.Log.Warning(error);
    }

    // ── Export and import ─────────────────────────────────────────────────────

    private static string PluginVersion => typeof(Plugin).Assembly.GetName().Version?.ToString() ?? "";

    /// `Name@World` of the logged-in character, or null when there's none.
    public static string? LocalCharacter
        => Plugin.ObjectTable.LocalPlayer is { } me ? $"{me.Name.TextValue}@{me.HomeWorld.Value.Name.ExtractText()}" : null;

    /// Writes the logged-in character's progress to <paramref name="path"/>. Returns an error, or null when it worked.
    public string? Export(string path, DateTime now)
    {
        if (Engine is not { } engine || contentId == 0) return "请先登录角色。";
        engine.Flush();
        var save = progress.ForCharacter(contentId, now);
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
        => Engine is not { } engine || contentId == 0 ? "请先登录角色。"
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
        progress.Characters[key] = ProgressExport.PrepareForImport(export.Save, now);
        SaveProgress();
        // Next frame's UpdateSession sees a "new" character and rebuilds the engine, tags and bridges from the save.
        contentId = 0;
        return null;
    }

#if DEBUG
    public bool DebugSlappyRequested { private get; set; }
    public string DebugSlappyStatus { get; private set; } = "等待检测";
    public SlappyScene? DebugSlappyPartner { get; private set; }

    // ── Debug partner simulator ────────────────────────────────────────────────

    public const string DebugName = "Debug Partner";
    public const string DebugWorld = "Debug";

    public bool DebugPartnerActive { get; set; }
    public float DebugDistance { get; set; } = 1;
    public PresenceTag DebugTag { get; set; } = new(new PoseKey(50, 0), 30, 40, 0, false);
    public ExtraTag? DebugExtra { get; set; }
    public BodyTag? DebugBody { get; set; } = BodyTag.Empty;
    public string? DebugTitle { get; set; }
    public PersonaTag? DebugPersona { get; set; }
    public SignalTag? DebugSignal { get; set; }
    public LandingTag? DebugLanding { get; set; }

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
        var part = CummyParts.All[Random.Shared.Next(CummyParts.All.Count)];
        DebugLog(cummy.LayerSelf(part, DebugName, DebugWorld) is { } outcome
            ? $"Cummy 添加涂层（{part}）：{outcome}."
            : "未安装 Cummy 或其 API 版本低于 3。");
    }
#endif
}
