namespace Fgaesq.Desktop.Cleanup.Preview.Layout;

internal sealed record CleanupPreviewTile(CleanupPreviewChoice Choice, double Width);
internal sealed record CleanupPreviewRow(CleanupPreviewTile[] Tiles, double Height);

internal static class CleanupPreviewLayout
{
    internal const double Gap = 10;
    private const double HorizontalChrome = 16;
    private const double VerticalChrome = 76;
    private const double MinimumCardWidth = 170;
    private const double MinimumImageHeight = 222;
    private const double MaximumImageHeight = 460;

    public static IEnumerable<CleanupPreviewRow> Arrange(CleanupPreviewChoice[] choices, double width)
    {
        var targetHeight = Math.Clamp(width / 3.3, 300, 390);
        var start = 0;
        while (start < choices.Length)
        {
            var end = ChooseRowEnd(choices, start, width, targetHeight);
            var heightLimit = end == choices.Length ? Math.Min(MaximumImageHeight, targetHeight * 1.16) : MaximumImageHeight;
            var count = end - start;
            var columnsWidth = width - Gap * (count - 1);
            var imageHeight = FitHeight(choices, start, end, columnsWidth, heightLimit);
            var tiles = new CleanupPreviewTile[count];
            for (var i = 0; i < count; i++)
            {
                var choice = choices[start + i];
                tiles[i] = new(choice, Math.Min(columnsWidth, CardWidth(choice, imageHeight)));
            }
            yield return new(tiles, imageHeight + VerticalChrome);
            start = end;
        }
    }

    private static int ChooseRowEnd(CleanupPreviewChoice[] choices, int start, double width, double targetHeight)
    {
        var end = start;
        var preferredWidth = 0d;
        var minimumWidth = 0d;
        while (end < choices.Length)
        {
            var gap = end == start ? 0 : Gap;
            var nextPreferred = preferredWidth + gap + CardWidth(choices[end], targetHeight);
            var nextMinimum = minimumWidth + gap + CardWidth(choices[end], MinimumImageHeight);
            if (end > start && (nextMinimum > width || (nextPreferred > width && width - preferredWidth < nextPreferred - width)))
                break;

            preferredWidth = nextPreferred;
            minimumWidth = nextMinimum;
            end++;
            if (preferredWidth >= width)
                break;
        }
        return end;
    }

    private static double FitHeight(CleanupPreviewChoice[] choices, int start, int end, double width, double heightLimit)
    {
        // Card widths increase with image height, including when narrow portraits need room for their controls.
        var low = 0d;
        var high = heightLimit;
        for (var i = 0; i < 12; i++)
        {
            var height = (low + high) / 2;
            var total = 0d;
            for (var index = start; index < end; index++)
                total += CardWidth(choices[index], height);
            if (total <= width)
                low = height;
            else
                high = height;
        }
        return low;
    }

    private static double CardWidth(CleanupPreviewChoice choice, double imageHeight) =>
        Math.Max(MinimumCardWidth, choice.Aspect * imageHeight + HorizontalChrome);
}
