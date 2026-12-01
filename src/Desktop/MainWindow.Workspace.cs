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
    }, RatingPassesPicker.SelectedIndex < 0 ? RatingSampling.DefaultPasses : RatingPassesPicker.SelectedIndex + 1);

    private async Task ImportAsync(WorkspaceVisit visit, bool fromHistory = false)
    {
        var defaults = CurrentSettings;
        SetBusy(true, canCancel: false);
        StatusLabel.Text = "正在读取工作目录…";
        try
        {
            var imported = await Task.Run(() =>
            {
                var selection = visit.SelectPhotos();
                var requiredConfigs = fromHistory ? visit.ConfigDirectories().ToHashSet(StringComparer.OrdinalIgnoreCase) : null;
                var (state, warning) = WorkspaceState.Open(visit.Folders, selection, defaults, requiredConfigs);
                var remembered = fromHistory || visit.Folders.Length > 0
                    ? visit : new WorkspaceVisit([], selection.SelectMany(group => group.Paths).ToArray());
                var historyWarning = workspaceHistory.Remember(remembered);
                if (historyWarning is not null)
                    warning = warning is null ? historyWarning : $"{warning} · {historyWarning}";
                return (Selection: selection, State: state, Warning: warning);
            });
            groups = imported.Selection;
            workspace = imported.State;
            stateWarning = imported.Warning;
            restoringWorkspace = true;
            try
            {
                ModePicker.SelectedIndex = workspace.Settings.Mode == "series" ? 0 : 1;
                DevicePicker.SelectedIndex = workspace.Settings.Device switch { "cuda" => 1, "cpu" => 2, _ => 0 };
                RatingPassesPicker.SelectedIndex = workspace.Settings.RatingPasses - 1;
            }
            finally { restoringWorkspace = false; }
            PresentWorkspace();
            previews?.Preload(imported.Selection.SelectMany(group => group.Paths));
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

    private async void OnRatingPassesChanged(object? sender, SelectionChangedEventArgs args)
    {
        if (restoringWorkspace || SelectionLabel is null)
            return;
        UpdateSelection();
        await SaveWorkspaceSettingsAsync();
    }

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
