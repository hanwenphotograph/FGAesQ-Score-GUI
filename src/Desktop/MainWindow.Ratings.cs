using Avalonia.Controls;
using Avalonia.Interactivity;
using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Metadata;

namespace Fgaesq.Desktop;

public partial class MainWindow
{
    private async void OnWriteRatings(object? sender, RoutedEventArgs args)
    {
        if (!WriteRatings.IsEnabled || ratingWriter is null || workspace is not { } activeWorkspace)
            return;

        var photos = PhotoRatingScale.FromRows(ranked);
        if (photos.Length == 0)
            return;

        SetBusy(true, canCancel: false);
        PhotosList.IsEnabled = false;
        OpenOriginal.IsEnabled = false;
        WorkProgress.IsVisible = true;
        WorkProgress.IsIndeterminate = true;
        ToolTip.SetTip(StatusLabel, null);
        StatusLabel.Text = "正在写入照片分级…";

        try
        {
            await activePreview;
            var before = await Task.Run(activeWorkspace.Capture);
            var result = await ratingWriter.WriteAsync(photos);
            var status = $"已写入分级 {result.Written} 张 · 已是该分级 {result.Unchanged} 张";
            if (result.Failures.Count > 0)
            {
                var first = result.Failures[0];
                status += $" · 跳过 {result.Failures.Count} 张 · {Path.GetFileName(first.Path)}（{first.Reason}）";
                ToolTip.SetTip(StatusLabel, string.Join(Environment.NewLine, result.Failures.Take(10)
                    .Select(failure => $"{Path.GetFileName(failure.Path)} · {failure.Reason}")));
            }

            var failed = result.Failures.Select(failure => failure.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var written = photos.Select(photo => photo.Path).Where(path => !failed.Contains(path));
            var warning = await Task.Run(() => activeWorkspace.RefreshMetadata(before, written));
            SetWorkspaceStatus(status, warning);
        }
        catch (Exception error)
        {
            StatusLabel.Text = $"写入分级失败 · {error.Message}";
        }
        finally
        {
            WorkProgress.IsVisible = false;
            PhotosList.IsEnabled = true;
            OpenOriginal.IsEnabled = PhotosList.SelectedItem is DisplayPhoto;
            SetBusy(false);
        }
    }
}
