using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Fgaesq.Desktop.Inference.Previews;

namespace Fgaesq.Desktop.Photos;

public sealed class PhotoList : ListBox
{
    public static readonly StyledProperty<bool> IsGridProperty =
        AvaloniaProperty.Register<PhotoList, bool>(nameof(IsGrid));

    protected override Type StyleKeyOverride => typeof(ListBox);

    public bool IsGrid => GetValue(IsGridProperty);
    internal int Columns { get; private set; } = 1;
    internal PreviewCache? Previews { get; set; }

    internal void SetColumns(int columns)
    {
        if (Columns == columns)
            return;

        Columns = columns;
        SetValue(IsGridProperty, columns > 1);
        ItemsPanelRoot?.InvalidateMeasure();

        Dispatcher.UIThread.Post(() =>
        {
            if (SelectedIndex >= 0)
                ScrollIntoView(SelectedIndex);
        }, DispatcherPriority.Loaded);
    }
}
