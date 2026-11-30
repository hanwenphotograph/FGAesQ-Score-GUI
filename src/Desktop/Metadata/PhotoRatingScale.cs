using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop.Metadata;

internal sealed record PhotoRatingRange(double Minimum, double Maximum);

internal static class PhotoRatingScale
{
    public static PhotoRatingRange? GetRange(IEnumerable<RankRow> rows)
    {
        var scores = rows.Select(row => row.Score).Where(double.IsFinite).ToArray();
        return scores.Length == 0 ? null : new(scores.Min(), scores.Max());
    }

    public static PhotoRating[] FromRows(IEnumerable<RankRow> rows, PhotoRatingRange? range = null)
    {
        var valid = rows.Where(row => double.IsFinite(row.Score))
            .DistinctBy(row => row.Path, StringComparer.OrdinalIgnoreCase).ToArray();
        range ??= GetRange(valid);
        return range is null ? [] : valid.Select(row =>
            new PhotoRating(row.Path, GetStars(row.Score, range.Minimum, range.Maximum))).ToArray();
    }

    public static int GetStars(double score, double minimum, double maximum)
    {
        if (minimum == maximum)
            return 3;

        var width = (maximum - minimum) / 5;
        // Scores on a boundary belong to the higher band. The maximum gets five stars.
        for (var band = 1; band < 5; band++)
        {
            if (score < minimum + width * band)
                return band;
        }

        return 5;
    }
}
