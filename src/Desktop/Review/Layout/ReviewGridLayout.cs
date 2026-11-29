namespace Fgaesq.Desktop.Review.Layout;

internal readonly record struct ReviewGridLayout(int Columns, int VisibleRows, double CellWidth, double CellHeight)
{
    public const double Gap = 10;
    private const double TileChrome = 76;

    public static ReviewGridLayout Choose(IReadOnlyList<double> aspects, double width, double height)
    {
        var count = aspects.Count;
        var visibleLimit = Math.Min(6, count);
        var minimumEdge = Math.Clamp(width / 7, 125, 175);
        var best = new ReviewGridLayout(1, 1, width, height);
        var bestVisible = 0;
        var bestArea = 0d;
        var bestLegible = false;

        for (var columns = 1; columns <= visibleLimit; columns++)
        {
            var cellWidth = (width - Gap * (columns - 1)) / columns;
            if (columns > 1 && cellWidth < 172)
                break;

            for (var rows = 1; rows <= Math.Min((count + columns - 1) / columns, 6 / columns); rows++)
            {
                var visible = Math.Min(count, columns * rows);
                if (visible < Math.Min(2, count))
                    continue;

                var cellHeight = (height - Gap * (rows - 1)) / rows;
                if (cellHeight <= TileChrome)
                    break;

                var area = 0d;
                var minimum = double.PositiveInfinity;
                foreach (var aspect in aspects)
                {
                    var imageHeight = Math.Min(cellHeight - TileChrome, (cellWidth - 16) / aspect);
                    var imageWidth = imageHeight * aspect;
                    area += imageWidth * imageHeight;
                    minimum = Math.Min(minimum, Math.Min(imageWidth, imageHeight));
                }

                var legible = minimum >= minimumEdge;
                if (bestVisible > 0 && !Better(legible, visible, area, bestLegible, bestVisible, bestArea))
                    continue;

                best = new(columns, rows, cellWidth, cellHeight);
                bestVisible = visible;
                bestArea = area;
                bestLegible = legible;
            }
        }
        return best;
    }

    private static bool Better(bool legible, int visible, double area, bool bestLegible, int bestVisible, double bestArea)
    {
        if (legible != bestLegible)
            return legible;
        if (legible && visible != bestVisible)
            return visible > bestVisible;
        return area > bestArea;
    }
}
