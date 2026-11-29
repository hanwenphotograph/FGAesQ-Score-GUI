namespace Fgaesq.Desktop.Metadata;

internal static class PhotoRatingScale
{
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
