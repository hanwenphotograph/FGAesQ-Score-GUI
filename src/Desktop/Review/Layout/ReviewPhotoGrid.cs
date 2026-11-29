using Avalonia;
using Avalonia.Controls;

namespace Fgaesq.Desktop.Review.Layout;

public sealed class ReviewPhotoGrid : Panel
{
    private double viewportHeight = 560;
    private double[] aspects = [];
    private ReviewGridLayout layout;

    internal void SetViewportHeight(double height)
    {
        if (height <= 0 || Math.Abs(viewportHeight - height) < 0.5)
            return;
        viewportHeight = height;
        InvalidateMeasure();
    }

    internal void SetAspects(double[] values)
    {
        aspects = values;
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count == 0 || availableSize.Width <= 0)
            return default;

        var width = double.IsFinite(availableSize.Width) ? availableSize.Width : 1000;
        layout = ReviewGridLayout.Choose(aspects, width, viewportHeight);
        var cell = new Size(layout.CellWidth, layout.CellHeight);
        foreach (var child in Children)
            child.Measure(cell);

        var rows = (Children.Count + layout.Columns - 1) / layout.Columns;
        return new Size(width, rows * layout.CellHeight + (rows - 1) * ReviewGridLayout.Gap);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (layout.Columns == 0)
            return finalSize;

        for (var index = 0; index < Children.Count; index++)
        {
            var column = index % layout.Columns;
            var row = index / layout.Columns;
            Children[index].Arrange(new Rect(column * (layout.CellWidth + ReviewGridLayout.Gap),
                row * (layout.CellHeight + ReviewGridLayout.Gap), layout.CellWidth, layout.CellHeight));
        }
        return finalSize;
    }
}
