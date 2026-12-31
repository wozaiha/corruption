using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Ape;
using Ape.Game;

namespace Corruption.Game;

// Keep the two spots together. Comparing a skin point to a bone origin biases the nearer side.
internal sealed class OpeningFit
{
    private static CharacterCapture? capture;
    private readonly LivePose pose = new();
    private Task<BodyMeasures>? work;
    private BodyMeasures? body;
    private int[]? needed;
    private ulong signature;
    private nint actor;
    private long checkAt;
    private bool obsolete;
    internal string Source { get; private set; } = "骨骼";
    internal bool Pending => work != null;

    internal void Apply(nint player, Dictionary<string, Vector3> positions)
    {
        var now = Environment.TickCount64;
        Source = "骨骼";
        try
        {
            capture ??= new(Plugin.PluginInterface, Plugin.DataManager, Plugin.Log);
            if (actor != player || now >= checkAt || work?.IsCompleted == true)
            {
                var current = capture.Signature(player);
                if (actor != player || signature != current)
                {
                    actor = player;
                    signature = current;
                    body = null;
                    needed = null;
                    if (work != null) obsolete = true;
                }
                checkAt = now + 500;
                if (work is { IsCompleted: true } completed)
                {
                    work = null;
                    if (obsolete) _ = completed.Exception;
                    else
                    {
                        body = completed.GetAwaiter().GetResult();
                        if (body.Parts.Front is { } front && body.Parts.Rear is { } rear)
                            needed = BodyMeasures.NeededBy(front.Spot, rear.Spot);
                    }
                }
                if (body == null && work == null && signature != 0 && capture.Copy(player) is { } input)
                {
                    obsolete = false;
                    var reader = capture.Reader;
                    work = Task.Run(() => reader.Measure(input));
                }
            }
            if (work != null) Source = "骨骼（拟合中）";
            if (needed == null || body == null || !capture.Pose(player, body, pose, needed)) return;
            Vector3 World(BodySpot spot) => Vector3.Transform(spot.At(pose.Bones).At, pose.World);
            var a = World(body.Parts.Front!.Spot);
            var b = World(body.Parts.Rear!.Spot);
            if (!positions.TryGetValue("iv_omanko", out var frontBone) || !positions.TryGetValue("iv_koumon", out var rearBone)
                || !(Vector3.Distance(a, frontBone) < .15f && Vector3.Distance(b, rearBone) < .15f)) return;
            positions["iv_omanko"] = a;
            positions["iv_koumon"] = b;
            Source = $"Ape 蒙皮 · 间距 {Vector3.Distance(a, b) * 1000:0.0} mm";
        }
        catch (Exception ex)
        {
            body = null;
            needed = null;
            checkAt = now + 5000;
            Plugin.Log.Warning(ex, "Opening fit unavailable, using bones");
        }
    }
}
