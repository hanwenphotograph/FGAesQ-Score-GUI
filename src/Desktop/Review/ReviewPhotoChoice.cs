using System.Globalization;
using Avalonia.Media;

namespace Fgaesq.Desktop.Review;

public sealed class ReviewPhotoChoice
{
    private readonly ReviewPhoto photo;
    private readonly Action selectionChanged;
    private bool isKept;

    internal ReviewPhotoChoice(ReviewPhoto photo, int stars, double lowestScore, double highestScore,
        bool isKept, Action selectionChanged)
    {
        this.photo = photo;
        this.isKept = isKept;
        this.selectionChanged = selectionChanged;
        StarsLabel = $"★ {stars}";
        var color = photo.Score is { } score && double.IsFinite(score) && highestScore > lowestScore
            ? new HsvColor(1, 132 * Math.Clamp((score - lowestScore) / (highestScore - lowestScore), 0, 1), 0.46, 0.95).ToRgb()
            : Color.Parse("#B6C3C0");
        ScoreBrush = new SolidColorBrush(color);
    }

    public string Path => photo.Path;
    public string Name => System.IO.Path.GetFileName(Path);
    public string AiRankLabel => photo.Rank is { } rank ? $"AI 第 {rank} 名" : "";
    public string AiScoreLabel => photo.Score is { } score && double.IsFinite(score)
        ? score.ToString("0.0000", CultureInfo.InvariantCulture) : "—";
    public string StarsLabel { get; }
    public IBrush ScoreBrush { get; }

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
