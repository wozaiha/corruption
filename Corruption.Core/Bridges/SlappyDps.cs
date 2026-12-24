using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Corruption.Core;

/// Read-only snapshot of Slappy's active links. Do not retain plugin objects across reloads.
public static class SlappyDps
{
    // GrabbySlappy 0.1.1885: dpsNow contains (From, On, Which, Hole), including local actors and spectators' links.
    public static HashSet<nint>? Partners(object plugin, nint self, out bool readable)
    {
        readable = false;
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = plugin.GetType();
        if (self == 0 || type.GetField("dpsNow", fields)?.GetValue(plugin) is not Array links ||
            type.GetField("remotes", fields)?.GetValue(plugin) is not IDictionary remotes) return null;

        readable = true;
        HashSet<nint>? others = null;
        foreach (var link in links)
        {
            if (link is not ITuple { Length: 4 } pair || pair[0] is not nint from || pair[1] is not nint on) continue;
            if ((from == self) == (on == self)) continue;
            (others ??= []).Add(from == self ? on : from);
        }
        if (others is null) return null;

        // Owner may be a local display copy. Only a synced peer has a corresponding real BoundActor.
        var result = new HashSet<nint>();
        foreach (var remote in remotes.Values)
        {
            if (remote == null) continue;
            var remoteType = remote.GetType();
            if (remoteType.GetField("Owner")?.GetValue(remote) is nint owner && owner != 0 && others.Contains(owner)
                && remoteType.GetField("BoundActor")?.GetValue(remote) is nint actor && actor != 0 && actor != self)
                result.Add(actor);
        }
        return result;
    }
}
