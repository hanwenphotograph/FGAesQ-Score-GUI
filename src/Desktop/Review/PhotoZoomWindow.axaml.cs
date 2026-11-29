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
        FitImage.Source = bitmap;
        ActualImage.Source = bitmap;
        Closed += (_, _) =>
        {
            FitImage.Source = null;
            ActualImage.Source = null;
        };
    }

    private void OnZoomChanged(object? sender, RoutedEventArgs args)
    {
        if (ActualScroll is null || FitImage is null)
            return;
        ActualScroll.IsVisible = ActualSize.IsChecked == true;
        FitImage.IsVisible = !ActualScroll.IsVisible;
    }
}
