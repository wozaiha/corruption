using System;
using System.Threading.Tasks;
using Ape;
using Ape.Game;
using Corruption.Core;

namespace Corruption.Game;

/// Copy on the framework thread. Workers only see managed snapshots, never game pointers.
internal sealed class BellyOutfit
{
    private CharacterCapture? capture;
    private Task<BellyCoverage>? reading;
    private ulong signature;
    private long nextCheck;
    private bool obsolete;
    internal BellyCoverage? Coverage { get; private set; }
    internal string Status { get; private set; } = "尚未检测";

    internal void Reset()
    {
        obsolete = true;
        signature = 0;
        Coverage = null;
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
                Coverage = null;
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
                    Coverage = completed.GetAwaiter().GetResult();
                    Status = Coverage.Value.Reason;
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
            Coverage = null;
            Status = $"模型读取失败 · {ex.GetType().Name}";
            nextCheck = now + 5000;
            Plugin.Log.Warning(ex, "Belly outfit inspection failed");
        }
    }

    private static BellyCoverage Inspect(BodyReader reader, CharacterInput copy)
    {
        var partials = new CapturedPartial[copy.Skeletons.Length];
        for (int i = 0; i < partials.Length; i++) partials[i] = new(i, copy.Skeletons[i]);
        var slots = new ModelSlot[copy.Models.Length];
        for (int i = 0; i < slots.Length; i++) slots[i] = new(i, copy.Models[i]);
        var outfit = reader.Open(new OutfitInput(copy.Race, partials, slots, copy.RaceFile));
        var follows = new bool[outfit.Bones.Length];
        for (int i = 0; i < follows.Length; i++)
            follows[i] = outfit.Bones.Span[i].Name.EndsWith("nf_bulge_a", StringComparison.Ordinal);
        if (!Array.Exists(follows, static b => b)) return default;
        var grid = new BellyGrid();
        foreach (var slot in outfit.Slots.Span)
        {
            if (slot.Input.Hidden) continue;
            if (slot.Model == null) throw new InvalidOperationException("Visible model unavailable");
            foreach (var mesh in slot.Meshes.Span)
            {
                if (mesh.Drawn.Hidden || mesh.Source.Slots == 0) continue;
                foreach (var vertex in mesh.Vertices.Span)
                {
                    if (vertex.Count == 0) continue;
                    var weight = 0f;
                    foreach (var link in mesh.Influences.Span.Slice(vertex.FirstInfluence, vertex.Count))
                        if (follows[link.Bone]) weight += link.Weight;
                    grid.Add(vertex.Rest, weight);
                }
                grid.FinishMesh(BellyGrid.IsSkin(mesh.Source.Material));
            }
        }
        return grid.Measure();
    }
}
