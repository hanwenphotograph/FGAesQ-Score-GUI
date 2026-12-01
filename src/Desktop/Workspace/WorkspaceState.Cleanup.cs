using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Fgaesq.Desktop.Cleanup;
using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Metadata;

namespace Fgaesq.Desktop.Workspace;

internal sealed record CleanupFailure(string Path, string Reason);
internal sealed record CleanupResult(IReadOnlyList<PhotoGroup> Groups, int Moved, CleanupFailure[] Failures, string? Warning);

internal sealed partial class WorkspaceState
{
    public CleanupPhoto[] GetCleanupPhotos(IReadOnlySet<string> exclusions)
    {
        if (Results is not { } results)
            return [];

        var rejected = new HashSet<string>(Paths);
        var similarityChoices = ReadSavedReviewChoices().ToDictionary(choice => choice.Path, choice => choice.Keep, Paths);
        var warnings = results.Rows.Where(row => RatingSampling.HasWarning(row.Variance))
            .Select(row => row.Path).ToHashSet(Paths);
        if (results.Reviews is { } reviews)
        {
            foreach (var group in reviews)
            {
                var kept = (group.KeptPaths ?? group.PreviousKeptPaths)?.ToHashSet(Paths);
                foreach (var photo in group.Photos)
                {
                    var keep = kept?.Contains(photo.Path) == true;
                    if (group.KeptPaths is not null || keep)
                        similarityChoices[photo.Path] = keep;
                    else
                        similarityChoices.TryAdd(photo.Path, false);
                    if (group.KeptPaths is not null && !keep)
                        rejected.Add(photo.Path);
                    if (RatingSampling.HasWarning(photo.Variance))
                        warnings.Add(photo.Path);
                }
            }
        }

        var rated = results.GetRatings();
        var ratedPaths = rated.Select(photo => photo.Path).ToHashSet(Paths);
        var unratedExcluded = directories.SelectMany(directory => directory.Photos)
            .Where(photo => exclusions.Contains(photo.Path) && !ratedPaths.Contains(photo.Path));
        CleanupPhoto CreatePhoto(string path, int stars) => new(path, stars,
            rejected.Contains(path), warnings.Contains(path))
        {
            SimilarityKeep = similarityChoices.TryGetValue(path, out var keep) ? keep : null
        };
        return rated.Select(photo => CreatePhoto(photo.Path, photo.Stars))
            .Concat(unratedExcluded.Select(photo => CreatePhoto(photo.Path, 0)))
            .Where(photo => photo.SimilarityKeep != true).ToArray();
    }

    [SupportedOSPlatform("windows")]
    public Task<CleanupResult> CleanupAsync(IReadOnlyList<PhotoGroup> groups, CleanupRequest request)
    {
        var completion = new TaskCompletionSource<CleanupResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { completion.SetResult(Cleanup(groups, request)); }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    [SupportedOSPlatform("windows")]
    private CleanupResult Cleanup(IReadOnlyList<PhotoGroup> groups, CleanupRequest request)
    {
        var active = directories.Where(directory => directory.Photos.Length > 0).OrderBy(directory => directory.Path, Paths).ToArray();
        var locks = new List<IDisposable>(active.Length);
        try
        {
            // A concurrent review or ranking must not change the saved selection while files are being moved.
            foreach (var directory in active)
            {
                locks.Add(DirectoryStateFile.AcquireWriteLock(directory.Path));
                DirectoryStateFile.RequireUnchanged(directory.Path, directory.SavedConfig);
                if (!directory.Writable || directory.Config?.Run is not { } run || run != directory.SavedConfig?.Run)
                    throw new IOException($"请先重新导入工作目录并保存当前结果 · {directory.Path}");
            }

            return RecycleSelected(groups, active, request);
        }
        finally
        {
            for (var i = locks.Count - 1; i >= 0; i--)
                locks[i].Dispose();
        }
    }

    [SupportedOSPlatform("windows")]
    private CleanupResult RecycleSelected(IReadOnlyList<PhotoGroup> groups, DirectoryEntry[] active,
        CleanupRequest request)
    {
        var savedPhotos = active.SelectMany(directory => directory.Config!.Run!.Photos
                .Select(photo => (Path: Path.Combine(directory.Path, photo.Name), Photo: photo)))
            .ToDictionary(item => item.Path, item => item.Photo, Paths);
        var excluded = ReadCleanupExclusions(active);
        var candidates = GetCleanupPhotos(excluded).ToDictionary(photo => photo.Path, Paths);
        var failures = new List<CleanupFailure>();
        var moved = new HashSet<string>(Paths);
        using var recycleBin = new WindowsRecycleBin();
        foreach (var path in request.Paths.Distinct(Paths))
        {
            try
            {
                var saved = savedPhotos.GetValueOrDefault(path);
                if (saved?.GetKeepChoice() == true)
                    throw new IOException("照片已选作保留");
                if (saved?.Stamp is not { } stamp || stamp != FileStamp.Read(path))
                    throw new IOException("照片已变动或无法读取");
                var manuallyExcluded = excluded.Contains(path);
                if (!candidates.TryGetValue(path, out var photo) || !request.Criteria.Matches(photo, manuallyExcluded))
                    throw new IOException(manuallyExcluded ? "照片已移出删除池" : "照片不符合当前清理条件");
                recycleBin.Send(path);
                moved.Add(path);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or COMException)
            {
                failures.Add(new(path, error.Message));
            }
        }

        if (moved.Count == 0)
            return new(groups, 0, failures.ToArray(), null);

        var remaining = groups.Select(group => group with { Paths = group.Paths.Where(path => !moved.Contains(path)).ToArray() })
            .Where(group => group.Paths.Count > 0).ToArray();
        var warning = SaveAfterCleanup(active, remaining, moved);
        return new(remaining, moved.Count, failures.ToArray(), warning);
    }

    private string? SaveAfterCleanup(DirectoryEntry[] active, IReadOnlyList<PhotoGroup> remaining, HashSet<string> moved)
    {
        var seriesKeys = remaining.SelectMany(group => group.Paths.Select(path => (Path: path, Key: group.Paths[0])))
            .DistinctBy(item => item.Path, Paths).ToDictionary(item => item.Path, item => item.Key, Paths);
        var candidates = active.SelectMany(directory => directory.Config!.Run!.Photos
                .Where(photo => photo.Candidate is not null && !moved.Contains(Path.Combine(directory.Path, photo.Name))))
            .GroupBy(photo => photo.Candidate!.Group).ToDictionary(group => group.Key, group => group.Count());
        var ratingRange = Results?.RatingRange ?? PhotoRatingScale.GetRange(Results?.Rows ?? []);

        foreach (var directory in active)
            directory.Photos = directory.Photos.Where(photo => !moved.Contains(photo.Path))
                .Select(photo => photo with { SeriesKey = seriesKeys[photo.Path] }).ToArray();
        var directoryCount = active.Count(directory => directory.Photos.Length > 0);
        foreach (var directory in active)
        {
            var config = directory.Config!;
            var run = config.Run!;
            var saved = run.Photos.ToDictionary(photo => photo.Name, Paths);
            var photos = directory.Photos.Select(input =>
            {
                var photo = saved[Path.GetFileName(input.Path)];
                if (photo.Candidate is { } candidate && candidates[candidate.Group] < 2)
                    photo = photo with { Candidate = null, PreviousKeep = photo.GetKeepChoice() };
                return photo with { SeriesKey = run.Mode == "series" ? input.SeriesKey : null };
            }).ToArray();
            directory.Config = config with
            {
                Run = photos.Length == 0 ? null : run with { DirectoryCount = directoryCount, Photos = photos, RatingRange = ratingRange }
            };
        }

        var warning = Save(active);
        Results = WorkspaceResults.Restore(active.Select(directory => (directory.Photos, directory.Config?.Run)), Capture());
        return warning;
    }
}
