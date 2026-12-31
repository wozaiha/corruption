namespace Corruption.Core;

/// Folders the user just ticked: the mods a scan finds in them are what they're looking at, not "new". A mod that
/// scan can't read shows as new once a later one can. Only a scan that started while a folder was ticked has read it,
/// and only for that tick: unticking drops it, and a folder ticked again during a scan waits for the next one.
public sealed class FolderBaseline
{
    /// Each waiting folder with the number of its tick, so a scan can't use up a tick that came after it started.
    private readonly Dictionary<string, int> waiting = new(StringComparer.OrdinalIgnoreCase);
    private List<(string Folder, int Tick)> scanning = [];
    private int ticks;

    public void Ticked(string folder) => waiting[folder] = ++ticks;

    public void Unticked(string folder) => waiting.Remove(folder);

    /// A scan starts and reads the folders ticked now. A waiting folder that isn't one of them is dropped.
    public void ScanStarted(IEnumerable<string> tickedFolders)
    {
        var ticked = new HashSet<string>(tickedFolders, StringComparer.OrdinalIgnoreCase);
        foreach (var folder in waiting.Keys.Where(f => !ticked.Contains(f)).ToList()) waiting.Remove(folder);
        scanning = waiting.Select(w => (w.Key, w.Value)).ToList();
    }

    /// The scan that started last is in. A folder still waiting on the tick that scan read is done and its mods are
    /// seen. One unticked or ticked again since stays as it is. True when any mod became seen, so the caller can save.
    public bool Applied(IEnumerable<(string Directory, string Folder)> mods, ISet<string> knownMods)
    {
        var done = scanning.Where(s => waiting.TryGetValue(s.Folder, out var tick) && tick == s.Tick)
            .Select(s => s.Folder).ToList();
        scanning = [];
        foreach (var folder in done) waiting.Remove(folder);

        var added = false;
        foreach (var (directory, folder) in mods)
            if (done.Any(ticked => InFolder(folder, ticked))) added |= knownMods.Add(directory);
        return added;
    }

    private static bool InFolder(string folder, string ticked)
        => folder.Equals(ticked, StringComparison.OrdinalIgnoreCase)
        || (ticked.Length > 0 && folder.StartsWith(ticked + "/", StringComparison.OrdinalIgnoreCase));
}
