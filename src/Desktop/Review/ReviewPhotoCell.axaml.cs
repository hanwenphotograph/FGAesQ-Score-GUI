using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Inference.Previews;

namespace Fgaesq.Desktop.Review;

public partial class ReviewPhotoCell : UserControl
{
    private readonly PhotoCardChoice? choice;
    private readonly Func<string, CancellationToken, Task<PreviewFrame?>>? loadPreview;
    private readonly Action<string, PreviewFrame>? zoom;
    private CancellationTokenSource? loading;
    private PreviewFrame? frame;
    private bool failed;

    public ReviewPhotoCell() => InitializeComponent();

    internal ReviewPhotoCell(PhotoCardChoice choice, Func<string, CancellationToken, Task<PreviewFrame?>>? loadPreview,
        Action<string, PreviewFrame> zoom) : this()
    {
        this.choice = choice;
        this.loadPreview = loadPreview;
        this.zoom = zoom;
        DataContext = choice;
        if (loadPreview is null)
            PreviewHint.Text = "预览运行时不可用";
        EffectiveViewportChanged += OnViewportChanged;
        DetachedFromVisualTree += (_, _) => ReleasePreview();
    }

    private async void OnViewportChanged(object? sender, EffectiveViewportChangedEventArgs args)
    {
        var viewport = args.EffectiveViewport;
        if (!viewport.Intersects(new Rect(Bounds.Size)))
        {
            ReleasePreview();
            return;
        }
        if (loadPreview is null || choice is null || loading is not null || frame is not null || failed)
            return;

        using var request = new CancellationTokenSource();
        loading = request;
        try
        {
            var image = await loadPreview(choice.Path, request.Token);
            if (!request.IsCancellationRequested && image is not null)
            {
                var bitmap = await Task.Run(() => PreviewBitmap.Decode(image, 1280), request.Token);
                if (request.IsCancellationRequested)
                {
                    bitmap.Dispose();
                    return;
                }
                frame = image;
                PhotoPreview.Source = bitmap;
                PreviewHint.IsVisible = false;
                ZoomButton.IsEnabled = true;
            }
            else if (!request.IsCancellationRequested)
            {
                ShowFailure();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception)
        {
            if (!request.IsCancellationRequested)
                ShowFailure();
        }
        finally
        {
            if (loading == request)
                loading = null;
        }
    }

    private void ShowFailure()
    {
        failed = true;
        PreviewHint.Text = "此照片无法预览";
    }

    private void ReleasePreview()
    {
        loading?.Cancel();
        loading = null;
        frame = null;
        if (PhotoPreview.Source is Bitmap bitmap)
        {
            PhotoPreview.Source = null;
            bitmap.Dispose();
            PreviewHint.IsVisible = true;
            ZoomButton.IsEnabled = false;
        }
    }

    private void OnZoom(object? sender, RoutedEventArgs args)
    {
        if (choice is not null && frame is not null)
            zoom?.Invoke(choice.Name, frame);
    }

    private void OnCardContextRequested(object? sender, ContextRequestedEventArgs args)
    {
        OnZoom(sender, args);
        args.Handled = true;
    }

    private void OnCardTapped(object? sender, TappedEventArgs args)
    {
        if (choice is null || args.Source is not Visual source ||
            source.GetSelfAndVisualAncestors().TakeWhile(visual => visual != this)
                .Any(visual => visual is Button || (visual == PhotoPreview && PhotoPreview.WasPanning)))
            return;

        SelectPhoto.SetCurrentValue(ToggleButton.IsCheckedProperty, SelectPhoto.IsChecked != true);
        args.Handled = true;
    }
}
