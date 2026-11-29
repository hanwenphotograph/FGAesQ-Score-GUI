using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Review;

namespace Fgaesq.Desktop.Workspace;

internal sealed record WorkspacePhoto(string Path, string Group, int GroupIndex, string SeriesKey);

internal sealed record WorkspaceResults(string Mode, RankRow[] Rows, int Skipped,
    SimilarPhotoGroup[]? Reviews = null, int SimilaritySkipped = 0)
{
    private static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;

    public static WorkspaceResults? Restore(
        IEnumerable<(WorkspacePhoto[] Photos, SavedRun? Run)> directories,
        IReadOnlyDictionary<string, FileStamp?> stamps)
    {
        var active = directories.Where(directory => directory.Photos.Length > 0).ToArray();
        var first = active.FirstOrDefault().Run;
        if (first is null || first.DirectoryCount != active.Length)
            return null;

        var rows = new List<(int Group, RankRow Row)>();
        var candidates = new List<(string Path, SavedCandidate Candidate)>();
        var skipped = 0;
        var comparisonFinished = true;
        var series = first.Mode == "series";
        foreach (var (inputs, run) in active)
        {
            if (run is null || run.Id != first.Id || run.Mode != first.Mode ||
                run.DirectoryCount != active.Length || run.Photos.Length != inputs.Length)
                return null;

            var byName = run.Photos.ToLookup(photo => photo.Name, Paths);
            foreach (var input in inputs)
            {
                var matches = byName[Path.GetFileName(input.Path)];
                if (matches.Count() != 1)
                    return null;

                var photo = matches.First();
                if (photo.Stamp is null || photo.Stamp != stamps[input.Path] ||
                    (series && !Paths.Equals(photo.SeriesKey, input.SeriesKey)))
                    return null;

                if (photo.Rank is { } rank && photo.Score is { } score)
                    rows.Add((series ? input.GroupIndex : 0,
                        new(series ? input.Group : "独立评分", rank, input.Path, score)));
                else
                    skipped++;
                if (photo.Candidate is { } candidate)
                    candidates.Add((input.Path, candidate));
            }
            comparisonFinished &= run.SimilarityComplete;
        }

        var ordered = rows.OrderBy(item => item.Group).ThenBy(item => item.Row.Rank)
            .Select(item => item.Row).ToArray();
        var reviews = comparisonFinished ? RestoreReviews(candidates) : null;
        return new(first.Mode, ordered, skipped, reviews, first.SimilaritySkipped);
    }

    private static SimilarPhotoGroup[]? RestoreReviews(List<(string Path, SavedCandidate Candidate)> candidates)
    {
        var reviews = new List<SimilarPhotoGroup>();
        foreach (var group in candidates.GroupBy(item => item.Candidate.Group).OrderBy(group => group.Key))
        {
            var stars = group.First().Candidate.Stars;
            if (group.Count() < 2 || group.Any(item => item.Candidate.Stars != stars))
                return null;

            var photos = group.OrderBy(item => item.Candidate.Rank ?? int.MaxValue)
                .ThenBy(item => item.Path, Paths)
                .Select(item => new ReviewPhoto(item.Path, item.Candidate.Rank, item.Candidate.Score)).ToArray();
            var kept = group.Where(item => item.Candidate.Keep == true).Select(item => item.Path).ToArray();
            var decisionId = group.First().Candidate.DecisionId;
            reviews.Add(new(group.Key, stars, photos)
            {
                KeptPaths = kept.Length > 0 && decisionId.HasValue &&
                    group.All(item => item.Candidate.Keep.HasValue && item.Candidate.DecisionId == decisionId) ? kept : null
            });
        }
        return reviews.ToArray();
    }
}
