using System;
using System.Collections.Generic;
using System.Numerics;
using Corruption.Core;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace Corruption.Game;

internal sealed unsafe class BellyRig
{
    private readonly record struct Identity(nint Body, nint Skeleton, nint Pose, nint Rig, nint Bones, nint Names, int Count);
    private Identity identity;
    private sealed class Bone(int index)
    {
        public readonly int Index = index;
        public BellyFrame Frame;
    }
    private readonly List<Bone> bones = [];
    private Quaternion rest, hipRest;
    private int hips;
    private bool dedicated;
    private BellyMode boundMode;
    private bool boundCompatible;
    internal bool Compatible { get; set; }
    internal BellyTuning Tuning { get; set; } = BellyTuning.Default;
    internal BellyMode Mode { get; set; }
    internal bool Bound => identity != default;
    internal bool HasBulge { get; private set; }
    internal bool HasSpine { get; private set; }
    internal string Result { get; private set; } = "";
    internal string Name => bones.Count == 0 ? "无" : dedicated ? "nf_bulge_a" : "j_sebo_a";
    internal int Count => bones.Count;
    internal BellyFrame? Sample => Pending ? bones[0].Frame : null;
    internal bool Pending { get; private set; }
    internal int Frames, Recoveries, Skips;
    internal int Restored { get; private set; }
    internal BellyPose Current { get; private set; }

    internal void Clear()
    {
        identity = default;
        HasBulge = HasSpine = false;
        bones.Clear();
        Pending = false;
        Restored = 0;
    }

    private hkaPose* Resolve(nint player, bool bind)
    {
        var me = Plugin.ObjectTable.LocalPlayer;
        if (me == null || me.Address != player || PoseReader.ExclusionOf(me) != Exclusion.None) return null;
        var body = (CharacterBase*)((Character*)player)->DrawObject;
        if (body == null || body->GetObjectType() != ObjectType.CharacterBase ||
            body->GetModelType() != CharacterBase.ModelType.Human) return null;
        var skeleton = body->Skeleton;
        if (skeleton == null || skeleton->PartialSkeletonCount == 0 || skeleton->PartialSkeletons == null) return null;
        var pose = skeleton->PartialSkeletons[0].GetHavokPose(0);
        if (pose == null || pose->Skeleton == null || pose->ModelInSync == 0) return null;
        var rig = pose->Skeleton;
        int count = rig->Bones.Length;
        if (count is <= 0 or > 4096 || rig->Bones.Data == null || rig->ReferencePose.Data == null ||
            rig->ParentIndices.Data == null || pose->ModelPose.Data == null || pose->LocalPose.Data == null ||
            pose->BoneFlags.Data == null || pose->LocalPose.Length < count ||
            pose->ModelPose.Length < count || rig->ReferencePose.Length < count ||
            rig->ParentIndices.Length < count || pose->BoneFlags.Length < count) return null;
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

    private static Quaternion Rest(hkaSkeleton* rig, int index)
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
        int belly = -1, spine = -1;
        hips = -1;
        for (int i = 0; i < count; i++)
        {
            switch (rig->Bones[i].Name.String)
            {
                case "nf_bulge_a": belly = i; break;
                case "j_kosi": hips = i; break;
                case "j_sebo_a": spine = i; break;
            }
        }
        HasBulge = belly >= 0 && hips >= 0;
        HasSpine = spine >= 0;
        var selected = BellyShape.Select(Mode, HasBulge && (Mode != BellyMode.Auto || Compatible), HasSpine);
        if (selected == null) return;
        dedicated = selected == BellyMode.Bulge;
        int root = dedicated ? belly : spine;
        rest = Rest(rig, root);
        if (!(rest.LengthSquared() > .99f)) return;
        if (hips >= 0)
        {
            hipRest = Rest(rig, hips);
            if (!(hipRest.LengthSquared() > .99f)) return;
        }
        bones.Add(new(root));
        if (!dedicated) return;
        // Some garments use child copies of the bulge bone. Never propagate the spine fallback.
        for (var i = root + 1; i < count; i++)
        {
            var parent = rig->ParentIndices[i];
            if (parent < root || !bones.Exists(b => b.Index == parent)) continue;
            if (bones.Count >= 32) { bones.Clear(); return; }
            bones.Add(new(i));
        }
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
        if (boundMode != Mode || (Mode == BellyMode.Auto && boundCompatible != Compatible))
        {
            if (Pending) Restore(player);
            if (Pending) return Skip("等待旧骨骼可恢复");
            Clear();
            boundMode = Mode;
            boundCompatible = Compatible;
        }
        var pose = Resolve(player, true);
        if (pose == null) return Skip(identity == default || bones.Count != 0
            ? "等待骨架同步"
            : Mode switch
            {
                BellyMode.Bulge => "缺少 nf_bulge_a 或 j_kosi，未回退",
                BellyMode.Spine => "缺少 j_sebo_a，未回退",
                _ => "没有可用的腹部骨骼",
            });
        var growth = BellyShape.Growth(rest, dedicated, progress, Tuning.Size);
        var move = Vector3.Zero;
        if (hips >= 0)
        {
            var q = pose->ModelPose[hips].Rotation;
            var facing = Quaternion.Normalize(new Quaternion(q.X,q.Y,q.Z,q.W) * Quaternion.Inverse(hipRest));
            move = BellyShape.Offset(facing, progress, dedicated, Tuning);
        }
        Current = Read(pose, bones[0].Index);
        Restored = 0;
        // Validate the entire set before committing any change.
        Span<BellyFrame> next = stackalloc BellyFrame[bones.Count];
        for (int i = 0; i < bones.Count; i++)
        {
            var bone = bones[i];
            var start = Read(pose, bone.Index);
            if (!start.Valid) return Skip("姿势异常");
            if (Pending)
            {
                start = bone.Frame.Recover(start, out var restored);
                Restored += restored;
                if (!bone.Frame.Plausible(start))
                    return Skip("缩放来源不明，等待骨骼刷新");
            }
            if (!BellyShape.TryApply(start, growth, move, out var applied)) return Skip("超出安全范围");
            next[i] = new(start, applied, applied);
        }
        for (int i = 0; i < bones.Count; i++)
        {
            bones[i].Frame = next[i];
            Write(pose, bones[i].Index, next[i].Applied);
        }
        Pending = true;
        Frames++;
        if (Restored > 0) Recoveries++;
        Result = Restored > 0 ? "已恢复残留并应用" : "已应用";
        return true;
    }

    private bool Skip(string reason)
    {
        Result = reason;
        Skips++;
        return false;
    }

    internal void Capture(nint player)
    {
        var pose = Resolve(player, false);
        if (pose == null) return;
        foreach (var bone in bones)
        {
            var final = Read(pose, bone.Index);
            if (final.Valid) bone.Frame = bone.Frame with { Final = final };
        }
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
