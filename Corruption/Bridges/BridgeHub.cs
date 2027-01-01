using System;
using System.Collections.Generic;
using System.Linq;
using Buttplug.Client;
using Corruption.Core;
using Corruption.Mods;
using Dalamud.Game.ClientState.Conditions;

namespace Corruption.Bridges;

/// Drives tier visuals, toys and Moodles from the engine. Each is off until the player turns it on, fails closed, and
/// never affects scenes. Framework thread.
public sealed class BridgeHub : IDisposable
{
    private readonly Settings settings;
    private readonly Dictionary<string, ToyController> toyControllers = new(StringComparer.Ordinal);

    /// Toys being tested, and until when.
    private readonly Dictionary<string, DateTime> toyTests = new(StringComparer.Ordinal);
    private ToyInput toyInput;

    public GlamourerIpc Glamourer { get; }
    public TierVisualService Visuals { get; }
    public IntifaceService Toys { get; } = new();
    public CustomizePlusIpc Customize { get; } = new();
    public string? ProfileProblem { get; private set; }
    private SceneEngine? profileOwner;
    private DateTime nextProfileCheck;
    private Guid? previousProfile;

    // Only undo profiles switched on here. A failed list read cannot establish that a profile was deleted.
    private void UpdateProfile(SceneEngine engine, Guid? wanted, DateTime now)
    {
        var p = engine.Save.Pregnancy;
        if (wanted == null && p.AppliedBellyProfile == null)
        {
            ProfileProblem = null;
            previousProfile = null;
            return;
        }
        if (wanted == previousProfile && now < nextProfileCheck) return;
        previousProfile = wanted;
        nextProfileCheck = now.AddSeconds(5);
        profileOwner = engine;
        ProfileProblem = Customize.Problem;
        if (ProfileProblem != null) return;
        if (Customize.Profiles() is not { } profiles) { ProfileProblem = "无法读取 Customize+ 预设。"; return; }
        if (p.AppliedBellyProfile is { } old && old != wanted)
        {
            if (profiles.Any(x => x.Id == old && x.Enabled) && !Customize.Disable(old))
            {
                ProfileProblem = "未能停用上个孕期预设，暂停切换。";
                return;
            }
            p.AppliedBellyProfile = null;
            engine.Flush();
        }
        if (wanted is not { } id) return;
        var selected = profiles.FirstOrDefault(x => x.Id == id);
        if (selected.Name == null) { ProfileProblem = "找不到所选预设，请重新选择。"; return; }
        if (selected.Enabled) return;
        if (!Customize.Enable(id)) { ProfileProblem = "无法启用所选预设。"; return; }
        p.AppliedBellyProfile = id;
        engine.Flush();
    }

    public MoodlesService Moodles { get; } = new();

    public BridgeHub(Settings settings, PenumbraIpc penumbra)
    {
        this.settings = settings;
        Glamourer = new GlamourerIpc();
        Visuals = new TierVisualService(Glamourer, penumbra);
        if (settings.ToysEnabled) Toys.Connect(settings.IntifaceAddress);
    }

    public void Dispose()
    {
        EndSession();
        Toys.Dispose();
        Visuals.Dispose();
        Glamourer.Dispose();
    }

    /// What a toy is doing now, for Settings.
    public double ToyIntensity(string name) => toyControllers.TryGetValue(name, out var controller) ? controller.Current : 0;

    /// A toy's settings, to read. One that has never been changed has the defaults.
    public ToySettings SettingsOf(string name) => settings.Toys.TryGetValue(name, out var toy) ? toy : new ToySettings();

    /// This toy is set to movement but uses arousal, since there are no bones to see movement by.
    public bool ToyFallsBack(string name) => toyInput.Live && ToyMapping.FallsBack(toyInput, SettingsOf(name));

    /// Runs one toy at its own maximum for a second, to tell it from the others.
    public void TestToy(string name) => toyTests[name] = DateTime.UtcNow.AddSeconds(1);

    /// Every frame: toys follow the scene closely, and a stop goes out on the frame it's needed.
    public void UpdateToys(DateTime now, SceneEngine engine, ContactState contact)
    {
        if (!settings.ToysEnabled || !Toys.IsConnected)
        {
            toyControllers.Clear();
            return;
        }
        var save = engine.Save;
        var live = engine.IsVerified && !save.Paused && !save.Hidden;
        var climax = save.Paused || save.Hidden || engine.Exclusion != Exclusion.None ? null : engine.LastOwnClimaxUtc;
        var fighting = settings.ToysPauseInCombat && Plugin.Condition[ConditionFlag.InCombat];
        toyInput = new ToyInput(live, save.Arousal, contact, climax, settings.ToyMaxIntensity, settings.ToyClimax, fighting);
        if (save.Paused) toyTests.Clear();

        var changed = new List<(ButtplugClientDevice Device, double Intensity)>();
        var running = false;
        var toys = Toys.Toys;
        // A toy that went away starts over when it's back, since it isn't doing what it was last told.
        if (toyControllers.Count > toys.Count)
            foreach (var gone in toyControllers.Keys.Except(toys.Select(t => t.Name)).ToList()) toyControllers.Remove(gone);
        foreach (var (name, device) in toys)
        {
            var toy = SettingsOf(name);
            if (!toyControllers.TryGetValue(name, out var controller)) toyControllers[name] = controller = new ToyController();
            var top = ToyMapping.Top(toy, settings.ToyMaxIntensity);
            var testing = toyTests.TryGetValue(name, out var until) && now < until;
            var target = testing ? top : ToyMapping.Target(now, toyInput, toy);
            if (controller.Update(now, target, top, ToyMapping.IsFast(now, toyInput, toy)) is { } intensity) changed.Add((device, intensity));
            running |= controller.Current > 0;
        }
        if (changed.Count == 0) return;
        // With nothing left running, the protocol's own stop covers devices that came or went in between too.
        if (!running) Toys.StopAll();
        else foreach (var (device, intensity) in changed) Toys.Vibrate(device, intensity);
    }

    /// Once a second, after the engine's sample.
    public void Update(DateTime now, SceneEngine engine, string selfKey, bool bonePending)
    {
        if (engine.IsExcluded)
        {
            Visuals.RemoveApplied();
            Moodles.RemoveAll(force: false);
            return;
        }
        var save = engine.Save;
        var visual = PregnancyVisualPlan.Wanted(save, now, settings.RemoveVisualWhilePaused, settings.TierVisualsEnabled);
        var profile = visual?.Kind == VisualKind.CustomizePlus;
        var wanted = profile && !bonePending && !Visuals.PregnancyApplied ? visual!.DesignId : (Guid?)null;
        UpdateProfile(engine, wanted, now);
        Visuals.Update(now,
            settings.TierVisualsEnabled ? TierVisualPlan.Wanted(save, settings.RemoveVisualWhilePaused) : null,
            // Wait for the renderer to restore the previous pose before a design or mod redraws it.
            bonePending || profile || save.Pregnancy.AppliedBellyProfile != null ? null : visual);

        if (!settings.MoodlesEnabled || save.Hidden || save.Setup is null)
        {
            Moodles.RemoveAll(force: false);
            return;
        }
        var partner = engine.Status.Partner;
        var input = MoodlesPlan.WithPregnancy(new MoodlesInput(
            Visible: true,
            save.Arousal,
            engine.IsMarked ? 1 : engine.LayersWorn,
            engine.IsVerified,
            engine.Status.Watchers,
            partner is not null && engine.Bonds.PaysWith(partner.Key),
            Arousal.InRefractory(save, now),
            Progression.IsFading(save, now),
            Dripping: engine.DrippingHoles, Edge: engine.EdgeFraction, OnStage: engine.OnStage,
            Slappy: engine.UsesSlappy, Coverage: engine.Coverage), save.Pregnancy, now);
        var plan = MoodlesPlan.Build(input, save, now, settings.MoodlesShowEffects, engine.Status.Fatigue);
        Moodles.Update(plan, selfKey, now);
    }

    /// The safeword, hiding, or turning toys off: every device stops now, without waiting for a tick.
    public void StopToysNow()
    {
        Toys.StopAll();
        toyTests.Clear();
        foreach (var controller in toyControllers.Values) controller.Stopped();
    }

    public void SetToysEnabled(bool enabled)
    {
        settings.ToysEnabled = enabled;
        settings.Save();
        if (enabled) Toys.Connect(settings.IntifaceAddress);
        else
        {
            StopToysNow();
            Toys.Disconnect();
        }
    }

    public void SetMoodlesEnabled(bool enabled)
    {
        settings.MoodlesEnabled = enabled;
        settings.Save();
        if (!enabled) Moodles.RemoveAll();
    }

    public void SetTierVisualsEnabled(bool enabled)
    {
        settings.TierVisualsEnabled = enabled;
        settings.Save();
        // This takes the pregnancy belly off too; the next Update puts it back within a second.
        if (!enabled) Visuals.RemoveApplied();
    }

    /// Logout, a character change or unload: take off everything Corruption put on.
    public void EndSession()
    {
        StopToysNow();
        nextProfileCheck = default;
        if (profileOwner != null) UpdateProfile(profileOwner, null, DateTime.UtcNow);
        profileOwner = null;
        previousProfile = null;
        nextProfileCheck = default;
        Moodles.EndSession();
        Visuals.RemoveApplied();
    }
}
