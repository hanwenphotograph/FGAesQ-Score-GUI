using System.Globalization;
using System.Text;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop;

public partial class MainWindow
{
    private async void OnRank(object? sender, RoutedEventArgs args)
    {
        if (worker is null || currentRank is not null || groups.Count == 0)
            return;

        var device = DevicePicker.SelectedIndex switch
        {
            1 => "cuda",
            2 => "cpu",
            _ => "auto"
        };
        using var cancellation = new CancellationTokenSource();
        currentRank = cancellation;
        skipped = 0;
        ToolTip.SetTip(StatusLabel, null);
        SetBusy(true);
        WorkProgress.Value = 0;
        WorkProgress.IsVisible = true;
        WorkProgress.IsIndeterminate = true;
        StatusLabel.Text = "正在加载本地模型…";
        try
        {
            var request = new RankRequest(SeriesMode ? "series" : "single", device, groups);
            ranked = await worker.RankAsync(request, ShowProgress, cancellation.Token);
            ShowRankedPhotos();
            ResultsTitle.Text = SeriesMode ? "分组排序结果" : "独立评分结果";
            StatusLabel.Text = skipped > 0
                ? $"完成 · 已评分 {ranked.Count} 张 · 跳过 {skipped} 张无法读取的照片"
                : $"完成 · 已评分 {ranked.Count} 张";
        }
        catch (OperationCanceledException)
        {
            StatusLabel.Text = "已取消排序。";
        }
        catch (Exception error)
        {
            StatusLabel.Text = $"排序失败 · {error.Message}";
        }
        finally
        {
            currentRank = null;
            WorkProgress.IsVisible = false;
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy, bool canCancel = true)
    {
        PickFiles.IsEnabled = !busy;
        PickFolders.IsEnabled = !busy;
        ModePicker.IsEnabled = !busy;
        DevicePicker.IsEnabled = !busy;
        CancelRank.IsVisible = busy && canCancel;
        CancelRank.IsEnabled = busy && canCancel;
        ExportCsv.IsEnabled = !busy && ranked.Count > 0;
        WriteRatings.IsEnabled = !busy && ratingWriter is not null && ranked.Any(row => double.IsFinite(row.Score));
        if (busy)
            StartRank.IsEnabled = false;
        else
            UpdateSelection();
    }

    private void ShowRankedPhotos()
    {
        var photos = ranked.Select(row => new DisplayPhoto(row.Group, row.Path, row.Rank, row.Score)).ToArray();
        PhotosList.ItemsSource = photos;
        PhotosList.SelectedIndex = photos.Length > 0 ? 0 : -1;
    }

    private void ShowProgress(WorkerEvent message)
    {
        switch (message.Type)
        {
            case "device":
                DeviceLabel.Text = message.Message;
                break;
            case "performance":
                ToolTip.SetTip(DeviceLabel, message.Message);
                DeviceLabel.Text += " · 并行";
                break;
            case "status":
                StatusLabel.Text = message.Message;
                break;
            case "progress":
                WorkProgress.IsIndeterminate = false;
                WorkProgress.Value = 100d * message.Completed / Math.Max(1, message.Total);
                StatusLabel.Text = $"{message.Message} · {message.Completed:N0} / {message.Total:N0}";
                break;
            case "result":
                skipped = message.Skipped;
                break;
        }
    }

    private void OnCancel(object? sender, RoutedEventArgs args)
    {
        CancelRank.IsEnabled = false;
        currentRank?.Cancel();
    }

    private async void OnExport(object? sender, RoutedEventArgs args)
    {
        if (ranked.Count == 0)
            return;
        try
        {
            var results = ranked;
            var file = await StorageProvider.SaveFilePickerAsync(new()
            {
                Title = "导出排序结果",
                SuggestedFileName = "照片排序.csv",
                DefaultExtension = "csv",
                FileTypeChoices = new[] { new FilePickerFileType("CSV") { Patterns = new[] { "*.csv" } } }
            });
            if (file is null)
                return;

            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek)
                stream.SetLength(0);
            await using var writer = new StreamWriter(stream, new UTF8Encoding(true));
            await writer.WriteLineAsync("组别,名次,文件名,审美分,完整路径");
            foreach (var row in results)
                await writer.WriteLineAsync(string.Join(",", Escape(row.Group), row.Rank.ToString(CultureInfo.InvariantCulture),
                    Escape(row.Name), row.Score.ToString("0.000000", CultureInfo.InvariantCulture), Escape(row.Path)));

            StatusLabel.Text = $"已导出 {results.Count} 张照片的排名。";
        }
        catch (Exception error)
        {
            StatusLabel.Text = $"导出失败 · {error.Message}";
        }
    }

    private static string Escape(string value)
    {
        if (value.Length > 0 && "=+-@\t\r\n".Contains(value[0]))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
