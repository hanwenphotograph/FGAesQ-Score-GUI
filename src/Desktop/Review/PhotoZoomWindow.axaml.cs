using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Inference.Previews;

namespace Fgaesq.Desktop.Review;

public partial class PhotoZoomWindow : Window
{
    public PhotoZoomWindow() => InitializeComponent();

    internal PhotoZoomWindow(string name, Bitmap bitmap) : this()
    {
        Title = $"放大查看 · {name}";
        PhotoName.Text = name;
        Preview.Source = bitmap;
        Closed += (_, _) => Preview.Source = null;
    }

    internal static async Task OpenAsync(Window owner, string name, PreviewFrame frame)
    {
        using var bitmap = await Task.Run(() => PreviewBitmap.Decode(frame, Math.Max(frame.Width, frame.Height)));
        if (owner.IsVisible)
            await new PhotoZoomWindow(name, bitmap).ShowDialog(owner);
    }

    private void OnActualSize(object? sender, RoutedEventArgs args) => Preview.ToggleActualSize();
}
