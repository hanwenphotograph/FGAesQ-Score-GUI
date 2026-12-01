using Fgaesq.Desktop.Review;

namespace Fgaesq.Desktop.Workspace;

internal sealed partial class WorkspaceState
{
    public IEnumerable<(string Path, bool Keep)> ReadSavedReviewChoices()
    {
        if (Results is null)
            yield break;

        foreach (var directory in directories)
        {
            if (directory.Photos.Length == 0 || directory.SavedConfig?.Run is not { } saved || saved.Id != directory.Config?.Run?.Id)
                continue;

            foreach (var photo in saved.Photos)
                if (photo.GetKeepChoice() is { } keep)
                    yield return (Path.Combine(directory.Path, photo.Name), keep);
        }
    }

    public string? SaveSimilarity(SimilarPhotoGroup[] reviews, int skipped)
    {
        if (Results is null)
            return null;

        var active = directories.Where(directory => directory.Config?.Run is not null).ToArray();
        var previousPhotos = active.SelectMany(directory => directory.Config!.Run!.Photos
                .Select(photo => (Path: Path.Combine(directory.Path, photo.Name), Photo: photo)))
            .ToDictionary(item => item.Path, item => item.Photo, Paths);
        var candidates = ApplyPreviousChoices(reviews, previousPhotos);

        var similarityId = Guid.NewGuid();
        foreach (var directory in active)
        {
            var run = directory.Config!.Run!;
            var photos = run.Photos.Select(photo =>
            {
                var path = Path.Combine(directory.Path, photo.Name);
                var candidate = candidates.GetValueOrDefault(path);
                return photo with { Candidate = candidate, PreviousKeep = candidate is null ? photo.GetKeepChoice() : null };
            }).ToArray();
            directory.Config = directory.Config with
            {
                Run = run with
                {
                    Photos = photos, SimilarityComplete = true, SimilaritySkipped = skipped,
                    SimilarityId = similarityId, SimilarityVersion = SavedRun.CurrentSimilarityVersion
                }
            };
        }
        Results = Results with { Reviews = reviews, SimilaritySkipped = skipped, NeedsSimilarityRefresh = false };
        return Save(active);
    }

    private static Dictionary<string, SavedCandidate> ApplyPreviousChoices(SimilarPhotoGroup[] reviews,
        Dictionary<string, SavedPhoto> previousPhotos)
    {
        var decisionSizes = previousPhotos.Values.Where(photo => photo.Candidate is { DecisionId: not null, Keep: not null })
            .GroupBy(photo => photo.Candidate!.DecisionId!.Value).ToDictionary(group => group.Key, group => group.Count());
        var candidates = new Dictionary<string, SavedCandidate>(Paths);
        foreach (var group in reviews)
        {
            var members = group.Photos.Select(photo => (Photo: photo, Previous: previousPhotos.GetValueOrDefault(photo.Path))).ToArray();
            var id = members[0].Previous?.Candidate?.DecisionId;
            var unchanged = id is { } decision && decisionSizes.GetValueOrDefault(decision) == members.Length &&
                members.All(member => member.Previous?.Candidate is { Keep: not null } candidate && candidate.DecisionId == id);
            var keptPaths = members.Where(member => member.Previous?.GetKeepChoice() == true)
                .Select(member => member.Photo.Path).ToArray();
            if (unchanged)
                group.KeptPaths = keptPaths;
            else if (members.Any(member => member.Previous?.GetKeepChoice() is not null))
                group.PreviousKeptPaths = keptPaths;

            foreach (var (photo, previous) in members)
                candidates.Add(photo.Path, new SavedCandidate(group.Id, photo.Stars ?? group.Stars, photo.Rank, photo.Score,
                    previous?.GetKeepChoice(), unchanged ? id : null, photo.Variance));
        }
        return candidates;
    }

    public string? SaveDecision(SimilarPhotoGroup group, IReadOnlyList<string> keptPaths)
    {
        var kept = keptPaths.ToHashSet(Paths);
        var decisionId = Guid.NewGuid();
        var touched = UpdatePhotos((path, photo) => photo.Candidate is { } candidate && candidate.Group == group.Id
            ? photo with { Candidate = candidate with { Keep = kept.Contains(path), DecisionId = decisionId } }
            : photo);
        return Save(touched);
    }
}
