using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Fgaesq.Desktop.Cleanup.Preview.Layout;
using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Inference.Previews;
using Fgaesq.Desktop.Review;
using Fgaesq.Desktop.Workspace;

namespace Fgaesq.Desktop.Cleanup.Preview;

public partial class CleanupPreviewWindow : Window
{
    private readonly CleanupPreviewChoice[] choices = [];
    private readonly CleanupCriteria? criteria;
    private readonly PreviewCache? previews;
    private readonly HashSet<string> exclusions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<IReadOnlyList<string>, bool, Task<CleanupExclusionUpdate>>? saveExclusions;
    private bool savingExclusions;
    private bool openingZoom;

    public CleanupPreviewWindow() => InitializeComponent();

    internal CleanupPreviewWindow(CleanupPhoto[] photos, CleanupCriteria criteria, PreviewCache? previews, HashSet<string> exclusions,
        Func<IReadOnlyList<string>, bool, Task<CleanupExclusionUpdate>> saveExclusions) : this()
    {
        this.criteria = criteria;
        this.previews = previews;
        this.exclusions = exclusions;
        this.saveExclusions = saveExclusions;
        choices = photos.Select(photo => new CleanupPreviewChoice(photo, criteria, exclusions.Contains(photo.Path), OnSelectionChanged)).ToArray();
        PreviewRows.DataTemplates.Add(new FuncDataTemplate<CleanupPreviewRow>((row, _) => BuildPhotoRow(row)));
        Opened += OnOpened;
        Closing += (_, args) => args.Cancel |= savingExclusions;
        Closed += (_, _) =>
        {
            resizing?.Cancel();
            readingSizes?.Cancel();
        };
        PreviewScroll.PropertyChanged += OnViewportChanged;
        UpdateControls();
    }

    private async void OnExclude(object? sender, RoutedEventArgs args) => await SetExcludedAsync(true);
    private async void OnRestore(object? sender, RoutedEventArgs args) => await SetExcludedAsync(false);

    private async Task SetExcludedAsync(bool excluded)
    {
        if (savingExclusions || saveExclusions is null)
            return;
        var changes = choices.Where(choice => choice.IsSelected && choice.IsExcluded != excluded).ToArray();
        if (changes.Length == 0)
            return;

        savingExclusions = true;
        PreviewStatus.IsVisible = false;
        UpdateControls();
        try
        {
            var result = await saveExclusions(changes.Select(choice => choice.Path).ToArray(), excluded);
            var saved = result.UpdatedPaths.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var choice in changes.Where(choice => saved.Contains(choice.Path)))
            {
                if (excluded)
                    exclusions.Add(choice.Path);
                else
                    exclusions.Remove(choice.Path);
                choice.SetExcluded(excluded);
                if (excluded)
                    choice.IsSelected = false;
            }
            if (result.Warning is { } warning)
                ShowWarning(warning);
        }
        catch (Exception error) { ShowWarning($"无法保存排除记录 · {error.Message}"); }
        finally
        {
            savingExclusions = false;
            UpdateControls();
        }
    }

    private void OnSelectionChanged()
    {
        if (!savingExclusions)
            UpdateControls();
    }

    private void UpdateControls()
    {
        var excluded = choices.Count(choice => choice.IsExcluded);
        var selected = choices.Count(choice => choice.IsSelected);
        var remaining = choices.Count(choice => choice.CanRecycle);
        PoolSummary.Text = layoutWidth > 0 ? $"待删除 {remaining:N0} 张 · 已移出 {excluded:N0} 张 · 已选 {selected:N0} 张"
            : "正在读取照片尺寸…";
        ExcludeSelected.IsEnabled = !savingExclusions && choices.Any(choice => choice.IsSelected && !choice.IsExcluded);
        RestoreSelected.IsEnabled = !savingExclusions && choices.Any(choice => choice.IsSelected && choice.IsExcluded);
        RecyclePhotos.IsEnabled = !savingExclusions && layoutWidth > 0 && remaining > 0;
        ReturnToFilters.IsEnabled = !savingExclusions;
    }

    private async void OpenZoom(string name, PreviewFrame frame)
    {
        if (openingZoom)
            return;

        openingZoom = true;
        PreviewStatus.IsVisible = false;
        try { await PhotoZoomWindow.OpenAsync(this, name, frame); }
        catch (Exception error) { ShowWarning($"无法放大照片 · {error.Message}"); }
        finally { openingZoom = false; }
    }

    private void OnBack(object? sender, RoutedEventArgs args) => Close();

    private void ShowWarning(string message)
    {
        PreviewStatus.Text = message;
        PreviewStatus.IsVisible = true;
    }

    private void OnRecycle(object? sender, RoutedEventArgs args)
    {
        if (savingExclusions || criteria is not { } filter)
            return;
        var remaining = choices.Where(choice => choice.CanRecycle).Select(choice => choice.Path).ToArray();
        if (remaining.Length > 0)
            Close(new CleanupRequest(filter, remaining));
    }
}
