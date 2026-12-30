using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Corruption.Core;
using Dalamud.Hooking;

namespace Corruption.Game;

/// Local player only. Never retain a dereferenceable bone pointer across Original or between frames.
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
    internal BellyOutfit Outfit { get; } = new();
    internal float Progress => progress;
#if DEBUG
    internal float? Preview;
    internal BellyTuning? PreviewTuning;
    internal void EndPreview()
    {
        Preview = null;
        PreviewTuning = null;
    }
#endif

    internal void Update(SceneEngine? engine, Settings settings, bool hidden)
    {
        if (!settings.BoneBellyEnabled && !rig.Pending && active == null
#if DEBUG
            && Preview == null
#endif
            ) return;
        var me = Plugin.ObjectTable.LocalPlayer;
        var address = me?.Address ?? 0;
        if (address != player)
        {
            rig.Clear();
            Outfit.Reset();
            player = address;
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
#if DEBUG
        else if (Preview is { } preview)
        {
            progress = preview;
            rig.Tuning = PreviewTuning?.Clamped() ?? rig.Tuning;
            if (progress == 0) Status = "预览进度为零";
        }
#endif
        else if (!settings.BoneBellyEnabled) Status = "未开启";
        else if (engine.Save.Setup == null || (engine.Save.Paused && settings.RemoveVisualWhilePaused))
            Status = "未设置或已暂停";
        else if (!PregnancyBook.IsConfirmed(engine.Save.Pregnancy)) Status = "等待确认怀孕";
        else progress = (float)(PregnancyBook.DaysPregnant(engine.Save.Pregnancy, DateTime.UtcNow) / PregnancyBook.DaysLong);
        if (progress > 0)
        {
            Outfit.Update(player);
            rig.Compatible = Outfit.Coverage?.Compatible == true;
            if (rig.Tuning.Size == 0)
            {
                Status = "大小为零";
                progress = 0;
            }
        }
        if (progress <= 0)
        {
            if (Status is "已应用" or "已恢复残留并应用") Status = "孕期进度为零";
            return;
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
        if (hook != active || busy || failed || (progress <= 0 && !rig.Pending))
            return hook.Original(a,b,c,d);
        if (!Plugin.Framework.IsInFrameworkUpdateThread)
        {
            Status = "非框架线程，跳过";
            return hook.Original(a,b,c,d);
        }
        busy = true;
        try
        {
            var capture = false;
            try
            {
                if (First() && !Plugin.ClientState.IsGPosing)
                {
                    if (progress > 0)
                    {
                        capture = rig.Apply(player, progress);
                        Status = rig.Result;
                    }
                    else rig.Restore(player);
                }
            }
            catch (Exception ex) { Fail(ex); }
            var result = hook.Original(a,b,c,d);
            // Keep the rendered pose intact for Slappy's later UI measurements.
            if (capture)
            {
                try { rig.Capture(player); }
                catch (Exception ex) { Fail(ex); }
            }
            return result;
        }
        finally { busy = false; }
    }

    private void Fail(Exception ex)
    {
        failed = true;
        Status = $"已停用 · {ex.GetType().Name}";
        Plugin.Log.Error(ex, "Bone belly disabled");
    }

    public void Dispose()
    {
        active = null;
        try
        {
            if (rig.Pending && !behind && Plugin.Framework.IsInFrameworkUpdateThread && !Plugin.ClientState.IsGPosing)
                rig.Restore(player);
        }
        catch (Exception ex) { Fail(ex); }
        finally
        {
            for (var i = hooks.Count - 1; i >= 0; --i) hooks[i].Dispose();
        }
    }
}
