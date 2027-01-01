using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Corruption.Core;

namespace Corruption.Bridges;

// WRITE reflection: SlappyGrabby c27d43eb, CumKeep/KeptStore, FillLevels.
// Only the consenting local owner. Never edit a pair's snapshot or call global cleanup.
internal sealed class SlappyClean : IDisposable
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    private object? source;
    private Action<double>? callback;
    private readonly object gate = new();
    private CleanResult? result;
    internal float Removed { get; private set; }
    internal float Remaining { get; private set; }

    internal CleanResult? Result
    {
        get { lock (gate) return result; }
    }

    internal void Start(object? handler, uint owner, nint self, CleanTag ask, bool canFill)
    {
        lock (gate)
        {
            Removed = Remaining = 0;
            result = CleanResult.Unavailable;
            if (owner is 0 or 0xe0000000 || self == 0 || handler == null || ask.Inside && !canFill) return;
            try
            {
                if (SlappyShotReflection.Fluid(handler) is not { } fluid) return;
                var type = fluid.GetType();
                if (type.GetMethod("remove_BeforeDraw", Instance) == null) return;
                var until = Environment.TickCount64 + 1500;
                void Run(double _)
                {
                    lock (gate)
                    {
                        if (callback != Run || result != null) return;
                        result = CleanResult.Unavailable;
                        try
                        {
                            if (Environment.TickCount64 > until || DateTime.UtcNow >= ask.Until ||
                                Plugin.ClientState.IsGPosing || Plugin.ObjectTable.LocalPlayer is not { } me ||
                                me.Address != self || me.EntityId != owner) return;
                            result = ask.Inside ? Drain(handler, ask.Part == CleanPart.Front ? 0 : 1)
                                : Remove(fluid, owner, self, ask.Part);
                        }
                        catch (Exception) { /* Never propagate a layout change into Slappy's update. */ }
                    }
                }
                callback = Run;
                source = fluid;
                type.GetMethod("add_BeforeDraw", Instance)!.Invoke(fluid, [callback]);
                result = null;
            }
            catch (Exception) { result = CleanResult.Unavailable; }
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            try { source?.GetType().GetMethod("remove_BeforeDraw", Instance)?.Invoke(source, [callback]); }
            catch (Exception) { /* Plugin unloaded. */ }
            source = null;
            callback = null;
            result = null;
        }
    }

    private static object Field(object obj, string name) => obj.GetType().GetField(name, Instance)!.GetValue(obj)!;
    private static object Property(object obj, string name) => obj.GetType().GetProperty(name, Instance)!.GetValue(obj)!;

    private CleanResult Drain(object handler, int spot)
    {
        var hearts = SlappyShotReflection.Capture(handler, "GrabbySlappy.ClimaxHearts")!;
        var flood = SlappyShotReflection.Capture(hearts, "GrabbySlappy.Flood")!;
        var levels = Property(flood, "Levels");
        if (levels.GetType().FullName != "GrabbySlappy.FillLevels" || Property(levels, "Active") is not -1
            || Field(levels, "spill") is not float[] { Length: 2 } spill || spill[spot] != 0
            || Field(levels, "level") is not float[] { Length: 2 } amounts) return CleanResult.Unavailable;
        var before = amounts[spot];
        if (!float.IsFinite(before) || before <= 0) return CleanResult.Empty;
        if (before <= 50) levels.GetType().GetMethod("ClearSpot", Instance)!.Invoke(levels, [spot]);
        else amounts[spot] = before - 50;
        Remaining = amounts[spot];
        Removed = before - Remaining;
        return Removed > 0 ? CleanResult.Done : CleanResult.Unavailable;
    }

    private CleanResult Remove(object fluid, uint owner, nint self, CleanPart part)
    {
        var type = fluid.GetType();
        var group = type.GetMethod("PiecesOn", Instance)!.Invoke(fluid, [owner]);
        if (group == null) return CleanResult.Empty;
        if ((uint)Property(group, "Owner") != owner || Property(group, "SentVersion") is not 0) return CleanResult.Unavailable;
        var skin = type.Assembly.GetType("GrabbySlappy.SkinLibrary")!.GetMethod("Skin", Static)!.Invoke(null, [self]);
        if (skin == null) return CleanResult.Unavailable;
        var read = (int)Field(skin, "Read");
        var vertices = (IList)Field(skin, "Vertices");
        var names = (List<string>)Field(skin, "BoneNames");
        bool Matches(object point)
        {
            var index = (int)Field(point, "Vertex");
            if ((uint)index >= vertices.Count) return false;
            var vertex = vertices[index]!;
            var weights = (float[])Field(vertex, "Weights");
            var bone = names[((int[])Field(vertex, "Bones"))[Array.IndexOf(weights, weights.Max())]];
            var forward = ((Vector3)Field(vertex, "RestNormal")).Z;
            var region = SlappyRegions.Region(bone, (bool)Field(vertex, "OwnSkin"), forward);
            return part switch
            {
                CleanPart.Face => region == SkinRegion.Face,
                CleanPart.Arms => region is SkinRegion.LeftArm or SkinRegion.RightArm,
                CleanPart.Legs => region is SkinRegion.LeftLeg or SkinRegion.RightLeg,
                CleanPart.Butt => bone.StartsWith("j_kosi") && forward < 0,
                CleanPart.Back => bone.StartsWith("j_sebo") && forward < 0,
                CleanPart.Chest => forward > 0 && (bone.StartsWith("j_mune") || bone is "j_sebo_b" or "j_sebo_c"),
                CleanPart.Belly => forward > 0 && (bone is "j_sebo_a" or "j_kosi" or "nf_bulge_a" || bone.Contains("fukubu")),
                _ => false
            };
        }
        var selected = new List<(object Piece, int Order, int Score)>();
        bool Current(object piece) => Property(piece, "OnSelf") is true && (int)Field(piece, "Read") == read;
        foreach (object blob in (IList)Property(group, "Blobs"))
            if (Current(blob) && Field(blob, "OnSkin") is true && Matches(blob)) selected.Add((blob, (int)Field(blob, "Nth"), 1));
        foreach (object strand in (IList)Property(group, "Strands"))
        {
            if (!Current(strand)) continue;
            // Slappy stores the strand as one piece, even across multiple regions.
            foreach (object point in (Array)Field(strand, "P"))
                if (Field(point, "State") is 2 && Matches(point))
                {
                    selected.Add((strand, (int)Field(strand, "Nth"), 4));
                    break;
                }
        }
        if (selected.Count == 0) return CleanResult.Empty;
        var store = Field(fluid, "store");
        var take = store.GetType().GetMethod("Take", Instance)!;
        var key = group.GetType().GetMethod("On", Static)!.Invoke(null, [owner]);
        // Nth is shared by blobs and strands within one owner. Count only confirmed removals.
        selected.Sort(static (a, b) => b.Order.CompareTo(a.Order));
        Remaining = selected.Sum(item => item.Score);
        foreach (var item in selected)
        {
            var before = (int)Property(group, "Count");
            take.Invoke(store, [key, item.Piece]);
            if ((int)Property(group, "Count") >= before) continue;
            Removed += item.Score;
            Remaining -= item.Score;
            if (Removed >= 50) break; // Never split the final strand (up to 53 points).
        }
        return Removed > 0 ? CleanResult.Done : CleanResult.Unavailable;
    }
}
