using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Metadata;

namespace Fgaesq.Desktop;

public partial class MainWindow : Window
{
    private static readonly FilePickerFileType ImageFileType = new("照片")
    {
        Patterns = new[] { "*.jpg", "*.jpeg", "*.png", "*.webp", "*.bmp", "*.tif", "*.tiff" }
    };

    private IReadOnlyList<PhotoGroup> groups = Array.Empty<PhotoGroup>();
    private IReadOnlyList<RankRow> ranked = Array.Empty<RankRow>();
    private readonly FgaWorker? worker;
    private readonly PhotoRatingWriter? ratingWriter;
    private CancellationTokenSource? currentRank;
    private CancellationTokenSource? currentPreview;
    private Task activePreview = Task.CompletedTask;
    private int skipped;

    public MainWindow()
    {
        InitializeComponent();
        try
        {
            var package = PackageLayout.Find();
            worker = new FgaWorker(package);
            var exifTool = Path.Combine(package.Root, "runtime", "exiftool", "exiftool.exe");
            if (File.Exists(exifTool))
                ratingWriter = new PhotoRatingWriter(exifTool);
            else
                ToolTip.SetTip(WriteRatings, "整合包内缺少 ExifTool，无法写入分级。");
        }
        catch (IOException error)
        {
            StatusLabel.Text = error.Message;
        }
        Closed += (_, _) =>
        {
            currentRank?.Cancel();
            currentPreview?.Cancel();
            ClearPreview();
        };
    }

    private bool SeriesMode => ModePicker.SelectedIndex == 0;

    private async void OnPickFiles(object? sender, RoutedEventArgs args)
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new()
            {
                Title = "选择要比较的照片",
                AllowMultiple = true,
                FileTypeFilter = new[] { ImageFileType }
            });
            if (files.Count > 0)
                SetGroups(new[] { PhotoSelection.FromFiles(files.Select(x => x.TryGetLocalPath()).OfType<string>()) });
        }
        catch (Exception error)
        {
            StatusLabel.Text = error.Message;
        }
    }

    private async void OnPickFolders(object? sender, RoutedEventArgs args)
    {
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new()
            {
                Title = "选择照片文件夹",
                AllowMultiple = true
            });
            if (folders.Count == 0)
                return;

            StatusLabel.Text = "正在扫描文件夹…";
            var paths = folders.Select(x => x.TryGetLocalPath()).OfType<string>().ToArray();
            SetBusy(true, canCancel: false);
            try { SetGroups(await Task.Run(() => PhotoSelection.FromFolders(paths))); }
            finally { SetBusy(false); }
        }
        catch (Exception error)
        {
            StatusLabel.Text = error.Message;
        }
    }

    private void SetGroups(IReadOnlyList<PhotoGroup> selection)
    {
        groups = selection.Where(group => group.Paths.Count > 0).ToArray();
        ResetResults();
        StatusLabel.Text = groups.Count == 0
            ? "未找到支持的照片。请选 JPG、PNG、WebP、BMP 或 TIFF。"
            : "已导入照片，可以开始排序。";
        UpdateSelection();
    }

    private void ResetResults()
    {
        ranked = Array.Empty<RankRow>();
        ExportCsv.IsEnabled = false;
        WriteRatings.IsEnabled = false;
        ToolTip.SetTip(StatusLabel, null);
        ResultsTitle.Text = "照片列表";
        PhotosList.ItemsSource = groups.SelectMany(group =>
            group.Paths.Select(path => new DisplayPhoto(group.Name, path))).ToArray();
        PhotosList.SelectedIndex = groups.Count == 0 ? -1 : 0;
    }

    private void OnModeChanged(object? sender, SelectionChangedEventArgs args)
    {
        if (SelectionLabel is null || PhotosList is null)
            return;
        if (ranked.Count > 0)
        {
            ResetResults();
            StatusLabel.Text = "已切换评分模式。";
        }
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        var count = groups.Sum(group => group.Paths.Count);
        StartRank.IsEnabled = worker is not null && count > 0 && currentRank is null;
        SelectionLabel.Text = count == 0
            ? "选择照片或文件夹"
            : SeriesMode
                ? $"{count} 张照片 · {groups.Count} 组 · 约 {PhotoSelection.WorkCount(groups, true):N0} 次比较或评分"
                : $"{count} 张照片 · 每张独立打分后统一排序";
    }

    private void OnPhotoSelected(object? sender, SelectionChangedEventArgs args) =>
        activePreview = RefreshPreviewAsync();

    private async Task RefreshPreviewAsync()
    {
        currentPreview?.Cancel();
        ClearPreview();
        if (PhotosList.SelectedItem is not DisplayPhoto photo)
        {
            OpenOriginal.IsEnabled = false;
            PreviewCaption.Text = "";
            PreviewHint.Text = "选中照片后显示预览";
            return;
        }

        OpenOriginal.IsEnabled = true;
        PreviewCaption.Text = photo.Name;
        PreviewHint.Text = "正在加载…";
        if (worker is null)
            return;

        using var cancellation = new CancellationTokenSource();
        currentPreview = cancellation;
        try
        {
            using var image = await worker.GetPreviewAsync(photo.Path, cancellation.Token);
            if (!cancellation.IsCancellationRequested)
            {
                PreviewImage.Source = new Bitmap(image);
                PreviewHint.Text = "";
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception)
        {
            if (!cancellation.IsCancellationRequested)
                PreviewHint.Text = "此照片无法预览";
        }
        finally
        {
            if (currentPreview == cancellation)
                currentPreview = null;
        }
    }

    private void ClearPreview()
    {
        var previous = PreviewImage.Source as Bitmap;
        PreviewImage.Source = null;
        previous?.Dispose();
    }

    private void OnOpenOriginal(object? sender, RoutedEventArgs args)
    {
        if (PhotosList.SelectedItem is not DisplayPhoto photo)
            return;
        try { Process.Start(new ProcessStartInfo(photo.Path) { UseShellExecute = true }); }
        catch (Exception error) { StatusLabel.Text = error.Message; }
    }
}
