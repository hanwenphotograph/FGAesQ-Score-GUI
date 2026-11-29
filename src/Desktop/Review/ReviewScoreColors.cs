using Avalonia.Media;
using Avalonia.Media.Immutable;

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

    public static Dictionary<double, IBrush> Sample(IEnumerable<ReviewPhoto> photos)
    {
        var scores = photos.Select(photo => photo.Score).OfType<double>().Where(double.IsFinite).Order().ToArray();
        var colors = new Dictionary<double, IBrush>();
        if (scores.Length < 2 || scores[0] == scores[^1])
            return colors;

        for (var first = 0; first < scores.Length;)
        {
            var next = first + 1;
            while (next < scores.Length && scores[next] == scores[first])
                next++;

            // Tied scores use the midpoint of their ranks, with the lowest and highest scores anchoring the palette.
            var rank = first + (next - first - 1) / 2d;
            var percentile = first == 0 ? 0 : next == scores.Length ? 1 : rank / (scores.Length - 1);
            var band = Math.Min(Bands.Length - 1, (int)(percentile * Bands.Length));
            colors.Add(scores[first], Bands[band]);
            first = next;
        }
        return colors;
    }
}
