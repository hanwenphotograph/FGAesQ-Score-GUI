using Avalonia.Controls;
using Avalonia.Interactivity;
using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop;

public partial class MainWindow
{
    private async void OnRenameScored(object? sender, RoutedEventArgs args)
    {
        if (!RenameScored.IsEnabled || ranked.Count == 0)
            return;

        var selectedPath = (PhotosList.SelectedItem as DisplayPhoto)?.Path;
        var results = ranked;
        SetBusy(true, canCancel: false);
        PhotosList.IsEnabled = false;
        OpenOriginal.IsEnabled = false;
        ToolTip.SetTip(StatusLabel, null);
        StatusLabel.Text = "正在写入文件名…";

        try
        {
            await activePreview;
            var result = await Task.Run(() => PhotoRenamer.Rename(results));

            var updatedPaths = result.Renamed;
            string NewPath(string path) => updatedPaths.TryGetValue(path, out var updated) ? updated : path;
            if (updatedPaths.Count > 0)
            {
                ranked = results.Select(row => row with { Path = NewPath(row.Path) }).ToArray();
                groups = groups.Select(group => group with
                {
                    Paths = group.Paths.Select(NewPath).ToArray()
                }).ToArray();
                ShowRankedPhotos(selectedPath is null ? null : NewPath(selectedPath));
            }

            var status = $"已重命名 {updatedPaths.Count} 张 · 文件名已是最新 {result.Unchanged} 张";
            if (result.Failures.Count > 0)
            {
                var first = result.Failures[0];
                status += $" · 跳过 {result.Failures.Count} 张 · {first.Name}（{first.Reason}）";
                ToolTip.SetTip(StatusLabel, string.Join(Environment.NewLine,
                    result.Failures.Take(10).Select(failure => $"{failure.Name} · {failure.Reason}")));
            }

            StatusLabel.Text = status;
        }
        catch (Exception error)
        {
            StatusLabel.Text = $"重命名失败 · {error.Message}";
        }
        finally
        {
            PhotosList.IsEnabled = true;
            OpenOriginal.IsEnabled = PhotosList.SelectedItem is DisplayPhoto;
            SetBusy(false);
        }
    }

    private void ShowRankedPhotos(string? selectedPath = null)
    {
        var photos = ranked.Select(row => new DisplayPhoto(row.Group, row.Path, row.Rank, row.Score)).ToArray();
        var selection = Array.FindIndex(photos,
            photo => string.Equals(photo.Path, selectedPath, StringComparison.OrdinalIgnoreCase));
        PhotosList.ItemsSource = photos;
        PhotosList.SelectedIndex = selection >= 0 ? selection : photos.Length > 0 ? 0 : -1;
    }
}
