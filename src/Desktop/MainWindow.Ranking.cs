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
        if (worker is null || workspace is null || currentRank is not null || groups.Count == 0)
            return;

        var settings = CurrentSettings;
        var activeWorkspace = workspace;
        var scoresReady = false;
        var openReview = false;
        using var cancellation = BeginWork("正在加载本地模型…");
        try
        {
            var stamps = await Task.Run(activeWorkspace.Capture, cancellation.Token);
            var request = new RankRequest(settings.Mode, settings.Device, groups);
            var result = await worker.RankAsync(request, ShowProgress, cancellation.Token);
            ranked = result.Rows;
            skipped = result.Skipped;
            similarGroups = null;
            scoresReady = true;
            ShowRankedPhotos();
            var warning = await Task.Run(() => activeWorkspace.SaveRanking(settings, ranked, skipped, stamps));
            stateWarning = warning;
            SetResultStatus("评分完成");
            await CompareSimilarAsync(settings.Device, cancellation.Token);
            openReview = true;
        }
        catch (OperationCanceledException)
        {
            SetWorkspaceStatus(scoresReady ? "评分已完成 · 相似照片分析已取消。" : "已取消排序。");
        }
        catch (Exception error)
        {
            var stage = scoresReady ? "相似照片分析失败" : "排序失败";
            SetWorkspaceStatus($"{stage} · {error.Message}");
        }
        finally { EndWork(); }
        if (openReview)
            await OpenReviewAsync();
    }

    private CancellationTokenSource BeginWork(string message)
    {
        var cancellation = new CancellationTokenSource();
        currentRank = cancellation;
        ToolTip.SetTip(StatusLabel, null);
        SetBusy(true);
        WorkProgress.Value = 0;
        WorkProgress.IsVisible = true;
        WorkProgress.IsIndeterminate = true;
        StatusLabel.Text = message;
        return cancellation;
    }

    private void EndWork()
    {
        currentRank = null;
        WorkProgress.IsVisible = false;
        SetBusy(false);
    }

    private void SetBusy(bool busy, bool canCancel = true)
    {
        PickFiles.IsEnabled = !busy;
        PickFolders.IsEnabled = !busy;
        ModePicker.IsEnabled = !busy;
        DevicePicker.IsEnabled = !busy;
        CancelRank.IsVisible = busy && canCancel;
        CancelRank.IsEnabled = busy && canCancel;
        UpdateResultActions(busy);
        if (busy)
            StartRank.IsEnabled = false;
        else
            UpdateSelection();
    }

    private void UpdateResultActions(bool busy = false)
    {
        ExportCsv.IsEnabled = !busy && ranked.Count > 0;
        WriteRatings.IsEnabled = !busy && ratingWriter is not null && ranked.Any(row => double.IsFinite(row.Score));
        ReviewSimilar.IsEnabled = !busy && (similarGroups is { Length: > 0 } ||
            (similarGroups is null && worker is not null && ranked.Count > 1));
    }

    private void ShowRankedPhotos()
    {
        var selected = (PhotosList.SelectedItem as DisplayPhoto)?.Path;
        var decisions = ReviewLabels();
        var photos = ranked.Select(row => new DisplayPhoto(row.Group, row.Path, row.Rank, row.Score,
            decisions.GetValueOrDefault(row.Path))).ToArray();
        ResultsTitle.Text = SeriesMode ? "分组排序结果" : "独立评分结果";
        PhotosList.ItemsSource = photos;
        PhotosList.SelectedIndex = photos.Length == 0 ? -1 : Math.Max(0, Array.FindIndex(photos,
            photo => StringComparer.OrdinalIgnoreCase.Equals(photo.Path, selected)));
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
                WorkProgress.IsIndeterminate = true;
                StatusLabel.Text = message.Message;
                break;
            case "progress":
                WorkProgress.IsIndeterminate = false;
                WorkProgress.Value = 100d * message.Completed / Math.Max(1, message.Total);
                StatusLabel.Text = $"{message.Message} · {message.Completed:N0} / {message.Total:N0}";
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
