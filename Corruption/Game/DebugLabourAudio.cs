#if DEBUG
using System;
using System.IO;
using System.Collections.Generic;
using Corruption.Core;
using FFXIVClientStructs.FFXIV.Client.Sound;
using Penumbra.Api.Enums;
using Penumbra.Api.IpcSubscribers;

namespace Corruption.Game;

// Debug only. Neither path falls back to the other, and following labour events is opt-in.
internal sealed class DebugLabourAudio
{
    private const string Tag = "Corruption.Debug.LabourAudio";
    private const int Priority = 99;
    private static readonly (string File, int DurationMs)[] Clips =
        [("contraction.scd", 5125), ("push.scd", 1533), ("birth.scd", 7600)];
    internal static readonly string[] Names = ["宫缩", "用力", "出生"];
    private sealed record Request(int Clip, float Volume, bool Mapped);
    private volatile Request? queued;
    private long until;
    private bool mapped;
    private long retryCleanup;
    internal string DirectResult { get; private set; } = "尚未测试";
    internal string MappedResult { get; private set; } = "尚未测试";
    internal string MappingState { get; private set; } = "无";
    internal bool Busy => queued != null || Environment.TickCount64 < until;

    internal void Queue(int clip, float volume, bool viaPenumbra)
    {
        if (!Busy) queued = new(clip, volume, viaPenumbra);
    }

    private readonly LabourCues cues = new();
    internal int FollowMode;
    internal float Volume = 60;

    internal void Update(SceneEngine? engine)
    {
        var now = Environment.TickCount64;
        if (mapped && now >= until && now >= retryCleanup) ClearMapping();
        if (cues.Update(engine is { IsExcluded: false, IsPaused: false } ? engine.Save.Pregnancy : null) is { } cue
            && FollowMode != 0 && Volume > 0 && queued == null)
            queued = new((int)cue, Volume / 100, FollowMode == 2);
        if (queued is not { } request) return;
        string result;
        try { result = Play(request); }
        catch (Exception e)
        {
            Plugin.Log.Warning(e, "Labour SCD preview failed");
            result = $"调用失败（{e.GetType().Name}），详见插件日志";
        }
        if (request.Mapped) MappedResult = result;
        else DirectResult = result;
        queued = null;
    }

    private unsafe string Play(Request request)
    {
        if (!OperatingSystem.IsWindows() || !Plugin.Framework.IsInFrameworkUpdateThread) return "仅限 Windows 游戏框架线程";
        if (Plugin.ObjectTable.LocalPlayer == null || Plugin.ClientState.TerritoryType == 0 ||
            Plugin.Condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.BetweenAreas] ||
            Plugin.Condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.BetweenAreas51])
            return "请等待角色登录和切图完成";
        var (file, duration) = Clips[request.Clip];
        var local = Path.Combine(Plugin.PluginInterface.AssemblyLocation.DirectoryName!, "sounds", file);
        if (!File.Exists(local)) return $"找不到 sounds/{file}";
        var path = local.Replace('\\', '/');
        if (request.Mapped)
        {
            // SoundManager has no actor collection context. Only map this plugin-specific virtual path.
            path = $"sound/corruption/debug/{file}";
            var pi = Plugin.PluginInterface;
            if (!mapped)
            {
                // Push can follow a contraction before its clip ends. Keep both redirects alive.
                var paths = new Dictionary<string, string>();
                foreach (var clip in Clips)
                    paths[$"sound/corruption/debug/{clip.File}"] = Path.Combine(Path.GetDirectoryName(local)!, clip.File);
                var code = new AddTemporaryModAll(pi).Invoke(Tag, paths, "", Priority);
                if (code != PenumbraApiEc.Success) return $"Penumbra 注册失败（{code}）";
                mapped = true;
            }
            MappingState = path;
            var resolved = new ResolveDefaultPath(pi).Invoke(path);
            if (!Path.IsPathFullyQualified(resolved) ||
                !string.Equals(Path.GetFullPath(resolved), local, StringComparison.OrdinalIgnoreCase))
                return $"Penumbra 未解析到 sounds/{file}，未播放";
        }
        var manager = SoundManager.Instance();
        if (manager == null || manager->Disabled || manager->SoundDataPool == null) return "游戏声音系统未就绪";
        var se = manager->GetEffectiveVolume(SoundBus.SE);
        var info = $"{Names[request.Clip]} · 试听 {request.Volume:P0} · SE {se:P0}";
        // FFXIVClientStructs SoundManager.PlaySound defaults, except player volume rules and 2D playback.
        // The returned entry is game-owned. Never dereference or retain it after an auto-release request.
        var accepted = manager->PlaySound(path, request.Volume, 0, 0, 0, 0, 1, 0, 0,
            autoRelease: true, volumeCategory: SoundVolumeCategory.Player, a13: false, midiNote: -1,
            a15: false, defaultFadeOut: false, isPositional: false, a18: false) != null;
        if (!accepted) return $"{info} · 游戏返回空值";
        // Keep the redirect alive through asynchronous loading and playback.
        until = Math.Max(until, Environment.TickCount64 + duration + 500);
        return $"{info} · 已提交，请听音确认";
    }

    internal void ClearMapping()
    {
        if (!mapped) return;
        try
        {
            var code = new RemoveTemporaryModAll(Plugin.PluginInterface).Invoke(Tag, Priority);
            if (code is not (PenumbraApiEc.Success or PenumbraApiEc.NothingChanged))
                throw new InvalidOperationException(code.ToString());
            MappingState = "已清理";
            mapped = false;
        }
        catch (Exception e)
        {
            MappingState = $"清理失败（{e.GetType().Name}）";
            Plugin.Log.Warning(e, "Labour SCD preview mapping cleanup failed");
            retryCleanup = Environment.TickCount64 + 5000;
        }
    }
}
#endif
