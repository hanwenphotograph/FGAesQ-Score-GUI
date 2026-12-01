using Avalonia.Controls;
using Avalonia.Interactivity;
using Fgaesq.Desktop.Cleanup.Preview;
using Fgaesq.Desktop.Inference.Previews;
using Fgaesq.Desktop.Workspace;

namespace Fgaesq.Desktop.Cleanup;

public partial class PhotoCleanupWindow : Window
{
    private readonly CleanupPhoto[] photos = [];
    private readonly PreviewCache? previews;
    private readonly HashSet<string> exclusions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<IReadOnlyList<string>, bool, Task<CleanupExclusionUpdate>>? saveExclusions;
    private CleanupPhoto[] matches = [];
    private CleanupCriteria? criteria;

    public PhotoCleanupWindow() => InitializeComponent();

    internal PhotoCleanupWindow(CleanupPhoto[] photos, PreviewCache? previews, HashSet<string> exclusions,
        Func<IReadOnlyList<string>, bool, Task<CleanupExclusionUpdate>> saveExclusions) : this()
    {
        this.photos = photos.DistinctBy(photo => photo.Path, StringComparer.OrdinalIgnoreCase).ToArray();
        this.previews = previews;
        this.exclusions = exclusions;
        this.saveExclusions = saveExclusions;
        for (var stars = 1; stars <= 5; stars++)
        {
            var option = new CheckBox { Content = $"{stars} 星", Tag = stars, IsChecked = stars >= 4 };
            option.IsCheckedChanged += (_, _) => RefreshMatches();
            RatingOptions.Children.Add(option);
        }

        IncludeRejectedDuplicates.IsCheckedChanged += (_, _) => RefreshMatches();
        ExcludeHighVariance.IsCheckedChanged += (_, _) => RefreshMatches();
        RefreshMatches();
    }

    private void RefreshMatches()
    {
        var stars = RatingOptions.Children.OfType<CheckBox>().Where(option => option.IsChecked == true)
            .Select(option => (int)option.Tag!).ToHashSet();
        var filter = new CleanupCriteria(stars, IncludeRejectedDuplicates.IsChecked == true, ExcludeHighVariance.IsChecked == true);
        criteria = filter;
        matches = photos.Where(photo => filter.Matches(photo, exclusions.Contains(photo.Path))).ToArray();
        Matches.ItemsSource = matches;
        var byRating = matches.ToLookup(photo => photo.Stars);
        var counts = Enumerable.Range(1, 5).Where(filter.FallsOutsideKeptStars).Union(byRating.Select(group => group.Key)).Order()
            .Select(rating => $"{rating} 星 {byRating[rating].Count():N0} 张");
        var previouslyExcluded = photos.Count(photo => exclusions.Contains(photo.Path));
        var summary = string.Join(" · ", new[] { $"匹配 {matches.Length:N0} 张照片" }.Concat(counts));
        MatchCount.Text = previouslyExcluded == 0 ? summary : $"{summary} · 另有已排除 {previouslyExcluded:N0} 张";
        PreviewMatches.IsEnabled = matches.Length + previouslyExcluded > 0;
    }

    private void OnCancel(object? sender, RoutedEventArgs args) => Close();

    private async void OnPreview(object? sender, RoutedEventArgs args)
    {
        if (!PreviewMatches.IsEnabled || criteria is not { } filter || saveExclusions is null)
            return;

        try
        {
            var recalled = photos.Where(photo => exclusions.Contains(photo.Path));
            var preview = new CleanupPreviewWindow(matches.Concat(recalled).ToArray(), filter, previews, exclusions, saveExclusions);
            var request = await preview.ShowDialog<CleanupRequest?>(this);
            if (IsVisible && request is { Paths.Length: > 0 })
                Close(request);
            else if (IsVisible)
                RefreshMatches();
        }
        catch (Exception error)
        {
            MatchCount.Text = $"无法打开删除预览 · {error.Message}";
        }
    }
}
