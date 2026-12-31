namespace Corruption.Core;

/// Which ticked folders the Acts list was read for, to tell when it's out of date. Starting a scan makes it out of date
/// at once, since Penumbra's mods may have moved since the last one; only that scan's result makes it current again, so
/// a scan that fails or never gets going leaves it out of date until one gets through.
public sealed class ScannedFolders
{
    private List<string> reading = [];
    private List<string>? shown;

    /// A scan of these folders starts, or tries to.
    public void Started(IEnumerable<string> folders)
    {
        reading = folders.ToList();
        shown = null;
    }

    /// The scan that started last is in, and the list now shows its result.
    public void Applied() => shown = reading;

    /// The list shows what the folders ticked in this file hold, as far as the last scan could tell.
    public bool IsFor(ActsFile file) => shown is not null && file.HasFolders(shown);
}
