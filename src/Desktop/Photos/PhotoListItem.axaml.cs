using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Inference.Previews;

namespace Fgaesq.Desktop.Photos;

public partial class PhotoListItem : UserControl
{
    public static readonly StyledProperty<bool> IsGridProperty =
        AvaloniaProperty.Register<PhotoListItem, bool>(nameof(IsGrid));

    private CancellationTokenSource? loading;

    public PhotoListItem() => InitializeComponent();

    public bool IsGrid
    {
        get => GetValue(IsGridProperty);
        set => SetValue(IsGridProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsGridProperty && Card is not null)
        {
            Card.ColumnDefinitions = new ColumnDefinitions(IsGrid ? "Auto,*,Auto" : "Auto,42,*,Auto");
            Card.RowDefinitions = new RowDefinitions(IsGrid ? "*,32,20" : "*");
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _ = LoadThumbnailAsync();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ClearThumbnail();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (this.IsAttachedToVisualTree())
            _ = LoadThumbnailAsync();
    }

    private async Task LoadThumbnailAsync()
    {
        ClearThumbnail();
        if (DataContext is not DisplayPhoto photo)
            return;
        if (this.FindAncestorOfType<PhotoList>()?.Previews is not { } previews)
        {
            ThumbnailUnavailable.IsVisible = true;
            return;
        }

        using var request = new CancellationTokenSource();
        loading = request;
        try
        {
            var frame = await previews.GetAsync(photo.Path, request.Token);
            request.Token.ThrowIfCancellationRequested();
            if (frame is null)
            {
                ThumbnailUnavailable.IsVisible = true;
                return;
            }

            var bitmap = await Task.Run(() => PreviewBitmap.Decode(frame, 384), request.Token);
            if (request.IsCancellationRequested)
                bitmap.Dispose();
            else
                Thumbnail.Source = bitmap;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception)
        {
            if (!request.IsCancellationRequested)
                ThumbnailUnavailable.IsVisible = true;
        }
        finally
        {
            if (loading == request)
                loading = null;
        }
    }

    private void ClearThumbnail()
    {
        loading?.Cancel();
        loading = null;

        var bitmap = Thumbnail.Source as Bitmap;
        Thumbnail.Source = null;
        bitmap?.Dispose();
        ThumbnailUnavailable.IsVisible = false;
    }
}
