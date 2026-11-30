using System.Globalization;
using Fgaesq.Desktop.Review;
using Fgaesq.Desktop.Workspace;

namespace Fgaesq.Desktop.CommandLine;

internal static class CliReview
{
    public static void Run(CliOptions options, WorkspaceState workspace, WorkspaceResults results)
    {
        var groups = results.Reviews ?? throw new InvalidOperationException("相似分析尚未完成，运行 score 可继续。");
        if (options.Group is { } number)
        {
            var group = groups.FirstOrDefault(candidate => candidate.Id == number)
                ?? throw new CliUsageException($"没有第 {number} 组相似照片。");
            if (options.Keep is { } keep)
                Save(workspace, group, keep);
            groups = [group];
        }

        var display = groups.Select(Describe).ToArray();
        var text = options.Json ? "" : string.Join(Environment.NewLine, display.Select(Format));
        CliCommands.Print(options, display, display.Length == 0 ? "没有相似照片。" : text);
    }

    private static void Save(WorkspaceState workspace, SimilarPhotoGroup group, int[] keep)
    {
        if (keep.Any(index => index > group.Photos.Length))
            throw new CliUsageException($"第 {group.Id} 组只有 {group.Photos.Length} 张照片。");

        var paths = keep.Select(index => group.Photos[index - 1].Path).ToArray();
        CliCommands.RequireSaved(workspace.SaveDecision(group, paths));
        group.KeptPaths = paths;
    }

    private static GroupDetails Describe(SimilarPhotoGroup group)
    {
        var kept = group.KeptPaths?.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var previous = kept is null ? group.PreviousKeptPaths?.ToHashSet(StringComparer.OrdinalIgnoreCase) : null;
        var photos = group.Photos.Select((photo, index) =>
            new PhotoDetails(index + 1, photo.Path, photo.Rank, photo.Score, kept?.Contains(photo.Path),
                photo.Stars ?? group.Stars, previous?.Contains(photo.Path) == true ? true : null, photo.Variance)).ToArray();
        return new(group.Id, group.Stars, kept is not null, photos);
    }

    private static string Format(GroupDetails group)
    {
        var minimum = group.Photos.Min(photo => photo.Stars);
        var stars = minimum == group.Stars ? $"{group.Stars} 星" : $"{minimum}–{group.Stars} 星";
        var lines = new List<string> { $"第 {group.Id} 组 · {stars} · {(group.Reviewed ? "已复核" : "待复核")}" };
        foreach (var photo in group.Photos)
        {
            var score = photo.AiScore?.ToString("0.0000", CultureInfo.InvariantCulture);
            var ai = photo.AiRank is { } rank ? $"AI 第 {rank} 名 · {score}" : "AI 评分不可用";
            var decision = photo.Kept switch
            {
                true => " · 保留",
                false => " · 未选作保留",
                null => photo.PreviouslyKept == true ? " · 上次保留" : ""
            };
            lines.Add($"  {photo.Index}. {photo.Path} · {photo.Stars} 星 · {ai}{decision}");
        }
        return string.Join(Environment.NewLine, lines);
    }

    private sealed record GroupDetails(int Id, int Stars, bool Reviewed, PhotoDetails[] Photos);
    private sealed record PhotoDetails(int Index, string Path, int? AiRank, double? AiScore, bool? Kept,
        int Stars, bool? PreviouslyKept, double? Variance);
}
