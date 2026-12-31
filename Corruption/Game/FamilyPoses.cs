using System;
using System.Collections.Generic;
using System.Linq;
using Corruption.Core;
using Dalamud.Game.ClientState.Objects.SubKinds;

namespace Corruption.Game;

// Framework thread only. Peer eligibility comes from the existing BumpTag sample.
internal sealed class FamilyPoses
{
    private readonly List<FamilyPose> actors = [];
    internal readonly List<(IPlayerCharacter Player, float Distance)> Candidates = [];
    private FamilyPose? own;
    private long last, rubStart, lastLyingFrame;
    internal bool Lying => own is { Weight: >= .99f } && lastLyingFrame != 0 &&
        Environment.TickCount64 - lastLyingFrame < 250;
    private bool requested;
    private float elapsed;
    internal bool Active => actors.Count > 0;
    internal string Status { get; private set; } = "空闲";
    internal bool NeedsRubCheck => requested || rubStart != 0
#if DEBUG
        || PreviewRub
#endif
        ;
    internal bool NeedsCheck(SceneEngine? engine, Settings settings) =>
#if DEBUG
        PreviewLie ||
#endif
        Active || NeedsRubCheck || (settings.LieInLabour && engine?.InLabour == true);
    internal void Rub() => requested = true;

    internal void Reset()
    {
        requested = false;
        lastLyingFrame = 0;
        rubStart = 0;
        Status = "空闲";
        foreach (var actor in actors)
        {
            actor.Wanted = false;
            actor.Weight = 0;
        }
        // Keep pending frames until the render hook has checked their identities and restored them.
    }
#if DEBUG
    internal bool PreviewLie;
    internal bool PreviewRub;
    internal int Others => actors.Count(a => a != own && a.Weight > 0);
    internal void EndPreview()
    {
        PreviewLie = false;
        if (PreviewRub) rubStart = 0;
        PreviewRub = false;
    }
#endif

    private FamilyPose Track(IPlayerCharacter pc)
    {
        foreach (var actor in actors)
            if (actor.Matches(pc)) return actor;
        var added = new FamilyPose(pc);
        actors.Add(added);
        return added;
    }

    internal void Sample()
    {
        foreach (var a in actors) a.Wanted = false;
        if (Candidates.Count == 0) return;
        foreach (var (player, _) in Candidates.OrderBy(c => c.Distance).Take(8))
            Track(player).Wanted = true;
        Candidates.Clear();
    }

    internal void Update(SceneEngine? engine, Settings settings, bool hidden, bool busy,
        HashSet<int> linked, string? handBlock)
    {
        var lie = settings.LieInLabour && engine?.InLabour == true;
        var rub = settings.ShowBellyRub && NeedsRubCheck;
#if DEBUG
        lie |= PreviewLie;
        rub |= PreviewRub;
#endif
        if (!lie && !rub && !Active) { requested = false; return; }
        var now = Environment.TickCount64;
        var step = Math.Clamp((now - last) / 1000f, 0, .1f) / LabourLie.EaseSeconds;
        last = now;
        var me = Plugin.ObjectTable.LocalPlayer;
        var blocked = engine == null || me == null || engine.IsExcluded || hidden || engine.Save.Hidden || engine.Save.Paused
            || Plugin.ClientState.IsGPosing || Plugin.PluginInterface.UiBuilder.CutsceneActive;
        if (me != null && (lie || rub)) own = Track(me);
        if (own == null && rub)
        {
            rubStart = 0;
            Status = "等待登录";
#if DEBUG
            PreviewRub = false;
#endif
        }
        if (own != null) own.Wanted = lie;
        for (int i = actors.Count - 1; i >= 0; i--)
        {
            var a = actors[i];
            var pc = a.Player;
            var self = a == own;
            var reason = blocked || pc == null ? "隐藏、暂停、拍照或角色不可用"
                : linked.Contains(a.Index) ? "DPS 互动中"
                : !PoseReader.IsPlain(pc) || (self && busy) ? "其他动作占用"
                : !a.Still(pc.Position) ? "移动中" : null;
            if (!self && !settings.ShowOthersLabour) a.Wanted = false;
            // Stop writing immediately on conflicts. Ease out when labour ends normally.
            var wasLying = a.Weight > 0;
            a.Weight = reason != null ? 0 : Math.Clamp(a.Weight + (a.Wanted ? step : -step), 0, 1);
            if (self)
            {
                if (rub && (lie || a.Weight > 0)) reason ??= "分娩姿势优先";
                else if (rub) reason ??= handBlock;
                if (rub && reason == null && rubStart == 0) rubStart = now;
                elapsed = (now - rubStart) / 1000f;
                if (!rub || reason != null || elapsed >= BellyRub.Seconds)
                {
                    rubStart = 0;
#if DEBUG
                    PreviewRub = false;
#endif
                }
                if (reason != null || a.Wanted || wasLying || rub)
                    Status = reason ?? (a.Weight > 0 ? $"{(a.Wanted ? "躺下" : "起身")} {a.Weight:P0}"
                        : rubStart != 0 ? $"抚摸中 {elapsed:0.0} 秒" : "空闲");
            }
            if (pc == null || (!a.Pending && a.Weight == 0 && !a.Wanted && (!self || rubStart == 0)))
            {
                actors.RemoveAt(i);
                if (self) own = null;
            }
        }
        requested = false;
    }

    internal void Apply(BellyRig rig, bool fitted)
    {
        lastLyingFrame = 0;
        foreach (var a in actors)
        {
            var self = a == own;
            if (a.Weight <= 0 && (!self || rubStart == 0 || elapsed <= 0)) continue;
            var reach = self && fitted && rig.Fit is { } fit ? fit.WristReach(rig.Adjustment) : RubShape.Default.Forward;
            var applied = a.Apply(elapsed, reach);
            if (self && !applied) Status = "骨骼暂不可用，跳过姿势";
            if (self && applied && a.Weight >= .99f) lastLyingFrame = Environment.TickCount64;
        }
    }

    internal void Finish(bool restore)
    {
        foreach (var actor in actors) actor.Finish(restore);
    }
}
