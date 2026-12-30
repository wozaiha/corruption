namespace Corruption.Core;

// Moodles V2 returns the original duration, not the continuously decreasing time left.
public readonly record struct MoodleReceipt(int Icon, string Title, string Description, string Vfx,
    long DurationMs, int Type);

/// Reconcile only Corruption's IDs. A successful IPC call does not imply that Moodles accepted the change.
public sealed class MoodleSync
{
    private readonly Dictionary<MoodleKind, (MoodleState State, MoodleReceipt Receipt)> confirmed = [];
    private readonly HashSet<MoodleKind> pendingRemoval = [];
    private IReadOnlyDictionary<MoodleKind, MoodleState>? previous;
    private DateTime nextCheck;
    private bool suspended;

    public int Count => confirmed.Count;
    public string? Problem { get; private set; }

    public void Reset()
    {
        confirmed.Clear();
        pendingRemoval.Clear();
        previous = null;
        nextCheck = default;
        Problem = null;
    }

    public void Update(IReadOnlyDictionary<MoodleKind, MoodleState> plan, DateTime now, bool suspend,
        Func<IReadOnlyDictionary<Guid, MoodleReceipt>> read,
        Func<MoodleKind, MoodleState, MoodleReceipt> apply, Action<Guid> remove, bool force = false)
    {
        if (!force && suspend == suspended && now < nextCheck && previous != null &&
            previous.Count == plan.Count && plan.All(p => previous.TryGetValue(p.Key, out var old) && old == p.Value))
            return;

        previous = plan;
        suspended = suspend;
        nextCheck = now.AddSeconds(5);
        try
        {
            var actual = read();
            var failed = 0;
            foreach (var kind in MoodleCatalog.All.Keys)
            {
                var id = MoodleCatalog.Id(kind);
                if (!actual.TryGetValue(id, out var received))
                {
                    confirmed.Remove(kind);
                    pendingRemoval.Remove(kind);
                    continue;
                }

                var wanted = plan.TryGetValue(kind, out var state);
                var current = confirmed.TryGetValue(kind, out var known)
                    && known.State == state && known.Receipt == received;
                if (wanted && current) continue;
                confirmed.Remove(kind);
                // Never add or refresh in a duty. Remove stale entries even while suspended.
                if (wanted && !suspend) continue;

                // Cancel only marks an entry expired. Check again on a later frame.
                var retry = !pendingRemoval.Add(kind);
                try { remove(id); }
                catch { retry = true; }
                if (retry) failed++;
            }

            var sent = new Dictionary<MoodleKind, MoodleReceipt>();
            if (!suspend)
            {
                foreach (var (kind, state) in plan)
                {
                    if (confirmed.ContainsKey(kind)) continue;
                    try { sent[kind] = apply(kind, state); }
                    catch { failed++; }
                }
            }
            if (sent.Count > 0)
            {
                var after = read();
                foreach (var (kind, expected) in sent)
                {
                    if (after.TryGetValue(MoodleCatalog.Id(kind), out var receipt) && receipt == expected)
                    {
                        confirmed[kind] = (plan[kind], receipt);
                        pendingRemoval.Remove(kind);
                    }
                    else failed++;
                }
            }
            Problem = failed == 0 ? null : $"有 {failed} 项状态未同步，将自动重试。请检查 Moodles 的应用权限和白名单。";
            if (pendingRemoval.Count > 0) nextCheck = now.AddSeconds(1);
            else if (plan.Count == 0 && failed == 0) nextCheck = DateTime.MaxValue;
        }
        catch
        {
            // A read failure must not prevent an immediate hide/disable request.
            foreach (var kind in confirmed.Keys.Where(k => !plan.ContainsKey(k)).ToArray())
            {
                confirmed.Remove(kind);
                pendingRemoval.Add(kind);
            }
            foreach (var kind in pendingRemoval)
            {
                if (plan.ContainsKey(kind)) continue;
                try { remove(MoodleCatalog.Id(kind)); }
                catch { /* keep pending until a successful read confirms removal */ }
            }
            Problem = "无法读取 Moodles 状态，将自动重试。";
            throw;
        }
    }
}
