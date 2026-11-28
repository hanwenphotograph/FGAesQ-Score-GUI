using System.Text.RegularExpressions;

namespace Fgaesq.Desktop.Inference;

internal sealed record RenameFailure(string Name, string Reason);

internal sealed record RenameResult(
    IReadOnlyDictionary<string, string> Renamed, int Unchanged, IReadOnlyList<RenameFailure> Failures);

internal static partial class PhotoRenamer
{
    private const string ModelName = "FGAesQ";
    private static readonly StringComparer PathComparer = StringComparer.OrdinalIgnoreCase;

    [GeneratedRegex(@"(?:_" + ModelName + @"-[0-9]+(?:\.[0-9]+)?)+\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HistoricalSuffix();

    public static RenameResult Rename(IReadOnlyList<RankRow> rows)
    {
        var renamed = new Dictionary<string, string>(PathComparer);
        var failures = new List<RenameFailure>();
        var candidates = new List<(RankRow Row, string Destination)>();
        var unchanged = 0;

        foreach (var row in rows.DistinctBy(row => row.Path, PathComparer))
        {
            if (!double.IsFinite(row.Score))
            {
                failures.Add(new(row.Name, "分数无效"));
                continue;
            }

            if (!File.Exists(row.Path))
            {
                failures.Add(new(row.Name, "无法找到或读取原文件"));
                continue;
            }

            var stem = HistoricalSuffix().Replace(Path.GetFileNameWithoutExtension(row.Path), "");
            var name = $"{stem}_{ModelName}-{row.ScoreLabel}{Path.GetExtension(row.Path)}";
            var destination = Path.Combine(Path.GetDirectoryName(row.Path)!, name);
            if (PathComparer.Equals(row.Path, destination))
                unchanged++;
            else
                candidates.Add((row, destination));
        }

        // Decide collisions before moving any originals, regardless of the displayed order.
        var ready = new List<(RankRow Row, string Destination)>();
        foreach (var target in candidates.GroupBy(candidate => candidate.Destination, PathComparer))
        {
            if (target.Count() > 1 || File.Exists(target.Key) || Directory.Exists(target.Key))
            {
                foreach (var candidate in target)
                    failures.Add(new(candidate.Row.Name, "目标名称已被占用"));
            }
            else
            {
                ready.Add(target.Single());
            }
        }

        foreach (var (row, destination) in ready)
        {
            try
            {
                File.Move(row.Path, destination, overwrite: false);
                renamed.Add(row.Path, destination);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                failures.Add(new(row.Name, error.Message));
            }
        }

        return new(renamed, unchanged, failures);
    }
}
