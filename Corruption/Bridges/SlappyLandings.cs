using System;
using System.Collections.Generic;
using System.Reflection;

namespace Corruption.Bridges;

// SlappyGrabby c27d43eb, CumKeep.cs / KeptOwners.cs / KeptPieces.cs.
// No IPC gives both owner and shooter. Listen only, never keep a piece from the pose thread.
internal sealed class SlappyLandings : IDisposable
{
    private sealed class Listener(uint owner, nint self)
    {
        private readonly Dictionary<nint, int> scores = new();
        internal bool Matches(uint id, nint address) => owner == id && self == address;
        internal void Landed(uint id, object piece)
        {
            if (id != owner) return;
            try
            {
                var type = piece.GetType();
                var points = type.FullName switch
                {
                    "GrabbySlappy.KeptBlob" => 1,
                    "GrabbySlappy.KeptStrand" => 4,
                    _ => 0
                };
                if (points == 0 || type.GetField("Shooter")?.GetValue(piece) is not nint from || from == 0 || from == self) return;
                lock (scores) scores[from] = scores.GetValueOrDefault(from) + points;
            }
            catch (Exception) { /* Never interrupt Slappy's pose update. */ }
        }

        internal Dictionary<nint, int> Drain()
        {
            lock (scores)
            {
                var result = new Dictionary<nint, int>(scores);
                scores.Clear();
                return result;
            }
        }
    }

    private WeakReference<object>? source;
    private Listener? listener;
    private uint zone;
    private static MethodInfo? Accessor(object fluid, string name) =>
        fluid.GetType().GetMethod(name + "_Landed", BindingFlags.Instance | BindingFlags.NonPublic);

    private static void Subscribe(object fluid, Listener target, string name)
    {
        var method = Accessor(fluid, name) ?? throw new MissingMethodException();
        var callback = ((Action<uint, object>)target.Landed).Method.CreateDelegate(method.GetParameters()[0].ParameterType, target);
        method.Invoke(fluid, [callback]);
    }

    internal Dictionary<nint, int>? Sample(object? fluid, uint id, nint self, uint territory)
    {
        if (source != null && source.TryGetTarget(out var live) && ReferenceEquals(fluid, live)
            && zone == territory && listener != null && listener.Matches(id, self)) return listener.Drain();
        Dispose();
        if (fluid == null || id is 0 or 0xE0000000 || self == 0 || territory == 0) return null;
        try
        {
            var next = new Listener(id, self);
            if (Accessor(fluid, "remove") == null) return null;
            Subscribe(fluid, next, "add");
            source = new(fluid);
            listener = next;
            zone = territory;
            return new();
        }
        catch (Exception) { return null; }
    }

    public void Dispose()
    {
        try
        {
            if (source != null && source.TryGetTarget(out var live) && listener != null)
                Subscribe(live, listener, "remove");
        }
        catch (Exception) { /* The other plugin may already be unloading. */ }
        source = null;
        listener = null;
    }
}
