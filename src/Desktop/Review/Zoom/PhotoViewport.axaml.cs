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

    public bool IsStandalone { get; set; }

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
        if (Math.Abs(zoom - actual) < 0.001)
            RestoreView();
        else
            SetZoom(actual);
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

        if (!IsStandalone && !args.KeyModifiers.HasFlag(KeyModifiers.Control))
            return;

        var fitted = Fit();
        if (fitted.Scale <= 0)
            return;

        var actual = 1 / fitted.Scale;
        var next = Math.Clamp(zoom * Math.Pow(ZoomStep, args.Delta.Y), Math.Min(1, actual), Math.Max(ZoomLimit, actual));
        SetZoom(next, IsStandalone ? null : args.GetPosition(Surface));
        args.Handled = true;
    }

    private void SetZoom(double next, Point? anchor = null)
    {
        if (Math.Abs(next - 1) < 0.001)
            next = 1;

        if (!IsStandalone && next == 1)
            offset = default;
        else if (anchor is { } point)
        {
            Vector relativeAnchor = point - new Point(Surface.Bounds.Width / 2, Surface.Bounds.Height / 2);
            offset = relativeAnchor + (offset - relativeAnchor) * (next / zoom);
        }
        zoom = next;
        ApplyTransform();
    }

    private void OnPressed(object? sender, PointerPressedEventArgs args)
    {
        if (args.GetCurrentPoint(Surface).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed)
            return;

        WasPanning = false;
        if (Photo.Source is null || (!IsStandalone && zoom <= 1))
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
        Vector movement = position - dragOrigin;
        if (!WasPanning)
        {
            if (!IsStandalone && movement.Length < 8)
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

    private void OnCaptureLost(object? sender, PointerCaptureLostEventArgs args)
    {
        if (dragPointer == args.Pointer)
            dragPointer = null;
    }

    private void OnResized(object? sender, SizeChangedEventArgs args) => ApplyTransform();
    private void OnRestore(object? sender, RoutedEventArgs args) => RestoreView();

    private void RestoreView()
    {
        offset = default;
        SetZoom(1);
    }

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

        var fitted = Fit();
        if (!IsStandalone && fitted.Scale > 0 && zoom != 1)
            offset = new Vector(ClampOffset(offset.X, fitted.Width, Surface.Bounds.Width),
                ClampOffset(offset.Y, fitted.Height, Surface.Bounds.Height));

        var hasTransform = fitted.Scale > 0 && (zoom != 1 || offset != default);
        RestorePhoto.IsVisible = hasTransform;
        Photo.RenderTransform = hasTransform
            ? new MatrixTransform(new Matrix(zoom, 0, 0, zoom, offset.X, offset.Y))
            : null;
    }

    private double ClampOffset(double position, double image, double viewport)
    {
        var limit = Math.Max(0, (image * zoom - viewport) / 2);
        return Math.Clamp(position, -limit, limit);
    }
}
