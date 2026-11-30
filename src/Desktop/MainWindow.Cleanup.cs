using Avalonia.Controls;
using Avalonia.Interactivity;
using Fgaesq.Desktop.Cleanup;
using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop;

public partial class MainWindow
{
    private bool cleaning;

    private async void OnConditionalCleanup(object? sender, RoutedEventArgs args)
    {
        if (!OperatingSystem.IsWindows() || !ConditionalCleanup.IsEnabled || workspace is not { } activeWorkspace)
            return;

        try
        {
            var dialog = new PhotoCleanupWindow(activeWorkspace.GetCleanupPhotos());
            var selection = await dialog.ShowDialog<CleanupPhoto[]?>(this);
            if (selection is not { Length: > 0 } || !IsVisible)
                return;

            cleaning = true;
            SetBusy(true, canCancel: false);
            PhotosList.IsEnabled = false;
            OpenOriginal.IsEnabled = false;
            WorkProgress.IsVisible = true;
            WorkProgress.IsIndeterminate = true;
            ToolTip.SetTip(StatusLabel, null);
            SetWorkspaceStatus($"正在将 {selection.Length:N0} 张照片移入回收站…");

            await activePreview;
            SetSimilarGroups(null);
            var result = await activeWorkspace.CleanupAsync(groups, selection);
            groups = result.Groups;
            PresentWorkspace();

            var status = $"已移入回收站 {result.Moved:N0} 张";
            if (result.Failures.Length > 0)
            {
                var first = result.Failures[0];
                status += $" · 未移入 {result.Failures.Length:N0} 张 · {Path.GetFileName(first.Path)}（{first.Reason}）";
                ToolTip.SetTip(StatusLabel, string.Join(Environment.NewLine, result.Failures.Take(10)
                    .Select(failure => $"{failure.Path} · {failure.Reason}")));
            }
            SetWorkspaceStatus(status, result.Warning);
        }
        catch (Exception error)
        {
            SetSimilarGroups(activeWorkspace.Results?.Reviews);
            SetWorkspaceStatus($"条件清理失败 · {error.Message}");
        }
        finally
        {
            if (cleaning)
            {
                cleaning = false;
                WorkProgress.IsVisible = false;
                PhotosList.IsEnabled = true;
                OpenOriginal.IsEnabled = PhotosList.SelectedItem is DisplayPhoto;
                SetBusy(false);
            }
        }
    }
}
