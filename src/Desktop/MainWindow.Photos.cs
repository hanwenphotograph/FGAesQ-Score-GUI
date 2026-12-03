using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Inference.Previews;

namespace Fgaesq.Desktop;

public partial class MainWindow
{
    private CancellationTokenSource? currentPreview;
    private Task activePreview = Task.CompletedTask;

    private void OnPhotoSelected(object? sender, SelectionChangedEventArgs args) =>
        activePreview = RefreshPreviewAsync();

    private void OnPhotoLayoutChanged(object? sender, SelectionChangedEventArgs args)
    {
        if (PhotosList is not null && sender is ComboBox { SelectedIndex: >= 0 } picker)
            PhotosList.SetColumns(picker.SelectedIndex + 1);
    }

    private async Task RefreshPreviewAsync()
    {
        currentPreview?.Cancel();
        ClearPreview();
        PreviewScoreWarning.DataContext = PhotosList.SelectedItem;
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
        if (previews is null)
            return;

        using var cancellation = new CancellationTokenSource();
        currentPreview = cancellation;
        try
        {
            var frame = await previews.GetAsync(photo.Path, cancellation.Token);
            if (frame is null)
            {
                if (!cancellation.IsCancellationRequested)
                    PreviewHint.Text = "此照片无法预览";
                return;
            }

            var bitmap = await Task.Run(() => PreviewBitmap.Decode(frame, 1440), cancellation.Token);
            if (cancellation.IsCancellationRequested)
            {
                bitmap.Dispose();
                return;
            }
            PreviewImage.Source = bitmap;
            PreviewHint.Text = "";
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
