using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Corruption.Core;

namespace Corruption.Bridges;

// Read-only, SlappyGrabby c27d43eb: CumKeepSync, SkinLibrary, SkinReading, KeptAnchors.
// Decode published pages into private copies, never walk the live KeptGroup or mutate Slappy's mesh.
internal sealed class SlappyRegions
{
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    private WeakReference<object>? previous;
    private int reading;
    private SkinCoverage cached;

    internal SkinCoverage Read(object snapshot, nint self, SkinCoverage counts)
    {
        if (self == 0 || counts.Score == 0) return counts;
        try
        {
            var assembly = snapshot.GetType().Assembly;
            var library = assembly.GetType("GrabbySlappy.SkinLibrary")!;
            var cloud = library.GetMethod("Skin", Static)!.Invoke(null, [self]);
            if (cloud == null || Field(cloud, "Read") is not int read) return counts;
            if (read == reading && previous != null && previous.TryGetTarget(out var old) && ReferenceEquals(old, snapshot))
                return cached;
            // KeptPlace normally uses a prebuilt filter. Do not initialize Slappy's lazy cache ourselves.
            if (Field(cloud, "GenitalBone") is not bool[]) return counts;
            var decode = assembly.GetType("GrabbySlappy.KeptSyncBytes")!.GetMethod("KeptSyncRead", Static)!;
            var args = decode.GetParameters();
            var blobs = (IList)Activator.CreateInstance(args[2].ParameterType)!;
            var strands = (IList)Activator.CreateInstance(args[3].ParameterType)!;
            var pages = (string[])Field(snapshot, "Pages");
            var looks = (string[][])Field(snapshot, "Looks");
            if (pages.Length > 24 || pages.Length != looks.Length) return counts;
            for (int i = 0; i < pages.Length; i++)
            {
                if (pages[i].Length > 2400 || decode.Invoke(null, [Convert.FromBase64String(pages[i]), looks[i], blobs, strands, null, null]) is not true)
                    return counts;
            }
            if (blobs.Count != counts.Blobs || strands.Count != counts.Strands) return counts;
            var place = assembly.GetType("GrabbySlappy.KeptAnchors")!.GetMethod("KeptPlace", Static)!;
            var vertices = (IList)Field(cloud, "Vertices");
            var names = (List<string>)Field(cloud, "BoneNames");
            var regions = SkinRegion.None;
            int face = 0;
            foreach (object blob in blobs)
                if (Locate(blob) == SkinRegion.Face) face++;
            foreach (object strand in strands)
            {
                int attached = 0, onFace = 0;
                foreach (object point in (Array)Field(strand, "P"))
                {
                    if (Field(point, "State") is not 2) continue;
                    attached++;
                    if (Locate(point) == SkinRegion.Face) onFace++;
                }
                // A strand is worth four in total, even when several nodes touch the same region.
                if (attached > 0) face += (4 * onFace + attached / 2) / attached;
            }
            reading = read;
            previous = new(snapshot);
            return cached = counts with { Regions = regions, Face = face };

            SkinRegion Locate(object piece)
            {
                var anchor = Field(piece, "Anchor");
                if (place.Invoke(null, [cloud, anchor, false]) is not int index || index < 0) return SkinRegion.None;
                var closest = vertices[index]!;
                var skin = (bool)Field(closest, "OwnSkin");
                var normal = (Vector3)Field(closest, "RestNormal");
                var bones = (int[])Field(closest, "Bones");
                var weights = (float[])Field(closest, "Weights");
                var region = Region(names[bones[Array.IndexOf(weights, weights.Max())]], skin, normal.Z);
                regions |= region;
                return region;
            }
        }
        catch (Exception) { return counts; } // Unknown layout: total still usable, region achievements unavailable.
    }

    private static object Field(object o, string name) => o.GetType().GetField(name)!.GetValue(o)!;
    internal static SkinRegion Region(string bone, bool skin, float forward)
    {
        if (bone.StartsWith("j_f_") || bone.StartsWith("j_kao") || bone.StartsWith("j_ago"))
            return skin && forward > 0 ? SkinRegion.Face : SkinRegion.None;
        var left = bone.EndsWith("_l");
        if (left || bone.EndsWith("_r"))
        {
            if (bone.StartsWith("j_ude") || bone.StartsWith("j_hiji") || bone.StartsWith("j_te_"))
                return left ? SkinRegion.LeftArm : SkinRegion.RightArm;
            if (bone.StartsWith("j_asi") || bone.StartsWith("j_hiza"))
                return left ? SkinRegion.LeftLeg : SkinRegion.RightLeg;
        }
        return bone.StartsWith("j_sebo") || bone.StartsWith("j_kosi") || bone.StartsWith("j_mune") ||
            bone.Contains("fukubu") ? SkinRegion.Torso : SkinRegion.None;
    }
}
