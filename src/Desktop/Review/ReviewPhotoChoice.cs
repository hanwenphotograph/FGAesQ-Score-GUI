using System.Globalization;

namespace Fgaesq.Desktop.Review;

public sealed class ReviewPhotoChoice
{
    private readonly ReviewPhoto photo;
    private readonly Action selectionChanged;
    private bool isKept;

    internal ReviewPhotoChoice(ReviewPhoto photo, bool isKept, Action selectionChanged)
    {
        this.photo = photo;
        this.isKept = isKept;
        this.selectionChanged = selectionChanged;
    }

    public string Path => photo.Path;
    public string Name => System.IO.Path.GetFileName(Path);
    public string AiLabel => photo.Rank is { } rank && photo.Score is { } score
        ? $"AI 第 {rank} 名 · {score.ToString("0.0000", CultureInfo.InvariantCulture)}"
        : "AI 评分不可用";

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
