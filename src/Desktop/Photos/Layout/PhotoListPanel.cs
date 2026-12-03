using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Fgaesq.Desktop.Photos.Layout;

public sealed class PhotoListPanel : VirtualizingPanel
{
    // In grid mode the square thumbnail is followed by 60 pixels of metadata.
    private const double GridDetailsHeight = 60;
    private const double ListRowHeight = 72;
    private readonly Dictionary<int, Control> realized = new();
    private Rect viewport;
    private Size cell;
    private int columns = 1;
    private bool measuring;

    public PhotoListPanel() => EffectiveViewportChanged += (_, args) =>
    {
        if (viewport == args.EffectiveViewport)
            return;

        viewport = args.EffectiveViewport;
        InvalidateMeasure();
    };

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Items.Count == 0 || availableSize.Width <= 0 || !double.IsFinite(availableSize.Width))
            return default;

        measuring = true;
        try
        {
            columns = ((PhotoList)ItemsControl!).Columns;
            var width = availableSize.Width / columns;
            cell = new Size(width, columns == 1 ? ListRowHeight : width + GridDetailsHeight);
            var rows = (Items.Count - 1) / columns + 1;
            var firstRow = (int)Math.Clamp(Math.Floor(viewport.Top / cell.Height) - 1, 0, rows - 1);
            var lastRow = (int)Math.Clamp(Math.Ceiling(viewport.Bottom / cell.Height), firstRow, rows - 1);
            var start = firstRow * columns;
            var end = Math.Min(Items.Count, (lastRow + 1) * columns);

            foreach (var (index, child) in realized)
            {
                if ((index < start || index >= end) && !child.IsKeyboardFocusWithin)
                    Release(index, child);
            }

            for (var index = start; index < end; index++)
                Realize(index);

            foreach (var child in realized.Values)
                child.Measure(cell);

            return new Size(availableSize.Width, rows * cell.Height);
        }
        finally { measuring = false; }
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var (index, child) in realized)
            child.Arrange(CellBounds(index));
        return finalSize;
    }

    protected override void OnItemsChanged(IReadOnlyList<object?> items, NotifyCollectionChangedEventArgs args)
    {
        foreach (var (index, child) in realized)
            Release(index, child);
        InvalidateMeasure();
    }

    protected override void OnItemsControlChanged(ItemsControl? oldValue) => realized.Clear();

    protected override Control? ContainerFromIndex(int index) => realized.GetValueOrDefault(index);

    protected override int IndexFromContainer(Control container)
    {
        foreach (var (index, child) in realized)
            if (child == container)
                return index;
        return -1;
    }

    protected override IEnumerable<Control> GetRealizedContainers() => realized.Values;

    protected override Control? ScrollIntoView(int index)
    {
        if (measuring || index < 0 || index >= Items.Count || cell.Width <= 0 || !IsEffectivelyVisible)
            return null;

        var child = Realize(index);
        child.Measure(cell);
        child.Arrange(CellBounds(index));
        child.BringIntoView();
        return child;
    }

    protected override IInputElement? GetControl(NavigationDirection direction, IInputElement? from, bool wrap)
    {
        var index = from is Control control ? IndexFromContainer(control) : -1;
        var target = direction switch
        {
            NavigationDirection.First => 0,
            NavigationDirection.Last => Items.Count - 1,
            NavigationDirection.Next => index + 1,
            NavigationDirection.Previous => index - 1,
            NavigationDirection.Right when columns > 1 => index + 1,
            NavigationDirection.Left when columns > 1 => index - 1,
            NavigationDirection.Down => index + columns,
            NavigationDirection.Up => index - columns,
            _ => index
        };

        if (wrap && Items.Count > 0)
            target = target < 0 ? Items.Count - 1 : target >= Items.Count ? 0 : target;
        return target == index ? from : ScrollIntoView(target);
    }

    private Rect CellBounds(int index) =>
        new((index % columns) * cell.Width, (index / columns) * cell.Height, cell.Width, cell.Height);

    private Control Realize(int index)
    {
        if (realized.TryGetValue(index, out var child))
            return child;

        var item = Items[index];
        var generator = ItemContainerGenerator!;
        generator.NeedsContainer(item, index, out var key);
        child = generator.CreateContainer(item, index, key);
        realized.Add(index, child);
        generator.PrepareItemContainer(child, item, index);
        AddInternalChild(child);
        generator.ItemContainerPrepared(child, item, index);
        return child;
    }

    private void Release(int index, Control child)
    {
        ItemContainerGenerator!.ClearItemContainer(child);
        RemoveInternalChild(child);
        realized.Remove(index);
    }
}
