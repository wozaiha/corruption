using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Corruption.Core;
using Dalamud.Hooking;

namespace Corruption.Game;

/// Never retain a dereferenceable bone pointer across Original or between frames.
internal sealed class BellyRenderer : IDisposable
{
    private const string Signature = "E8 ?? ?? ?? ?? 48 81 C3 ?? ?? ?? ?? BF ?? ?? ?? ?? 33 ED";
    private delegate nint Render(nint a, nint b, nint c, int d);
    private readonly List<Hook<Render>> hooks = [];
    private Hook<Render>? active;
    private bool failed, behind, busy;
    private long checkAt, retryAt;
    private float progress;
    private nint player;
    private readonly BellyRig rig = new();
    internal string Status { get; private set; } = "未开启";
    internal string Order { get; private set; } = "未检测";
    internal int Hooks => hooks.Count;
    internal BellyRig Rig => rig;
    internal NewbornProp Newborn { get; } = new();
    internal bool CanDrawProp => !failed && !behind && active != null;
    internal FamilyPoses Poses { get; } = new();
    internal PeerBellies Peers { get; } = new();
    internal BellyOutfit Outfit { get; } = new();
    internal float Progress => progress;
    // Null while paused, waiting for a pose or changing outfits.
    internal bool? Applied { get; private set; }
    private long slappyUntil;
    private bool receiving;
    internal string PulseGate { get; private set; } = "未启用";
    internal void ObserveSlappy(bool incoming, bool available)
    {
        slappyUntil = available ? Environment.TickCount64 + 1500 : 0;
        receiving = incoming;
    }

    private void UpdatePulse()
    {
        rig.Keep = 1;
        rig.ObserveOnly = false;
        PulseGate = "孕腹未生效";
        if (progress <= 0) return;
        if (Environment.TickCount64 >= slappyUntil) { PulseGate = "等待 SLP"; return; }
        PulseGate = receiving ? "受方连接" : "无腹部受方连接";
        var enabled = receiving;
#if DEBUG
        if (Preview.HasValue && TestToy) { enabled = true; PulseGate = "测试玩具"; }
        if (Preview.HasValue && BypassPulse && enabled)
        {
            rig.ObserveOnly = true;
            PulseGate = "预览对照 · 仅采样";
            return;
        }
#endif
        if (enabled) rig.Keep = BellyPulse.Keep(progress);
    }
#if DEBUG
    internal BellyTrace Trace { get; } = new();
    private int updateNumber;
    private double lastRow;
    private void Record(string kind, bool captured)
    {
        lastRow = Trace.Elapsed;
        Trace.Add(new(lastRow * 1000, updateNumber, kind, Status, Hooks, Order,
            Preview.HasValue, TestToy, BypassPulse, progress, rig.Tuning, rig.Mode, rig.Name,
            PulseGate, receiving, Environment.TickCount64 < slappyUntil, rig.Keep, rig.Pulses.Status,
            rig.Pulses.Consecutive, rig.Pulses.Total, rig.Frames, rig.Skips, rig.Restored, rig.Compensation,
            rig.TraceFacing, captured ? rig.TraceMain : null, captured ? rig.TraceSpine : null,
            rig.Pulses.BellyCalibration, rig.Pulses.BellyBaseline, rig.Pulses.SpineBaseline,
            rig.Fit?.Profile, rig.BypassRue, rig.Adjustment.Retained, captured ? rig.TraceLower : null));
    }

    internal void StartTrace()
    {
        Trace.Start(Plugin.PluginInterface.GetPluginConfigDirectory());
        Record("start", false);
    }

    internal bool TestToy, BypassPulse, PreviewTwins;
    internal float? Preview;
    internal BellyTuning? PreviewTuning;
    internal void EndPreview()
    {
        rig.BypassRue = TestToy = BypassPulse = PreviewTwins = false;
        Preview = null;
        PreviewTuning = null;
        Poses.EndPreview();
        Newborn.Preview = null;
    }
#endif

    internal bool SettingsPreview;
    internal void Update(SceneEngine? engine, Settings settings, bool hidden, bool pregnancyApplied)
    {
#if DEBUG
        updateNumber++;
        Trace.Tick();
        if (Trace.Running && Trace.Elapsed - lastRow >= .25) Record("no-render", false);
#endif
        var nowUtc = DateTime.UtcNow;
        var visual = engine == null ? null : PregnancyVisualPlan.Wanted(engine.Save, nowUtc,
            settings.RemoveVisualWhilePaused, settings.TierVisualsEnabled);
        if (!SettingsPreview && visual?.Kind != VisualKind.BoneBelly && !rig.Pending && active == null && Peers.Count == 0 && !Poses.Active && !Newborn.NeedsUpdate
#if DEBUG
            && Preview == null
#endif
            ) return;
        var me = Plugin.ObjectTable.LocalPlayer;
        var address = me?.Address ?? 0;
        if (address != player)
        {
            rig.Clear();
            rig.Analysis = null;
            Outfit.Reset();
            player = address;
            slappyUntil = 0;
#if DEBUG
            if (player == 0)
            {
                EndPreview();
                rig.Mode = BellyMode.Auto;
            }
#endif
        }
        if (failed) return;
        progress = 0;
        rig.Tuning = settings.BoneBellyTuning.Clamped();
        if (me == null || engine == null) Status = "等待登录";
        else if (hidden || Plugin.ClientState.IsGPosing || Plugin.PluginInterface.UiBuilder.CutsceneActive)
            Status = "清屏、拍照或过场暂停";
        else if (engine.IsExcluded || PoseReader.ExclusionOf(me) != Exclusion.None) Status = "角色不可用";
        else if (pregnancyApplied || engine.Save.Pregnancy.AppliedBellyProfile != null || visual is { Kind: not VisualKind.BoneBelly })
            Status = "孕期外观优先，骨骼孕腹已暂停";
#if DEBUG
        else if (Preview is { } preview)
        {
            progress = BellyTag.GrowthProgress(preview, PreviewTwins);
            rig.Tuning = PreviewTuning?.Clamped() ?? rig.Tuning;
            if (progress == 0) Status = "预览进度为零";
        }
#endif
        else if (SettingsPreview) progress = BellyTag.GrowthProgress(1, false);
        else if (visual?.Kind != VisualKind.BoneBelly) Status = "未选择骨骼孕腹或尚未确认怀孕";
        else progress = BellyTag.GrowthProgress(engine.Save.Pregnancy, nowUtc);
        Peers.Update(settings.ShowPeerBellies && me != null && engine != null && !engine.IsExcluded &&
            !hidden && !Plugin.ClientState.IsGPosing && !Plugin.PluginInterface.UiBuilder.CutsceneActive);
        if (progress > 0)
        {
            Outfit.Update(player);
            rig.Analysis = Outfit.Result;
            if (rig.Analysis == null)
            {
                Status = Outfit.Status;
                progress = 0;
            }
            if (rig.Tuning.Size == 0)
            {
                Status = "大小为零";
                progress = 0;
            }
        }
        UpdatePulse();
        if (progress <= 0)
        {
            Applied = null;
            rig.ResetPulse();
            if (Status is "已应用" or "已恢复残留并应用") Status = "孕期进度为零";
            if (Peers.Count == 0 && !Poses.Active && !Newborn.NeedsUpdate) return;
        }
        var now = Environment.TickCount64;
        if (active != null && (!behind || now < retryAt || hooks.Count >= 4)) return;
        try
        {
            // Leave previous hooks forwarding only. Never remove another plugin's hook.
            Hook<Render>? mine = null;
            mine = Plugin.Interop.HookFromSignature<Render>(Signature, (a,b,c,d) => Run(mine!, a,b,c,d));
            hooks.Add(mine);
            mine.Enable();
            active = mine;
            behind = false;
            checkAt = 0;
            retryAt = now + 2000;
            Status = "等待渲染";
        }
        catch (Exception ex) { Fail(ex); }
    }

    private bool First()
    {
        var now = Environment.TickCount64;
        if (now < checkAt) return !behind;
        checkAt = now + 2000;
        foreach (var frame in new StackTrace(false).GetFrames())
        {
            var name = frame.GetMethod()?.DeclaringType?.Assembly.GetName().Name;
            if (name is not ("CustomizePlus" or "GrabbySlappy")) continue;
            behind = true;
            Order = $"{name} 先执行";
            Status = hooks.Count < 4 ? "暂停，等待调整顺序" : "调整次数已达上限，暂停写入";
            return false;
        }
        Order = "调用栈未发现 SLP / C+ 在前";
        behind = false;
        return true;
    }

    private nint Run(Hook<Render> hook, nint a, nint b, nint c, int d)
    {
        if (hook != active || busy || failed || (progress <= 0 && !rig.Pending && Peers.Count == 0 && !Poses.Active && !Newborn.Drawn))
            return hook.Original(a,b,c,d);
        Applied = null;
        if (!Plugin.Framework.IsInFrameworkUpdateThread)
        {
            Status = "非框架线程，跳过";
            return hook.Original(a,b,c,d);
        }
        busy = true;
        try
        {
#if DEBUG
            rig.Tracing = Trace.Running;
            rig.TraceMain = rig.TraceSpine = rig.TraceLower = null;
#endif
            var capture = false;
            try
            {
                if (First() && !Plugin.ClientState.IsGPosing)
                {
                    Poses.Finish(restore: true);
                    if (progress > 0)
                    {
                        capture = rig.Apply(player, progress);
                        Status = rig.Result;
                        if (capture || (rig.Bound && rig.Count == 0)) Applied = capture;
                    }
                    else if (rig.Pending) rig.Restore(player);
                    Peers.Apply();
                    Poses.Apply(rig, capture);
                    Newborn.Place();
                }
            }
            catch (Exception ex) { Fail(ex); }
            var result = hook.Original(a,b,c,d);
            // Keep the rendered pose intact for Slappy's later UI measurements.
            try { Poses.Finish(restore: false); }
            catch (Exception ex) { Fail(ex); }
            Peers.Capture();
            if (capture)
            {
                try { rig.Capture(player); }
                catch (Exception ex) { Fail(ex); }
            }
#if DEBUG
            if (rig.Tracing) Record(capture ? "render" : "skip", capture);
#endif
            return result;
        }
        finally { busy = false; }
    }

    private void Fail(Exception ex)
    {
        Applied = null;
        failed = true;
        Status = $"已停用 · {ex.GetType().Name}";
        Plugin.Log.Error(ex, "Bone belly disabled");
    }

    public void Dispose()
    {
#if DEBUG
        Trace.Stop();
#endif
        active = null;
        try
        {
            if (!behind && Plugin.Framework.IsInFrameworkUpdateThread && !Plugin.ClientState.IsGPosing)
            {
                Poses.Finish(restore: true);
                if (rig.Pending) rig.Restore(player);
                Peers.Apply(restore: true);
            }
        }
        catch (Exception ex) { Fail(ex); }
        finally
        {
            for (var i = hooks.Count - 1; i >= 0; --i) hooks[i].Dispose();
        }
    }
}
