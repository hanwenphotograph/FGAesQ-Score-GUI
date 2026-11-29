using Avalonia.Controls;
using Avalonia.Interactivity;
using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Review.Imaging;

namespace Fgaesq.Desktop.Review;

public partial class PhotoReviewWindow : Window
{
    private readonly SimilarPhotoGroup[] groups = [];
    private readonly Func<SimilarPhotoGroup, IReadOnlyList<string>, Task<string?>>? saveDecision;
    private readonly ReviewImageCache? images;
    private readonly Dictionary<int, ReviewPhotoChoice[]> drafts = new();
    private ReviewPhotoChoice[] choices = [];
    private CancellationTokenSource? measuringPhotos;
    private bool saving;
    private bool openingZoom;
    private bool confirmingEmpty;

    public PhotoReviewWindow() => InitializeComponent();

    internal PhotoReviewWindow(SimilarPhotoGroup[] groups, ReviewImageCache? images,
        Func<SimilarPhotoGroup, IReadOnlyList<string>, Task<string?>> saveDecision) : this()
    {
        this.groups = groups;
        this.images = images;
        this.saveDecision = saveDecision;
        Closing += (_, args) => args.Cancel = saving;
        Closed += (_, _) => measuringPhotos?.Cancel();
        GroupPicker.ItemsSource = groups.Select((group, index) => $"第 {index + 1} 组 · {group.Stars} 星").ToArray();
        GroupPicker.SelectedIndex = Math.Max(0, Array.FindIndex(groups, group => group.KeptPaths is null));
    }

    internal bool Changed { get; private set; }

    private void OnGroupChanged(object? sender, SelectionChangedEventArgs args)
    {
        var index = GroupPicker.SelectedIndex;
        if (index < 0)
            return;

        confirmingEmpty = false;
        var group = groups[index];
        if (!drafts.TryGetValue(group.Id, out var draft))
        {
            var kept = group.KeptPaths?.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var scores = group.Photos.Select(photo => photo.Score).OfType<double>().Where(double.IsFinite).DefaultIfEmpty().ToArray();
            var minimum = scores.Min();
            var maximum = scores.Max();
            draft = group.Photos.Select(photo => new ReviewPhotoChoice(photo, group.Stars, minimum, maximum,
                kept?.Contains(photo.Path) == true, OnChoiceChanged)).ToArray();
            drafts.Add(group.Id, draft);
        }
        choices = draft;
        PhotoGrid.Children.Clear();
        PhotoGrid.SetAspects(Enumerable.Repeat(1.5, choices.Length).ToArray());
        foreach (var choice in choices)
            PhotoGrid.Children.Add(new ReviewPhotoCell(choice, images, OpenZoom));
        ReviewScroll.Offset = default;
        _ = MeasurePhotosAsync(choices);
        GroupTitle.Text = $"{group.Stars} 星 · {group.Photos.Length} 张相似照片";
        SaveStatus.Text = group.KeptPaths switch
        {
            null => "",
            { Count: 0 } => "此组已确认不保留照片。",
            var kept => $"此组已保存 {kept.Count} 张保留照片。"
        };
        UpdateControls();
    }

    private void OnChoiceChanged()
    {
        confirmingEmpty = false;
        UpdateControls();
    }

    private void UpdateControls()
    {
        var index = GroupPicker.SelectedIndex;
        ReviewProgress.Text = $"已复核 {groups.Count(group => group.KeptPaths is not null)} / {groups.Length} 组";
        PreviousGroup.IsEnabled = !saving && index > 0;
        NextGroup.IsEnabled = !saving && index + 1 < groups.Length;
        GroupPicker.IsEnabled = !saving;
        PhotoGrid.IsEnabled = !saving;
        CloseReview.IsEnabled = !saving;
        SaveSelection.IsEnabled = !saving && index >= 0 && saveDecision is not null;
        SaveSelection.Content = confirmingEmpty ? "确定不留任何?" : "已决定好";
        SaveSelection.Classes.Set("confirm-empty", confirmingEmpty);
    }

    private async void OnSave(object? sender, RoutedEventArgs args)
    {
        var index = GroupPicker.SelectedIndex;
        if (index < 0 || saving || saveDecision is null)
            return;

        var kept = choices.Where(photo => photo.IsKept).Select(photo => photo.Path).ToArray();
        if (kept.Length == 0 && !confirmingEmpty)
        {
            confirmingEmpty = true;
            UpdateControls();
            return;
        }

        confirmingEmpty = false;
        var group = groups[index];
        saving = true;
        UpdateControls();
        SaveStatus.Text = "正在保存…";
        try
        {
            var warning = await saveDecision(group, kept);
            if (warning is not null)
            {
                SaveStatus.Text = warning;
                return;
            }

            group.KeptPaths = kept;
            Changed = true;
            var next = Array.FindIndex(groups, index + 1, candidate => candidate.KeptPaths is null);
            if (next < 0)
                next = Array.FindIndex(groups, 0, index, candidate => candidate.KeptPaths is null);
            if (next >= 0)
                GroupPicker.SelectedIndex = next;
            else
                SaveStatus.Text = "所有相似照片组已复核。";
        }
        catch (Exception error)
        {
            SaveStatus.Text = $"保存失败 · {error.Message}";
        }
        finally
        {
            saving = false;
            UpdateControls();
        }
    }

    private void OnPrevious(object? sender, RoutedEventArgs args) => GroupPicker.SelectedIndex--;
    private void OnNext(object? sender, RoutedEventArgs args) => GroupPicker.SelectedIndex++;
    private void OnClose(object? sender, RoutedEventArgs args) => Close();

    private void OnReviewSizeChanged(object? sender, SizeChangedEventArgs args) =>
        PhotoGrid?.SetViewportHeight(args.NewSize.Height);

    private async Task MeasurePhotosAsync(ReviewPhotoChoice[] photos)
    {
        measuringPhotos?.Cancel();
        if (images is null)
            return;

        using var request = new CancellationTokenSource();
        measuringPhotos = request;
        try
        {
            var frames = await Task.WhenAll(photos.Select(photo => images.GetAsync(photo.Path, request.Token)));
            if (!request.IsCancellationRequested)
                PhotoGrid.SetAspects(frames.Select(frame => frame is null ? 1.5 : (double)frame.Width / frame.Height).ToArray());
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (measuringPhotos == request)
                measuringPhotos = null;
        }
    }

    private async void OpenZoom(ReviewPhotoChoice choice, PreviewFrame frame)
    {
        if (openingZoom)
            return;

        openingZoom = true;
        try
        {
            using var bitmap = await Task.Run(() => ReviewImageCache.Decode(frame, Math.Max(frame.Width, frame.Height)));
            if (IsVisible)
                await new PhotoZoomWindow(choice.Name, bitmap).ShowDialog(this);
        }
        catch (Exception error) { SaveStatus.Text = $"无法放大照片 · {error.Message}"; }
        finally { openingZoom = false; }
    }
}
