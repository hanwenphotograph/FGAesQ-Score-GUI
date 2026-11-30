using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Fgaesq.Desktop.Cleanup;

public partial class PhotoCleanupWindow : Window
{
    private readonly CleanupPhoto[] photos = [];
    private CleanupPhoto[] matches = [];

    public PhotoCleanupWindow() => InitializeComponent();

    internal PhotoCleanupWindow(CleanupPhoto[] photos) : this()
    {
        this.photos = photos;
        for (var stars = 1; stars <= 5; stars++)
            AddOption(RatingOptions, $"{stars} 星", stars, selected: true);

        AddOption(StatusOptions, "已复核 · 未保留", PhotoReviewStatus.NotKept, selected: true);
        AddOption(StatusOptions, "已复核 · 保留", PhotoReviewStatus.Kept);
        AddOption(StatusOptions, "待复核", PhotoReviewStatus.Pending);
        AddOption(StatusOptions, "未分入相似组", PhotoReviewStatus.Ungrouped);
        AddOption(StatusOptions, "尚未完成相似分析", PhotoReviewStatus.AnalysisIncomplete);
        RefreshMatches();
    }

    private void AddOption(Panel panel, string label, object value, bool selected = false)
    {
        var option = new CheckBox { Content = label, Tag = value, IsChecked = selected };
        option.IsCheckedChanged += (_, _) => RefreshMatches();
        panel.Children.Add(option);
    }

    private void RefreshMatches()
    {
        var ratings = ReadSelected<int>(RatingOptions);
        var statuses = ReadSelected<PhotoReviewStatus>(StatusOptions);
        matches = photos.Where(photo => ratings.Contains(photo.Stars) && statuses.Contains(photo.Status)).ToArray();
        Matches.ItemsSource = matches;
        MatchCount.Text = $"匹配 {matches.Length:N0} 张照片";
        RecyclePhotos.IsEnabled = matches.Length > 0;
    }

    private static HashSet<T> ReadSelected<T>(Panel panel) => panel.Children.OfType<CheckBox>()
        .Where(option => option.IsChecked == true).Select(option => (T)option.Tag!).ToHashSet();

    private void OnCancel(object? sender, RoutedEventArgs args) => Close();

    private void OnRecycle(object? sender, RoutedEventArgs args)
    {
        if (matches.Length > 0)
            Close(matches);
    }
}
