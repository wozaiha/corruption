using Corruption.Core;

namespace Corruption.Tests;

public sealed class SaveBackupTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), $"corruption-tests-{Guid.NewGuid():N}");
    private string SavePath => Path.Combine(dir, "progress.json");
    private string BackupDir => Path.Combine(dir, "backups");

    public SaveBackupTests() => Directory.CreateDirectory(dir);

    public void Dispose() => Directory.Delete(dir, recursive: true);

    private static ProgressFile WithLevel(int level)
    {
        var file = new ProgressFile();
        file.Characters["1"] = new CharacterSave { Level = level };
        return file;
    }

    [Fact]
    public void SavingOverAFileLeavesValidJsonAndNoTemp()
    {
        JsonStore.SaveSealed(SavePath, WithLevel(3));
        JsonStore.SaveSealed(SavePath, WithLevel(27));

        Assert.False(File.Exists($"{SavePath}.tmp"));
        var loaded = JsonStore.Load<ProgressFile>(SavePath, out var error);
        Assert.Null(error);
        Assert.Equal(27, loaded.Characters["1"].Level);
    }

    private static readonly DateTime Day1 = new(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc);

    private string Backup(string name) => Path.Combine(BackupDir, name);

    private string[] BackupNames()
        => Directory.Exists(BackupDir) ? Directory.GetFiles(BackupDir).Select(Path.GetFileName).Order().ToArray()! : [];

    [Fact]
    public void FirstSaveOfTheDayIsBackedUp()
    {
        JsonStore.SaveSealed(SavePath, WithLevel(5));
        Assert.Null(SaveBackups.TryDaily(SavePath, BackupDir, Day1));
        Assert.Equal(["progress-20261201.json"], BackupNames());
        Assert.Equal(5, JsonStore.Load<ProgressFile>(Backup("progress-20261201.json"), out _).Characters["1"].Level);
    }

    [Fact]
    public void LaterSavesTheSameDayDontRewriteIt()
    {
        JsonStore.SaveSealed(SavePath, WithLevel(5));
        SaveBackups.TryDaily(SavePath, BackupDir, Day1);
        JsonStore.SaveSealed(SavePath, WithLevel(6));
        SaveBackups.TryDaily(SavePath, BackupDir, Day1.AddHours(5));
        Assert.Equal(5, JsonStore.Load<ProgressFile>(Backup("progress-20261201.json"), out _).Characters["1"].Level);
    }

    [Fact]
    public void OnlyTheNewestSevenDailyBackupsAreKept()
    {
        JsonStore.SaveSealed(SavePath, WithLevel(5));
        for (var i = 0; i < 8; i++) SaveBackups.TryDaily(SavePath, BackupDir, Day1.AddDays(i));
        var names = BackupNames();
        Assert.Equal(SaveBackups.DailyKept, names.Length);
        Assert.DoesNotContain("progress-20261201.json", names);
        Assert.Contains("progress-20261208.json", names);
    }

    [Fact]
    public void AFailedBackupReturnsAnErrorInsteadOfThrowing()
    {
        // The source doesn't exist, so the copy fails.
        var error = SaveBackups.TryDaily(SavePath, BackupDir, Day1);
        Assert.NotNull(error);
    }

    [Fact]
    public void SafetyCopiesAndDailyCopiesRotateApart()
    {
        JsonStore.SaveSealed(SavePath, WithLevel(5));
        for (var i = 0; i < 7; i++) SaveBackups.Safety(SavePath, BackupDir, Day1.AddMinutes(i));
        for (var i = 0; i < 9; i++) SaveBackups.TryDaily(SavePath, BackupDir, Day1.AddDays(i));
        var names = BackupNames();
        Assert.Equal(SaveBackups.SafetyKept, names.Count(n => n.StartsWith("pre-import-")));
        Assert.Equal(SaveBackups.DailyKept, names.Count(n => n.StartsWith("progress-")));
        Assert.DoesNotContain("pre-import-20261201150000.json", names);
        Assert.Contains("pre-import-20261201150600.json", names);
    }

    private void Damage(string path) => File.WriteAllText(path, "{ not json");

    private ProgressStore Open(bool required = true)
    {
        var store = new ProgressStore(SavePath, BackupDir);
        store.Open(required);
        return store;
    }

    [Fact]
    public void DamagedSaveStaysInPlaceUntilUserChoosesABackup()
    {
        JsonStore.SaveSealed(SavePath, WithLevel(20));
        SaveBackups.TryDaily(SavePath, BackupDir, Day1);
        JsonStore.SaveSealed(SavePath, WithLevel(27));
        SaveBackups.TryDaily(SavePath, BackupDir, Day1.AddDays(1));
        Damage(SavePath);
        var store = Open();
        Assert.Null(store.Current);
        Assert.Contains("无法读取", store.Error);
        Assert.False(store.Save());
        Assert.Equal("{ not json", File.ReadAllText(SavePath));
        Assert.Equal("progress-20261202.json", store.Choices[0].Name);
        Assert.True(store.Restore(store.Choices[1]));
        Assert.Equal(20, store.Current!.Characters["1"].Level);
        Assert.Equal("{ not json", File.ReadAllText(store.PreservedPath!));
        Assert.Equal(20, Open().Current!.Characters["1"].Level);
    }

    [Fact]
    public void DamagedAndChangedBackupsAreNotOfferedOrRenamed()
    {
        JsonStore.SaveSealed(SavePath, WithLevel(20));
        SaveBackups.Safety(SavePath, BackupDir, Day1);
        SaveBackups.TryDaily(SavePath, BackupDir, Day1);
        SaveBackups.TryDaily(SavePath, BackupDir, Day1.AddDays(1));
        Damage(Backup("progress-20261202.json"));
        File.AppendAllText(Backup("progress-20261201.json"), " ");
        Damage(SavePath);
        var store = Open();
        var choice = Assert.Single(store.Choices);
        Assert.StartsWith("pre-import-", choice.Name);
        Assert.True(choice.Sealed);
        Assert.True(store.Restore(choice));
        Assert.Equal(20, store.Current!.Characters["1"].Level);
        Assert.Equal(3, BackupNames().Length);
    }

    [Fact]
    public void MissingSaveRequiresConfirmationIfBackupExists()
    {
        JsonStore.SaveSealed(SavePath, WithLevel(12));
        SaveBackups.TryDaily(SavePath, BackupDir, Day1);
        File.Delete(SavePath);
        var store = Open(false);
        Assert.Contains("未找到", store.Error);
        Assert.False(store.Save());
        Assert.False(File.Exists(SavePath));
        Assert.True(store.Restore(Assert.Single(store.Choices)));
        Assert.Equal(12, store.Current!.Characters["1"].Level);
    }

    [Fact]
    public void OnlyAFreshInstallStartsEmpty()
    {
        var store = Open(false);
        Assert.Empty(store.Current!.Characters);
        Assert.Null(store.Error);
        Assert.Null(Open().Current);
    }

    [Fact]
    public void NormalLoadIgnoresBackupsAndSubsequentEditsAreResealed()
    {
        JsonStore.SaveSealed(SavePath, WithLevel(3));
        SaveBackups.TryDaily(SavePath, BackupDir, Day1);
        JsonStore.SaveSealed(SavePath, WithLevel(4));
        var store = Open();
        Assert.Equal(4, store.Current!.Characters["1"].Level);
        Assert.Empty(store.Choices);
        store.Current.Characters["1"].Level = 5;
        Assert.True(store.Save());
        Assert.Equal(5, Open().Current!.Characters["1"].Level);
    }

    [Fact]
    public void InvalidSealWithoutBackupBlocksWritesAndAllowsRetry()
    {
        var original = SaveSeal.Serialize(WithLevel(3));
        File.WriteAllText(SavePath, original + " ");
        var store = Open(false);
        Assert.Contains("校验失败", store.Error);
        Assert.Empty(store.Choices);
        Assert.False(store.Save());
        Assert.Equal(original + " ", File.ReadAllText(SavePath));
        File.WriteAllText(SavePath, original);
        store.Open(false);
        Assert.Null(store.Error);
        Assert.Equal(3, store.Current!.Characters["1"].Level);
    }

    [Fact]
    public void RestoreKeepsOriginalBytesEvenAfterACrash()
    {
        JsonStore.SaveSealed(SavePath, WithLevel(27));
        SaveBackups.TryDaily(SavePath, BackupDir, Day1);
        byte[] bytes = [.. new byte[24576], 0xff, 0x01];
        File.WriteAllBytes(SavePath, bytes);
        var store = Open();
        Assert.True(store.Restore(Assert.Single(store.Choices)));
        Assert.Equal(bytes, File.ReadAllBytes(store.PreservedPath!));
        Assert.Equal(27, store.Current!.Characters["1"].Level);
    }

    [Fact]
    public void OldProgressMigratesOnceAndLegacyBackupsCanBeChosenExplicitly()
    {
        File.WriteAllText(SavePath, """{"Characters":{"1":{"Level":13}}}""");
        SaveBackups.TryDaily(SavePath, BackupDir, Day1);
        var old = Open(false);
        Assert.Equal(13, old.Current!.Characters["1"].Level);
        var locked = Open();
        Assert.Null(locked.Current);
        var backup = Assert.Single(locked.Choices);
        Assert.False(backup.Sealed);
        Assert.True(locked.Restore(backup));
        Assert.Equal(13, Open().Current!.Characters["1"].Level);
    }

    [Fact]
    public void BackupReplacedAfterSelectionCannotOverwriteTheOriginal()
    {
        JsonStore.SaveSealed(SavePath, WithLevel(12));
        SaveBackups.TryDaily(SavePath, BackupDir, Day1);
        Damage(SavePath);
        var store = Open();
        var choice = Assert.Single(store.Choices);
        JsonStore.SaveSealed(Backup(choice.Name), WithLevel(1));
        Assert.False(store.Restore(choice));
        Assert.False(store.Save());
        Assert.Equal("{ not json", File.ReadAllText(SavePath));
    }

    [Fact]
    public void ExportAcceptsLineEndingChangesButRejectsChangedContent()
    {
        var text = ProgressExport.Create(Rich(), "Someone@World", "0.4.5.0", Day1).Serialize();
        Assert.Equal(SealState.Valid, SaveSeal.Check(text.ReplaceLineEndings("\r\n")));
        Assert.Null(ProgressExport.Parse(text.Replace("Someone@World", "Other@World"), out var error));
        Assert.Contains("校验失败", error);
        Assert.Null(ProgressExport.Parse("""{"Seal":"","Format":1,"Save":{}}""", out _));
    }

    private static CharacterSave Rich() => new()
    {
        Level = 27,
        Xp = 40,
        Setup = new ProfileSetup { Decay = DecayMode.Harsh },
        Titles = new TitleSave { Unlocked = ["crowd_pleaser"], Equipped = "crowd_pleaser", Initialized = true },
        Goals = new GoalSave { Achievements = ["first_taste"] },
        Wallet = new Wallet { Sins = 1234 },
    };

    [Fact]
    public void AnExportRoundTrips()
    {
        var text = ProgressExport.Create(Rich(), "Someone@World", "0.3.9.0", Day1).Serialize();
        var export = ProgressExport.Parse(text, out var error);

        Assert.Null(error);
        Assert.NotNull(export);
        Assert.Equal("Someone@World", export.Character);
        Assert.Equal(Day1, export.ExportedUtc);
        var save = export.Save!;
        Assert.Equal(27, save.Level);
        Assert.Equal(40, save.Xp);
        Assert.Equal("crowd_pleaser", save.Titles.Equipped);
        Assert.Contains("first_taste", save.Goals.Achievements);
        Assert.Equal(1234, save.Wallet.Sins);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[1, 2]")]
    [InlineData("{\"Characters\": {}}")]
    [InlineData("{\"Format\": 1}")]
    public void ANonExportIsRefused(string text)
    {
        Assert.Null(ProgressExport.Parse(text, out var error));
        Assert.Contains("不是 Corruption 导出的进度", error);
    }

    [Fact]
    public void ANewerFormatIsRefused()
    {
        var export = ProgressExport.Create(Rich(), "Someone@World", "9.0.0.0", Day1);
        export.Format = ProgressExport.CurrentFormat + 1;
        Assert.Null(ProgressExport.Parse(export.Serialize(), out var error));
        Assert.Contains("请更新插件", error);
    }

    [Fact]
    public void AnOlderExportMissingNewFieldsTakesDefaults()
    {
        var export = ProgressExport.Parse("{\"Format\": 1, \"Save\": {\"Level\": 9}}", out var error);
        Assert.Null(error);
        Assert.Equal(9, export!.Save!.Level);
        Assert.NotNull(export.Save.Titles);
        Assert.Equal(long.MinValue, export.Save.LastFullMoonCycle);
    }

    [Fact]
    public void AnOldImportDoesntFade()
    {
        var save = Rich();
        save.LastVerifiedUtc = Day1;
        save.FadedThroughUtc = Day1;
        var importedAt = Day1.AddDays(30);

        ProgressExport.PrepareForImport(save, importedAt);
        Assert.False(Progression.ApplyFading(save, importedAt.AddMinutes(1), TestBalance.Classic()));
        Assert.Equal(27, save.Level);
    }
}
