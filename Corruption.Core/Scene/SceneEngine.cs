using System.Numerics;

namespace Corruption.Core;

/// What the engine asks of the outside world.
public interface IEngineHost
{
    /// Writes this character's tag, or removes it when null. False when it couldn't be written, so it's tried again.
    bool PublishTag(string? value);

    /// Writes the extra tag (stars and bond request), or removes it when null. False when it couldn't be written.
    bool PublishExtraTag(string? value);

    /// Writes the body tag, or removes it when null. False when it couldn't be written.
    bool PublishBodyTag(string? value);

    /// Writes the title tag, or removes it when null. False when it couldn't be written.
    bool PublishTitleTag(string? value);

    /// Writes the persona tag, or removes it when null. False when it couldn't be written.
    bool PublishPersonaTag(string? value);

    /// Writes the signal tag, or removes it when null. False when it couldn't be written.
    bool PublishSignalTag(string? value);

    bool PublishInterestTag(string? value) => true;
    bool PublishPingTag(string? value) => true;
    bool PublishStageTag(string? value);
    bool PublishKinTag(string? value);
    bool PublishBumpTag(string? value);
    bool PublishMilkTag(string? value);
    bool PublishRubTag(string? value);

    /// Writes the bonds tag, or removes it when null. False when it couldn't be written.
    bool PublishBondsTag(string? value);

    /// Writes the landing tag, or removes it when null. False when it couldn't be written.
    bool PublishLandingTag(string? value);

    /// Whether the local character's skeleton shows a penis, for a player whose anatomy is Not set.
    bool HasPenisBones() => false;

    /// Asks this player's own Cummy to layer them as if <paramref name="source"/> had. Cummy's outcome (layered, advanced,
    /// full, blocked, unknown-part, no-character), or null when Cummy can't do it.
    string? LayerSelf(PeerRecord source, string partId);

    /// Cummy parts from nearest to farthest from the giver's genitals, read from both skeletons. Null when either
    /// character's bones can't be read, such as when the giver isn't drawn.
    IReadOnlyList<string>? AimParts(PeerRecord giver, Anatomy anatomy);

    /// The local character's own parts from nearest to farthest from their own genitals. Null when the bones can't be read.
    IReadOnlyList<string>? AimSelf(Anatomy anatomy);

    /// A partner's parts from nearest to farthest from the local character's genitals: where their climax most likely
    /// landed on the partner. Null when either character's bones can't be read.
    IReadOnlyList<string>? AimOnto(PeerRecord partner, Anatomy own);

    /// The hole ("pussy", "ass") the giver's penis tip is inside on the local character, by bones. Null when it's outside,
    /// the giver has no penis, or either skeleton can't be read.
    string? InsideOf(PeerRecord giver, Anatomy giverAnatomy, Anatomy own);

    string? InsideByBones(PeerRecord giver, Anatomy giverAnatomy, Anatomy own) => null;

    /// The hole the local character's penis tip is inside on a partner, by bones. Null as for <see cref="InsideOf"/>.
    string? InsideOnto(PeerRecord partner, Anatomy own, Anatomy theirs);

    /// Asks this player's own Cummy to creampie them in a hole as if <paramref name="source"/> had. Cummy's outcome
    /// (creampied, refreshed, blocked, blacklisted, unknown-hole, no-character), or null below Cummy version 6.
    string? CreampieSelf(PeerRecord source, string hole);

    /// Asks Cummy to lick a partner's part. Cummy's outcome, or null below Cummy version 5.
    string? SendLick(PeerRecord partner, string partId);

    /// The parts a Cummy partner is last known to block, or null when they aren't a Cummy partner.
    IReadOnlyCollection<string>? PartnerBlocks(PeerRecord partner);

    void Notify(string text);

    /// The Dalamud log only, never chat: for things the player mustn't see, such as a secret conception roll.
    void Log(string text) { }

    /// A goal or achievement was completed, with the XP it actually paid.
    void Celebrate(GoalReward reward);

    /// A scene has ended, with what it added up to.
    void SceneEnded(SceneSummary summary);

    /// Whether this player is left out of Corruption, for calls that name someone outside a sample: another plugin's, or
    /// Cummy's. False for someone who isn't around to look at.
    bool IsExcluded(PeerRecord player) => false;

    /// Asks for a save now, rather than waiting for the periodic flush.
    void SaveProgress();
    void SlappyPush();
    void SlappyMilk();
    void BellyRubbed();
    void SlappyGrope(PeerRecord? target);
}

/// A nearby player whose Corruption tag this client can read: distance, and the looping pose this client can see on
/// them (null when they aren't in a loop).
/// Extra is null when they publish no extra tag, such as a client without prestige and bonds. Body is null for a client
/// without the body tag, which still sends Cummy layer tells.
/// TitleId is the id from their title tag, null for none or a client without titles. Persona is null for a client
/// without personalities. Signal is what they're telling one scene partner, null for nothing. Landing is where their
/// last climax lands on someone, null for nothing.
public readonly record struct VisiblePlayer(PeerRecord Player, double Distance, PoseKey? Pose, PresenceTag Tag, ExtraTag? Extra = null,
    BodyTag? Body = null, string? TitleId = null, PersonaTag? Persona = null, SignalTag? Signal = null,
    LandingTag? Landing = null, BondsTag? Bonds = null, bool AnimLocked = false, bool OnStage = false, Vector3? Position = null, KinTag? Kin = null,
    BumpTag? Bump = null, RubTag? Rub = null, MilkTag? Milk = null, InterestTag? Interest = null, PingTag? Ping = null);

/// One second's worth of game state.
/// <param name="LayersWorn">Cummy layer stages worn, 0 when Cummy can't say.</param>
/// <param name="SelfKey">This character's `Name@World`, for reading bond requests.</param>
/// <param name="Stages">From Cummy version 5: each layered part's stage. Null below it.</param>
/// <param name="Blocked">From Cummy version 5: the parts the wearer blocks. Null below it.</param>
/// <param name="PartSizes">From Cummy version 5: each part's stage count. Null below it.</param>
/// <param name="Creampies">From Cummy version 6: seconds left per dripping hole ("pussy", "ass"). Null below it.</param>
/// <param name="Contact">What this character and their scene partner are doing with each other.</param>
/// <param name="Slappy">Live DPS link (null partner for self) and local speed setting.</param>
/// <param name="Exclusion">Whether the local character is left out. Excluded players never get into Visible.</param>
public readonly record struct SceneSample(ActEntry? OwnAct, PoseKey? OwnPose, Vector3 OwnPosition, IReadOnlyList<VisiblePlayer> Visible, int Watchers = 0,
    int LayersWorn = 0, string? SelfKey = null, ActEntry? Excluded = null, IReadOnlyDictionary<string, int>? Stages = null,
    IReadOnlyCollection<string>? Blocked = null, IReadOnlyDictionary<string, int>? PartSizes = null,
    IReadOnlyDictionary<string, int>? Creampies = null, Exclusion Exclusion = Exclusion.None,
    ContactState Contact = default, SlappyScene? Slappy = null, SignalLoss Loss = SignalLoss.None, int? SlappyHeart = null,
    SlappyLevels? Levels = null, PeerRecord? Performer = null, IReadOnlyList<SlappyShot>? Shots = null, SkinCoverage? Coverage = null,
    IReadOnlyDictionary<string, int>? Landings = null, IReadOnlyList<SlappyDepth>? Depths = null,
    IReadOnlyList<SlappyCame>? Cames = null);

public enum SceneState { Idle, Waiting, Earning, Paused }

public sealed record SceneStatus(
    SceneState State,
    SceneFailure Failure,
    PeerRecord? Partner,
    ActEntry? Act,
    DateTime? SceneStartedUtc,
    double Fatigue,
    double LastTickXp,
    int Watchers,
    TickFactors Factors,
    ActEntry? Excluded = null,
    bool Solo = false,
    bool SkippedPartnerPose = false)
{
    public static readonly SceneStatus Empty = new(SceneState.Idle, SceneFailure.NoKnownAct, null, null, null, 1, 0, 0, TickFactors.None);
}

/// One character's scene loop: ties the scene check to XP, arousal, climaxes and the tag. Everything here is decided from
/// this client's own view; all it shares is its tag.
public sealed partial class SceneEngine(CharacterSave save, Balance balance, IEngineHost host, Random? random = null)
{
    private readonly Random random = random ?? Random.Shared;

    private readonly GoalBook goals = new(save);
    private readonly TagPublisher publisher = new();
    private readonly ExtraTagPublisher extraPublisher = new();
    private readonly BodyTagPublisher bodyPublisher = new();
    private readonly TitleTagPublisher titlePublisher = new();
    private readonly PersonaTagPublisher personaPublisher = new();
    private readonly Dictionary<string, PersonaTag> personas = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, BodyTag> bodies = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, PresenceTag> tags = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ExtraTag> extras = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> titles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> climaxCounts = new(StringComparer.OrdinalIgnoreCase);
    private readonly SceneTicker ticker = new();
    private double tickXpSoFar;
    public double LastRewardXp { get; private set; }
    public double? VerificationSecondsLeft(DateTime now) => verified && !ticker.Qualified
        && ticker.NextReward(balance.TickSeconds) is { } first ? Math.Max(0, (first - now).TotalSeconds) : null;
    private readonly ContactTally contactTally = new();
    private readonly ContactTally goalContact = new();

    /// The openings used for a tick or more in the running scene, by either partner, for Full Service.
    private readonly HashSet<string> sceneOpenings = [];

    /// What the last tick's rhythm did to arousal; 1 when it did nothing.
    public double LastRhythmFactor { get; private set; } = 1;
    private readonly Dictionary<string, DateTime> partnerClimaxes = new(StringComparer.OrdinalIgnoreCase);
    private DateTime? lastOwnClimax;
    private DateTime? lastBondedClimax;
    private DateTime? lastTogetherPaid;
    private int ownClimaxCount;
    private bool tagPublished;
    private bool extraPublished;
    private bool bodyPublished;
    private bool titlePublished;
    private bool personaPublished;
    private bool signalPublished;
    private SignalTag? lastSignal;
    private int layersWorn;

    /// Lick clean, after the local character's climax with a partner. Null when none is offered.
    private LickOffer? lickOffer;

    /// When each player last had a verified tick with this character, for being licked clean by a recent partner.
    private readonly Dictionary<string, DateTime> lastTickWith = new(StringComparer.OrdinalIgnoreCase);
    private DateTime lastCleanedArousal = DateTime.MinValue;

    /// The arousal paid at <see cref="lastCleanedArousal"/>, so being licked out can top a plain lick up rather than add to it.
    private double lastCleanedPaid;

    /// What Cummy version 5 says about the wearer: stages, blocks and part sizes. Null below it.
    private IReadOnlyDictionary<string, int>? stages;
    private IReadOnlyCollection<string>? blocked;
    private IReadOnlyDictionary<string, int>? partSizes;

    /// What Cummy version 6 says is dripping: seconds left per hole. Null below it.
    private IReadOnlyDictionary<string, int>? creampies;

    /// The holes dripping now, by Cummy version 6. Empty below it.
    public IReadOnlyCollection<string> DrippingHoles => SlappyOnly ? slappyFill.Holes : creampies?.Where(c => c.Value > 0).Select(c => c.Key).ToList() ?? [];

    private readonly Dictionary<string, DateTime> lastClimaxCredit = new(StringComparer.OrdinalIgnoreCase);

    private string? lastTickPartner;
    private DateTime lastTickUtc = DateTime.MinValue;
    private DateTime lastPassUtc = DateTime.MinValue;
    private DateTime? sceneStarted;

    /// Verified seconds in the current scene: one per verified sample, which comes once a second.
    private double sceneVerifiedSeconds;

    /// The running scene's totals, while one is running.
    private SceneSummary? tally;
    private long tallySinsAtStart;
    private string? fatigueAct;
    private DateTime fatigueStart;
    private double lastTickXp;
    private TickFactors lastFactors = TickFactors.None;
    private int watchers;
    private DateTime lastSave = DateTime.MinValue;
    private bool dirty;
    private DateTime nextFadeCheck = DateTime.MinValue;

    private bool verified;

    /// The verified scene this second is solo: no partner, a solo-marked act.
    private bool solo;
    public PeerRecord? AnimationPartner { get; private set; }
    public bool CountingSlappyDps { get; private set; }
    private readonly ActEntry slappySoloAct = new() { ModName = "Slappy DPS（单人）", Group = "slappy-dps-solo", Solo = true };
    private readonly ActEntry slappyAct = new() { ModName = "Slappy DPS", Group = "slappy-dps" };
    private ActEntry? verifiedAct;
    private PeerRecord? nearestInRange;

    public SceneStatus Status { get; private set; } = SceneStatus.Empty;

    /// "Get layered when a partner climaxes", from Settings.
    public bool LayerOnPartnerClimax { get; set; } = true;

    /// Whether the local character is left out, as of the last sample.
    public Exclusion Exclusion { get; private set; }

    /// The local character is a Lalafell, so nothing of Corruption applies to them.
    public bool IsExcluded => Exclusion == Exclusion.Lalafell;

    public CharacterSave Save => save;

    public Balance Balance => balance;

    public bool IsPaused => save.Paused;

    public BondBook Bonds { get; } = new(save);

    /// A verified scene is running this second.
    public bool IsVerified => verified;

    public DateTime? LastOwnClimaxUtc => lastOwnClimax;

    /// The layer count from the last sample.
    public int LayersWorn => layersWorn;

    /// What a nearby player's tag says about them, for their nameplate. Null when no tag can be read.
    public PlateValues? PlateOf(PeerRecord player)
        => tags.TryGetValue(player.Key, out var tag)
            ? new PlateValues(tag.Level, tag.Arousal, StarsOf(player), TitleOf(player), PersonaOf(player)?.Personality, onStage.Contains(player.Key),
                KinOf(player)?.Born ?? 0, KinOf(player)?.Fathered ?? 0, Role: InterestCatalog.RoleName(InterestOf(player)?.Role ?? Role.NotSet),
                Body: BodyLabelOf(player), StatusTags: InterestOf(player)?.StatusText ?? "")
            : null;

    /// A nearby player's stars, from their extra tag; 0 when they have none.
    public int StarsOf(PeerRecord player) => extras.TryGetValue(player.Key, out var extra) ? extra.Stars : 0;

    public PlateValues OwnPlate => new(save.Level, save.Arousal, save.Prestige, TitleBook.Equipped(save)?.Id, PersonaBook.Personality(save).Id, OnStage,
        save.Pregnancy.Enabled ? save.Pregnancy.ChildrenBorn : 0, save.Pregnancy.Enabled ? save.Pregnancy.Fathered : 0,
        Role: InterestCatalog.RoleName(save.Role), Body: OwnBodyLabel, StatusTags: InterestBook.TagOf(save).StatusText);

    public PlateScene OwnPlateScene => new(Status.Act is not null && !save.Paused, lastOwnClimax);

    public PlateScene PlateSceneOf(PeerRecord player)
        => new(tags.TryGetValue(player.Key, out var tag) && tag.Pose is not null,
            partnerClimaxes.TryGetValue(player.Key, out var at) ? at : null);

    /// The tag has to be written again, such as when SimpleHeels has just appeared.
    public void RepublishTag()
    {
        refreshKin = refreshBump = refreshRub = refreshMilk = true;
        publisher.Forget();
        extraPublisher.Forget();
        bodyPublisher.Forget();
        titlePublisher.Forget();
        personaPublisher.Forget();
        lastSignal = null;
        lastLanding = null;
        lastInterest = null;
        lastBonds = null;
    }

    /// A nearby player's body tag, or null when their client has none.
    public BodyTag? BodyOf(PeerRecord player) => bodies.TryGetValue(player.Key, out var body) ? body : null;

    /// The title id a nearby player's title tag shows, or null. It may be one this version doesn't know.
    public string? TitleOf(PeerRecord player) => titles.TryGetValue(player.Key, out var title) ? title : null;

    /// What this character's body tag says now.
    public BodyTag OwnBodyAt(DateTime now)
    {
        var p = save.Pregnancy;
        // A plugin forcing creampies on this side tells partners' clients, which decide where a climax lands.
        var anatomy = Anatomies.Flags(save.OwnAnatomy) | (ForcesCreampies ? BodyFlags.AlwaysInside : 0);
        if (!p.Enabled) return BodyTag.Empty with { Flags = anatomy };
        var flags = anatomy | (p.CanCarry ? BodyFlags.CanCarry : 0) | (p.CanBreed ? BodyFlags.CanBreed : 0)
                    | (p.CanBreed && ItemBook.Virile(save, now) ? BodyFlags.Virile : 0);
        // A secret pregnancy reads as none, so neither the father nor anyone else can tell.
        var father = PregnancyBook.IsConfirmed(p) && p.FatherKey is { } key ? BondHashes.Of(key) : null;
        return new BodyTag(flags, PregnancyBook.ShownStage(p, now), father);
    }

    private DateTime? idleSince;
    private double arousalAfterDecay = double.MaxValue;

    /// Run about once per second.
    public void Sample(DateTime now, in SceneSample sample, Func<PeerRecord?, int>? countWatchers = null)
    {
        CountingSlappyDps = false;
        AnimationPartner = null;
#if DEBUG
        if (sample.Exclusion != Exclusion.None && Exclusion != sample.Exclusion)
            DebugEvent(now, $"中断 · 角色不可用 {sample.Exclusion}");
#endif
        Exclusion = sample.Exclusion;
        if (Exclusion != Exclusion.None)
        {
            ObserveHeart(now, null, null);
            ResetFill("角色不可用");
            ResetSurface();
            pendingShot = null;
            SampleExcluded(now, sample);
            return;
        }
        // On load the saved decay anchor is the last available activity estimate.
        idleSince ??= save.ArousalAnchorUtc == default ? now : save.ArousalAnchorUtc;
        if (Status.State != SceneState.Idle || save.Arousal > arousalAfterDecay + 1e-9)
            idleSince = now;
        // Don't lose eligibility during a shared countdown or decay a full bar while waiting.
        if (finish.Continuous && (finish.Phase == FinishPhase.Counting ||
            finish.Phase == FinishPhase.Waiting && save.Arousal >= 100))
            save.ArousalAnchorUtc = now;
        else
            Arousal.ApplyDecay(save, now, balance, ModifierBook.For(save).ArousalDecay, idleSince);
        arousalAfterDecay = save.Arousal;
        ApplyFading(now);
        PregnancyBook.Migrate(save.Pregnancy);
        if (save.Setup is not null)
        {
            UpdateCare(now, sample.Visible);
            UpdatePregnancy(now);
            if (PregnancyBook.IsConfirmed(save.Pregnancy)) Nurture.Rollover(save.Pregnancy, now);
            if (CravingBook.Roll(save.Pregnancy, now, save.Goals.Seed, Bonds.HasFormedBond, save.HadCummyV6 || save.HadSlappy) is { } craving)
                host.Notify(save.Pregnancy.Unsatisfied
                    ? $"今日渴求：{CravingBook.Describe(craving).ToLowerInvariant()}。昨天的渴求尚未满足。"
                    : $"今日渴求：{CravingBook.Describe(craving).ToLowerInvariant()}。");
        }
        if (save.Setup is not null)
        {
            goals.Roll(now);
            CheckIn(now);
            PartnerBook.Seed(save);
        }
        selfKey = sample.SelfKey;
        layersWorn = Math.Max(0, sample.LayersWorn);
        stages = sample.Stages;
        blocked = sample.Blocked;
        partSizes = sample.PartSizes;
        creampies = sample.Creampies;
#if DEBUG
        if (DebugLayers is { } simulatedLayers)
        {
            layersWorn = simulatedLayers;
            stages = new Dictionary<string, int> { ["st"] = simulatedLayers };
            blocked = [];
        }
        if (DebugDripping is { } mask)
        {
            creampies = new Dictionary<string, int> { ["pussy"] = mask & 1, ["ass"] = (mask >> 1) & 1 };
            stages ??= new Dictionary<string, int> { ["st"] = layersWorn };
        }
#endif
        NoteCummyStages();
        NoteCreampies();
        ItemBook.Expire(save, now);

        ObserveHeart(now, sample.SlappyHeart ?? sample.Slappy?.Heart, sample.Levels, sample.Coverage, sample.Landings != null);
        var climaxed = ReadTags(now, sample.Visible);
        ReadInterest(now, sample.Visible);
        if (!SlappyOnly) LandWaiting(now);
        NoticeFatherhood(sample.SelfKey, sample.Visible);
        var bondNews = Bonds.Observe(sample.SelfKey, sample.Visible.Select(v => (v.Player, v.Extra, v.Bonds)));
        foreach (var news in bondNews) host.Notify(news);
        if (bondNews.Count > 0) host.SaveProgress();

        // The partner is the nearest player actually in an act, if one's in range; otherwise whoever is nearest, so the
        // status can say what's missing.
        var inRange = sample.Visible.Where(v => v.Distance <= balance.SceneRangeYalms && v.Tag.Pose is not null).ToList();
        VisiblePlayer? nearest = inRange.Count > 0 ? inRange.MinBy(v => v.Distance)
            : sample.Visible.Count > 0 ? sample.Visible.MinBy(v => v.Distance) : null;
        var act = sample.OwnAct;
        var input = new SceneInput(
            save.Paused,
            act is not null,
            nearest is not null,
            nearest?.Distance ?? 0,
            nearest?.Tag.Pose,
            nearest?.Pose,
            save.Setup is null,
            save.Hidden,
            act is null && sample.Excluded is not null,
            act?.Solo == true,
            SoloBook.SecondsLeft(save, now, ModifierBook.For(save)) > 0,
            PartnerAnimLocked: nearest is { AnimLocked: true, Tag.Paused: false });
        var (failure, isSolo) = SceneCheck.Check(input, balance.SceneRangeYalms);

        // An automatic link must not keep its own source animation alive.
        if (failure == SceneFailure.None && !isSolo && nearest is { Tag.Paused: false } animated)
            AnimationPartner = animated.Player;

        // A full-rate DPS pair takes priority. Half-rate DPS only replaces a failed or solo check.
        var halfDps = false;
        if (sample.Slappy is { Partner: { } peer } dps && (dps.PositiveSpeed || failure != SceneFailure.None || isSolo)
            && !peer.Tag.Paused && peer.Distance <= balance.SceneRangeYalms && (dps.Untagged || sample.Visible.Contains(peer)))
        {
            nearest = peer;
            act ??= slappyAct;
            halfDps = !dps.PositiveSpeed;
            (failure, isSolo) = SceneCheck.Check(input with
            {
                HasKnownAct = true, PartnerLoaded = true, Distance = peer.Distance, SlappyDps = true,
            }, balance.SceneRangeYalms);
            CountingSlappyDps = failure == SceneFailure.None;
        }
        else if (failure != SceneFailure.None && sample.Slappy is { Partner: null, PositiveSpeed: true })
        {
            // Use the ordinary solo budget and multiplier. Nearby actors cannot turn a self link into a duo.
            act = slappySoloAct;
            (failure, isSolo) = SceneCheck.Check(input with
            {
                HasKnownAct = true, SoloAct = true, PartnerLoaded = false,
            }, balance.SceneRangeYalms);
            CountingSlappyDps = failure == SceneFailure.None;
        }
        var holding = HoldWindow(now, sample, nearest, failure, isSolo);
        if (holding)
        {
            failure = SceneFailure.Reconnecting;
            nearest = null;
        }
        nearestInRange = nearest is { } n && n.Distance <= balance.SceneRangeYalms ? n.Player : null;

#if DEBUG
        DebugTransition(now, failure, act, isSolo ? null : nearest?.Player);
#endif
        verified = failure == SceneFailure.None;
        solo = verified && isSolo;
        verifiedAct = verified ? act : null;
        UpdateGroup(sample, nearest);
        foreach (var participant in climaxed)
            if (groupKeys.Contains(participant.Key) && !string.Equals(lastTickPartner, participant.Key, StringComparison.OrdinalIgnoreCase))
                CreditParticipantClimax(now, participant);
        watchers = countWatchers?.Invoke(solo ? null : nearest?.Player) ?? sample.Watchers;
#if DEBUG
        if (DebugWatchers is { } simulatedWatchers) watchers = simulatedWatchers;
#endif

        if (verified)
        {
            // A long break also starts fatigue afresh, so yesterday's scene doesn't count against today's.
            if (act!.Key != fatigueAct || (now - lastPassUtc).TotalMinutes >= balance.FatigueForgetMinutes)
            {
                fatigueAct = act.Key;
                fatigueStart = now;
            }
            lastPassUtc = now;
            // A solo scene has no partner. One arriving later joins the same scene.
            var partnerKey = solo ? null : nearest!.Value.Player.Key;
            if (sceneStarted is null)
            {
                sceneStarted = now;
                sceneVerifiedSeconds = 0;
                sceneOpenings.Clear();
                LastRhythmFactor = 1;
                tally = new SceneSummary { StartedUtc = now };
                tallySinsAtStart = save.Wallet.EarnedTotal;
                if (partnerKey is not null) goals.RecordPartnerScene(partnerKey);
                SceneStarted?.Invoke(solo ? null : nearest!.Value.Player, solo);
            }
            if (solo) SoloBook.Spend(save, now);
            sceneVerifiedSeconds++;
            if (save.PentUpSecondsLeft > 0) save.PentUpSecondsLeft = Math.Max(0, save.PentUpSecondsLeft - 1);
            save.LongestVerifiedSceneSeconds = Math.Max(save.LongestVerifiedSceneSeconds, sceneVerifiedSeconds);
            if (IsGroupScene && GroupSize > save.PeakGroup)
            {
                save.PeakGroup = GroupSize;
                dirty = true;
            }
            save.PeakWatchers = Math.Max(save.PeakWatchers, watchers);
            if (tally is not null)
            {
                tally.VerifiedSeconds = sceneVerifiedSeconds;
                if (IsGroupScene)
                {
                    tally.GroupSeconds++;
                    tally.PeakGroup = Math.Max(tally.PeakGroup, GroupSize);
                }
                tally.PeakWatchers = Math.Max(tally.PeakWatchers, watchers);
                if (partnerKey is not null)
                {
                    if (!tally.Partners.Contains(partnerKey, StringComparer.OrdinalIgnoreCase))
                    {
                        tally.Partners.Add(partnerKey);
                        PartnerBook.Started(save, partnerKey, now);
                    }
                    PartnerBook.Together(save, partnerKey, now, 1);
                }
            }
        }
        else if (sceneStarted is not null && (now - lastPassUtc).TotalSeconds >= balance.SceneEndSeconds)
        {
            save.LongestSceneSeconds = Math.Max(save.LongestSceneSeconds, (lastPassUtc - sceneStarted.Value).TotalSeconds);
            sceneStarted = null;
            EndTally(now);
            host.SaveProgress();
            dirty = false;
            lastSave = now;
        }

        var partner = solo ? null : nearest?.Player;
        var fatigue = verified && !ItemBook.NoFatigue(save, now)
            ? Progression.Fatigue(now - fatigueStart, balance, ModifierBook.For(save).FatigueGraceMinutes)
            : 1.0;
        if (!holding)
        {
            var fullTick = ticker.Sample(now, verified, solo ? SoloRules.TickerKey : partner?.Key, act?.Key, balance.TickSeconds);
            if (!verified || ticker.Started)
            {
                contactTally.Reset();
                goalContact.Reset();
                tickXpSoFar = LastRewardXp = 0;
                LastRhythmFactor = 1;
            }
            if (verified && !solo)
            {
                contactTally.Add(sample.Contact);
                goalContact.Add(SlappyDepth.ForGoals(sample.Contact, SlappyOnly ? sample.Depths : null, partner?.Key));
            }
            if (ticker.RewardSeconds > 0 || fullTick)
                AwardProgress(now, act!, partner, fatigue, halfDps, fullTick);
        }

        UpdateEdge(now);
        SettleSharedMoment(now);
        UpdateAudience(now, sample, holding);

        ObservePartnerEvents(now, sample, partner, climaxed);
        // A live report takes precedence over a Corr choice expiring on the same sample.
        if (SlappyOnly) LandWaiting(now);

        if (dirty && (now - lastSave).TotalSeconds >= balance.SaveIntervalSeconds)
        {
            host.SaveProgress();
            dirty = false;
            lastSave = now;
        }

        Status = new SceneStatus(StateOf(failure), failure, partner, act, sceneStarted, fatigue, lastTickXp, watchers, lastFactors,
            act is null ? sample.Excluded : null, solo,
            SkippedPartnerPose: verified && !solo && !CountingSlappyDps && input.PartnerAnimLocked && input.Observed is null);
        // The pose the game shows is what partners' clients read for this character. An act played through another
        // emote (BypassEmote) is that other emote's pose, not the act's own, so the tag carries the one they'll see.
        ReadCare(now, sample.Visible);
        UpdateFinish(now, partner, nearest);
        if (picker.Update(now) is { Alone: true }) LayerSelfAlone(null);
        PublishTag(now, sample.OwnAct is null ? null : sample.OwnPose ?? sample.OwnAct.Pose);
        PublishStage();
        PublishInterest(now);
        PublishKin();
        PublishCare(now);
        PayRewards();
        SyncTitles();
        NoteApiTransitions(now);
    }

    /// A second in which the local character can't take part. The save isn't touched, so when they're back, everything that
    /// runs on the clock catches up as after a logout.
    private void SampleExcluded(DateTime now, in SceneSample sample)
    {
        verified = false;
        solo = false;
        verifiedAct = null;
        nearestInRange = null;
        watchers = 0;
        ResetTick();
        selfKey = sample.SelfKey;
        Audience = null;
        audienceTick = 0;
        if (Exclusion != Exclusion.Lalafell)
        {
            // A body between draws. Its tags stay up, since taking them down and back would only make partners blink.
            Status = Status with { State = SceneState.Idle, Failure = SceneFailure.NoKnownAct, Act = null, Partner = null };
            return;
        }
        lickOffer = null;
        Cleaning = null;
        picker.Reset();
        landingWait.Clear();
        pendingShot = null;
        finish.Reset();
        heldClimax = false;
        shared.Reset();
        ReadTags(now, []);
        ReadInterest(now, []);
        ReadCare(now, []);
        ClearEdge();
        if (sceneStarted is not null)
        {
            sceneStarted = null;
            EndTally(now);
            host.SaveProgress();
            dirty = false;
            lastSave = now;
        }
        Status = SceneStatus.Empty with { Failure = SceneFailure.Lalafell };
        PublishTag(now, null);
        OnStage = false;
        PublishStage();
        PublishInterest(now);
        PublishKin();
        PublishCare(now);
    }

    /// The scene has ended: its summary becomes the last scene and goes to the host.
    private void EndTally(DateTime now)
    {
        if (tally is not { } summary) return;
#if DEBUG
        DebugEvent(now, $"场景结束 · 有效 {summary.VerifiedSeconds} 秒 · {summary.Xp:0.###} XP");
#endif
        EdgeLocked = false;
        tally = null;
        summary.EndedUtc = lastPassUtc;
        summary.Sins = save.Wallet.EarnedTotal - tallySinsAtStart;
        save.LastScene = summary;
        host.SceneEnded(summary);
        SceneFinished?.Invoke(summary.VerifiedSeconds, summary.Xp);
    }

    private void CheckIn(DateTime now)
    {
        var paid = Sins.CheckIn(save.Wallet, now);
        if (paid <= 0) return;
        if (ModifierBook.For(save).CheckInBonus is > 0 and var extra)
        {
            Sins.Earn(save.Wallet, extra);
            paid += extra;
        }
        var streak = save.Wallet.CheckInStreak;
        host.Notify(streak > 1
            ? $"每日签到：+{paid} 罪币（已连续 {streak} 天）。"
            : $"每日签到：+{paid} 罪币。");
        dirty = true;
    }

    private void PayRewards()
    {
        if (save.Setup is null) return;
        foreach (var reward in goals.TakeRewards())
        {
            var sins = Sins.ForReward(reward.Kind);
            Sins.Earn(save.Wallet, sins);
            host.Notify($"{reward.Message} +{sins} 罪币。");
            GiveXp(reward.Xp);
            host.Celebrate(reward with { Xp = reward.Xp * save.Setup.XpMultiplier });
            host.SaveProgress();
        }
    }

    /// No setup, being hidden or being a Lalafell means no tag, so nobody counts this character as having Corruption.
    private void PublishTag(DateTime now, PoseKey? ownAct)
    {
        if (save.Setup is null || save.Hidden || IsExcluded)
        {
            if (tagPublished && host.PublishTag(null)) tagPublished = false;
            if (extraPublished && host.PublishExtraTag(null)) extraPublished = false;
            if (bondsPublished && host.PublishBondsTag(null)) bondsPublished = false;
            lastBonds = null;
            if (bodyPublished && host.PublishBodyTag(null)) bodyPublished = false;
            if (titlePublished && host.PublishTitleTag(null)) titlePublished = false;
            if (personaPublished && host.PublishPersonaTag(null)) personaPublished = false;
            PublishSignal(null);
            PublishLanding(null);
            publisher.Forget();
            extraPublisher.Forget();
            bodyPublisher.Forget();
            titlePublisher.Forget();
            personaPublisher.Forget();
            return;
        }
        if (publisher.Update(now, ownAct, save.Level, save.Arousal, ownClimaxCount, save.Paused) is { } tag)
        {
            if (host.PublishTag(tag.Format())) tagPublished = true;
            else publisher.Forget();
        }
        if (extraPublisher.Update(save.Prestige, Bonds.OwnTagHash) is { } extra)
        {
            if (host.PublishExtraTag(extra.Format())) extraPublished = true;
            else extraPublisher.Forget();
        }
        var bonds = Bonds.OwnBondsTag;
        if (lastBonds != bonds && host.PublishBondsTag(bonds.Format()))
        {
            lastBonds = bonds;
            bondsPublished = true;
        }
        if (bodyPublisher.Update(OwnBodyAt(now)) is { } body)
        {
            if (host.PublishBodyTag(body.Format())) bodyPublished = true;
            else bodyPublisher.Forget();
        }
        if (titlePublisher.Update(new TitleTag(TitleBook.Equipped(save)?.Id)) is { } title)
        {
            if (host.PublishTitleTag(title.Format())) titlePublished = true;
            else titlePublisher.Forget();
        }
        if (personaPublisher.Update(PersonaTag.Of(save)) is { } persona)
        {
            if (host.PublishPersonaTag(persona.Format())) personaPublished = true;
            else personaPublisher.Forget();
        }
        PublishSignal(finish.Tag(now));
        PublishLanding(picker.Tag(now));
    }

    private void PublishLanding(LandingTag? tag)
    {
        if (tag == lastLanding && landingPublished == tag is not null) return;
        if (tag is null && !landingPublished) return;
        if (!host.PublishLandingTag(tag?.Format())) return;
        lastLanding = tag;
        landingPublished = tag is not null;
    }

    /// Written only when it changes, and gone when there's nothing to say.
    private void PublishSignal(SignalTag? tag)
    {
        if (tag == lastSignal && signalPublished == tag is not null) return;
        if (tag is null && !signalPublished) return;
        if (!host.PublishSignalTag(tag?.Format())) return;
        lastSignal = tag;
        signalPublished = tag is not null;
    }

    /// Takes in what nearby players' tags say. A climax shows as their count going up. The first time a player is seen
    /// doesn't count, since the count could be from earlier.
    private List<PeerRecord> ReadTags(DateTime now, IReadOnlyList<VisiblePlayer> visible)
    {
        onStage.Clear();
        kins.Clear();
        tags.Clear();
        extras.Clear();
        bodies.Clear();
        titles.Clear();
        personas.Clear();
        landings.Clear();
        foreach (var player in visible)
        {
            if (player.Kin is { } kin) kins[player.Player.Key] = kin;
            if (player.OnStage) onStage.Add(player.Player.Key);
            if (player.Landing is { } landing) landings[player.Player.Key] = landing;
            if (player.Persona is { } persona) personas[player.Player.Key] = persona;
            tags[player.Player.Key] = player.Tag;
            if (player.Extra is { } extra) extras[player.Player.Key] = extra;
            if (player.Body is { } body) bodies[player.Player.Key] = body;
            if (player.TitleId is { } title) titles[player.Player.Key] = title;
        }

        // Every climax seen this second goes into the group window first, so the order players are read in doesn't
        // decide whether a credited climax becomes Full Body.
        var climaxed = new List<PeerRecord>();
        foreach (var player in visible)
        {
            var count = player.Tag.ClimaxCount;
            if (climaxCounts.TryGetValue(player.Player.Key, out var last) && (SlappyOnly ? count > last : count != last) && count > 0)
            {
                climaxed.Add(player.Player);
                if (player.Distance <= balance.SharedMomentYalms) shared.NoteRise(player.Player.Key, now);
                if (player.Distance <= balance.SceneRangeYalms && player.Tag.Pose is not null) groupClimaxes.Add(now);
            }
            climaxCounts[player.Player.Key] = count;
        }
        foreach (var player in climaxed)
        {
            partnerClimaxes[player.Key] = now;
            if (!SlappyOnly) CreditPartnerClimax(now, player);
        }
        return climaxed;
    }

    /// Times of climaxes from nearby players in acts, credited or not, for Full Body.
    private readonly List<DateTime> groupClimaxes = [];

    /// Three climaxes nearby within the last 60 seconds, with Cummy version 5.
    private bool FullBodyDue(DateTime now)
    {
        groupClimaxes.RemoveAll(t => now - t > FullBodyWindow);
        return stages is not null && groupClimaxes.Count >= FullBodyClimaxes;
    }

    public static readonly TimeSpan FullBodyWindow = TimeSpan.FromSeconds(60);
    public const int FullBodyClimaxes = 3;

    private static SceneState StateOf(SceneFailure failure) => failure switch
    {
        SceneFailure.None => SceneState.Earning,
        SceneFailure.Paused => SceneState.Paused,
        SceneFailure.NoKnownAct => SceneState.Idle,
        _ => SceneState.Waiting,
    };

    private void ApplyFading(DateTime now)
    {
        if (now < nextFadeCheck) return;
        nextFadeCheck = now.AddMinutes(1);
        if (Progression.ApplyFading(save, now, balance))
        {
            host.Notify($"堕落进度正在衰减，当前等级 {save.Level}。");
            host.SaveProgress();
        }
    }

    /// The first-time setup is done, so scenes can earn. Time before now doesn't count as being away.
    public void CompleteSetup(ProfileSetup setup, DateTime now)
    {
        save.Setup = setup;
        save.LastVerifiedUtc = now;
        save.FadedThroughUtc = now;
        host.SaveProgress();
    }

    // Only recurring XP and arousal are prorated. The original ticker still owns every other reward.
    private void AwardProgress(DateTime now, ActEntry act, PeerRecord? partner, double fatigue, bool halfDps, bool fullTick)
    {
        var title = ModifierBook.For(save);
        if (fullTick)
        {
            lastTickPartner = partner?.Key;
            if (partner is not null) lastTickWith[partner.Key] = now;
            lastTickUtc = now;
            if (title.PentUp && save.LastVerifiedUtc != default && now - save.LastVerifiedUtc >= PersonaCatalog.PentUpAfter)
                save.PentUpSecondsLeft = PersonaCatalog.PentUpSeconds;
            save.LastVerifiedUtc = now;
            Progression.UpdateStreak(save, now, () => ItemBook.TrySpendUse(save, ItemIds.StreakCharm), title.StreakEndsOnMiss);
        }
        var bondLevel = partner is null ? 0 : Bonds.LevelWith(partner.Key);
        var seenWatchers = SeenWatchers(now, title, partner is null);
        lastFactors = Progression.Factors(save.Level, partner is null ? null : PlateOf(partner)?.Level, seenWatchers, save.StreakDays, fatigue, balance,
            bondLevel, layersWorn, save.Prestige, title, FullMoonAt(now)) with
            {
                Items = ItemBook.TickXpFactor(save, now),
                Pregnancy = PregnancyBook.TickXpFactor(save.Pregnancy),
                Trimester = TrimesterFactor(now, partner),
                Persona = PersonaTickFactor(partner, title),
                // Cummy version 5 knows each part, so the marked factor can weigh the face and a full coat.
                Marked = SlappyOnly ? FluidBonus.Factor : stages is not null
                    ? Progression.WeightedMarkedFactor(stages, blocked ?? [], balance, title, DrippingHoles.Count)
                    : Progression.MarkedFactor(layersWorn, balance, title.MarkedCap, title.MarkedPerLayer),
                Solo = partner is null ? SoloRules.TickXp * title.SoloTickXp : 1,
                Indulgence = Indulgences.Factor(save.IndulgenceRank),
                Group = GroupCheck.Factor(GroupSize, balance),
                SlappyDps = halfDps ? 0.5 : 1,
            };
        LastRewardXp = balance.TickXp * lastFactors.Total * ticker.RewardSeconds / balance.TickSeconds;
        var xp = LastRewardXp;
        if (fullTick)
        {
            if (partner is not null && save.SeenPartners.Add(partner.Key)) xp += balance.FirstPartnerXp * title.FirstPartnerXp;
            if (!IsDpsOnly(act) && save.SeenActs.Add(act.Key)) xp += balance.FirstActXp * title.FirstActXp;
        }
#if DEBUG
        DebugReward(now, xp, fullTick);
#endif
        tickXpSoFar += xp;
        GiveXp(xp);
        if (fullTick)
        {
            var contact = contactTally.Take();
            LastRhythmFactor = Rhythm.ArousalFactor(contact, balance);
            lastTickXp = tickXpSoFar;
            tickXpSoFar = 0;
            RecordTick(now, act, partner);
            if (!save.Paused && PregnancyBook.IsConfirmed(save.Pregnancy))
            {
                Nurture.SceneTime(save.Pregnancy, now, balance.TickSeconds, partner is not null && IsCloseTo(partner.Key));
                if (Nurture.SceneSecondsToday(save.Pregnancy, now) >= Nurture.SettleSeconds) SettleMorning(now);
                TryKick(now);
            }
            RecordContact(goalContact.Take());
            CountFullMoon(now);
            if (partner is not null) GrowBond(partner);
            Sins.ForScene(save.Wallet, balance.TickSeconds * title.SceneSins * SceneSinsMoonFactor(now));
        }

        var refractory = Arousal.InRefractory(save, now);
        var gain = SecondGain(now, seenWatchers, refractory, title, bondLevel, partner is null) * ticker.RewardSeconds;
#if DEBUG
        var rate = save.Level >= balance.LevelCap ? 0 : LastRewardXp * (save.Setup?.XpMultiplier ?? 1) / ticker.RewardSeconds;
        DebugRate = $"{rate:0.###} XP/秒 · 兴奋 +{gain / ticker.RewardSeconds:0.###}/秒 · ×{lastFactors.Total:0.###}";
#endif
        save.Arousal = Math.Min(100, Math.Round(save.Arousal + gain, 10));
        save.ArousalAnchorUtc = now;
        dirty = true;

        if (save.Arousal < 100 || refractory || save.Setup?.AutoClimax == false) return;
        // A countdown or an agreed continuous session holds the first automatic climax.
        if (finish.Phase is FinishPhase.Counting or FinishPhase.Waiting) heldClimax = true;
        else FireClimax(now, partner);
    }

    private double SecondGain(DateTime now, double seenWatchers, bool refractory, Modifiers title, int bondLevel, bool alone)
        => Arousal.Gain(Progression.TierOf(save.Level), seenWatchers, refractory, balance, title.WatcherCap)
            * (save.Setup?.ArousalGain ?? 1) * ArousalFactor(now, bondLevel) * LastRhythmFactor
            * (alone ? SoloArousalFactor(now, title) : 1) / balance.TickSeconds;

    // Only forecast our own ticks. A pending invitation or a partner who is still waiting has no deadline.
    public double? SlappySecondsLeft(DateTime now)
    {
        if (!verified || save.Paused || save.Hidden || Arousal.InRefractory(save, now)) return null;
        if (finish.Phase == FinishPhase.Counting)
            return !solo && ClimaxRefusal(now) is null ? finish.SecondsLeft(now) : null;
        return finish.Phase == FinishPhase.Idle && save.Setup?.AutoClimax == true ? SecondsToFull(now) : null;
    }

    // A forecast uses the running tick window and current modifiers, never a partner's delayed nameplate.
    public double? SecondsToFull(DateTime now)
    {
        if (!verified || save.Paused || save.Hidden || Arousal.InRefractory(save, now)) return null;
        if (save.Arousal >= 100) return 0;
        if (ticker.NextReward(balance.TickSeconds) is not { } next) return null;
        var mods = ModifierBook.For(save);
        var bond = Status.Partner is { } peer ? Bonds.LevelWith(peer.Key) : 0;
        var gain = SecondGain(now, SeenWatchers(now, mods, solo), false, mods, bond, solo);
        if (!double.IsFinite(gain) || gain <= 0) return null;
        var ticks = Math.Max(1, Math.Ceiling((100 - save.Arousal) / gain - 1e-9));
        var firstPayment = ticker.Qualified ? 1 : balance.TickSeconds;
        var left = (next - now).TotalSeconds + Math.Max(0, ticks - firstPayment);
        return solo && SoloSecondsLeft(now) < Math.Ceiling(left) ? null : left;
    }

    /// Everything beyond tier, watchers and the setup gain that speeds or slows arousal on a tick.
    private double ArousalFactor(DateTime now, int bondLevel)
    {
        var mods = ModifierBook.For(save);
        return (bondLevel >= BondLevels.InTuneLevel ? balance.InTuneArousalFactor : 1) * ItemBook.ArousalFactor(save, now)
               * PregnancyBook.ArousalFactor(save.Pregnancy, now) * Lactation.ArousalFactor(save.Pregnancy, now)
               * ArousalMoonFactor(now)
               * mods.Arousal * (save.Arousal >= TitleRules.HighArousal ? mods.HighArousal : 1)
               * (watchers == 0 ? mods.QuietArousal : 1);
    }

    /// The personality's and traits' part of a tick: their own factor, quiet scenes, time away from the bond, Pent Up
    /// and chemistry with the partner.
    private double PersonaTickFactor(PeerRecord? partner, Modifiers mods)
    {
        // Alone isn't time away from the bond, and has no one to have chemistry with.
        var awayFromBond = partner is not null && Bonds.HasFormedBond && !Bonds.IsBondedWith(partner.Key);
        return mods.PersonaTickXp
               * (watchers == 0 ? mods.QuietTickXp : 1)
               * (awayFromBond ? mods.AwayFromBondTickXp : 1)
               * (IsPentUp ? PersonaCatalog.PentUpXp : 1)
               * (partner is not null && HasChemistryWith(partner) ? PersonaCatalog.ChemistryXp : 1);
    }

    /// Watchers as a tick counts them: each one weighed by items, titles and the persona, and alone, a Vanity Mirror
    /// counts as one more.
    private double SeenWatchers(DateTime now, Modifiers mods, bool alone)
        => (watchers + (alone && ItemBook.IsActive(save, ItemIds.VanityMirror, now) ? 1 : 0))
           * ItemBook.WatcherMultiplier(save, now) * mods.WatcherCount * (alone ? mods.SoloWatcherCount : 1);

    /// What speeds arousal only alone: a Toy, and solo titles.
    private double SoloArousalFactor(DateTime now, Modifiers mods)
        => mods.SoloArousal * (ItemBook.IsActive(save, ItemIds.Toy, now) ? ItemBook.ToyArousal : 1);

    /// The verified scene right now is solo.
    public bool IsSolo => solo;

    /// "Layer yourself when you climax alone", from Settings.
    public bool LayerSelfWhenAlone { get; set; } = true;

    /// This character as `Name@World`, from the last sample, so a solo climax can name them as its source.
    private string? selfKey;

    /// A solo climax layers this character on the part they picked, or else aimed from their own genitals as measured at
    /// the climax. Pays no layer XP.
    private void LayerSelfAlone(string? picked)
    {
        var aimed = soloAim ?? SelfAimOrder(save.OwnAnatomy, host.AimSelf(save.OwnAnatomy));
        soloAim = null;
        if (!LayerSelfWhenAlone || selfKey is not { } key || key.IndexOf('@') is not (> 0 and var at)) return;
        var self = new PeerRecord { Name = key[..at], World = key[(at + 1)..] };
        IEnumerable<string> order = picked is null ? aimed : [picked, .. aimed.Where(p => p != picked)];
        foreach (var part in Unblocked(order))
        {
            var outcome = host.LayerSelf(self, part);
            if (outcome is "layered" or "advanced") return;
            // A full or blocked part moves on to the next nearest, as with a partner.
            if (outcome is not ("blocked" or "full")) return;
        }
    }

    /// Where a solo climax lands. A vagina gets the groin first. Otherwise the groin is left out, since its anchor sits
    /// at the genitals and would always be nearest; the next nearest is usually a hand. Without bones, Cummy's order.
    public static IReadOnlyList<string> SelfAimOrder(Anatomy anatomy, IReadOnlyList<string>? aimed)
    {
        var order = (aimed is { Count: > 0 } ? aimed : CummyParts.All).ToList();
        if (anatomy == Anatomy.Vagina)
        {
            order.Remove(CummyParts.Groin);
            order.Insert(0, CummyParts.Groin);
            return order;
        }
        order.Remove(CummyParts.Groin);
        return order;
    }

    /// What Cummy version 5's stages unlock: lick goals, Head to Toe and Glazed.
    private void NoteCummyStages()
    {
        if (stages is null || save.Setup is null) return;
        if (!save.HadCummyV5)
        {
            save.HadCummyV5 = true;
            dirty = true;
        }
        if (save.HeadToToe == 0 && Progression.IsFullCoat(stages, blocked ?? []))
        {
            save.HeadToToe = 1;
            dirty = true;
        }
        if (save.Glazed == 0 && partSizes?.GetValueOrDefault("mo") is > 0 and var top && stages.GetValueOrDefault("mo") >= top)
        {
            save.Glazed = 1;
            dirty = true;
        }
    }

    /// What Cummy version 6 unlocks: creampie goals and cravings, and Both Ways.
    private void NoteCreampies()
    {
        if (creampies is null || save.Setup is null) return;
        if (!save.HadCummyV6)
        {
            save.HadCummyV6 = true;
            dirty = true;
        }
        if (save.BothWays == 0 && DrippingHoles.Count >= 2)
        {
            save.BothWays = 1;
            dirty = true;
        }
    }

    /// Parts the wearer doesn't block in Cummy, so Cummy is never asked for one it would refuse. Below version 5 the
    /// blocks aren't known, and Cummy's "blocked" answer moves the aim on instead.
    private IEnumerable<string> Unblocked(IEnumerable<string> parts) => blocked is null ? parts : parts.Where(p => !blocked.Contains(p));

    /// Solo seconds left today.
    public double SoloSecondsLeft(DateTime now) => SoloBook.SecondsLeft(save, now, ModifierBook.For(save));

    /// Pent Up right now, with the verified seconds it has left.
    public bool IsPentUp => save.PentUpSecondsLeft > 0 && ModifierBook.For(save).PentUp;

    /// Whether this character's personality suits the partner's, from their persona tag.
    public bool HasChemistryWith(PeerRecord partner)
        => PersonaCatalog.HaveChemistry(PersonaBook.Personality(save).Id, PersonaOf(partner)?.Personality);

    /// A nearby player's persona tag, or null for a client without personalities.
    public PersonaTag? PersonaOf(PeerRecord player) => personas.TryGetValue(player.Key, out var persona) ? persona : null;

    /// The moon right now, which every client works out the same way.
    public MoonInfo MoonAt(DateTime now)
    {
        var moon = EorzeaMoon.At(now, balance);
#if DEBUG
        if (DebugMoon is { } phase)
        {
            var shift = TimeSpan.FromMinutes(((int)phase - (int)moon.Phase) * EorzeaMoon.DaysPerPhase * 70);
            var simulated = EorzeaMoon.At(now + shift, balance);
            return simulated with { PhaseEndsUtc = simulated.PhaseEndsUtc - shift, NextEventUtc = simulated.NextEventUtc - shift };
        }
#endif
        return moon;
    }

    private bool FullMoonAt(DateTime now) => MoonAt(now).Phase == MoonPhase.FullMoon;

    private double ArousalMoonFactor(DateTime now) => FullMoonAt(now) ? balance.FullMoonArousalFactor : 1;

    private double SceneSinsMoonFactor(DateTime now) => MoonAt(now).Phase == MoonPhase.NewMoon ? balance.NewMoonSceneSinsFactor : 1;

    /// Each Full Moon with a verified tick counts once toward Moon-Touched.
    private void CountFullMoon(DateTime now)
    {
        var moon = MoonAt(now);
        if (moon.Phase != MoonPhase.FullMoon || moon.Cycle == save.LastFullMoonCycle) return;
        save.LastFullMoonCycle = moon.Cycle;
        save.FullMoonsSeen++;
    }

    /// Time with the bonded partner raises the bond's level.
    private void GrowBond(PeerRecord partner)
    {
        if (!Bonds.PaysWith(partner.Key)) return;
        if (Bonds.AddSeconds(partner.Key, balance.TickSeconds * ModifierBook.For(save).BondTime) is not var (before, after)) return;
        if (after > before)
        {
            host.Notify($"你和 {partner.Name} 的羁绊升至 {after} 级。{BondLevels.QuirkOf(after)}。");
            host.SaveProgress();
        }
    }

    /// At bond level 3, the player's own climax and the bonded partner's credited one within 30 seconds pay once.
    private void CheckTogether(DateTime now, PeerRecord partner)
    {
        if (Bonds.LevelWith(partner.Key) < BondLevels.TogetherLevel) return;
        if (lastOwnClimax is not { } mine || lastBondedClimax is not { } theirs) return;
        var title = ModifierBook.For(save);
        if (Math.Abs((mine - theirs).TotalSeconds) > (title.TogetherSeconds ?? balance.TogetherSeconds)) return;
        var pair = mine > theirs ? mine : theirs;
        if (lastTogetherPaid == pair) return;
        lastTogetherPaid = pair;
        var sins = (int)Math.Round(Sins.Together * title.TogetherPay);
        GiveXp(balance.TogetherXp * title.TogetherPay);
        Sins.Earn(save.Wallet, sins);
        goals.Record(GoalKind.ClimaxesTogether);
        host.Notify($"你与 {partner.Name} 同时高潮。+{sins} 罪币。");
    }

    private bool IsDpsOnly(ActEntry act) => act == slappyAct || act == slappySoloAct;

    private void RecordTick(DateTime now, ActEntry act, PeerRecord? partner)
    {
        CravingsFromTick(now, act, partner);
        var seconds = (long)balance.TickSeconds;
        goals.Record(GoalKind.SceneSeconds, seconds);
        if (partner is null) goals.Record(GoalKind.SoloSeconds, seconds);
        else if (IsGroupScene) goals.Record(GoalKind.GroupSeconds, seconds);
        if (watchers > 0) goals.Record(GoalKind.WatchedSeconds, seconds);
        if (watchers >= 3) goals.Record(GoalKind.CrowdSeconds, seconds);
        if (save.Arousal >= 100) goals.Record(GoalKind.EdgedSeconds, (long)Math.Round(seconds * ModifierBook.For(save).EdgedCount));
        if (!IsDpsOnly(act)) goals.RecordOnce(GoalKind.DistinctAnimations, act.Key);
        if (partner is not null) goals.RecordOnce(GoalKind.DistinctPartners, partner.Key);
        goals.RecordOnce(GoalKind.ActiveDays, ResetClock.DayKey(now));
    }

    /// A tick with contact, for goals. Both partners count it, whichever of them is entering.
    private void RecordContact(in ContactTick tick)
    {
        if (!tick.Counted) return;
        var seconds = (long)balance.TickSeconds;
        goals.Record(GoalKind.ContactSeconds, seconds);
        if (tick.Opening == ContactAim.Mouth) goals.Record(GoalKind.MouthSeconds, seconds);
        if (tick.IsFast) goals.Record(GoalKind.FastSeconds, seconds);
        if (tick.IsDeep) goals.Record(GoalKind.DeepSeconds, seconds);
        sceneOpenings.Add(tick.Opening!);
        if (sceneOpenings.Count >= 3) save.FullService = 1;
    }

    private void GiveXp(double amount)
    {
        var scaled = amount * (save.Setup?.XpMultiplier ?? 1);
        if (tally is not null && save.Level < balance.LevelCap) tally.Xp += scaled;
        var result = Progression.AddXp(save, scaled, balance);
        dirty = true;
        if (result.LevelsGained > 0)
        {
            var sins = 0;
            for (var level = save.Level - result.LevelsGained + 1; level <= save.Level; level++) sins += Sins.ForLevel(level);
            Sins.Earn(save.Wallet, sins);
            host.Notify(result.NewTier is { } tier
                ? $"你已达到 {save.Level} 级，进入「{Zh.Stage(tier)}」阶段。+{sins} 罪币。"
                : $"你已达到 {save.Level} 级。+{sins} 罪币。");
            if (result.NewTier is { } reached)
                host.Celebrate(new GoalReward(RewardKind.Tier, Zh.Stage(reached), "", 0, $"等级 {save.Level}"));
            if (save.Level >= balance.LevelCap)
                host.Notify("已满级。可在个人资料页转生，或输入 /corr prestige。");
            host.SaveProgress();
            LeveledUp?.Invoke(save.Level);
        }
    }

    /// <paramref name="partner"/> is null for a climax alone.
    private void FireClimax(DateTime now, PeerRecord? partner)
    {
        lastOwnClimax = now;
        ownClimaxCount++;
        heldClimax = false;
        finish.Climaxed(now);
        if (tally is not null) tally.OwnClimaxes++;
        Crave(now, CravingKind.Climax);
        goals.Record(GoalKind.Climaxes);
        var mods = ModifierBook.For(save);
        var share = 1.0;
        if (partner is null)
        {
            // Alone pays half, unless an Afterglow Candle use makes it whole.
            share = (ItemBook.TrySpendUse(save, ItemIds.AfterglowCandle) ? 1 : SoloRules.ClimaxXp) * mods.SoloClimaxXp;
            goals.Record(GoalKind.SoloClimaxes);
            if (watchers >= 3) save.CaughtInTheAct++;
        }
        GiveXp(ReleaseEdge(balance.ClimaxXp * mods.ClimaxXp * share));
        save.Arousal = mods.ArousalAfterClimax ?? balance.ArousalAfterClimax;
        save.ArousalAnchorUtc = now;
        save.RefractoryUntilUtc = now.AddSeconds(RefractorySeconds(now, partner));

        // The partner's own client layers them when it credits this climax, so nothing is sent from here. Alone, this
        // client layers its own character.
        host.Notify("你高潮了。");
        if (partner is not null)
        {
            CheckTogether(now, partner);
            shared.OwnClimax(now);
        }
        TakeMilk(now, partner);
        OpenPicker(now, partner);
        // Aftercare: with Cummy version 5, the partner can be licked clean for a while.
        // With version 6, a climax inside them is licked up from that hole.
        if (partner is not null && currentSource == FluidSource.Slappy)
            OfferCleaning(partner, now);
        else if (partner is not null && stages is not null)
            lickOffer = new LickOffer(partner, now + AftercareRules.OfferFor,
                Hole: creampies is null ? null : host.InsideOnto(partner, save.OwnAnatomy, BodyOf(partner)?.Anatomy ?? Anatomy.NotSet));
        host.SaveProgress();
        Climaxed?.Invoke();
    }

    // ── Aftercare ──────────────────────────────────────────────────────────────

    /// Lick clean as it stands now, while it's offered or waiting; null otherwise. Message is the last answer, if any.
    public LickOffer? LickOfferAt(DateTime now) => lickOffer is { } offer && offer.IsOpen(now) ? offer : null;

    /// The last lick's outcome, kept a little while for the UI even after the offer closes.
    public LickOffer? LastLick => lickOffer;

    /// Licks the partner's part nearest this character's genitals. Null when sent, otherwise why not.
    public string? TryLickClean(DateTime now)
    {
        if (Exclusion != Exclusion.None) return SceneCheck.Describe(SceneFailure.Lalafell) + ".";
        if (lickOffer is not { } offer || !offer.IsOpen(now)) return "当前没有可舔净的对象。";
        if (offer.State == LickState.Waiting) return "已发送舔净请求。";
        var blocks = host.PartnerBlocks(offer.Partner);
        var holePart = offer.Hole is { } hole ? CreampieAim.PartOf(hole) : null;
        var part = holePart is not null && blocks?.Contains(holePart) != true
            ? holePart
            : (host.AimOnto(offer.Partner, save.OwnAnatomy) ?? []).FirstOrDefault(p => blocks?.Contains(p) != true) ?? AftercareRules.FallbackPart;
        var outcome = host.SendLick(offer.Partner, part);
        if (outcome == "sent")
        {
            lickOffer = offer with { State = LickState.Waiting, Message = null, AtHole = part == holePart };
            return null;
        }
        var why = outcome switch
        {
            null => "舔净功能需要 Cummy API 5。",
            "not-paired" => $"{offer.Partner.Name} 不是你的 Cummy 伴侣，且 Cummy 未开启公开模式。",
            "out-of-range" => $"{offer.Partner.Name} 距离太远，无法舔净。",
            "blacklisted" => $"{offer.Partner.Name} 在你的 Cummy 黑名单中。",
            "queue-full" => "Cummy 正忙，请稍后再试。",
            _ => $"Cummy 无法发送舔净请求（{outcome}）。",
        };
        lickOffer = offer with { Message = why };
        return why;
    }

    /// Cummy's answer to a lick this client sent. Pays once per climax for "licked"; "nothing" allows one more try.
    public void LickAnswered(string name, string world, string result)
    {
        if (lickOffer is not { State: LickState.Waiting } offer || !offer.Partner.Matches(name, world)) return;
        if (result != "licked")
        {
            lickOffer = offer.Retried
                ? offer with { State = LickState.Done, Message = "没有清除任何覆盖效果，可能落在其他位置。" }
                : offer with { State = LickState.Offered, Retried = true, Message = "此处没有清除任何效果，还可再试一次。" };
            return;
        }
        var mods = ModifierBook.For(save);
        GiveXp((offer.AtHole ? AftercareRules.CreampieLickXp : AftercareRules.LickXp) * mods.LickXp);
        goals.Record(GoalKind.Licks);
        Bonds.AddSeconds(offer.Partner.Key, AftercareRules.LickBondSeconds);
        var done = offer.AtHole ? $"你已舔净 {offer.Partner.Name} 体内的残留。" : $"你已为 {offer.Partner.Name} 舔净。";
        lickOffer = offer with { State = LickState.Paid, Message = done };
        host.Notify(done);
        host.SaveProgress();
    }

    /// A part of this character was licked or kissed clean by that player. A recent scene partner's touch is arousing.
    public void CleanedBy(PeerRecord who, DateTime now) => TouchedBy(who, now, AftercareRules.CleanedArousal);

    /// A lick from that player ended one of this character's creampies. Cummy also reports the same lick lowering Groin
    /// or Butt, in either order, so within the 30-second gap this tops a plain lick's arousal up to the lick-out amount
    /// instead of adding both.
    public void LickedOut(PeerRecord who, DateTime now) => TouchedBy(who, now, AftercareRules.LickedOutArousal);

    /// Arousal from a recent scene partner's lick or kiss, at most <paramref name="amount"/> in each 30-second gap.
    private void TouchedBy(PeerRecord who, DateTime now, double amount)
    {
        if (save.Paused || Exclusion != Exclusion.None || !lastTickWith.TryGetValue(who.Key, out var last) || now - last > AftercareRules.RecentPartner) return;
        var pay = amount;
        if (now - lastCleanedArousal < AftercareRules.CleanedGap)
        {
            pay = amount - lastCleanedPaid;
            if (pay <= 0) return;
            lastCleanedPaid = amount;
        }
        else
        {
            lastCleanedArousal = now;
            lastCleanedPaid = amount;
        }
        save.Arousal = Math.Min(100, save.Arousal + pay);
        dirty = true;
    }

    private double RefractorySeconds(DateTime now, PeerRecord? partner)
    {
        var seconds = balance.RefractorySeconds * ItemBook.RefractoryFactor(save, now) * ModifierBook.For(save).Refractory;
        if (partner is not null && Bonds.LevelWith(partner.Key) >= BondLevels.DevotedLevel) seconds /= 2;
        return Math.Max(balance.MinimumRefractorySeconds, seconds);
    }

    // ── Titles ─────────────────────────────────────────────────────────────────

    /// Why the title can't change right now, or null when it can: not during a scene, nor during refractory. Arousal left
    /// over after a scene doesn't count.
    public string? TitleLock(DateTime now)
    {
        if (sceneStarted is not null) return "只能在场景外更换称号。";
        if (Arousal.InRefractory(save, now))
            return $"恢复期间无法更换称号，还需 {Math.Ceiling((save.RefractoryUntilUtc - now).TotalSeconds):0} 秒。";
        return null;
    }

    /// Equips a title, or none with null. Null when done, otherwise why not.
    public string? TryEquipTitle(string? id, DateTime now)
    {
        if (save.Setup is null) return "请先完成个人资料设置。";
        if (TitleBook.EquipRefusal(save, id) is { } refusal) return refusal;
        if (TitleLock(now) is { } locked) return locked;
        if (save.Titles.Equipped == id) return null;
        save.Titles.Equipped = id;
        host.SaveProgress();
        return null;
    }

    /// Buys a shop title. Null when done, otherwise why not.
    public string? BuyTitle(string id)
    {
        if (save.Setup is null) return "请先完成个人资料设置。";
        if (TitleCatalog.Find(id) is not { } title) return "该称号不存在。";
        if (TitleBook.BuyRefusal(save, title) is { } refusal) return refusal;
        if (!TitleBook.Buy(save, title)) return "购买失败。";
        host.Notify($"已购买称号「{title.Name}」，花费 {title.Price} 枚罪币。");
        host.SaveProgress();
        return null;
    }

    /// What rerolling a daily goal costs right now.
    public long RerollPrice(DateTime now) => goals.RerollPrice(now);

    /// Rerolls today's daily goal at <paramref name="index"/>. Null when done, otherwise why not.
    public string? RerollGoal(int index, DateTime now)
    {
        var old = index >= 0 && index < save.Goals.Daily.Count ? GoalCatalog.Find(save.Goals.Daily[index].Id)?.Text : null;
        if (goals.Reroll(index, now) is { } refusal) return refusal;
        var replacement = GoalCatalog.Find(save.Goals.Daily[index].Id)?.Text;
        host.Notify($"已将「{old}」重抽为「{replacement}」。");
        host.SaveProgress();
        return null;
    }

    /// Buys 3 days of Absolution, after applying any fading owed up to now. Null when done, otherwise why not.
    public string? BuyAbsolution(DateTime now)
    {
        if (Absolution.Refusal(save, now) is { } refusal) return refusal;
        if (Progression.ApplyFading(save, now, balance)) host.Notify($"堕落进度正在衰减，当前等级 {save.Level}。");
        if (Absolution.Buy(save, now) is { } failed) return failed;
        host.Notify($"赦免剩余 {ProfileTimers.Describe(save.AbsolvedUntilUtc - now)}。期间不会衰减，结束后重新计算衰减等待时间。");
        host.SaveProgress();
        return null;
    }

    /// Buys the next Indulgence rank. Null when done, otherwise why not.
    public string? BuyIndulgence()
    {
        var price = Indulgences.PriceFor(save);
        if (Indulgences.Buy(save) is { } refusal) return refusal;
        host.Notify($"放纵达到 {save.IndulgenceRank} 阶，花费 {price} 枚罪币。转生前场景经验 ×{Indulgences.Factor(save.IndulgenceRank):0.00}。");
        host.SaveProgress();
        return null;
    }

    /// Titles unlocked since the last sample, for the popups. Taken by the engine itself; kept for tests.
    public IReadOnlyList<TitleDef> LastUnlockedTitles { get; private set; } = [];

    private void SyncTitles()
    {
        if (save.Setup is null) return;
        LastUnlockedTitles = TitleBook.Sync(save);
        foreach (var title in LastUnlockedTitles)
        {
            host.Notify(title.IsCosmetic ? $"解锁称号「{title.Name}」。" : $"解锁称号「{title.Name}」：{title.EffectFor(SlappyOnly)}。");
            host.Celebrate(new GoalReward(RewardKind.Title, title.Name, "", 0, title.IsCosmetic ? "仅装饰" : title.EffectFor(SlappyOnly)));
        }
        if (LastUnlockedTitles.Count > 0) host.SaveProgress();
    }

    /// Whether `/corr climax` would fire now, and whether it needs a Hair Trigger use to.
    private (string? Refusal, bool SpendsHairTrigger) CheckManualClimax(DateTime now)
    {
        if (IsExcluded) return (SceneCheck.Describe(SceneFailure.Lalafell) + ".", false);
        if (save.Paused) return ("你已暂停。", false);
        if (!verified || verifiedAct is null || (nearestInRange is null && !solo)) return ("当前没有已验证的场景。", false);
        if (Arousal.InRefractory(save, now)) return ("上次高潮后仍在恢复中。", false);
        // A title can lower the threshold for free, and a personality can raise every threshold. A Hair Trigger lowers it
        // further, and is only spent when it's needed.
        var mods = ModifierBook.For(save);
        var free = Math.Min(balance.ManualClimaxMinimum, mods.ManualClimaxMinimum ?? double.MaxValue) + mods.ManualClimaxShift;
        var hairTrigger = ItemBook.IsActive(save, ItemIds.HairTrigger, now);
        var minimum = hairTrigger ? Math.Min(ItemBook.HairTriggerMinimum + mods.ManualClimaxShift, free) : free;
        return save.Arousal < minimum
            ? ($"兴奋度至少需要 {minimum:0}（当前 {Math.Floor(save.Arousal):0}）。", false)
            : (null, save.Arousal < free);
    }

    /// `/corr climax`. Null when it fired, otherwise why it didn't.
    public string? TryManualClimax(DateTime now)
    {
        var (refusal, spends) = CheckManualClimax(now);
        if (refusal is not null) return refusal;
        if (spends) ItemBook.TrySpendUse(save, ItemIds.HairTrigger);
        FireClimax(now, solo ? null : nearestInRange);
        return null;
    }

    // ── Finishing together ─────────────────────────────────────────────────────

    private readonly FinishPlan finish = new(random);

    /// Automatic climax reached 100 while waiting for a partner or counting down.
    private bool heldClimax;

    /// "Let partners ask to finish together", from Settings.
    public bool AllowFinishAsks { get; set; } = true;

    /// The close signal and the countdown, to show. Its presses go through the engine below.
    public FinishPlan Finish => finish;

    private void UpdateFinish(DateTime now, PeerRecord? partner, VisiblePlayer? nearest)
    {
        if (save.Paused || save.Hidden || save.Setup is null)
        {
            finish.Reset();
            heldClimax = false;
            return;
        }
        // Only a tag that names this character is for them.
        var theirs = nearest?.Signal is { } signal && selfKey is { } key && signal.TargetHash == BondHashes.Of(key) ? nearest.Value.Signal : null;
        var name = partner?.Name ?? "你的伴侣";
        var ready = (finish.Phase == FinishPhase.Waiting || finish.FirstRound && finish.Phase == FinishPhase.Asking)
            && !EdgeLocked && ClimaxRefusal(now) is null;
        foreach (var news in finish.Update(now, verified && !solo ? partner?.Key : null, theirs,
                     nearest?.Tag.Paused == true, AllowFinishAsks, ready, ready && SecondsToFull(now) is <= FinishPlan.RepeatSeconds))
        {
            switch (news)
            {
                case FinishEvent.PartnerClose: host.Notify($"{name} 即将高潮。"); break;
                case FinishEvent.PartnerAsked:
                    if (finish.Continuous) host.Notify($"{name} 邀请你本场持续同步高潮。双方就绪且任一方预计在 {finish.Seconds} 秒内达到 100 时，开始倒计时 {finish.Seconds} 秒。输入 /corr together 同意。");
                    else host.Notify($"{name} 邀请你在 {finish.Seconds} 秒后同时高潮。输入 /corr together 接受。{(ClimaxRefusal(now) is { } notYet ? $"尚不能高潮。{notYet}" : "现在可以高潮。")}");
                    break;
                case FinishEvent.Started: host.Notify($"与 {name} 同步高潮，倒计时 {Math.Ceiling(finish.SecondsLeft(now))} 秒。"); break;
                case FinishEvent.Refused: host.Notify($"{name} 尚未准备好。"); break;
                case FinishEvent.NoAnswer: host.Notify($"{name} 没有回应。对方可能使用较旧版本或关闭了请求。"); break;
                case FinishEvent.CalledOff: host.Notify($"{name} 已取消同步高潮。"); ReleaseHeld(now); break;
                case FinishEvent.Lost:
                    host.Notify("场景或同步已中断，已停止同步高潮。");
                    // A held climax belongs to the previous pair, never to a replacement partner.
                    heldClimax = false;
                    break;
                case FinishEvent.Zero:
                    heldClimax = false;
                    if (TryManualClimax(now) is { } why)
                    {
                        host.Notify(finish.Continuous ? $"本轮未能高潮。{why}本场同步继续。" : $"倒计时结束，但你未能高潮。{why}");
                    }
                    break;
            }
        }
    }

    /// A countdown that isn't going to end leaves an automatic climax where it would have been without one.
    private void ReleaseHeld(DateTime now)
    {
        if (!heldClimax) return;
        heldClimax = false;
        if (verified && save.Arousal >= 100 && !Arousal.InRefractory(save, now) && save.Setup?.AutoClimax != false)
            FireClimax(now, solo ? null : nearestInRange);
    }

    /// Why a countdown ending now wouldn't end in a climax, or null when it would.
    public string? ClimaxRefusal(DateTime now) => CheckManualClimax(now).Refusal;

    /// Null when done, otherwise why not. The tag goes out on the next sample, within a second.
    public string? AskToFinish(DateTime now, int seconds, bool continuous = false)
        => !verified || solo ? "需要与伴侣一起参与场景。"
            : continuous && !AllowFinishAsks ? "请先在设置中允许伴侣提出同时高潮请求。"
            : finish.Ask(now, seconds, continuous);

    public bool CanCum(DateTime now) => save.Setup?.AutoClimax == false && save.Arousal >= 100 && ClimaxRefusal(now) is null;

    public string? AcceptFinish(DateTime now) => finish.Accept(now) ? null : "目前没有请求。";

    public void RefuseFinish(DateTime now) => finish.Refuse(now);

    public void CallOffFinish(DateTime now)
    {
        if (finish.CallOff(now)) ReleaseHeld(now);
    }

    /// `/corr close`: tells the partner, or takes it back. Null when done, otherwise why not.
    public string? ToggleClose(DateTime now)
    {
        var close = !finish.IsClose(now);
        if (close && (!verified || solo || !finish.SetClose(now, true))) return "需要与伴侣一起参与场景。";
        if (!close) finish.SetClose(now, false);
        return null;
    }

    /// `/corr together`: accepts the partner's ask, calls off a countdown or an ask, or asks.
    public string? Together(DateTime now, int seconds)
    {
        switch (finish.Phase)
        {
            case FinishPhase.Asked: return AcceptFinish(now);
            case FinishPhase.Idle: return AskToFinish(now, seconds);
            default:
                CallOffFinish(now);
                return null;
        }
    }

    // ── Partner's climax and layers ────────────────────────────────────────────

    private void CreditPartnerClimax(DateTime now, PeerRecord peer)
    {
        if (save.Paused) return;
        if (!string.Equals(lastTickPartner, peer.Key, StringComparison.OrdinalIgnoreCase)
            || (now - lastTickUtc).TotalSeconds > balance.PartnerClimaxRecencySeconds) return;
        if (ClimaxOnCooldown(now, peer.Key)) return;

        lastClimaxCredit[peer.Key] = now;
        PartnerClimaxed?.Invoke(peer);
        if (tally is not null) tally.PartnerClimaxes++;
        GiveXp(balance.ClimaxXp * (ModifierBook.For(save).PartnerClimaxShare ?? balance.PartnerClimaxShare));
        goals.Record(GoalKind.PartnerClimaxes);
        host.Notify($"{peer.Name} 高潮了。");
        if (Bonds.PaysWith(peer.Key))
        {
            lastBondedClimax = now;
            CheckTogether(now, peer);
        }
        if (!SlappyOnly) ExpectLanding(now, peer);
    }

    // ── Where climaxes land ────────────────────────────────────────────────────

    private readonly ClimaxPicker picker = new();
    private readonly LandingWait landingWait = new();
    private readonly Dictionary<string, LandingTag> landings = new(StringComparer.OrdinalIgnoreCase);
    private bool landingPublished;
    private bool bondsPublished;
    private BondsTag? lastBonds;
    private LandingTag? lastLanding;

    /// A solo climax's own aim, measured at the climax, for when the picker closes.
    private IReadOnlyList<string>? soloAim;

    /// "Choose where your climax lands", from Settings, and only while the picker can be seen. Off until the host says.
    public bool ChooseLanding { get; set; }

    /// The picker as it stands, or null when it's closed.
    public LandingPick? Picker => picker.Open;

    /// The player's pick, or null to let it land by itself. Null when done, otherwise why not.
    public string? PickLanding(DateTime now, string? spot)
    {
        if (picker.Choose(now, spot) is not { } pick) return picker.Open is null ? "目前没有可选择落点的高潮。" : "无法选择该部位。";
        if (pick.Alone) LayerSelfAlone(spot);
        return null;
    }

    /// After this character's own climax: the picker, or the partner told at once that it lands by itself.
    private void OpenPicker(DateTime now, PeerRecord? partner)
    {
        if (SlappyOnly && partner is null)
        {
            picker.Reset();
            return;
        }
        if (partner is null)
        {
            soloAim = SelfAimOrder(save.OwnAnatomy, host.AimSelf(save.OwnAnatomy));
            if (!ChooseLanding || !LayerSelfWhenAlone)
            {
                picker.Reset();
                LayerSelfAlone(null);
                return;
            }
        }
        else if (!ChooseLanding)
        {
            picker.Skip(now, partner, ownClimaxCount);
            return;
        }
        var spots = partner is null ? CummyParts.All : LandingSpots.Offered(save.OwnAnatomy, host.HasPenisBones(), BodyOf(partner));
        if (SlappyOnly)
        {
            spots = spots.Where(LandingSpots.IsHole).ToArray();
            if (spots.Count == 0) { picker.Skip(now, partner!, ownClimaxCount); return; }
        }
        picker.Start(now, new LandingPick(partner, ownClimaxCount, spots, now + ClimaxPicker.OpenFor));
    }

    /// A partner's credited climax waits for their choice. Where it would land without one is measured now, while the
    /// bodies are still where they were.
    private void ExpectLanding(DateTime now, PeerRecord peer)
    {
        var body = BodyOf(peer);
        var hole = body is not null && creampies is not null ? host.InsideOf(peer, body.Value.Anatomy, save.OwnAnatomy) ?? ForcedHole(body.Value) : null;
        var parts = host.AimParts(peer, body?.Anatomy ?? Anatomy.NotSet) is { Count: > 0 } aimed ? aimed : null;
        var count = tags.TryGetValue(peer.Key, out var tag) ? tag.ClimaxCount : 0;
        if (landingWait.Expect(now, peer, count, new Landing(hole, parts, FullBodyDue(now), body)) is { } older) Land(now, older);
        LandWaiting(now);
    }

    private void LandWaiting(DateTime now)
    {
        var mine = selfKey is { } key ? BondHashes.Of(key) : null;
        foreach (var due in landingWait.Update(now, giver => landings.TryGetValue(giver, out var t) && t.TargetHash == mine ? t : null))
            Land(now, due);
    }

    /// A chosen hole is inside without asking the bones; a chosen part goes first, then the aim. Otherwise as measured.
    private void Land(DateTime now, LandingDue due)
    {
        var (peer, fallback) = (due.Giver, due.Fallback);
        if ((!SlappyOnly && !LayerOnPartnerClimax) || fallback.Body is not { } body) return;
        var aimed = fallback.Parts ?? Shuffled();
        var (hole, parts) = due.Spot switch
        {
            { } spot when LandingSpots.IsHole(spot) => (LandingSpots.CanTake(spot, body.Anatomy, save.OwnAnatomy) ? spot : null, aimed),
            { } spot => (null, [spot, .. aimed.Where(p => p != spot)]),
            _ => (fallback.Hole, aimed),
        };
        if (hole is not null && CreampieFor(now, peer, hole, parts)) return;
        if (!SlappyOnly) LayerSelfFor(peer, parts, fallback.FullBody);
    }

    private IReadOnlyList<string> Shuffled()
    {
        var parts = CummyParts.All.ToArray();
        random.Shuffle(parts);
        return parts;
    }

    /// A credited partner's climax with their penis tip inside this character: a creampie through its own Cummy, which
    /// steps Groin or Butt itself. True when that settles the climax; false when it should land outside instead, because
    /// it wasn't inside, Cummy is older than version 6, or the hole is blocked. An optional setting also permits anal
    /// conception. Full Body never applies to an inside climax, and its window keeps its climaxes.
    private bool CreampieFor(DateTime now, PeerRecord peer, string hole, IReadOnlyList<string> parts)
    {
        if (SlappyOnly)
        {
            if (!(hole == CreampieAim.Pussy ? TakePussyCreampies : TakeAssCreampies)) return false;
            lastCreampieFrom[peer.Key] = now;
            RewardCreampie(now, peer, hole, slappyFill.Creampie(now, hole));
            if (slappyFill.Holes.Count >= 2) save.BothWays = 1;
            return true;
        }
        if (creampies is null) return false;
        sentCreampies[(peer.Key, hole)] = now;
        var outcome = host.CreampieSelf(peer, hole);
        if (outcome == "blocked") return false;
        // Blacklisted, an unknown hole, no character, or Cummy unusable: nothing lands, and the credit still stands.
        if (outcome is not ("creampied" or "refreshed")) return true;

        RewardCreampie(now, peer, hole, outcome);
        // Only a Cummy landing can add an extra Cummy layer.
        if (ItemBook.IsActive(save, ItemIds.CumMagnet, DateTime.MaxValue) && LayerOutside(peer, parts, except: [CummyParts.Groin, CummyParts.Butt]))
            ItemBook.TrySpendUse(save, ItemIds.CumMagnet);
        return true;
    }

    private void RewardCreampie(DateTime now, PeerRecord peer, string hole, string outcome)
    {
        Creampied?.Invoke(peer, hole, outcome);
        var mods = ModifierBook.For(save);
        if (!SlappyOnly || !insideXp.TryGetValue(peer.Key, out var last)
            || (now - last).TotalSeconds >= balance.PartnerClimaxLimitSeconds)
        {
            GiveXp(CreampieRules.Xp * mods.CreampieXp);
            if (SlappyOnly) insideXp[peer.Key] = now;
        }
        goals.Record(GoalKind.Creampies);
        save.CreampiePartners.Add(BondHashes.Of(peer.Key));
        if (outcome == "refreshed")
        {
            save.CreampieRefreshes++;
            if (mods.RefreshArousal > 0) save.Arousal = Math.Min(100, save.Arousal + mods.RefreshArousal);
        }
        Crave(lastTickUtc, CravingKind.Creampie);
        Crave(lastTickUtc, CravingKind.Layer);
        host.Notify(hole == CreampieAim.Pussy ? $"{peer.Name} 在你的阴道内射精。" : $"{peer.Name} 在你的肛门内射精。");
        if (CanConceiveIn(hole)) RollConception(now, peer);
        dirty = true;
    }

    /// One aimed outside layer from a partner, leaving out <paramref name="except"/>. True when one landed.
    private bool LayerOutside(PeerRecord peer, IReadOnlyList<string> parts, IReadOnlyCollection<string> except)
    {
        foreach (var part in Unblocked(parts).Where(p => !except.Contains(p)))
        {
            var outcome = host.LayerSelf(peer, part);
            if (outcome is "layered" or "advanced")
            {
                PayLayer();
                return true;
            }
            if (outcome is not ("blocked" or "full")) return false;
        }
        return false;
    }

    private void PayLayer()
    {
        GiveXp(balance.LayerXp);
        goals.Record(GoalKind.LayersReceived);
        Crave(lastTickUtc, CravingKind.Layer);
    }

    /// Layers this character through its own Cummy for a partner's credited climax: a random part, trying others while
    /// Cummy says the part is blocked. Only for partners whose client layers itself too (they publish the body tag); an
    /// older client still sends Cummy's own tell instead.
    /// The shot goes to the part nearest the giver's genitals, then the next nearest while a part is full or blocked.
    /// Random only when the bones can't be read. An outside shot never leads to conception, wherever it lands.
    private void LayerSelfFor(PeerRecord peer, IReadOnlyList<string> parts, bool fullBody = false)
    {
        // A group's third climax in a minute coats every unblocked part one stage. Anything but a landed layer falls back
        // to the usual aim.
        if (fullBody && host.LayerSelf(peer, CummyParts.FullBody) is "layered" or "advanced")
        {
            groupClimaxes.Clear();
            PayLayer();
            goals.Record(GoalKind.FullBodyLayers);
            host.Notify("你已被全身覆盖。");
            return;
        }
        var wanted = ItemBook.IsActive(save, ItemIds.CumMagnet, DateTime.MaxValue) ? 2 : 1;
        var landed = 0;
        foreach (var part in Unblocked(parts).Distinct())
        {
            var outcome = host.LayerSelf(peer, part);
            if (outcome is "layered" or "advanced")
            {
                PayLayer();
                if (++landed >= wanted) break;
                continue;
            }
            // A full part still took the shot, so try another for the layer.
            if (outcome is not ("blocked" or "full")) break;
        }
        // Only the extra successful part consumes the magnet. A normal hit is free.
        if (landed == 2) ItemBook.TrySpendUse(save, ItemIds.CumMagnet);
    }


    // ── Pregnancy ──────────────────────────────────────────────────────────────

    private bool IsFather(string key) => string.Equals(save.Pregnancy.FatherKey, key, StringComparison.OrdinalIgnoreCase);

    private bool IsCloseTo(string key) => IsFather(key) || Bonds.IsBondedWith(key);

    public bool Busy { get; set; }

    /// Whether the baby is due and labour is waiting for the player to start it. It never starts by itself.
    public bool LabourDue => LabourLength > 0 && PregnancyBook.IsPregnant(save.Pregnancy)
        && !Labour.IsOn(save.Pregnancy) && lastTickOrNow >= save.Pregnancy.DueUtc;

    private DateTime lastTickOrNow;
    private bool labourDueTold;

    /// "Start labour" and `/corr labour`. Null when it started, otherwise why not. Works while paused.
    public string? StartLabour(DateTime now)
    {
        if (IsExcluded) return SceneCheck.Describe(SceneFailure.Lalafell) + ".";
        var p = save.Pregnancy;
        if (Labour.IsOn(p)) return "你已经在分娩了。";
        if (LabourLength <= 0 || !PregnancyBook.IsPregnant(p) || now < p.DueUtc) return "还没到预产期。";
        if (Busy) return "请在空闲时开始分娩，先离开副本和战斗，停止动作并站好。";
        PregnancyBook.Confirm(p, now);
        Labour.Start(p, LabourLength);
        lastCareSample = now;
        host.Notify("分娩开始。宫缩时点击「用力」或输入 /corr push。"
            + "即使不用力，计时结束后也会自动分娩。");
        host.SaveProgress();
        return null;
    }

    private void UpdatePregnancy(DateTime now)
    {
        lastTickOrNow = now;
        if (!LabourDue) labourDueTold = false;
        else if (!labourDueTold)
        {
            labourDueTold = true;
            host.Notify("已到预产期。准备好后，请在主页、HUD 或用 /corr labour 开始分娩。");
        }
        // Labour is held until the player starts it, so a due pregnancy only waits here.
        switch (PregnancyBook.Update(save.Pregnancy, now, LabourLength, true))
        {
            case PregnancyEvent.Birth:
                var birth = save.Pregnancy.BirthLog[^1];
                var birthSins = (int)Math.Round(Sins.Birth * ModifierBook.For(save).BirthSins * Nurture.SinsFactor(birth.Outcome));
                Sins.Earn(save.Wallet, birthSins);
                if (birth.Outcome == BirthOutcome.DotedOn)
                    foreach (var newborn in birth.Children) ChildTraits.AddThird(random, newborn);
                var child = birth.ChildCount == 2 ? "双胞胎" : "孩子";
                var father = birth.FatherKey.Length > 0 ? $"{birth.FatherKey.Split('@')[0]} 的{child}" : child;
                Lactation.Start(save.Pregnancy, now, Nurture.LactationDays(birth.Outcome), PregnancyBook.MilkAtBirth, birth.FatherKey);
                host.Notify($"你已分娩，生下了{father}。+{birthSins} 罪币。休息两天后周期重新开始。"
                    + (IsLactating(now) ? "已进入泌乳期。" : ""));
                host.SaveProgress();
                var (fatherName, fatherWorld) = ApiSnapshots.Split(birth.FatherKey);
                Born?.Invoke(fatherName, fatherWorld);
                break;
            case PregnancyEvent.Revealed:
                host.Notify($"孕肚开始显现。你怀着 {FatherName()} 的{ChildOrTwins()}。");
                host.SaveProgress();
                RaiseConceived();
                break;
            case PregnancyEvent.RecoveryEnded:
                if (save.Pregnancy.CanCarry) host.Notify("恢复完毕，周期从第 1 天重新开始。");
                host.SaveProgress();
                RecoveryEnded?.Invoke();
                break;
        }
    }

    /// A carrier nearby whose body tag names this player as the father: told once per pregnancy. The tag only holds a hash,
    /// so nobody else can tell.
    private void NoticeFatherhood(string? selfKey, IReadOnlyList<VisiblePlayer> visible)
    {
        if (selfKey is null || save.Setup is null) return;
        var myHash = BondHashes.Of(selfKey);
        var told = save.Pregnancy.ToldFather;
        var credited = save.Pregnancy.ToldChildren;
        foreach (var player in visible)
        {
            if (player.Body is not { } body) continue;
            if (!body.IsPregnant || body.FatherHash != myHash)
            {
                told.Remove(player.Player.Key);
                credited.Remove(player.Player.Key);
                continue;
            }
            // Older clients and saves only know that one child has been credited.
            var key = player.Player.Key;
            var children = Math.Max(1, player.Kin?.Expecting ?? 1);
            var already = told.Contains(key) ? credited.GetValueOrDefault(key, 1) : 0;
            if (children <= already) continue;
            told.Add(key);
            credited[key] = children;
            save.Pregnancy.Fathered += children - already;
            host.Notify(children >= ChildTraits.TwinCount ? $"{player.Player.Name} 怀着你的双胞胎。" : $"{player.Player.Name} 怀着你的孩子。");
            host.SaveProgress();
        }
    }

    /// A breeder's credited climax can lead to conception, decided here on the carrier's side.
    /// Creampies this client sent Cummy itself, so Cummy's own report of them doesn't roll a second time.
    private readonly Dictionary<(string Key, string Hole), DateTime> sentCreampies = new();
    private readonly Dictionary<string, DateTime> lastCummyRoll = new(StringComparer.OrdinalIgnoreCase);

    /// How long after sending a creampie Cummy's report of it still counts as ours, and how often one partner's direct
    /// creampies can roll.
    public static readonly TimeSpan OwnCreampieWindow = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan CummyRollGap = TimeSpan.FromSeconds(60);

    /// Cummy says a creampie started or restarted on this character. One made directly in Cummy (its menu, or another
    /// plugin through it) into an eligible opening rolls for conception, at most once a minute per partner. A partner whose body
    /// tag is seen needs "can breed". Untagged partners require a separate opt-in.
    public void CreampieFromCummy(PeerRecord source, string hole, DateTime now)
    {
        if (SlappyOnly || save.Setup is null || !CanConceiveIn(hole) || source.Name.Length == 0) return;
        if (Exclusion != Exclusion.None || host.IsExcluded(source)) return;
        if (sentCreampies.TryGetValue((source.Key, hole), out var sent) && now - sent < OwnCreampieWindow) return;
        if (lastCummyRoll.TryGetValue(source.Key, out var last) && now - last < CummyRollGap)
        {
            host.Log($"来自 {source.Key} 的内射未判定：距上次仅 {(now - last).TotalSeconds:0} 秒（每分钟限一次）。");
            return;
        }
        var body = BodyOf(source);
        if (body is null && (!save.Pregnancy.AllowUntaggedBreeders || tags.ContainsKey(source.Key))) return;
        if (body is { CanBreed: false })
        {
            host.Log($"来自 {source.Key} 的内射未判定：对方没有开启“我可以使人受孕”。");
            return;
        }
        if (!PregnancyBook.HasCycle(save.Pregnancy, now))
        {
            host.Log($"来自 {source.Key} 的内射未判定：当前没有进行中的周期。");
            return;
        }
        lastCummyRoll[source.Key] = now;
        TryConceive(now, source, ConceptionChanceFor(now, source, body), ApiOutcomes.CummySource);
    }

    private bool CanConceiveIn(string hole) => hole == CreampieAim.Pussy || (hole == CreampieAim.Ass && save.Pregnancy.AnalCanConceive);

    private void RollConception(DateTime now, PeerRecord peer)
    {
        if (BodyOf(peer) is null && !tags.ContainsKey(peer.Key) && save.Pregnancy.AllowUntaggedBreeders)
        {
            TryConceive(now, peer, ConceptionChanceFor(now, peer, null), ApiOutcomes.SceneSource);
            return;
        }
        if (BodyOf(peer) is not { CanBreed: true } body)
        {
            host.Log($"来自 {peer.Key} 的内射未判定：对方没有开启“我可以使人受孕”。");
            return;
        }
        TryConceive(now, peer, ConceptionChanceFor(now, peer, body), ApiOutcomes.SceneSource);
    }

    /// The chance this partner's breeding has now. Their title (Sire) and traits (Virile) raise it when their tags are
    /// known; their Virility Tonic counts through their body tag, which an untagged breeder doesn't have.
    /// <paramref name="callerFactor"/> is a plugin's chance factor; <paramref name="shown"/> gives the chance a secret
    /// pregnancy would have had.
    private double ConceptionChanceFor(DateTime now, PeerRecord peer, BodyTag? body, double callerFactor = 1, bool shown = false)
    {
        var partnerTraits = PersonaOf(peer)?.KnownTraits.Select(t => t.Effects) ?? [];
        var partner = Modifiers.Combine(partnerTraits.Prepend(TitleCatalog.Find(TitleOf(peer))?.Bonus ?? Modifiers.None));
        var titles = ModifierBook.For(save).ConceptionOwn * partner.ConceptionPartner * callerFactor;
        var blocked = save.Paused || save.Hidden;
#if DEBUG
        if (!shown) debugFactors = DebugChanceFactors(now, peer, body, partner.ConceptionPartner, callerFactor);
#endif
        return shown
            ? PregnancyBook.ShownConceptionChance(save, now, body?.Virile == true, Bonds.LevelWith(peer.Key), blocked, titles)
            : PregnancyBook.ConceptionChance(save, now, body?.Virile == true, Bonds.LevelWith(peer.Key), blocked, titles);
    }

    /// Rolls once. A conception is secret: the partner is the father and the source is kept, but nobody is told until a
    /// test or day 5 confirms it.
    private bool TryConceive(DateTime now, PeerRecord peer, double chance, string source)
    {
        if (chance <= 0)
        {
#if DEBUG
            DebugRoll = $"{now.ToLocalTime():HH:mm:ss} {peer.Key} · {source}\n{debugFactors}\n最终 0% · 未掷骰";
#endif
            host.Log($"来自 {peer.Key} 的受孕判定（{source}）：概率为零（周期阶段、避孕、暂停或隐藏）。");
            return false;
        }
        var roll = random.NextDouble();
#if DEBUG
        DebugRoll = $"{now.ToLocalTime():HH:mm:ss} {peer.Key} · {source}\n{debugFactors}\n最终 {chance:P3} · 随机数 {roll:P5} · {(roll < chance ? "成功" : "未命中")}";
#endif
        host.Log($"Conception roll from {peer.Key} ({source}): chance {chance:P0}, rolled {roll:0.00}, {(roll < chance ? "conceived" : "missed")}.");
        if (roll >= chance) return false;
        Conceive(now, peer, source);
        return true;
    }

    public bool ForceTwins { get; set; }

    public void DebugConceive(DateTime now, PeerRecord father) => Conceive(now, father, "scene");

    private void Conceive(DateTime now, PeerRecord peer, string source)
    {
        PregnancyBook.Conceive(save.Pregnancy, now, peer.Key, source);
        var own = PersonaTag.Of(save);
        var mother = ChildTraits.Pool(own.Personality, own.Traits);
        var father = PersonaOf(peer) is { } persona ? ChildTraits.Pool(persona.Personality, persona.Traits) : ChildTraits.General;
        save.Pregnancy.Expecting = ChildTraits.Roll(random, ForceTwins ? 1 : balance.TwinChance, mother, father);
        ForceTwins = false;
        host.SaveProgress();
    }

    public void NameChild(ChildRecord child, string name)
    {
        var trimmed = name.Trim();
        child.Name = string.Concat(trimmed.EnumerateRunes().Take(ChildRecord.MaxNameLength));
        host.SaveProgress();
    }

    private string ChildOrTwins() => PregnancyBook.ExpectsTwins(save.Pregnancy) ? "双胞胎" : "孩子";

    /// The father's name, from the saved `Name@World`.
    private string FatherName() => ApiSnapshots.Split(save.Pregnancy.FatherKey).Name is { Length: > 0 } name ? name : "未知角色";

    /// Conceived, at confirmation, with the saved father and source.
    private void RaiseConceived()
    {
        var (name, world) = ApiSnapshots.Split(save.Pregnancy.FatherKey);
        Conceived?.Invoke(name, world, save.Pregnancy.ConceivedSource ?? ApiOutcomes.SceneSource);
    }

    /// A Pregnancy Test. Always used up unless the pregnancy is already known.
    private string? TakeTest(DateTime now)
    {
        switch (PregnancyBook.Test(save.Pregnancy, now))
        {
            case PregnancyBook.TestResult.AlreadyKnown:
                return "已确认怀孕。";
            case PregnancyBook.TestResult.Positive:
                host.Notify($"阳性。你怀着 {FatherName()} 的{ChildOrTwins()}。");
                RaiseConceived();
                return null;
            default:
                host.Notify("阴性。未怀孕。");
                return null;
        }
    }

    private void CravingsFromTick(DateTime now, ActEntry act, PeerRecord? partner)
    {
        var p = save.Pregnancy;
        if (!PregnancyBook.IsConfirmed(p) || p.Craving is not { } craving || p.CravingMet) return;
        p.CravingSeconds += balance.TickSeconds;
        var newToday = !IsDpsOnly(act) && !save.Goals.DaySeen.Contains($"{GoalKind.DistinctAnimations}:{act.Key}");
        var met = craving switch
        {
            CravingKind.BondedScene => partner is not null && Bonds.PaysWith(partner.Key),
            CravingKind.TenMinutes => p.CravingSeconds >= CravingBook.TenMinutesSeconds,
            CravingKind.Watched => watchers > 0,
            CravingKind.NewAnimation => newToday,
            _ => false,
        };
        if (met) Crave(now, craving);
    }

    private void Crave(DateTime now, CravingKind kind)
    {
        if (CravingBook.Met(save.Pregnancy, kind)) Satisfied(now);
    }

    private bool SatisfyCraving(DateTime now)
    {
        if (!CravingBook.Treat(save.Pregnancy)) return false;
        Satisfied(now);
        return true;
    }

    private void Satisfied(DateTime now)
    {
        var sins = (int)Math.Round(Sins.Craving * ModifierBook.For(save).CravingSins);
        Sins.Earn(save.Wallet, sins);
        if (!save.Paused)
        {
            Nurture.Add(save.Pregnancy, Nurture.Craving);
            SettleMorning(now);
        }
        goals.Record(GoalKind.CravingsSatisfied);
        save.Arousal = Math.Min(100, save.Arousal + CravingBook.SatisfiedArousal);
        save.ArousalAnchorUtc = now;
        host.Notify($"渴求已满足。+{sins} 罪币。");
        dirty = true;
    }

    /// Settings: turn pregnancy on with these roles. Null when done, otherwise why not.
    public string? EnablePregnancy(bool carry, bool breed, int startDay, DateTime now)
    {
        if (PregnancyBook.Enable(save.Pregnancy, carry, breed, startDay, now) is { } refusal) return refusal;
        host.SaveProgress();
        return null;
    }

    /// The welcome window's choices, all at once. The profile setup only applies before setup is done, since it's locked
    /// afterward. Null when done, otherwise why not, with nothing changed.
    public string? CompleteWelcome(WelcomeChoices choices, DateTime now)
    {
        var p = choices.Pregnancy;
        if (save.Setup is null && choices.Setup is null) return "请先设置个人资料。";
        if (p.On && !p.Carry && !p.Breed) return "请至少选择一种怀孕角色，或关闭怀孕功能。";
        // The persona is locked once chosen, so it's only taken when none is set yet.
        var choosing = Welcome.NeedsPersona(save);
        if (choosing && PersonaBook.Refusal(choices.Persona?.Personality, choices.Persona?.Traits ?? []) is { } personaRefusal)
            return personaRefusal;

        if (save.Setup is null) CompleteSetup(choices.Setup!, now);
        if (choosing)
        {
            save.Setup!.Personality = choices.Persona!.Personality;
            save.Setup.Traits = [.. choices.Persona.Traits];
        }
        save.Anatomy = choices.Anatomy;
        if (p.On)
        {
            // While pregnant only breeding can change, and carrying stays on whatever was chosen.
            PregnancyBook.Enable(save.Pregnancy, p.Carry || PregnancyBook.IsConfirmed(save.Pregnancy), p.Breed, p.StartDay, now);
            save.Pregnancy.Enabled = true;
            save.Pregnancy.ChanceFactor = Math.Clamp(p.ChanceFactor, PregnancyBook.MinChanceFactor, PregnancyBook.MaxChanceFactor);
        }
        else if (save.Pregnancy.Enabled) PregnancyBook.Disable(save.Pregnancy);

        save.WelcomeVersion = Welcome.CurrentVersion;
        host.Notify("设置完成。除已锁定的资料外，其余选项均可在设置中修改。");
        host.SaveProgress();
        return null;
    }

    /// Profile: climax automatically at 100, or only by hand. Can change any time.
    public void SetAutoClimax(bool auto)
    {
        if (save.Setup is not { } setup || setup.AutoClimax == auto) return;
        setup.AutoClimax = auto;
        if (auto) ClearEdge();
        host.SaveProgress();
    }

    /// Profile: how fast arousal builds, within the setup's range. Can change any time.
    public void SetArousalGain(double gain)
    {
        if (save.Setup is not { } setup) return;
        setup.ArousalGain = Math.Round(Math.Clamp(gain, ProfileSetup.MinArousalGain, ProfileSetup.MaxArousalGain), 2);
        host.SaveProgress();
    }

    public void NoteDetectedAnatomy(Anatomy? seen)
    {
        if (seen is not { } anatomy || anatomy == Anatomy.NotSet || save.DetectedAnatomy == anatomy) return;
        save.DetectedAnatomy = anatomy;
        dirty = true;
    }

    /// Settings: what this character has, sent to partners in the body tag.
    public void SetAnatomy(Anatomy anatomy)
    {
        save.Anatomy = anatomy;
        host.SaveProgress();
    }

    /// Settings, after asking: ends any pregnancy, the cycle and cravings.
    public void DisablePregnancy()
    {
        PregnancyBook.Disable(save.Pregnancy);
        host.Notify("怀孕功能已关闭。");
        host.SaveProgress();
    }

    // ── Items ──────────────────────────────────────────────────────────────────

    /// Null when bought, otherwise why not.
    public string? BuyItem(string id)
    {
        if (ItemBook.Buy(save, id) is { } refusal) return refusal;
        host.SaveProgress();
        return null;
    }

    /// Null when used, otherwise why not. Instant items go through <see cref="UseInstant"/>.
    public string? UseItem(string id, DateTime now)
    {
        if (ItemBook.Use(save, id, now, item => UseInstant(item, now)) is { } refusal) return refusal;
        // These items report their own results.
        if (id is not (ItemIds.PregnancyTest or ItemIds.MorningAfter or ItemIds.CheckUp)) host.Notify($"已使用「{ItemCatalog.Find(id)!.Name}」。");
        goals.Record(GoalKind.ItemsUsed);
        host.SaveProgress();
        return null;
    }

    /// A Do Not Disturb Sign: 20 more solo minutes today. Always useful, so never refused.
    private string? AddSoloTime(DateTime now)
    {
        SoloBook.Rollover(save, now);
        save.SoloBonusSecondsToday += SoloBook.SignSeconds;
        return null;
    }

    private string? Said(string message)
    {
        host.Notify(message);
        return null;
    }

    /// Instant items act on pregnancy or solo time. Null when it applied, otherwise why not.
    private string? UseInstant(ItemDef item, DateTime now) => item.Id switch
    {
        ItemIds.PregnancyTest => TakeTest(now),
        ItemIds.CheckUp => HaveCheckUp(now),
        ItemIds.MorningAfter => PregnancyBook.MorningAfter(save.Pregnancy, now) is { } tooLate ? tooLate : Said(PregnancyBook.PillTaken),
        ItemIds.HormoneTea => PregnancyBook.HormoneTea(save.Pregnancy, now),
        ItemIds.SwiftLabour => PregnancyBook.SwiftLabour(save.Pregnancy),
        ItemIds.CravingTreat => !PregnancyBook.IsConfirmed(save.Pregnancy) ? PregnancyBook.NeedsConfirmed
            : SatisfyCraving(now) ? null : "当前没有需要满足的渴求。",
        ItemIds.DoNotDisturb => AddSoloTime(now),
        _ => $"暂时无法使用「{item.Name}」。",
    };

    // ── Safeword ───────────────────────────────────────────────────────────────

    private void ResetTick()
    {
        EndRetry("已重置计时");
        source = null;
        ticker.Reset();
        contactTally.Reset();
        goalContact.Reset();
        tickXpSoFar = LastRewardXp = 0;
    }

    /// Stops everything at once. The tag goes out on the next sample, and nothing here waits for the partner.
    public void Pause()
    {
        if (save.Paused) return;
#if DEBUG
        DebugEvent(DateTime.UtcNow, "中断 · 已暂停");
#endif
        save.Paused = true;
        OnStage = false;
        ClearEdge();
        ResetTick();
        verified = false;
        verifiedAct = null;
        finish.Reset();
        heldClimax = false;
        picker.Reset();
        landingWait.Clear();
        pendingShot = null;
        Status = Status with { State = SceneState.Paused, Failure = SceneFailure.Paused };
        host.Notify("已暂停场景经验和兴奋度增长。输入 /corr resume 继续。");
        host.SaveProgress();
    }

    /// Hiding takes this character's tag down on the next sample, and cancels any layer still waiting to go out.
    public void SetHidden(bool hidden)
    {
        if (save.Hidden == hidden) return;
        save.Hidden = hidden;
        if (hidden)
        {
            OnStage = false;
            ClearEdge();
        }
        if (hidden) ResetTick();
        finish.Reset();
        picker.Reset();
        landingWait.Clear();
        pendingShot = null;
        heldClimax = false;
        host.Notify(hidden
            ? "已隐藏：其他玩家无法看到你在使用 Corruption，场景也不会产生收益。"
            : "已恢复可见。");
        host.SaveProgress();
    }

    public void Resume()
    {
        if (!save.Paused) return;
        save.Paused = false;
        host.Notify("已继续。");
        host.SaveProgress();
    }

    /// `/corr prestige confirm` or the Profile button. Null when it happened, otherwise why not.
    public string? Prestige(DateTime now)
    {
        if (PrestigeRules.Refusal(save, balance) is { } refusal) return refusal;
        PrestigeRules.Apply(save, now, balance);
        ResetTick();
        lastTickXp = 0;
        host.Notify($"转生成功。已回到 1 级，当前星级：{PrestigeRules.Label(save.Prestige, balance.StarsWithBonus)}。");
        host.SaveProgress();
        PayRewards();
        return null;
    }

    /// Bond, or Bond back. Null on success, otherwise why not.
    public string? RequestBond(PeerRecord player)
    {
        if (Bonds.Request(player.Key) is { } refusal) return refusal;
        host.SaveProgress();
        return null;
    }

    /// Ends the bond with this player, or withdraws the request to them.
    public void Unbond(string playerKey)
    {
        if (Bonds.Unbond(playerKey)) host.SaveProgress();
    }

    public void ResetProgress(DateTime now)
    {
        save.ResetProgress(now);
        ClearEdge();
        finish.Reset();
        heldClimax = false;
        ResetTick();
        lastTickXp = 0;
        host.SaveProgress();
    }

    /// Ends the session cleanly: the final save happens through the host.
    public void Flush()
    {
        host.SaveProgress();
        dirty = false;
    }
}
