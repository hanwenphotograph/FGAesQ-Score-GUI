using Avalonia.Interactivity;
using Fgaesq.Desktop.Metadata;
using Fgaesq.Desktop.Review;

namespace Fgaesq.Desktop;

public partial class MainWindow
{
    private SimilarPhotoGroup[]? similarGroups;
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

        cancellationToken.ThrowIfCancellationRequested();
        StatusLabel.Text = "正在识别同星级相似照片…";
        WorkProgress.IsIndeterminate = true;
        var ratings = PhotoRatingScale.FromRows(ranked);
        var candidates = ratings.GroupBy(photo => photo.Stars).Where(group => group.Skip(1).Any())
            .SelectMany(group => group).ToArray();
        var result = candidates.Length > 0
            ? await worker.CompareSimilarAsync(device, candidates, ShowProgress, cancellationToken)
            : (Groups: Array.Empty<SimilarPhotoGroup>(), Skipped: 0);

        similarGroups = result.Groups;
        similaritySkipped = result.Skipped;
        var warning = await Task.Run(() => workspace.SaveSimilarity(result.Groups, result.Skipped));
        SetResultStatus("分析完成", warning);
    }

    private async Task OpenReviewAsync()
    {
        if (similarGroups is not { Length: > 0 } || workspace is not { } activeWorkspace || !IsVisible)
            return;

        try
        {
            var dialog = new PhotoReviewWindow(similarGroups, worker,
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
