namespace Fgaesq.Desktop.Cleanup;

internal sealed record CleanupCriteria(IReadOnlySet<int> KeptStars, bool IncludeRejectedDuplicates, bool ExcludeHighVariance)
{
    public bool FallsOutsideKeptStars(int stars) => stars > 0 && KeptStars.Count > 0 && !KeptStars.Contains(stars);

    public bool Matches(CleanupPhoto photo, bool manuallyExcluded) =>
        photo.Stars > 0 && photo.SimilarityKeep != true && !manuallyExcluded &&
        (!ExcludeHighVariance || !photo.HasScoreWarning) &&
        ((IncludeRejectedDuplicates && photo.RejectedInReview) || FallsOutsideKeptStars(photo.Stars));
}

internal sealed record CleanupRequest(CleanupCriteria Criteria, string[] Paths);
