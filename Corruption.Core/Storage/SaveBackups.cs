namespace Corruption.Core;

/// Copies of a save kept beside it: one a day, and one before each import, so a damaged or overwritten save can be
/// recovered.
public static class SaveBackups
{
    public const int DailyKept = 7;
    public const int SafetyKept = 5;
    private const string SafetyPrefix = "pre-import-";

    private static string Stem(string path) => Path.GetFileNameWithoutExtension(path);

    private static string DailyName(string path, DateTime day) => $"{Stem(path)}-{day:yyyyMMdd}.json";

    /// The daily backups, newest first. Their names sort by date.
    private static IEnumerable<string> Daily(string path, string backupDir)
        => Newest(backupDir, $"{Stem(path)}-*.json").Where(f =>
        {
            var date = Path.GetFileNameWithoutExtension(f)[(Stem(path).Length + 1)..];
            return date.Length == 8 && date.All(char.IsAsciiDigit);
        });

    private static IEnumerable<string> Safety(string backupDir) => Newest(backupDir, $"{SafetyPrefix}*.json");

    private static IEnumerable<string> Newest(string backupDir, string pattern)
        => Directory.Exists(backupDir)
            ? Directory.GetFiles(backupDir, pattern).OrderByDescending(Path.GetFileName, StringComparer.Ordinal)
            : [];

    /// Copies <paramref name="path"/> to today's backup when there isn't one yet, and removes daily backups past the
    /// newest <see cref="DailyKept"/>. Returns an error rather than throwing, since a failed backup mustn't fail a save.
    public static string? TryDaily(string path, string backupDir, DateTime now)
    {
        try
        {
            var target = Path.Combine(backupDir, DailyName(path, now.Date));
            if (File.Exists(target)) return null;
            Directory.CreateDirectory(backupDir);
            JsonStore.CopyDurably(path, target);
            foreach (var old in Daily(path, backupDir).Skip(DailyKept)) File.Delete(old);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"无法备份 {Path.GetFileName(path)}：{ex.Message}";
        }
    }

    /// Copies <paramref name="path"/> aside before an import replaces part of it, keeping the newest
    /// <see cref="SafetyKept"/> such copies. Daily rotation never removes them. Throws when the copy can't be made, so
    /// the import doesn't go ahead without it.
    public static void Safety(string path, string backupDir, DateTime now)
    {
        if (!File.Exists(path)) return;
        Directory.CreateDirectory(backupDir);
        JsonStore.CopyDurably(path, Path.Combine(backupDir, $"{SafetyPrefix}{now:yyyyMMddHHmmss}.json"));
        foreach (var old in Safety(backupDir).Skip(SafetyKept)) File.Delete(old);
    }

    internal static IEnumerable<string> Candidates(string path, string backupDir)
        => Daily(path, backupDir).Concat(Safety(backupDir));
}
