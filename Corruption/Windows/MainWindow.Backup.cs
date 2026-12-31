using System;
using System.IO;
using Corruption.Core;
using Corruption.Scene;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.ImGuiFileDialog;

namespace Corruption.Windows;

/// The Backup card on the Settings page: export this character's progress to a file, or import one.
public sealed partial class MainWindow
{
    private readonly FileDialogManager fileDialog = new();

    /// The export picked for import, waiting on the confirmation. Null when nothing is pending.
    private ProgressExport? pendingImport;

    private ProgressStore.Backup? selectedBackup;

    private void DrawRecovery(ProgressStore store)
    {
        Theme.Heading(FontAwesomeIcon.ExclamationTriangle, "进度恢复");
        ImGui.TextColored(Theme.Warning, store.Error ?? "");
        Theme.MutedWrapped("已暂停所有角色的进度和自动保存。关闭窗口不会替换原存档，可用 /corr 重新打开。");
        Theme.MutedWrapped(scene.ProgressPath);
        if (ImGui.Button("复制存档目录")) ImGui.SetClipboardText(Path.GetDirectoryName(scene.ProgressPath)!);
        ImGui.SameLine();
        if (ImGui.Button("重新检查"))
        {
            selectedBackup = null;
            scene.LoadProgress();
            return;
        }
        ImGui.Separator();
        if (store.Choices.Count == 0)
        {
            Theme.MutedWrapped("未找到可用备份。请先保留原文件，将可用的完整存档放回上述位置，再点击“重新检查”。单角色导出文件不能直接用作 progress.json。");
            return;
        }
        Theme.MutedWrapped("请选择备份。日期为 UTC，pre-import 表示导入前备份。");
        foreach (var backup in store.Choices)
        {
            var status = backup.Sealed ? "校验通过" : "旧版，未校验";
            if (ImGui.Selectable($"{backup.Name}　{backup.Characters} 个角色　{status}", selectedBackup == backup))
                selectedBackup = backup;
        }
        if (selectedBackup == null) return;
        ImGui.Separator();
        Theme.MutedWrapped($"将用 {selectedBackup.Name} 恢复所有角色。现有文件会先另存到同一目录，备份之后的进度不会合并。");
        if (Theme.DangerButton(FontAwesomeIcon.Undo, "确认恢复所有角色"))
        {
            scene.LoadProgress(selectedBackup);
            selectedBackup = null;
        }
    }

    private static string DocumentsFolder => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    /// <paramref name="beforeSetup"/>: shown under the setup screen, where only importing makes sense.
    private void DrawBackup(SceneEngine engine, bool beforeSetup = false)
    {
        Theme.CardBox("backup", () =>
        {
            Theme.Heading(FontAwesomeIcon.Save, "备份");
            if (pendingImport is { } export)
            {
                DrawImportConfirm(engine, export);
                return;
            }

            if (beforeSetup)
            {
                Theme.MutedWrapped("进度丢失或更换电脑？导入已导出的进度，无需从头设置。");
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.FileImport, "导入进度")) OpenImportDialog();
                return;
            }

            if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.FileExport, "导出进度")) OpenExportDialog();
            ImGui.SameLine();
            if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.FileImport, "导入进度")) OpenImportDialog();
            Theme.MutedWrapped("每天自动备份，保留最近 7 天。重装或更换电脑前，可将进度导出到其他位置。"
                + "导入将替换当前角色的进度。");
        });
    }

    private void OpenExportDialog()
    {
        var name = SceneService.LocalCharacter is { } character ? character.Split('@')[0].Replace(' ', '-') : "角色";
        fileDialog.SaveFileDialog("导出进度", ".json", $"Corruption-{name}-{DateTime.Now:yyyy-MM-dd}", ".json",
            (ok, path) =>
            {
                if (!ok) return;
                if (scene.Export(path, DateTime.UtcNow) is { } error) Notifier.Error(error);
                else Notifier.Info($"进度已导出到 {path}。");
            }, DocumentsFolder);
    }

    private void OpenImportDialog()
    {
        if (scene.ImportRefusal() is { } refusal)
        {
            Notifier.Error(refusal);
            return;
        }
        fileDialog.OpenFileDialog("导入进度", ".json",
            (ok, paths) =>
            {
                if (!ok || paths.Count == 0) return;
                string text;
                try { text = File.ReadAllText(paths[0]); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Notifier.Error($"无法读取文件：{ex.Message}");
                    return;
                }
                if (ProgressExport.Parse(text, out var error) is { } export) pendingImport = export;
                else Notifier.Error(error!);
            }, 1, DocumentsFolder);
    }

    private void DrawImportConfirm(SceneEngine engine, ProgressExport export)
    {
        var save = export.Save!;
        ImGui.TextColored(Theme.Warning, $"替换当前角色的进度？等级 {engine.Save.Level} → 等级 {save.Level}");
        var from = export.Character.Length > 0 ? export.Character : "未知角色";
        var version = export.PluginVersion.Length > 0 ? $", Corruption {export.PluginVersion}" : "";
        Theme.MutedText($"来源：{from}，导出时间：{export.ExportedUtc.ToLocalTime():yyyy-MM-dd HH:mm}{version}。");
        if (SceneService.LocalCharacter is { } me && export.Character.Length > 0
            && !string.Equals(me, export.Character, StringComparison.OrdinalIgnoreCase))
            ImGui.TextColored(Theme.Warning, $"此备份来自 {export.Character}，并非当前角色 {me}。");
        if (string.IsNullOrEmpty(export.Seal)) ImGui.TextColored(Theme.Warning, "旧版导出文件不含校验信息，请确认文件来源。");
        else Theme.MutedText("文件校验通过。");
        Theme.MutedText("会先备份当前进度，其他角色不受影响。");

        if (Theme.DangerButton(FontAwesomeIcon.FileImport, "确认导入"))
        {
            pendingImport = null;
            if (scene.Import(export, DateTime.UtcNow) is { } error) Notifier.Error(error);
            else Notifier.Info($"已导入进度，当前等级 {save.Level}。");
        }
        ImGui.SameLine();
        if (ImGui.Button("取消")) pendingImport = null;
    }
}
