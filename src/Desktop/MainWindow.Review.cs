using Avalonia.Interactivity;
using Fgaesq.Desktop.Review;
using Fgaesq.Desktop.Review.Imaging;

namespace Fgaesq.Desktop;

public partial class MainWindow
{
    private SimilarPhotoGroup[]? similarGroups;
    private ReviewImageCache? reviewImages;
    private int similaritySkipped;

    private async void OnReviewSimilar(object? sender, RoutedEventArgs args)
    {
        if (!ReviewSimilar.IsEnabled)
            return;

        if (similarGroups is null)
        {
            using var cancellation = BeginWork("正在识别同星级相似照片…");
            try { await CompareSimilarAsync(CurrentSettings.Device, cancellation.Token); }
            catch (OperationCanceledException) { SetWorkspaceStatus("相似照片分析已取消。"); }
            catch (Exception error) { SetWorkspaceStatus($"相似照片分析失败 · {error.Message}"); }
            finally { EndWork(); }
        }
        await OpenReviewAsync();
    }

    private async Task CompareSimilarAsync(string device, CancellationToken cancellationToken)
    {
        if (worker is null || workspace is null)
            return;

        StatusLabel.Text = "正在识别同星级相似照片…";
        WorkProgress.IsIndeterminate = true;
        var result = await worker.CompareSimilarAsync(device, ranked, ShowProgress, cancellationToken);

        SetSimilarGroups(result.Groups);
        similaritySkipped = result.Skipped;
        var warning = await Task.Run(() => workspace.SaveSimilarity(result.Groups, result.Skipped));
        SetResultStatus("分析完成", warning);
    }

    private async Task OpenReviewAsync()
    {
        if (similarGroups is not { Length: > 0 } groups || workspace is not { } activeWorkspace || !IsVisible)
            return;

        try
        {
            if (reviewImages is null && worker is not null)
            {
                var first = Math.Max(0, Array.FindIndex(groups, group => group.KeptPaths is null));
                reviewImages = new ReviewImageCache(worker, groups.Skip(first).Concat(groups.Take(first).Reverse()));
            }

            var dialog = new PhotoReviewWindow(groups, reviewImages,
                (group, kept) => Task.Run(() => activeWorkspace.SaveDecision(group, kept)));
            await dialog.ShowDialog(this);
            if (dialog.Changed)
            {
                ShowRankedPhotos();
                SetResultStatus("复核进度已更新");
            }
        }
        catch (Exception error)
        {
            SetWorkspaceStatus($"打开相似照片复核失败 · {error.Message}");
        }
    }

    private void SetSimilarGroups(SimilarPhotoGroup[]? groups)
    {
        if (groups == similarGroups)
            return;

        reviewImages?.Dispose();
        reviewImages = null;
        similarGroups = groups;
    }

    private Dictionary<string, string> ReviewLabels()
    {
        var labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in similarGroups ?? [])
        {
            if (group.KeptPaths?.ToHashSet(StringComparer.OrdinalIgnoreCase) is not { } kept)
                continue;

            foreach (var photo in group.Photos)
                labels[photo.Path] = kept.Contains(photo.Path) ? "保留" : "未选作保留";
        }
        return labels;
    }

    private void SetResultStatus(string message, string? warning = null)
    {
        var status = $"{message} · 已评分 {ranked.Count} 张";
        if (skipped > 0)
            status += $" · 跳过 {skipped} 张无法读取的照片";
        if (similarGroups is { Length: 0 })
            status += " · 未发现同星级相似照片";
        else if (similarGroups is { } reviews)
            status += $" · 已复核 {reviews.Count(group => group.KeptPaths is not null)}/{reviews.Length} 组相似照片";
        if (similarGroups is not null && similaritySkipped > 0)
            status += $" · 有 {similaritySkipped} 张未能完成相似分析";
        SetWorkspaceStatus(status, warning);
    }
}
