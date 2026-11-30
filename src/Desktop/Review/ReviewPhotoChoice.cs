using System.Globalization;
using Avalonia.Media;
using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop.Review;

public sealed class ReviewPhotoChoice
{
    private readonly ReviewPhoto photo;
    private readonly Action selectionChanged;
    private bool isKept;

    internal ReviewPhotoChoice(ReviewPhoto photo, int stars, IBrush scoreBrush,
        bool isKept, Action selectionChanged)
    {
        this.photo = photo;
        this.isKept = isKept;
        this.selectionChanged = selectionChanged;
        StarsLabel = $"★ {stars}";
        ScoreBrush = scoreBrush;
    }

    public string Path => photo.Path;
    public string Name => System.IO.Path.GetFileName(Path);
    public string AiRankLabel => photo.Rank is { } rank ? $"AI 第 {rank} 名" : "";
    public string AiScoreLabel => photo.Score is { } score && double.IsFinite(score)
        ? score.ToString("0.0000", CultureInfo.InvariantCulture) : "—";
    public string StarsLabel { get; }
    public IBrush ScoreBrush { get; }
    public string? ScoreWarning => RatingSampling.Warning(photo.Variance);
    public bool HasScoreWarning => RatingSampling.HasWarning(photo.Variance);

    public bool IsKept
    {
        get => isKept;
        set
        {
            if (isKept == value)
                return;
            isKept = value;
            selectionChanged();
        }
    }
}
