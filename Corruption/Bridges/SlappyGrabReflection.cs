using System;
using System.Reflection;

namespace Corruption.Bridges;

// READ-ONLY REFLECTION fallback. SlappyGrabby c27d43eb, source/{Commands,GrabTits,Hands,HandSlots}.cs.
// Dps.Live.Pairs omits Grab Tits. Replace this adapter when Slappy exposes grab state/ownership via IPC.
// /slappy's handler captures SlashCommands. Resolve primary constructor captures by type, not compiler names.
// Keep no strong references or cached FieldInfo across plugin reloads. Missing/changed fields disable the action.
internal readonly record struct SlappyGrabReflection(object Controller, nint Target, double Started, bool HandsBusy)
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;

    private static object? Capture(object owner, string type)
    {
        foreach (var field in owner.GetType().GetFields(Fields))
            if (field.FieldType.FullName == type) return field.GetValue(owner);
        return null;
    }

    private static object? Read(object owner, string name) => owner.GetType().GetField(name, Fields)?.GetValue(owner);

    internal static SlappyGrabReflection? FromHandler(object? handler)
    {
        if (handler?.GetType().FullName != "GrabbySlappy.SlashCommands"
            || Capture(handler, "GrabbySlappy.GrabTits") is not { } grab
            || Read(grab, "grabTitsOf") is not nint target
            || Read(grab, "grabTitsAt") is not double started || !double.IsFinite(started)
            || Capture(grab, "GrabbySlappy.Holds") is not { } holds
            || Read(holds, "handsOwn") is not { } hands
            || Read(hands, "items") is not object?[] { Length: 2 } slots) return null;
        return new(grab, target, started, slots[0] != null || slots[1] != null);
    }

    // The command toggles. Never issue a second toggle unless this exact run still belongs to us.
    internal sealed class Run(SlappyGrabReflection state)
    {
        private readonly WeakReference<object> controller = new(state.Controller);
        private readonly nint target = state.Target;
        private readonly double started = state.Started;

        internal bool Matches(SlappyGrabReflection? current)
            => target != 0 && current is { } now && now.Target == target && now.Started == started
               && controller.TryGetTarget(out var owner) && ReferenceEquals(owner, now.Controller);
    }
}
