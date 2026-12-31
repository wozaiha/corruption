using System.Text.Json;

namespace Corruption.Core;

/// A failed load leaves Current null. No character can be created or saved until recovery succeeds.
public sealed class ProgressStore(string path, string backupDir)
{
    public sealed record Backup(string Name, int Characters, bool Sealed)
    {
        internal string Contents { get; init; } = "";
    }
    private readonly List<Backup> choices = [];
    public IReadOnlyList<Backup> Choices => choices;
    public ProgressFile? Current { get; private set; }
    public string? Error { get; private set; }
    public string? PreservedPath { get; private set; }

    private static ProgressFile Read(string text, bool required, out bool sealedFile)
    {
        var state = SaveSeal.Check(text);
        sealedFile = state == SealState.Valid;
        if (state == SealState.Broken || (required && !sealedFile))
            throw new InvalidDataException("存档校验失败。");
        var value = JsonStore.Deserialize<ProgressFile>(text);
        if (value?.Characters == null || value.Characters.Values.Any(c => c == null))
            throw new InvalidDataException("存档缺少角色数据。");
        return value;
    }

    private static bool ReadFailure(Exception e) =>
        e is JsonException or IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException;

    public void Open(bool required)
    {
        if (Current != null) return;
        bool firstOpen = Error == null;
        choices.Clear();
        Error = null;
        bool missing;
        try
        {
            Current = Read(File.ReadAllText(path), required, out _);
            return;
        }
        catch (Exception ex) when (ReadFailure(ex))
        {
            missing = ex is FileNotFoundException or DirectoryNotFoundException;
            Error = missing ? "未找到原存档。" : ex is InvalidDataException ? ex.Message : "无法读取原存档。";
        }

        try
        {
            var files = SaveBackups.Candidates(path, backupDir).ToArray();
            if (firstOpen && missing && !required && files.Length == 0)
            {
                Current = new();
                Error = null;
                return;
            }
            foreach (var file in files)
            {
                try
                {
                    var text = File.ReadAllText(file);
                    var backup = Read(text, false, out var valid);
                    choices.Add(new(Path.GetFileName(file), backup.Characters.Count, valid) { Contents = text });
                }
                catch (Exception ex) when (ReadFailure(ex)) { /* Leave unusable backups untouched. */ }
            }
        }
        catch (Exception ex) when (ReadFailure(ex)) { Error += $" 无法检查备份目录：{ex.Message}"; }
    }

    public bool Save()
    {
        if (Current == null) return false;
        JsonStore.SaveSealed(path, Current);
        return true;
    }

    public bool Restore(Backup choice)
    {
        if (Current != null || !choices.Contains(choice)) return false;
        try
        {
            var file = Path.Combine(backupDir, choice.Name);
            var text = File.ReadAllText(file);
            if (text != choice.Contents) throw new InvalidDataException("备份已更改，请重新检查。");
            var restored = Read(text, choice.Sealed, out _);
            if (File.Exists(path))
            {
                // Keep the exact original bytes, even for non-UTF8 or truncated files. Never rotate this copy.
                var preserved = $"{path}.before-restore-{DateTime.UtcNow:yyyyMMddHHmmssfff}";
                File.Copy(path, preserved);
                PreservedPath = preserved;
            }
            JsonStore.SaveSealed(path, restored);
            Current = restored;
            choices.Clear();
            Error = null;
            return true;
        }
        catch (Exception ex) when (ReadFailure(ex))
        {
            Error = $"恢复失败，未替换原存档。{ex.Message}";
            return false;
        }
    }
}
