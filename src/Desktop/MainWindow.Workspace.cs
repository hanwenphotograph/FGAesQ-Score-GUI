using Avalonia.Controls;
using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Workspace;

namespace Fgaesq.Desktop;

public partial class MainWindow
{
    private WorkspaceState? workspace;
    private bool restoringWorkspace;
    private string? stateWarning;

    private WorkspaceSettings CurrentSettings => new(SeriesMode ? "series" : "single", DevicePicker.SelectedIndex switch
    {
        1 => "cuda",
        2 => "cpu",
        _ => "auto"
    });

    private async Task ImportAsync(Func<IReadOnlyList<PhotoGroup>> select, string[] roots)
    {
        var defaults = CurrentSettings;
        SetBusy(true, canCancel: false);
        StatusLabel.Text = "正在读取工作目录…";
        try
        {
            var imported = await Task.Run(() =>
            {
                var selection = select().Where(group => group.Paths.Count > 0).ToArray();
                return (Selection: selection, Workspace: WorkspaceState.Open(roots, selection, defaults));
            });
            groups = imported.Selection;
            (workspace, stateWarning) = imported.Workspace;
            restoringWorkspace = true;
            try
            {
                ModePicker.SelectedIndex = workspace.Settings.Mode == "series" ? 0 : 1;
                DevicePicker.SelectedIndex = workspace.Settings.Device switch { "cuda" => 1, "cpu" => 2, _ => 0 };
            }
            finally { restoringWorkspace = false; }
            PresentWorkspace();
        }
        finally { SetBusy(false); }
    }

    private void PresentWorkspace()
    {
        if (workspace?.Results is { } saved && saved.Mode == CurrentSettings.Mode)
        {
            ranked = saved.Rows;
            SetSimilarGroups(saved.Reviews);
            skipped = saved.Skipped;
            similaritySkipped = saved.SimilaritySkipped;
            ToolTip.SetTip(StatusLabel, null);
            ShowRankedPhotos();
            SetResultStatus("已恢复工作目录");
        }
        else
        {
            ResetResults();
            SetWorkspaceStatus(groups.Count == 0 ? "未找到支持的照片。" : "已导入照片，可以开始排序。");
        }
        UpdateResultActions();
    }

    private async void OnDeviceChanged(object? sender, SelectionChangedEventArgs args) =>
        await SaveWorkspaceSettingsAsync();

    private async Task SaveWorkspaceSettingsAsync()
    {
        if (restoringWorkspace || workspace is not { } activeWorkspace)
            return;

        var settings = CurrentSettings;
        SetBusy(true, canCancel: false);
        try
        {
            var warning = await Task.Run(() => activeWorkspace.SaveSettings(settings));
            if (warning is not null)
                SetWorkspaceStatus("已更新设置", warning);
        }
        catch (Exception error)
        {
            SetWorkspaceStatus($"配置保存失败 · {error.Message}");
        }
        finally { SetBusy(false); }
    }

    private void SetWorkspaceStatus(string message, string? warning = null)
    {
        warning ??= stateWarning;
        StatusLabel.Text = warning is null ? message : $"{message} · {warning}";
    }
}
