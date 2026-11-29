using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop.Metadata;

internal static class PhotoRatingScale
{
    public static PhotoRating[] FromRows(IEnumerable<RankRow> rows)
    {
        var valid = rows.Where(row => double.IsFinite(row.Score))
            .DistinctBy(row => row.Path, StringComparer.OrdinalIgnoreCase).ToArray();
        if (valid.Length == 0)
            return [];

        var minimum = valid.Min(row => row.Score);
        var maximum = valid.Max(row => row.Score);
        return valid.Select(row => new PhotoRating(row.Path, GetStars(row.Score, minimum, maximum))).ToArray();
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
