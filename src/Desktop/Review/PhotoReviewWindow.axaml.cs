using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop.Review;

public partial class PhotoReviewWindow : Window
{
    private readonly SimilarPhotoGroup[] groups = [];
    private readonly Func<SimilarPhotoGroup, IReadOnlyList<string>, Task<string?>>? saveDecision;
    private readonly ReviewPreview? leftPreview;
    private readonly ReviewPreview? rightPreview;
    private readonly Dictionary<int, ReviewPhotoChoice[]> drafts = new();
    private ReviewPhotoChoice[] choices = [];
    private bool saving;

    public PhotoReviewWindow() => InitializeComponent();

    internal PhotoReviewWindow(SimilarPhotoGroup[] groups, FgaWorker? worker,
        Func<SimilarPhotoGroup, IReadOnlyList<string>, Task<string?>> saveDecision) : this()
    {
        this.groups = groups;
        this.saveDecision = saveDecision;
        leftPreview = new(worker, LeftImage, LeftHint);
        rightPreview = new(worker, RightImage, RightHint);
        Closing += (_, args) => args.Cancel = saving;
        Closed += (_, _) =>
        {
            leftPreview.Dispose();
            rightPreview.Dispose();
        };
        GroupPicker.ItemsSource = groups.Select((group, index) => $"第 {index + 1} 组 · {group.Stars} 星").ToArray();
        GroupPicker.SelectedIndex = Math.Max(0, Array.FindIndex(groups, group => group.KeptPaths is null));
    }

    internal bool Changed { get; private set; }

    private void OnGroupChanged(object? sender, SelectionChangedEventArgs args)
    {
        var index = GroupPicker.SelectedIndex;
        if (index < 0)
            return;

        var group = groups[index];
        if (!drafts.TryGetValue(group.Id, out var draft))
        {
            var kept = group.KeptPaths?.ToHashSet(StringComparer.OrdinalIgnoreCase);
            draft = group.Photos.Select(photo => new ReviewPhotoChoice(photo,
                kept?.Contains(photo.Path) == true, UpdateControls)).ToArray();
            drafts.Add(group.Id, draft);
        }
        choices = draft;
        KeepList.ItemsSource = choices;
        LeftPicker.ItemsSource = choices;
        RightPicker.ItemsSource = choices;
        LeftPicker.SelectedIndex = 0;
        RightPicker.SelectedIndex = 1;
        GroupTitle.Text = $"{group.Stars} 星 · {group.Photos.Length} 张相似照片";
        SaveStatus.Text = group.KeptPaths is null ? "" : $"此组已保存 {group.KeptPaths.Count} 张保留照片。";
        UpdateControls();
    }

    private void UpdateControls()
    {
        var index = GroupPicker.SelectedIndex;
        ReviewProgress.Text = $"已复核 {groups.Count(group => group.KeptPaths is not null)} / {groups.Length} 组";
        PreviousGroup.IsEnabled = !saving && index > 0;
        NextGroup.IsEnabled = !saving && index + 1 < groups.Length;
        GroupPicker.IsEnabled = !saving;
        KeepList.IsEnabled = !saving;
        CloseReview.IsEnabled = !saving;
        SaveSelection.IsEnabled = !saving && choices.Any(photo => photo.IsKept);
    }

    private async void OnSave(object? sender, RoutedEventArgs args)
    {
        var index = GroupPicker.SelectedIndex;
        var kept = choices.Where(photo => photo.IsKept).Select(photo => photo.Path).ToArray();
        if (index < 0 || kept.Length == 0 || saving || saveDecision is null)
            return;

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

    private async void OnLeftChanged(object? sender, SelectionChangedEventArgs args)
    {
        if (leftPreview is not null)
            await leftPreview.ShowAsync((LeftPicker.SelectedItem as ReviewPhotoChoice)?.Path);
    }

    private async void OnRightChanged(object? sender, SelectionChangedEventArgs args)
    {
        if (rightPreview is not null)
            await rightPreview.ShowAsync((RightPicker.SelectedItem as ReviewPhotoChoice)?.Path);
    }

    private void OnOpenLeft(object? sender, RoutedEventArgs args) => OpenOriginal(LeftPicker);
    private void OnOpenRight(object? sender, RoutedEventArgs args) => OpenOriginal(RightPicker);

    private void OpenOriginal(ComboBox picker)
    {
        if (picker.SelectedItem is not ReviewPhotoChoice photo)
            return;
        try { Process.Start(new ProcessStartInfo(photo.Path) { UseShellExecute = true }); }
        catch (Exception error) { SaveStatus.Text = error.Message; }
    }
}
