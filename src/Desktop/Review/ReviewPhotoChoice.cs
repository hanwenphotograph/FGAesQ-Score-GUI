using System.Globalization;
using Avalonia.Media;
using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop.Review;

internal sealed class ReviewPhotoChoice(ReviewPhoto photo, int stars, IBrush scoreBrush, bool kept, Action selectionChanged)
    : PhotoCardChoice(photo.Path, stars, "保留", kept, selectionChanged)
{
    public override string AiRankLabel => photo.Rank is { } rank ? $"AI 第 {rank} 名" : "";
    public override string AiScoreLabel => photo.Score is { } score && double.IsFinite(score)
        ? score.ToString("0.0000", CultureInfo.InvariantCulture) : "—";
    public override IBrush ScoreBrush { get; } = scoreBrush;
    public override string? ScoreWarning => RatingSampling.Warning(photo.Variance);
}
