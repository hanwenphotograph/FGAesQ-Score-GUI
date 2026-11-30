using Avalonia.Media;
using Avalonia.Media.Immutable;
using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop.Review;

internal static class ReviewScoreColors
{
    private static readonly IBrush[] Bands =
    [
        new ImmutableSolidColorBrush(Color.Parse("#F4878D")),
        new ImmutableSolidColorBrush(Color.Parse("#F4AD7A")),
        new ImmutableSolidColorBrush(Color.Parse("#EBCB78")),
        new ImmutableSolidColorBrush(Color.Parse("#BADD82")),
        new ImmutableSolidColorBrush(Color.Parse("#83E4A9"))
    ];

    public static IBrush Neutral { get; } = new ImmutableSolidColorBrush(Color.Parse("#B6C3C0"));

    public static Dictionary<string, IBrush> Sample(IEnumerable<RankRow> workspaceRows)
    {
        var rows = workspaceRows.Where(row => double.IsFinite(row.Score))
            .DistinctBy(row => row.Path, StringComparer.OrdinalIgnoreCase).OrderBy(row => row.Score).ToArray();
        var colors = new Dictionary<string, IBrush>(rows.Length, StringComparer.OrdinalIgnoreCase);
        if (rows.Length < 2 || rows[0].Score == rows[^1].Score)
            return colors;

        for (var first = 0; first < rows.Length;)
        {
            var next = first + 1;
            while (next < rows.Length && rows[next].Score == rows[first].Score)
                next++;

            // Tied scores use the midpoint of their ranks, with the lowest and highest scores anchoring the palette.
            var rank = first + (next - first - 1) / 2d;
            var percentile = first == 0 ? 0 : next == rows.Length ? 1 : rank / (rows.Length - 1);
            var band = Math.Min(Bands.Length - 1, (int)(percentile * Bands.Length));
            for (; first < next; first++)
                colors.Add(rows[first].Path, Bands[band]);
        }
        return colors;
    }
}
