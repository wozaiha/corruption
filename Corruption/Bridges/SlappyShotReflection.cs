using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using Corruption.Core;

namespace Corruption.Bridges;

// READ-ONLY REFLECTION fallback, SlappyGrabby c27d43eb, Commands.cs, ClimaxHeart.cs,
// Climax.cs (PoseClimaxShafts) and FrameTime.cs. Heart.Splash contains neither actor nor Inside.
// Copy the short-lived display records only. Never consume Slappy's queues or retain its objects.
internal sealed class SlappyShotReflection
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    private WeakReference<object>? previous;
    private double sampledAt;
    internal string Status { get; private set; } = "未采样";

    internal static object? Capture(object owner, string type)
    {
        foreach (var field in owner.GetType().GetFields(Fields))
            if (field.FieldType.FullName == type) return field.GetValue(owner);
        return null;
    }

    internal static object? Fluid(object? handler)
    {
        try
        {
            return handler?.GetType().FullName == "GrabbySlappy.SlashCommands" &&
                Capture(handler, "GrabbySlappy.ClimaxHearts") is { } hearts ? Capture(hearts, "GrabbySlappy.KeptFluid") : null;
        }
        catch (Exception) { return null; }
    }

    // READ-ONLY REFLECTION, c27d43eb CumKeep.cs and CumKeepSync.cs. BeforeDraw links the
    // skin store to its sync writer. Never invoke the delegate or enumerate live pose-thread pieces.
    internal static SkinCoverage? ReadCoverage(object? handler, uint territory, SlappyRegions? regions = null, nint self = 0)
    {
        try
        {
            if (territory == 0 || Fluid(handler) is not { } fluid
                || fluid.GetType().GetField("BeforeDraw", Fields)?.GetValue(fluid) is not Delegate draw) return null;
            foreach (var callback in draw.GetInvocationList())
            {
                var sync = callback.Target;
                if (sync?.GetType().FullName != "GrabbySlappy.KeptFluidSync") continue;
                if (sync.GetType().GetField("keptSyncStale", Fields)?.GetValue(sync) is not false
                    || sync.GetType().GetField("keptSyncMine", Fields)?.GetValue(sync) is not { } snapshot
                    || snapshot.GetType().GetField("Territory")?.GetValue(snapshot) is not uint zone || zone != territory
                    || snapshot.GetType().GetField("Blobs")?.GetValue(snapshot) is not int blobs || blobs is < 0 or > 300
                    || snapshot.GetType().GetField("Strands")?.GetValue(snapshot) is not int strands || strands is < 0 or > 60)
                    return null;
                var counts = new SkinCoverage(blobs, strands);
                return regions?.Read(snapshot, self, counts) ?? counts;
            }
        }
        catch (Exception) { /* A changed private layout must not interrupt Heart.Fill or shot detection. */ }
        return null;
    }

    internal Dictionary<nint, bool>? Sample(object? handler)
    {
        try
        {
            if (handler?.GetType().FullName != "GrabbySlappy.SlashCommands"
                || Capture(handler, "GrabbySlappy.ClimaxHearts") is not { } hearts
                || Capture(hearts, "GrabbySlappy.Climaxes") is not { } runs
                || runs.GetType().GetField("otherClimaxes", Fields)?.GetValue(runs) is not IList records
                || runs.GetType().Assembly.GetType("GrabbySlappy.FrameTime")?.GetField("clock",
                    BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) is not Stopwatch clock)
            {
                previous = null;
                Status = handler == null ? "未启用" : "版本不兼容，使用 IPC";
                return null;
            }

            var now = clock.Elapsed.TotalSeconds;
            var baseline = previous == null || !previous.TryGetTarget(out var old) || !ReferenceEquals(old, runs)
                || now - sampledAt > 2 || now < sampledAt;
            Dictionary<nint, bool>? result = null;
            if (!baseline)
            {
                // Slappy owns this list on the pose thread. Discard the entire read if it changes.
                foreach (var record in records)
                {
                    var type = record.GetType();
                    if (type.GetField("At")?.GetValue(record) is not double at || !double.IsFinite(at)
                        || type.GetField("Actor")?.GetValue(record) is not nint actor
                        || type.GetField("Inside")?.GetValue(record) is not bool inside)
                        throw new MissingFieldException();
                    if (actor != 0 && at > sampledAt && at <= now) (result ??= [])[actor] = inside;
                }
            }
            if (baseline) previous = new(runs);
            sampledAt = now;
            Status = baseline ? "建立基线" : "已连接";
            return result;
        }
        catch (Exception ex)
        {
            previous = null;
            Status = $"读取失败（{ex.GetType().Name}），使用 IPC";
            return null;
        }
    }
}
