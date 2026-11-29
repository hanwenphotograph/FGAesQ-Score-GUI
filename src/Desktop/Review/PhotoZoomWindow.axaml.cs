using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;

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

    private void OnActualSize(object? sender, RoutedEventArgs args) => Preview.ToggleActualSize();
}
