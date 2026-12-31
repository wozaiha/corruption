using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Corruption.Core;

namespace Corruption.Mods;

/// A mod with animations, as the Acts page lists it.
public sealed record ModRow(string Directory, string Name, string Folder, int Countable, int NotLooping);

/// The user's folder ticks and picked mods, and what the ticked folders currently offer. Framework thread, apart from
/// the file scan, whose result is picked up on the next update.
public sealed class ActsService
{
    private readonly PenumbraIpc penumbra;
    private readonly ModScanner scanner;
    private readonly string path;
    private readonly FolderBaseline folderBaseline = new();

    private Task<List<ActCandidate>>? scanning;
    private bool rescanWanted;

    /// The ticked folders <see cref="Mods"/> was read for.
    private readonly ScannedFolders scannedFolders = new();

    public ActsFile File { get; }

    /// A load problem to tell the user once, or null.
    public string? LoadError { get; }

    public IReadOnlyList<ActCandidate> Candidates { get; private set; } = [];

    public IReadOnlyList<ModRow> Mods { get; private set; } = [];

    public IReadOnlyList<string> AllFolders { get; private set; } = [];

    /// Bumped when the candidates or the picks change, for detection and the UI to rebuild from.
    public int Version { get; private set; }

    public bool IsScanning => scanning is not null;

    /// <see cref="Mods"/> shows what the ticked folders hold now: no scan is waiting or running, and the last one started
    /// got through, for the folders ticked now. After a folder change or a change in Penumbra it isn't until the scan for
    /// it is in; after a failed one it takes a Refresh.
    public bool IsListCurrent => scanning is null && !rescanWanted && !penumbra.ModsDirty && scannedFolders.IsFor(File);

    public ActsService(PenumbraIpc penumbra, ModScanner scanner, string configDirectory)
    {
        this.penumbra = penumbra;
        this.scanner = scanner;
        path = Path.Combine(configDirectory, "acts.json");
        File = JsonStore.Load<ActsFile>(path, out var error);
        if (!System.IO.File.Exists(path)) File.CountSlappyDps = true;
        LoadError = error;
        if (File.Migrate()) Save();
    }

    public void Save()
    {
        try { JsonStore.Save(path, File); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Plugin.Log.Error(ex, "Couldn't save acts.json."); }
        Version++;
    }

    public void Update()
    {
        if (penumbra.ModsDirty && penumbra.IsAvailable)
        {
            penumbra.ModsDirty = false;
            rescanWanted = true;
        }

        if (scanning is { IsCompleted: true } done)
        {
            scanning = null;
            if (done.IsCompletedSuccessfully) ApplyScan(done.Result);
            else Plugin.Log.Error(done.Exception, "Scanning mods failed.");
        }

        if (rescanWanted && scanning is null && penumbra.IsAvailable) StartScan();
    }

    public void RequestRescan() => rescanWanted = true;

    private void StartScan()
    {
        rescanWanted = false;
        // Out of date from here, even if this scan never gets going: what's listed may have moved.
        scannedFolders.Started(File.Folders);
        var root = penumbra.TryGetModDirectory();
        var list = penumbra.TryGetModList();
        if (string.IsNullOrEmpty(root) || list is null) return;

        var folders = new Dictionary<string, (string Name, string Folder)>();
        // A mod whose place Penumbra can't give right now is left out until a later scan, rather than listed in a folder
        // it isn't in, where Tick all or Untick all there would change it.
        foreach (var (directory, name) in list)
            if (penumbra.TryGetModPath(directory, name) is { } modPath)
                folders[directory] = (name, ActsFile.FolderOf(modPath));

        var all = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, folder) in folders.Values)
        {
            if (folder.Length == 0) all.Add("");
            for (var f = folder; f.Length > 0; f = ActsFile.FolderOf(f)) all.Add(f);
        }
        AllFolders = all.ToList();

        var wanted = folders.Where(m => File.IsInTickedFolder(m.Value.Folder))
            .Select(m => (m.Key, m.Value.Name, m.Value.Folder)).ToList();
        folderBaseline.ScanStarted(File.Folders);
        scanning = Task.Run(() => scanner.Scan(root, wanted));
    }

    private void ApplyScan(List<ActCandidate> found)
    {
        Candidates = found;
        Mods = found.GroupBy(c => c.ModDirectory, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ModRow(g.Key, g.First().ModName, g.First().Folder, g.Count(c => c.Pose is not null), g.Count(c => c.Pose is null)))
            .ToList();
        RefreshAuto();
        scannedFolders.Applied();

        // What this scan found in a folder the user just ticked is what they're looking at, not "new". A folder ticked or
        // ticked again while this scan ran waits for the next one, which reads it. One unticked since is dropped.
        if (folderBaseline.Applied(Mods.Select(m => (m.Directory, m.Folder)), File.KnownMods)) Save();
        Version++;
    }

    private void RefreshAuto() => File.SetAutoMods(Mods.Where(m => m.Countable > 0)
        .Select(m => (m.Directory, m.Name, m.Folder)));

    public void SetAutoFolder(string folder, bool enabled)
    {
        if (enabled) File.AutoFolders.Add(folder);
        else File.AutoFolders.RemoveAll(f => f.Equals(folder, StringComparison.OrdinalIgnoreCase));
        RefreshAuto();
        if (enabled && !File.Folders.Contains(folder, StringComparer.OrdinalIgnoreCase))
            SetFolderTicked(folder, true);
        else Save();
    }

    public void SetFolderTicked(string folder, bool ticked)
    {
        if (ticked)
        {
            if (!File.Folders.Contains(folder, StringComparer.OrdinalIgnoreCase)) File.Folders.Add(folder);
            folderBaseline.Ticked(folder);
        }
        else
        {
            File.Folders.RemoveAll(f => f.Equals(folder, StringComparison.OrdinalIgnoreCase));
            folderBaseline.Unticked(folder);
            if (File.AutoFolders.RemoveAll(f => f.Equals(folder, StringComparison.OrdinalIgnoreCase)) > 0)
                RefreshAuto();
        }
        Save();
        rescanWanted = true;
    }

    public bool IsNew(ModRow mod) => !File.KnownMods.Contains(mod.Directory) && File.Find(mod.Directory) is null;

    public void MarkAllSeen()
    {
        foreach (var mod in Mods) File.KnownMods.Add(mod.Directory);
        Save();
    }

    public void Pick(ModRow mod)
    {
        File.Mods.Add(new ModPick { ModDirectory = mod.Directory, ModName = mod.Name });
        File.KnownMods.Add(mod.Directory);
        Save();
    }

    /// Picks every mod listed that can count, saving once.
    public void PickAll(IEnumerable<ModRow> mods)
    {
        if (File.PickAll(mods.Where(m => m.Countable > 0).Select(m => (m.Directory, m.Name))) > 0) Save();
    }

    /// Unpicks these mods, saving once.
    public void UnpickAll(IEnumerable<string> modDirectories)
    {
        if (File.UnpickAll(modDirectories) > 0) Save();
    }

    /// Excludes or includes animations of a mod, saving and redetecting when anything changed.
    public void SetExcluded(string modDirectory, IEnumerable<string> keys, bool excluded)
    {
        if (File.SetExcluded(modDirectory, keys, excluded)) Save();
    }

    /// "Counts alone" on a picked mod.
    public void SetSolo(string modDirectory, bool solo)
    {
        if (File.SetSolo(modDirectory, solo)) Save();
    }

    public void Unpick(ModPick pick)
    {
        File.Mods.Remove(pick);
        Save();
    }
}
