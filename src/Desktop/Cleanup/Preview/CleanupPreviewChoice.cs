using Fgaesq.Desktop.Review;

namespace Fgaesq.Desktop.Cleanup.Preview;

internal sealed class CleanupPreviewChoice(CleanupPhoto photo, CleanupCriteria criteria, bool isExcluded, Action selectionChanged)
    : PhotoCardChoice(photo.Path, photo.Stars, "选中", false, selectionChanged)
{
    private bool excluded = isExcluded;

    public CleanupPhoto Photo { get; } = photo;
    public double Aspect { get; set; } = 1.5;
    public override string? ScoreWarning => Photo.HasScoreWarning ? "评分波动较大" : null;
    public bool IsExcluded => excluded;
    public bool CanRecycle => criteria.Matches(Photo, excluded);
    public override string? ExclusionStatus => excluded ? "已移出" : CanRecycle ? null : "不符合条件";

    public void SetExcluded(bool value)
    {
        if (excluded == value)
            return;
        excluded = value;
        NotifyPropertyChanged(nameof(ExclusionStatus));
        NotifyPropertyChanged(nameof(HasExclusionStatus));
    }
}

internal sealed record CleanupPreviewHeading(int Section, string Title, int Count, bool IsCollapsed)
{
    public string Label => $"{Title} · {Count:N0} 张";
    public string Arrow => IsCollapsed ? "▸" : "▾";
    public string ToggleLabel => $"{(IsCollapsed ? "展开" : "折叠")}{Label}";
}
