using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Corruption.Core;

namespace Corruption.Bridges;

internal readonly record struct SlappyDisplayLink(uint EntityId, string Direction, SlappyTarget Target, nint Partner);

// READ-ONLY REFLECTION, SlappyGrabby c27d43eb Commands.cs, Dps.cs and DpsPanel.cs.
// Live.Pairs supplies direction and spot only. Retire this when IPC exposes current depth.
// Addresses are lookup keys only. A weak key lets Slappy unload with its command handler.
internal static class SlappyDepthReflection
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly ConditionalWeakTable<object, Func<nint, nint, int, float?>> Readers = new();

    private static Func<nint, nint, int, float?> Bind(object handler)
    {
        foreach (var field in handler.GetType().GetFields(Fields))
        {
            if (field.FieldType.FullName != "GrabbySlappy.DpsCommands") continue;
            var read = field.FieldType.GetMethod("DpsInsideNow", Fields, [typeof(nint), typeof(nint), typeof(int)]);
            if (read?.ReturnType == typeof(float?) && field.GetValue(handler) is { } commands)
                return read.CreateDelegate<Func<nint, nint, int, float?>>(commands);
        }
        return static (_, _, _) => null;
    }

    internal static float? Centimetres(object? handler, nint self, SlappyDisplayLink link, IReadOnlyList<SlappyDisplayLink> links)
    {
        if (self == 0 || link.Partner == 0 || link.Target.Opening == null ||
            handler?.GetType().FullName != "GrabbySlappy.SlashCommands") return null;
        var (from, on) = link.Target.Entering ? (self, link.Partner) : (link.Partner, self);
        // DpsInsideNow currently ignores the giver. Never attribute a shared measurement to one partner.
        foreach (var other in links)
            if (other.Target.Spot == link.Target.Spot && (other.Target.Entering ? other.Partner : self) == on
                && (other.Target.Entering ? self : other.Partner) != from) return null;
        try
        {
            var metres = Readers.GetValue(handler, Bind)(from, on, link.Target.Spot);
            if (metres is >= 0 && float.IsFinite(metres.Value * 100)) return metres.Value * 100;
        }
        catch (Exception) { /* A missing or changed private API falls back to bone measurements. */ }
        return null;
    }
}
