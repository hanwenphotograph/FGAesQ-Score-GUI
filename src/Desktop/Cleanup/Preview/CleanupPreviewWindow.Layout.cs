using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Fgaesq.Desktop.Cleanup.Preview.Layout;
using Fgaesq.Desktop.Review;

namespace Fgaesq.Desktop.Cleanup.Preview;

public partial class CleanupPreviewWindow
{
    private const int DuplicateSection = -1;
    private readonly HashSet<int> collapsed = new();
    private CancellationTokenSource? readingSizes;
    private CancellationTokenSource? resizing;
    private double layoutWidth;
    private bool layoutReady;

    private async void OnOpened(object? sender, EventArgs args)
    {
        if (previews is not null && choices.Length > 0)
        {
            using var request = new CancellationTokenSource();
            readingSizes = request;
            try
            {
                var aspects = await previews.GetAspectsAsync(choices.Select(choice => choice.Path).ToArray(), request.Token);
                for (var i = 0; i < choices.Length; i++)
                    if (aspects[i] > 0)
                        choices[i].Aspect = aspects[i];
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
            catch (Exception error) when (error is IOException or InvalidOperationException or
                UnauthorizedAccessException or System.ComponentModel.Win32Exception) { }
            finally { readingSizes = null; }
        }

        if (!IsVisible)
            return;
        layoutReady = true;
        LayoutRows();
    }

    private async void OnViewportChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.Property != ScrollViewer.ViewportProperty || !layoutReady || ViewportWidth == layoutWidth)
            return;

        resizing?.Cancel();
        using var request = new CancellationTokenSource();
        resizing = request;
        try
        {
            await Task.Delay(120, request.Token);
            if (IsVisible)
                LayoutRows();
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        finally
        {
            if (resizing == request)
                resizing = null;
        }
    }

    private double ViewportWidth => Math.Floor(PreviewScroll.Viewport.Width - PreviewRows.Margin.Left - PreviewRows.Margin.Right);

    private void LayoutRows()
    {
        var width = ViewportWidth;
        if (width < 200 || width == layoutWidth)
            return;

        layoutWidth = width;
        RenderRows();
        UpdateControls();
    }

    private void RenderRows()
    {
        var offset = PreviewScroll.Offset;
        PreviewRows.ItemsSource = CreateRows(layoutWidth).ToArray();
        if (offset.Y > 0)
            Dispatcher.UIThread.Post(() => PreviewScroll.Offset = offset, DispatcherPriority.Loaded);
    }

    private IEnumerable<object> CreateRows(double width)
    {
        var byReason = choices.GroupBy(choice => choice.Photo.SimilarityKeep == false ? DuplicateSection : choice.Photo.Stars)
            .OrderBy(group => group.Key == 0 ? int.MaxValue : group.Key);
        foreach (var reason in byReason)
        {
            var title = reason.Key switch
            {
                DuplicateSection => "重复",
                0 => "未评分",
                _ => $"{reason.Key} 星级"
            };
            var isCollapsed = collapsed.Contains(reason.Key);
            yield return new CleanupPreviewHeading(reason.Key, title, reason.Count(), isCollapsed);
            if (isCollapsed)
                continue;
            foreach (var row in CleanupPreviewLayout.Arrange(reason.ToArray(), width))
                yield return row;
        }
    }

    private Control BuildPhotoRow(CleanupPreviewRow row)
    {
        var grid = new Grid
        {
            Height = row.Height, HorizontalAlignment = HorizontalAlignment.Left,
            ColumnSpacing = CleanupPreviewLayout.Gap, Margin = new Thickness(0, 0, 0, CleanupPreviewLayout.Gap)
        };
        foreach (var tile in row.Tiles)
        {
            var card = new ReviewPhotoCell(tile.Choice, previews is null ? null : previews.GetAsync, OpenZoom);
            Grid.SetColumn(card, grid.ColumnDefinitions.Count);
            grid.ColumnDefinitions.Add(new ColumnDefinition(tile.Width, GridUnitType.Pixel));
            grid.Children.Add(card);
        }
        return grid;
    }

    private void OnToggleSection(object? sender, RoutedEventArgs args)
    {
        if (sender is not Button { CommandParameter: CleanupPreviewHeading heading })
            return;
        if (!collapsed.Add(heading.Section))
            collapsed.Remove(heading.Section);
        RenderRows();
    }
}
