using System.Globalization;

namespace Fgaesq.Desktop.Inference;

public sealed record DisplayPhoto(string Group, string Path, int? Rank = null, double? Score = null, string? Review = null,
    double? Variance = null)
{
    public string Name => System.IO.Path.GetFileName(Path);
    public string RankLabel => Rank?.ToString(CultureInfo.InvariantCulture) ?? "—";
    public string ScoreLabel => Score?.ToString("0.0000", CultureInfo.InvariantCulture) ?? "—";
    public string GroupLabel => Review is null ? Group : $"{Group} · {Review}";
    public string? ScoreWarning => RatingSampling.Warning(Variance);
    public bool HasScoreWarning => RatingSampling.HasWarning(Variance);
}
