using System;
using System.Collections.Generic;
using System.Numerics;
using Corruption.Core;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace Corruption.Game;

internal sealed unsafe class BellyRig(int peerIndex = -1, uint peerId = 0)
{
    private readonly record struct Identity(nint Body, nint Skeleton, nint Pose, nint Rig, nint Bones, nint Names, int Count);
    private Identity identity;
    private sealed class Bone(int index)
    {
        public readonly int Index = index;
        public BellyFrame Frame;
    }
    private readonly List<Bone> bones = [];
    private Quaternion rest, hipRest, spineRest, lowerRest;
    private int support = -1, lower = -1;
    private bool boundRue;
    private bool UseRue => Mode == BellyMode.Auto && Analysis?.Rue != null;
    internal bool BypassRue { get; set; }
    private int hips;
    private bool dedicated;
    private BellyMode boundMode;
    private bool boundCompatible;
    internal BellyOutfit.Analysis? Analysis { get; set; }
    private bool Compatible => Analysis?.Special != null;
    internal BellyAdjustment Adjustment { get; private set; }
    internal BellyFit? Fit => dedicated ? Analysis?.Special : lower >= 0 ? Analysis?.Rue : Analysis?.Standard;
    internal BellyTuning Tuning { get; set; } = BellyTuning.Default;
    internal BellyMode Mode { get; set; }
    internal bool UsesDedicated => dedicated;
    internal bool UsesLower => lower >= 0;
    internal bool Bound => identity != default;
    internal bool HasBulge { get; private set; }
    internal bool HasHip => hips >= 0;
    internal bool HasSpine { get; private set; }
    internal string Result { get; private set; } = "";
    internal string Name => bones.Count == 0 ? "无" : dedicated ? "nf_bulge_a + j_sebo_a" : lower >= 0 ? "j_kosi + ya_fukubu_phys + j_sebo_a" : "j_kosi + j_sebo_a";
    internal int Count => bones.Count;
    internal BellyFrame? Sample => Pending ? bones[0].Frame : null;
    internal bool Pending { get; private set; }
    internal int Frames, Recoveries, Skips;
    internal int Restored { get; private set; }
    internal BellyPose Current { get; private set; }

    internal float Keep = 1;
    internal bool ObserveOnly { get; set; }
    internal BellyPulseTracker Pulses { get; } = new();
    internal BellyPulse Compensation => Pulses.Current;
    private Quaternion facing;
#if DEBUG
    internal bool Tracing;
    internal Quaternion TraceFacing => facing;
    internal BellyTrace.Bone? TraceMain, TraceSpine, TraceLower;
#endif
    internal void ResetPulse() => Pulses.Reset("暂停或骨架变更");

    internal void Clear()
    {
        ResetPulse();
        identity = default;
        HasBulge = HasSpine = false;
        bones.Clear();
        support = lower = -1;
        Pending = false;
        Restored = 0;
    }

    private hkaPose* Resolve(nint player, bool bind)
    {
        var actor = peerIndex < 0 ? Plugin.ObjectTable.LocalPlayer
            : Plugin.ObjectTable[peerIndex] as Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter;
        if (actor == null || actor.Address != player || (peerIndex >= 0 && actor.EntityId != peerId)
            || PoseReader.ExclusionOf(actor) != Exclusion.None) return null;
        var body = (CharacterBase*)((Character*)player)->DrawObject;
        if (body == null || body->GetObjectType() != ObjectType.CharacterBase ||
            body->GetModelType() != CharacterBase.ModelType.Human) return null;
        var skeleton = body->Skeleton;
        if (skeleton == null || skeleton->PartialSkeletonCount == 0 || skeleton->PartialSkeletons == null) return null;
        var pose = skeleton->PartialSkeletons[0].GetHavokPose(0);
        if (!Usable(pose)) return null;
        var rig = pose->Skeleton;
        int count = rig->Bones.Length;
        var key = new Identity((nint)body, (nint)skeleton, (nint)pose, (nint)rig, (nint)pose->ModelPose.Data, (nint)rig->Bones.Data, count);
        if (key != identity)
        {
            Clear();
            if (!bind) return null;
            Bind(rig, count);
            identity = key;
        }
        return bones.Count == 0 ? null : pose;
    }

    internal static bool Usable(hkaPose* pose)
    {
        if (pose == null || pose->Skeleton == null || pose->ModelInSync == 0) return false;
        var rig = pose->Skeleton;
        int count = rig->Bones.Length;
        if (count is <= 0 or > 4096 || rig->Bones.Data == null || rig->ReferencePose.Data == null ||
            rig->ParentIndices.Data == null || pose->ModelPose.Data == null || pose->LocalPose.Data == null ||
            pose->BoneFlags.Data == null || pose->LocalPose.Length < count ||
            pose->ModelPose.Length < count || rig->ReferencePose.Length < count ||
            rig->ParentIndices.Length < count || pose->BoneFlags.Length < count) return false;
        return true;
    }

    internal static Quaternion Rest(hkaSkeleton* rig, int index)
    {
        var turn = Quaternion.Identity;
        for (int depth = 0; index >= 0; depth++)
        {
            if (depth >= 128 || index >= rig->ReferencePose.Length || index >= rig->ParentIndices.Length) return default;
            var q = rig->ReferencePose[index].Rotation;
            turn = new Quaternion(q.X,q.Y,q.Z,q.W) * turn;
            index = rig->ParentIndices[index];
        }
        return Quaternion.Normalize(turn);
    }

    private void Bind(hkaSkeleton* rig, int count)
    {
        int belly = -1, spine = -1, yas = -1;
        hips = -1;
        for (int i = 0; i < count; i++)
        {
            switch (rig->Bones[i].Name.String)
            {
                case "ya_fukubu_phys": yas = i; break;
                case "nf_bulge_a": belly = i; break;
                case "j_kosi": hips = i; break;
                case "j_sebo_a": spine = i; break;
            }
        }
        HasBulge = belly >= 0;
        HasSpine = spine >= 0;
        var selected = BellyShape.Select(Mode, HasBulge && Compatible, HasSpine && HasHip);
        if (selected == null) return;
        dedicated = selected == BellyMode.Special;
        spineRest = Rest(rig, spine);
        hipRest = Rest(rig, hips);
        support = spine;
        int root = dedicated ? belly : hips;
        rest = dedicated ? Rest(rig, belly) : hipRest;
        if (!(rest.LengthSquared() > .99f && hipRest.LengthSquared() > .99f && spineRest.LengthSquared() > .99f)) return;
        bones.Add(new(root));
        if (!dedicated)
        {
            if (UseRue && yas >= 0)
            {
                lowerRest = Rest(rig, yas);
                lower = yas;
                bones.Add(new(lower));
            }
            bones.Add(new(spine));
            return;
        }
        // Some garments use child copies of the bulge bone. Never propagate the spine fallback.
        for (var i = root + 1; i < count; i++)
        {
            var parent = rig->ParentIndices[i];
            if (parent < root || !bones.Exists(b => b.Index == parent)) continue;
            if (bones.Count >= 32) { bones.Clear(); return; }
            bones.Add(new(i));
        }
        // Append after collecting clothing copies so we never propagate to the torso tree.
        bones.Add(new(support));
    }

    private static Quaternion Facing(hkaPose* pose, int index, Quaternion reference)
    {
        var q = pose->ModelPose[index].Rotation;
        return Quaternion.Normalize(new Quaternion(q.X,q.Y,q.Z,q.W) * Quaternion.Inverse(reference));
    }

    private static BellyPose Read(hkaPose* pose, int index)
    {
        var t = pose->ModelPose[index];
        return new(new(t.Scale.X,t.Scale.Y,t.Scale.Z), new(t.Translation.X,t.Translation.Y,t.Translation.Z));
    }

    private static void Write(hkaPose* pose, int index, BellyPose value)
    {
        var t = pose->AccessBoneModelSpace(index, hkaPose.PropagateOrNot.DontPropagate);
        if (t == null) return;
        t->Scale.X = value.Scale.X;
        t->Scale.Y = value.Scale.Y;
        t->Scale.Z = value.Scale.Z;
        t->Translation.X = value.Position.X;
        t->Translation.Y = value.Position.Y;
        t->Translation.Z = value.Position.Z;
    }

    internal bool Apply(nint player, float progress)
    {
        if (boundMode != Mode || boundRue != UseRue || (Mode != BellyMode.Standard && boundCompatible != Compatible))
        {
            if (Pending) Restore(player);
            if (Pending) return Skip("等待旧骨骼可恢复");
            Clear();
            boundMode = Mode;
            boundCompatible = Compatible;
            boundRue = UseRue;
        }
        var pose = Resolve(player, true);
        if (pose == null) return Skip(identity == default || bones.Count != 0
            ? "等待骨架同步"
            : Mode == BellyMode.Special && !Compatible ? "特殊模式需要腹骨且衣物检测通过"
            : "缺少所需骨骼或参考姿势");
        if (Fit is not { } fit) return Skip("等待体型检测");
        Adjustment = fit.Adjust(progress, Tuning, BypassRue);
        facing = Facing(pose, hips, hipRest);
        var (growth, move) = Adjustment.Main.Transform(rest, facing);
        Pulses.Begin(Environment.TickCount64, Keep, ObserveOnly);
        var spineChange = Adjustment.Spine.Transform(spineRest, Facing(pose, support, spineRest));
        Current = Read(pose, bones[0].Index);
        Restored = 0;
        // Validate the entire set before committing any change.
        Span<BellyFrame> next = stackalloc BellyFrame[bones.Count];
        for (int i = 0; i < bones.Count; i++)
        {
            var bone = bones[i];
            var start = Read(pose, bone.Index);
#if DEBUG
            var raw = start;
#endif
            if (!start.Valid) return Skip("姿势异常");
            if (Pending)
            {
                start = bone.Frame.Recover(start, out var restored);
                Restored += restored;
                if (!bone.Frame.Plausible(start))
                    return Skip("缩放来源不明，等待骨骼刷新");
            }
            var (scale, offset) = bone.Index == support
                ? spineChange
                : bone.Index == lower
                    ? (Vector3.One, Vector3.Transform(Vector3.UnitZ * Adjustment.Lower, facing))
                    : (growth, move);
            if (!BellyShape.TryApply(start, scale, offset, out var applied)) return Skip("超出安全范围");
#if DEBUG
            var unadjusted = applied;
#endif
            if (Compensation != default && (bone.Index == support ? Compensation.Spine : dedicated && !Compensation.Spine))
            {
                var adjusted = Compensation.Compensate(applied, facing, Keep);
                if (!adjusted.Valid) return Skip("膨起补偿异常");
                applied = adjusted;
            }
#if DEBUG
            if (Tracing && (i == 0 || bone.Index == support || bone.Index == lower))
            {
                var trace = new BellyTrace.Bone(raw, start, unadjusted, applied, null, null, i == 0 ? rest : bone.Index == lower ? lowerRest : spineRest);
                if (i == 0) TraceMain = trace;
                else if (bone.Index == lower) TraceLower = trace;
                else TraceSpine = trace;
            }
#endif
            next[i] = new(start, applied, applied);
        }
        for (int i = 0; i < bones.Count; i++)
        {
            bones[i].Frame = next[i];
            if (next[i].Applied != Read(pose, bones[i].Index))
                Write(pose, bones[i].Index, next[i].Applied);
        }
#if DEBUG
        if (Tracing)
        {
            if (TraceMain is { } main) TraceMain = main with { Readback = Read(pose, bones[0].Index) };
            if (lower >= 0 && TraceLower is { } y) TraceLower = y with { Readback = Read(pose, lower) };
            if (TraceSpine is { } spine) TraceSpine = spine with { Readback = Read(pose, support) };
        }
#endif
        Pending = true;
        Frames++;
        if (Restored > 0) Recoveries++;
        Result = Restored > 0 ? "已恢复残留并应用" : "已应用";
        return true;
    }

    private bool Skip(string reason)
    {
        Result = reason;
        ResetPulse();
        Skips++;
        return false;
    }

    internal void Capture(nint player)
    {
        var pose = Resolve(player, false);
        BellyFrame? belly = null, spine = null;
        if (pose != null)
        {
            foreach (var bone in bones)
            {
                var final = Read(pose, bone.Index);
#if DEBUG
                if (Tracing)
                {
                    if (bone == bones[0] && TraceMain is { } m) TraceMain = m with { Returned = final };
                    if (bone.Index == lower && TraceLower is { } y) TraceLower = y with { Returned = final };
                    if (bone.Index == support && TraceSpine is { } sp) TraceSpine = sp with { Returned = final };
                }
#endif
                if (!final.Valid) continue;
                bone.Frame = bone.Frame with { Final = final };
                if (dedicated && bone == bones[0]) belly = bone.Frame;
                if (bone.Index == support) spine = bone.Frame;
            }
        }
        if ((Keep < 1 || ObserveOnly) && Pending)
            Pulses.Record(Environment.TickCount64, belly, rest, facing, spine, spineRest);
    }

    internal void Restore(nint player)
    {
        var pose = Resolve(player, false);
        if (pose == null || !Pending) return;
        foreach (var bone in bones)
        {
            var current = Read(pose, bone.Index);
            var value = bone.Frame.Recover(current, out var restored);
            if (restored > 0 && value.Valid) Write(pose, bone.Index, value);
        }
        Clear();
    }
}
