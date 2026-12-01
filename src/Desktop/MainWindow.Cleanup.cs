using System.Runtime.Versioning;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Fgaesq.Desktop.Cleanup;
using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Workspace;

namespace Fgaesq.Desktop;

public partial class MainWindow
{
    private bool cleaning;
    private bool cleanupOpen;

    private async void OnConditionalCleanup(object? sender, RoutedEventArgs args)
    {
        if (!OperatingSystem.IsWindows() || cleanupOpen || !ConditionalCleanup.IsEnabled || workspace is not { } activeWorkspace)
            return;

        cleanupOpen = true;
        try { await CleanupPhotosAsync(activeWorkspace); }
        finally { cleanupOpen = false; }
    }

    [SupportedOSPlatform("windows")]
    private async Task CleanupPhotosAsync(WorkspaceState activeWorkspace)
    {
        try
        {
            var exclusions = await Task.Run(activeWorkspace.ReadCleanupExclusions);
            if (!IsVisible || !ConditionalCleanup.IsEnabled || workspace != activeWorkspace)
                return;

            var dialog = new PhotoCleanupWindow(activeWorkspace.GetCleanupPhotos(exclusions), previews, exclusions,
                (paths, excluded) => Task.Run(() => activeWorkspace.SaveCleanupExclusions(paths, excluded)));
            var request = await dialog.ShowDialog<CleanupRequest?>(this);
            if (request is not { Paths.Length: > 0 } || !IsVisible)
                return;

            cleaning = true;
            SetBusy(true, canCancel: false);
            PhotosList.IsEnabled = false;
            OpenOriginal.IsEnabled = false;
            WorkProgress.IsVisible = true;
            WorkProgress.IsIndeterminate = true;
            ToolTip.SetTip(StatusLabel, null);
            SetWorkspaceStatus($"正在将 {request.Paths.Length:N0} 张照片移入回收站…");

            await activePreview;
            SetSimilarGroups(null);
            var currentGroups = groups;
            Task<CleanupResult> RecycleAsync() => activeWorkspace.CleanupAsync(currentGroups, request);
            var result = previews is null ? await RecycleAsync() : await previews.WithoutPreloadingAsync(RecycleAsync);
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
            if (workspace == activeWorkspace)
            {
                SetSimilarGroups(activeWorkspace.Results?.Reviews);
                SetWorkspaceStatus($"条件清理失败 · {error.Message}");
            }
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
