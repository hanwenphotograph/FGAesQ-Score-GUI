using System.Text.Json;
using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Metadata;
using Fgaesq.Desktop.Workspace;

namespace Fgaesq.Desktop.CommandLine;

internal static class CliCommands
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<int> RunAsync(CliOptions options, WorkspaceState workspace, IReadOnlyList<PhotoGroup> groups,
        CancellationToken cancellationToken)
    {
        if (options.Command == "score")
            return await ScoreAsync(options, workspace, groups, cancellationToken);
        if (options.Command == "status")
        {
            PrintStatus(options, workspace.Results, workspace.Settings);
            return 0;
        }

        var results = workspace.Results ?? throw new InvalidOperationException("没有可恢复的评分，请对同一批照片运行 score。");
        cancellationToken.ThrowIfCancellationRequested();
        switch (options.Command)
        {
            case "review":
                CliReview.Run(options, workspace, results);
                return 0;
            case "export":
                await ExportAsync(options, results.Rows, cancellationToken);
                return 0;
            case "write-ratings":
                return await WriteRatingsAsync(options, workspace, results.GetRatings());
            default:
                throw new CliUsageException($"未知命令 {options.Command}。");
        }
    }

    private static async Task<int> ScoreAsync(CliOptions options, WorkspaceState workspace,
        IReadOnlyList<PhotoGroup> groups, CancellationToken cancellationToken)
    {
        if (groups.Count == 0)
            throw new CliUsageException("目录中没有支持的照片。");

        var settings = new WorkspaceSettings(options.Mode ?? workspace.Settings.Mode, options.Device ?? workspace.Settings.Device,
            options.RatingPasses ?? workspace.Settings.RatingPasses);
        var worker = new Lazy<FgaWorker>(() => new FgaWorker(PackageLayout.Find()));
        var results = workspace.Results;
        cancellationToken.ThrowIfCancellationRequested();
        if (options.Rescore || results is null || results.Mode != settings.Mode || results.RatingPasses != settings.RatingPasses)
        {
            var stamps = workspace.Capture();
            var request = new RankRequest(settings.Mode, settings.Device, groups, settings.RatingPasses);
            var ranking = await worker.Value.RankAsync(request, ShowProgress, cancellationToken);
            RequireSaved(workspace.SaveRanking(settings, ranking.Rows, ranking.Skipped, stamps));
            results = workspace.Results!;
        }
        else
        {
            RequireSaved(workspace.SaveSettings(settings));
        }

        if (results.Reviews is null || results.NeedsSimilarityRefresh)
        {
            var similarity = await worker.Value.CompareSimilarAsync(settings.Device, results.RatingPasses, results.GetRatings(), ShowProgress, cancellationToken);
            RequireSaved(workspace.SaveSimilarity(similarity.Groups, similarity.Skipped));
            results = workspace.Results!;
        }

        PrintStatus(options, results, settings);
        return results.Rows.Length > 0 ? 0 : 1;
    }

    private static async Task ExportAsync(CliOptions options, IReadOnlyList<RankRow> rows, CancellationToken cancellationToken)
    {
        var output = Path.GetFullPath(options.Output!);
        var temporary = Path.Combine(Path.GetDirectoryName(output)!, $".fgaesq-export-{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await RankCsv.WriteAsync(stream, rows, cancellationToken);
            File.Move(temporary, output);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
        Print(options, new { output, count = rows.Count }, $"已导出 {rows.Count} 张照片 · {output}");
    }

    private static async Task<int> WriteRatingsAsync(CliOptions options, WorkspaceState workspace, PhotoRating[] photos)
    {
        if (photos.Length == 0)
            throw new InvalidOperationException("没有可写入的星级。");

        var executable = Path.Combine(PackageLayout.Find().Root, "runtime", "exiftool", "exiftool.exe");
        if (!File.Exists(executable))
            throw new FileNotFoundException("整合包内缺少 ExifTool。");

        var before = workspace.Capture();
        var result = await new PhotoRatingWriter(executable).WriteAsync(photos);
        var failures = result.Failures.Select(failure => failure.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        RequireSaved(workspace.RefreshMetadata(before, photos.Select(photo => photo.Path).Where(path => !failures.Contains(path))));
        Print(options, result, $"已写入 {result.Written} 张 · 已是该分级 {result.Unchanged} 张 · 跳过 {failures.Count} 张");
        if (!options.Json)
            foreach (var failure in result.Failures)
                Console.Error.WriteLine($"{failure.Path} · {failure.Reason}");
        return failures.Count == 0 ? 0 : 1;
    }

    public static void RequireSaved(string? warning)
    {
        if (warning is not null)
            throw new IOException(warning);
    }

    public static void Print<T>(CliOptions options, T value, string text) =>
        Console.WriteLine(options.Json ? JsonSerializer.Serialize(value, Json) : text);

    private static void PrintStatus(CliOptions options, WorkspaceResults? results, WorkspaceSettings settings)
    {
        var details = new
        {
            saved = results is not null,
            mode = results?.Mode ?? settings.Mode,
            device = settings.Device,
            scored = results?.Rows.Length ?? 0,
            skipped = results?.Skipped ?? 0,
            ratingPasses = results?.RatingPasses ?? settings.RatingPasses,
            highVariance = results?.Rows.Count(row => RatingSampling.HasWarning(row.Variance)) ?? 0,
            similarityComplete = results?.Reviews is not null,
            similaritySkipped = results?.SimilaritySkipped ?? 0,
            groups = results?.Reviews?.Length ?? 0,
            reviewed = results?.Reviews?.Count(group => group.KeptPaths is not null) ?? 0
        };
        var status = $"已评分 {details.scored} 张 · 每张 {details.ratingPasses} 次 · 波动较大 {details.highVariance} 张 · 跳过 {details.skipped} 张";
        status += details.similarityComplete
            ? $" · 已复核 {details.reviewed}/{details.groups} 组 · 相似分析跳过 {details.similaritySkipped} 张"
            : " · 相似分析尚未完成";
        Print(options, details, details.saved ? status : "没有可恢复的评分结果。");
    }

    private static void ShowProgress(WorkerEvent message)
    {
        if (message.Type == "progress")
            Console.Error.WriteLine($"{message.Message} · {message.Completed}/{message.Total}");
        else if (message.Type is "status" or "device")
            Console.Error.WriteLine(message.Message);
    }
}
