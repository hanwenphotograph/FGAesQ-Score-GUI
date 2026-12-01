using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media;

namespace Fgaesq.Desktop.Review;

public abstract class PhotoCardChoice(string path, int stars, string selectionLabel, bool selected, Action selectionChanged)
    : INotifyPropertyChanged
{
    private bool isSelected = selected;

    public string Path { get; } = path;
    public string Name => System.IO.Path.GetFileName(Path);
    public string StarsLabel { get; } = stars > 0 ? $"★ {stars}" : "未评分";
    public string SelectionLabel { get; } = selectionLabel;
    public virtual string? AiRankLabel => null;
    public virtual string? AiScoreLabel => null;
    public bool HasAiScore => AiScoreLabel is not null;
    public virtual IBrush? ScoreBrush => null;
    public virtual string? ScoreWarning => null;
    public bool HasScoreWarning => ScoreWarning is not null;
    public virtual string? ExclusionStatus => null;
    public bool HasExclusionStatus => ExclusionStatus is not null;

    public bool IsSelected
    {
        get => isSelected;
        set
        {
            if (isSelected == value)
                return;
            isSelected = value;
            NotifyPropertyChanged();
            selectionChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void NotifyPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
