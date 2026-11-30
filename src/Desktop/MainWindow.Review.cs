using Avalonia.Interactivity;
using Fgaesq.Desktop.Review;
using Fgaesq.Desktop.Review.Imaging;

namespace Fgaesq.Desktop;

public partial class MainWindow
{
    private SimilarPhotoGroup[]? similarGroups;
    private ReviewImageCache? reviewImages;
    private int similaritySkipped;
    private int ReviewedGroupCount => similarGroups?.Count(group => group.KeptPaths is not null) ?? 0;

    private async void OnReviewSimilar(object? sender, RoutedEventArgs args)
    {
        if (!ReviewSimilar.IsEnabled)
            return;

        if (similarGroups is null || (worker is not null && workspace?.Results?.NeedsSimilarityRefresh == true))
        {
            using var cancellation = BeginWork("正在识别相似照片…");
            try { await CompareSimilarAsync(CurrentSettings.Device, cancellation.Token); }
            catch (OperationCanceledException)
            {
                SetWorkspaceStatus("相似照片分析已取消。");
                return;
            }
            catch (Exception error)
            {
                SetWorkspaceStatus($"相似照片分析失败 · {error.Message}");
                return;
            }
            finally { EndWork(); }
        }
        await OpenReviewAsync();
    }

    private async Task CompareSimilarAsync(string device, CancellationToken cancellationToken)
    {
        if (worker is null || workspace?.Results is not { } results)
            return;

        StatusLabel.Text = "正在识别相似照片…";
        WorkProgress.IsIndeterminate = true;
        var result = await worker.CompareSimilarAsync(device, results.RatingPasses, results.GetRatings(), ShowProgress, cancellationToken);

        var warning = await Task.Run(() => workspace.SaveSimilarity(result.Groups, result.Skipped));
        SetSimilarGroups(result.Groups);
        similaritySkipped = result.Skipped;
        ShowRankedPhotos();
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

            var dialog = new PhotoReviewWindow(groups, ranked, reviewImages,
                (group, kept) => Task.Run(() => activeWorkspace.SaveDecision(group, kept)));
            dialog.DecisionSaved += UpdateReviewCount;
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
        UpdateReviewCount();
    }

    private void UpdateReviewCount() => ReviewCount.Text = $"{ReviewedGroupCount}/{similarGroups?.Length ?? 0}已复核!";

    private Dictionary<string, string> ReviewLabels() => (workspace?.ReadSavedReviewChoices() ?? [])
        .ToDictionary(choice => choice.Path, choice => choice.Keep ? "保留" : "未选作保留",
            StringComparer.OrdinalIgnoreCase);

    private void SetResultStatus(string message, string? warning = null)
    {
        var status = $"{message} · 已评分 {ranked.Count} 张";
        if (workspace?.Results is { RatingPasses: > 1 } results)
            status += $" · {results.RatingPasses} 次取平均";
        if (skipped > 0)
            status += $" · 跳过 {skipped} 张无法读取的照片";
        if (similarGroups is { Length: 0 })
            status += " · 未发现相似照片";
        else if (similarGroups is { } reviews)
            status += $" · 已复核 {ReviewedGroupCount}/{reviews.Length} 组相似照片";
        if (similarGroups is not null && similaritySkipped > 0)
            status += $" · 有 {similaritySkipped} 张未能完成相似分析";
        SetWorkspaceStatus(status, warning);
    }
}
