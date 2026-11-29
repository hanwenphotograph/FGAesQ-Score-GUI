using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Fgaesq.Desktop.Review.Zoom;

public partial class PhotoViewport : UserControl
{
    private const double ZoomStep = 1.25;
    private const double ZoomLimit = 6;
    private double zoom = 1;
    private Vector offset;
    private IPointer? dragPointer;
    private Point dragOrigin;
    private Vector dragOffset;

    public PhotoViewport() => InitializeComponent();

    internal IImage? Source
    {
        get => Photo.Source;
        set
        {
            Photo.Source = value;
            ApplyTransform();
        }
    }

    internal bool WasPanning { get; private set; }

    internal void ToggleActualSize()
    {
        var fitted = Fit();
        if (fitted.Scale <= 0)
            return;

        var actual = 1 / fitted.Scale;
        SetZoom(Math.Abs(zoom - actual) < 0.001 ? 1 : actual,
            new Point(Surface.Bounds.Width / 2, Surface.Bounds.Height / 2));
    }

    private void OnWheel(object? sender, PointerWheelEventArgs args)
    {
        if (args.Delta.Y == 0)
            return;
        if (args.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            if (this.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault() is { } scroll)
            {
                scroll.Offset = new Vector(scroll.Offset.X, scroll.Offset.Y - args.Delta.Y * 72);
                args.Handled = true;
            }
            return;
        }

        var fitted = Fit();
        if (fitted.Scale <= 0)
            return;

        var actual = 1 / fitted.Scale;
        var next = Math.Clamp(zoom * Math.Pow(ZoomStep, args.Delta.Y), Math.Min(1, actual), Math.Max(ZoomLimit, actual));
        SetZoom(next, args.GetPosition(Surface));
        args.Handled = true;
    }

    private void SetZoom(double next, Point anchor)
    {
        if (Math.Abs(next - 1) < 0.001)
        {
            zoom = 1;
            offset = default;
        }
        else
        {
            var point = new Vector(anchor.X, anchor.Y);
            offset = point + (offset - point) * (next / zoom);
            zoom = next;
        }
        ApplyTransform();
    }

    private void OnPressed(object? sender, PointerPressedEventArgs args)
    {
        WasPanning = false;
        dragPointer = null;
        if (zoom <= 1 || !args.GetCurrentPoint(Surface).Properties.IsLeftButtonPressed)
            return;

        dragPointer = args.Pointer;
        dragOrigin = args.GetPosition(Surface);
        dragOffset = offset;
    }

    private void OnMoved(object? sender, PointerEventArgs args)
    {
        if (dragPointer != args.Pointer || !args.GetCurrentPoint(Surface).Properties.IsLeftButtonPressed)
            return;

        var position = args.GetPosition(Surface);
        var movement = new Vector(position.X - dragOrigin.X, position.Y - dragOrigin.Y);
        if (!WasPanning)
        {
            if (movement.Length < 8)
                return;
            WasPanning = true;
            args.Pointer.Capture(Surface);
        }
        offset = dragOffset + movement;
        ApplyTransform();
        args.Handled = true;
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs args)
    {
        if (dragPointer != args.Pointer)
            return;
        dragPointer = null;
        if (WasPanning && args.Pointer.Captured == Surface)
        {
            args.Pointer.Capture(null);
            args.Handled = true;
        }
    }

    private void OnResized(object? sender, SizeChangedEventArgs args) => ApplyTransform();
    private void OnRestore(object? sender, RoutedEventArgs args) => SetZoom(1, default);

    private (double Scale, double Width, double Height) Fit()
    {
        if (Photo.Source is not { } source || source.Size.Width <= 0 || source.Size.Height <= 0)
            return default;

        var scale = Math.Min(Surface.Bounds.Width / source.Size.Width, Surface.Bounds.Height / source.Size.Height);
        return (scale, source.Size.Width * scale, source.Size.Height * scale);
    }

    private void ApplyTransform()
    {
        if (Photo is null || RestorePhoto is null)
            return;

        RestorePhoto.IsVisible = Photo.Source is not null && zoom != 1;
        var fitted = Fit();
        if (fitted.Scale <= 0 || zoom == 1)
        {
            Photo.RenderTransform = null;
            return;
        }

        offset = new Vector(ClampOffset(offset.X, fitted.Width, Surface.Bounds.Width),
            ClampOffset(offset.Y, fitted.Height, Surface.Bounds.Height));
        Photo.RenderTransform = new MatrixTransform(new Matrix(zoom, 0, 0, zoom, offset.X, offset.Y));
    }

    private double ClampOffset(double position, double image, double viewport)
    {
        var left = (viewport - image) / 2 * zoom;
        var scaled = image * zoom;
        return scaled <= viewport ? (viewport - scaled) / 2 - left
            : Math.Clamp(position, viewport - scaled - left, -left);
    }
}
