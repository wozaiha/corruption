using System;
using System.Threading.Tasks;
using Ape;
using Ape.Game;
using Corruption.Core;

namespace Corruption.Game;

/// Copy on the framework thread. Workers only see managed snapshots, never game pointers.
internal sealed class BellyOutfit
{
    internal sealed record Analysis(BellyCoverage Coverage, BellyFit Standard, BellyFit? Special, BellyFit? Rue, BellyCoverage LowerCoverage);
    internal Analysis? Result { get; private set; }
    // Ape caches decoded models per reader. All captures run on the framework thread.
    private static CharacterCapture? capture;
    private Task<Analysis>? reading;
    private ulong signature;
    private long nextCheck;
    private bool obsolete;
    internal BellyCoverage? Coverage => Result?.Coverage;
    internal string Status { get; private set; } = "尚未检测";

    internal void Reset()
    {
        obsolete = true;
        signature = 0;
        Result = null;
        nextCheck = 0;
        Status = "等待检测";
    }

    internal void Update(nint player)
    {
        var now = Environment.TickCount64;
        if (now < nextCheck && reading?.IsCompleted != true) return;
        nextCheck = now + 500;
        try
        {
            capture ??= new(Plugin.PluginInterface, Plugin.DataManager, Plugin.Log);
            var current = capture.Signature(player);
            if (signature != current)
            {
                obsolete = true;
                Result = null;
                Status = "换装，等待检测";
                signature = current;
            }
            if (reading != null)
            {
                if (!reading.IsCompleted) return;
                var completed = reading;
                reading = null;
                if (!obsolete)
                {
                    Result = completed.GetAwaiter().GetResult();
                    Status = Result.Coverage.Reason;
                    return;
                }
                _ = completed.Exception;
            }
            if (Coverage != null) return;
            if (current == 0 || capture.Copy(player) is not { } copy)
            {
                Status = "等待模型加载";
                return;
            }
            var reader = capture.Reader;
            obsolete = false;
            Status = "正在检查皮肤与衣物";
            reading = Task.Run(() => Inspect(reader, copy));
        }
        catch (Exception ex)
        {
            Result = null;
            Status = $"模型读取失败 · {ex.GetType().Name}";
            nextCheck = now + 5000;
            Plugin.Log.Warning(ex, "Belly outfit inspection failed");
        }
    }

    private static Analysis Inspect(BodyReader reader, CharacterInput copy)
    {
        var partials = new CapturedPartial[copy.Skeletons.Length];
        for (int i = 0; i < partials.Length; i++) partials[i] = new(i, copy.Skeletons[i]);
        var slots = new ModelSlot[copy.Models.Length];
        for (int i = 0; i < slots.Length; i++) slots[i] = new(i, copy.Models[i]);
        var outfit = reader.Open(new OutfitInput(copy.Race, partials, slots, copy.RaceFile));
        int spine = -1, hip = -1, bulge = -1, lower = -1;
        var follows = new bool[outfit.Bones.Length];
        for (int i = 0; i < follows.Length; i++)
        {
            var name = outfit.Bones.Span[i].Name;
            follows[i] = name.EndsWith("nf_bulge_a", StringComparison.Ordinal);
            if (name == "j_sebo_a") spine = i;
            if (name == "j_kosi") hip = i;
            if (name == "nf_bulge_a") bulge = i;
            if (name == "ya_fukubu_phys") lower = i;
        }
        if (hip < 0 || spine < 0) throw new InvalidOperationException("Missing body joints");
        BellyJoint Joint(int index)
        {
            var rest = outfit.Rest.Span[index];
            if (!float.IsFinite(rest.At.LengthSquared()) || !(rest.Turn.LengthSquared() is > .98f and < 1.02f))
                throw new InvalidOperationException("Invalid skeleton reference");
            return new(rest.At, rest.Turn);
        }
        var fitter = new BellyFitter(Joint(hip), Joint(spine), bulge < 0 ? null : Joint(bulge));
        var grid = new BellyGrid();
        var lowerGrid = new BellyGrid();
        foreach (var slot in outfit.Slots.Span)
        {
            if (slot.Input.Hidden) continue;
            if (slot.Model == null) throw new InvalidOperationException("Visible model unavailable");
            foreach (var mesh in slot.Meshes.Span)
            {
                if (mesh.Drawn.Hidden || mesh.Source.Slots == 0) continue;
                var skin = BellyGrid.IsSkin(mesh.Source.Material);
                foreach (var vertex in mesh.Vertices.Span)
                {
                    if (vertex.Count == 0) continue;
                    float weight = 0, s = 0, h = 0, y = 0;
                    foreach (var link in mesh.Influences.Span.Slice(vertex.FirstInfluence, vertex.Count))
                    {
                        if (follows[link.Bone]) weight += link.Weight;
                        if (link.Bone == lower) y += link.Weight;
                        if (link.Bone == spine) s += link.Weight;
                        if (link.Bone == hip) h += link.Weight;
                    }
                    fitter.Add(vertex.Rest, s, h, weight, y, skin);
                    // Rue peaks near 0.098. Normalize only for coverage, never for skinning.
                    if (lower >= 0) lowerGrid.Add(vertex.Rest, y * 2.5f);
                    if (bulge >= 0) grid.Add(vertex.Rest, weight);
                }
                grid.FinishMesh(skin);
                lowerGrid.FinishMesh(skin);
            }
        }
        var coverage = grid.Measure();
        var lowerCoverage = lowerGrid.Measure();
        var rue = fitter.Identify(false, lowerCoverage.Compatible) == BellyProfile.Rue
            ? fitter.Fit(false, true) : null;
        return new(coverage, fitter.Fit(false), coverage.Compatible ? fitter.Fit(true) : null, rue, lowerCoverage);
    }
}
