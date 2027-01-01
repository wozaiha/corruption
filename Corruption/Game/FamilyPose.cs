using System;
using System.Collections.Generic;
using System.Numerics;
using Corruption.Core;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace Corruption.Game;

// Adapted from upstream BellyPose. Work on model-space copies after belly growth so the
// whole fitted shape follows the hips. Re-resolve every native address across render calls.
internal sealed unsafe class FamilyPose(IPlayerCharacter actor)
{
    internal readonly int Index = actor.ObjectIndex;
    private readonly uint id = actor.EntityId;
    private readonly nint address = actor.Address;
    internal bool Matches(IPlayerCharacter pc) => pc.ObjectIndex == Index && pc.Address == address && pc.EntityId == id;
    internal IPlayerCharacter? Player => Plugin.ObjectTable[Index] is IPlayerCharacter pc && Matches(pc)
        && PoseReader.ExclusionOf(pc) == Exclusion.None ? pc : null;

    internal float Weight;
    internal bool Wanted;
    internal bool Pending { get; private set; }
    private Vector3 lastPosition = actor.Position;
    private readonly Part?[] parts = new Part?[64];
    private int hips, upper, fore, hand, knuckle;
    private Quaternion rest;
    private readonly LegSet[] legs = [new(), new()];
    private int[] fromUpper = [], fromFore = [];

    internal bool Still(Vector3 position)
    {
        var still = Vector3.DistanceSquared(position, lastPosition) < 1e-6f;
        lastPosition = position;
        return still;
    }

    private sealed class Part(hkaPose* pose)
    {
        private readonly nint identity = (nint)pose;
        private readonly nint rig = (nint)pose->Skeleton;
        private readonly nint names = (nint)pose->Skeleton->Bones.Data;
        private readonly nint buffer = (nint)pose->ModelPose.Data;
        private readonly PoseMotion[] original = new PoseMotion[pose->Skeleton->Bones.Length];
        internal readonly PoseMotion[] Bones = new PoseMotion[pose->Skeleton->Bones.Length];
        private readonly PoseMotion[] final = new PoseMotion[pose->Skeleton->Bones.Length];
        internal bool Written;
        internal bool Captured;

        internal bool Same(hkaPose* current) => (nint)current == identity && (nint)current->Skeleton == rig
            && (nint)current->Skeleton->Bones.Data == names && (nint)current->ModelPose.Data == buffer
            && current->Skeleton->Bones.Length == Bones.Length;

        private static PoseMotion Read(hkQsTransformf b) => new(new(b.Translation.X, b.Translation.Y, b.Translation.Z),
            new(b.Rotation.X, b.Rotation.Y, b.Rotation.Z, b.Rotation.W));

        private static void Write(hkaPose* current, int i, PoseMotion motion)
        {
            var b = current->AccessBoneModelSpace(i, hkaPose.PropagateOrNot.DontPropagate);
            if (b == null) return;
            b->Translation.X = motion.Position.X;
            b->Translation.Y = motion.Position.Y;
            b->Translation.Z = motion.Position.Z;
            b->Rotation.X = motion.Rotation.X;
            b->Rotation.Y = motion.Rotation.Y;
            b->Rotation.Z = motion.Rotation.Z;
            b->Rotation.W = motion.Rotation.W;
        }

        internal void Load(hkaPose* current)
        {
            for (int i = 0; i < Bones.Length; ++i) original[i] = Bones[i] = Read(current->ModelPose[i]);
        }

        internal void Apply(hkaPose* current)
        {
            for (int i = 0; i < Bones.Length; ++i)
            {
                if (Bones[i] == original[i] || !Bones[i].Valid || !original[i].Valid) continue;
                final[i] = Bones[i];
                Written = true;
                Write(current, i, Bones[i]);
            }
        }

        internal void Finish(hkaPose* current, bool restore)
        {
            for (int i = 0; i < Bones.Length; ++i)
            {
                if (Bones[i] == original[i] || !Bones[i].Valid || !original[i].Valid) continue;
                var value = Read(current->ModelPose[i]);
                if (!restore) final[i] = value;
                else
                {
                    var recovered = value.Recover(original[i], Bones[i], final[i]);
                    if (recovered != value && recovered.Valid) Write(current, i, recovered);
                }
            }
            if (restore) Written = Captured = false;
            else Captured = true;
        }
    }

    private Skeleton* Resolve()
    {
        if (Player == null) return null;
        var body = (CharacterBase*)((Character*)address)->DrawObject;
        if (body == null || body->GetObjectType() != ObjectType.CharacterBase ||
            body->GetModelType() != CharacterBase.ModelType.Human) return null;
        var skeleton = body->Skeleton;
        return skeleton != null && skeleton->PartialSkeletons != null &&
            skeleton->PartialSkeletonCount is > 0 and <= 64 ? skeleton : null;
    }

    internal void Finish(bool restore)
    {
        if (!Pending) return;
        var skeleton = Resolve();
        if (restore) Pending = false;
        for (int p = 0; p < parts.Length; ++p)
        {
            var part = parts[p];
            if (part == null || !part.Written || (!restore && part.Captured)) continue;
            if (skeleton == null || p >= skeleton->PartialSkeletonCount) { parts[p] = null; continue; }
            var pose = skeleton->PartialSkeletons[p].GetHavokPose(0);
            if (pose == null || pose->Skeleton == null || !part.Same(pose)) { parts[p] = null; continue; }
            if (!BellyRig.Usable(pose)) { Pending = true; continue; }
            part.Finish(pose, restore);
        }
    }

    internal bool Apply(float elapsed, float reach)
    {
        if (Pending) return false;
        var skeleton = Resolve();
        if (skeleton == null) return false;
        var main = skeleton->PartialSkeletons[0].GetHavokPose(0);
        if (!BellyRig.Usable(main)) return false;
        if (parts[0] is not { } body || !body.Same(main))
        {
            Array.Clear(parts);
            parts[0] = body = new(main);
            Bind(main->Skeleton);
        }
        if (hips < 0) return false;
        body.Load(main);
        var bones = body.Bones;
        if (!bones[hips].Valid) return false;
        if (Weight > 0)
        {
            var w = LabourLie.Ease(Weight);
            var pivot = bones[hips].Position;
            var shape = LieShape.Default;
            var to = LabourLie.HipsAt(shape, pivot, w);
            var turn = LabourLie.Tilt(shape, w);
            for (int i = 1; i < bones.Length; i++) bones[i] = bones[i].Turn(pivot, to, turn);
            foreach (var leg in legs) Bend(bones, leg, shape, w, to);
            for (int p = 1; p < skeleton->PartialSkeletonCount; ++p)
            {
                var pose = skeleton->PartialSkeletons[p].GetHavokPose(0);
                if (!BellyRig.Usable(pose)) continue;
                if (parts[p] is not { } part || !part.Same(pose)) parts[p] = part = new(pose);
                part.Load(pose);
                for (int i = 0; i < part.Bones.Length; ++i) part.Bones[i] = part.Bones[i].Turn(pivot, to, turn);
                part.Apply(pose);
                Pending |= part.Written;
            }
        }
        else if (!Rub(bones, elapsed, reach)) return false;
        body.Apply(main);
        Pending |= body.Written;
        return Pending;
    }

    private bool Rub(PoseMotion[] bones, float elapsed, float reach)
    {
        if (upper < 0 || fore < 0 || hand < 0 || !bones[upper].Valid || !bones[fore].Valid || !bones[hand].Valid) return false;
        var lean = Quaternion.Normalize(bones[hips].Rotation * Quaternion.Inverse(rest));
        var right = Vector3.Transform(Vector3.UnitX, lean);
        var up = Vector3.Transform(Vector3.UnitY, lean);
        var forward = Vector3.Transform(Vector3.UnitZ, lean);
        var shape = RubShape.Default with { Forward = reach };
        var target = BellyRub.HandAt(shape, bones[hips].Position, forward, up, right, 0, elapsed);
        if (!float.IsFinite(target.LengthSquared())) return false;
        var shoulder = bones[upper].Position;
        var elbow = bones[fore].Position;
        var wrist = bones[hand].Position;
        var side = Vector3.Dot(shoulder - bones[hips].Position, right) < 0 ? -1 : 1;
        var pole = right * side - up * .6f - forward * .2f;
        var upperLength = Vector3.Distance(shoulder, elbow);
        var foreLength = Vector3.Distance(elbow, wrist);
        if (upperLength < .001f || foreLength < .001f) return false;
        if (knuckle >= 0 && bones[knuckle].Valid)
            target = BellyRub.WristTarget(target, right, shoulder, elbow, wrist, bones[knuckle].Position, pole);
        var bent = BellyRub.Elbow(shoulder, target, upperLength, foreLength, pole);
        var weight = BellyRub.Weight(elapsed);
        Turn(bones, fromUpper, shoulder, LabourLie.Part(LabourLie.FromTo(elbow - shoulder, bent - shoulder), weight));
        elbow = bones[fore].Position;
        Turn(bones, fromFore, elbow, LabourLie.Part(LabourLie.FromTo(bones[hand].Position - elbow, target - elbow), weight));
        return true;
    }

    private static void Turn(PoseMotion[] bones, int[] indices, Vector3 pivot, Quaternion turn)
    {
        foreach (var index in indices) bones[index] = bones[index].Turn(pivot, pivot, turn);
    }

    /// One leg's bones, each with everything that hangs off it, itself first.
    private sealed class LegSet
    {
        public int Thigh = -1, Knee = -1, Foot = -1, Toes = -1;
        public int[] FromThigh = [], FromKnee = [], FromFoot = [];
    }

    private static void Bend(PoseMotion[] pose, LegSet leg, LieShape shape, float weight, Vector3 hipsAt)
    {
        if (leg.Thigh < 0 || leg.Knee < 0 || leg.Foot < 0) return;
        var hip = pose[leg.Thigh].Position;
        var knee = pose[leg.Knee].Position;
        var side = hip.X - hipsAt.X;
        if (MathF.Abs(side) < 1e-4f) return;
        Turn(pose, leg.FromThigh, hip, LabourLie.Part(LabourLie.FromTo(knee - hip, LabourLie.ThighDirection(shape, side)), weight));

        knee = pose[leg.Knee].Position;
        var ankle = pose[leg.Foot].Position;
        var shin = LabourLie.ShinDirection(knee - hip, knee.Y, Vector3.Distance(knee, ankle), shape.AnkleHeight);
        Turn(pose, leg.FromKnee, knee, LabourLie.Part(LabourLie.FromTo(ankle - knee, shin), weight));

        if (leg.Toes < 0) return;
        ankle = pose[leg.Foot].Position;
        var toes = pose[leg.Toes].Position;
        if (LabourLie.Flat(toes - ankle) is { } flat)
            Turn(pose, leg.FromFoot, ankle, LabourLie.Part(LabourLie.FromTo(toes - ankle, flat), weight));
    }

    private void Bind(hkaSkeleton* skeleton)
    {
        hips = upper = fore = hand = knuckle = -1;
        legs[0] = new();
        legs[1] = new();
        var count = skeleton->Bones.Length;
        for (int i = 0; i < count; i++)
        {
            var name = skeleton->Bones[i].Name.String;
            if (name == LabourLie.Hips) hips = i;
            else if (name == BellyRub.UpperArm) upper = i;
            else if (name == BellyRub.Forearm) fore = i;
            else if (name == BellyRub.Hand) hand = i;
            else if (name == "j_naka_a_r") knuckle = i;
            for (int side = 0; side < 2; side++)
            {
                if (name == LabourLie.Thighs[side]) legs[side].Thigh = i;
                else if (name == LabourLie.Knees[side]) legs[side].Knee = i;
                else if (name == LabourLie.Feet[side]) legs[side].Foot = i;
                else if (name == LabourLie.Toes[side]) legs[side].Toes = i;
            }
        }
        rest = BellyRig.Rest(skeleton, hips);
        fromUpper = Below(skeleton, count, upper);
        fromFore = Below(skeleton, count, fore);
        foreach (var leg in legs)
        {
            leg.FromThigh = Below(skeleton, count, leg.Thigh);
            leg.FromKnee = Below(skeleton, count, leg.Knee);
            leg.FromFoot = Below(skeleton, count, leg.Foot);
        }
    }

    /// A bone and everything that hangs off it. A parent always comes before its children.
    private static int[] Below(hkaSkeleton* skeleton, int count, int top)
    {
        if (top < 0) return [];
        var under = new bool[count];
        var list = new List<int>();
        for (var i = top; i < count; i++)
        {
            var parent = skeleton->ParentIndices[i];
            under[i] = i == top || (parent >= 0 && parent < count && under[parent]);
            if (under[i]) list.Add(i);
        }
        return [.. list];
    }
}
