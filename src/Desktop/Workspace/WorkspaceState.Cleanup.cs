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
    public CleanupPhoto[] GetCleanupPhotos()
    {
        if (Results is not { } results)
            return [];

        var statuses = new Dictionary<string, PhotoReviewStatus>(Paths);
        if (results.Reviews is { } reviews)
        {
            foreach (var group in reviews)
            {
                var kept = group.KeptPaths?.ToHashSet(Paths);
                foreach (var photo in group.Photos)
                    statuses[photo.Path] = kept is null ? PhotoReviewStatus.Pending :
                        kept.Contains(photo.Path) ? PhotoReviewStatus.Kept : PhotoReviewStatus.NotKept;
            }
        }

        var fallback = results.Reviews is null ? PhotoReviewStatus.AnalysisIncomplete : PhotoReviewStatus.Ungrouped;
        return results.GetRatings().Select(photo => new CleanupPhoto(photo.Path, photo.Stars,
            statuses.GetValueOrDefault(photo.Path, fallback))).ToArray();
    }

    [SupportedOSPlatform("windows")]
    public Task<CleanupResult> CleanupAsync(IReadOnlyList<PhotoGroup> groups, IReadOnlyList<CleanupPhoto> selection)
    {
        var completion = new TaskCompletionSource<CleanupResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { completion.SetResult(Cleanup(groups, selection)); }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    [SupportedOSPlatform("windows")]
    private CleanupResult Cleanup(IReadOnlyList<PhotoGroup> groups, IReadOnlyList<CleanupPhoto> selection)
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

            return RecycleSelected(groups, active, selection);
        }
        finally
        {
            for (var i = locks.Count - 1; i >= 0; i--)
                locks[i].Dispose();
        }
    }

    [SupportedOSPlatform("windows")]
    private CleanupResult RecycleSelected(IReadOnlyList<PhotoGroup> groups, DirectoryEntry[] active,
        IReadOnlyList<CleanupPhoto> selection)
    {
        var stamps = active.SelectMany(directory => directory.Config!.Run!.Photos
                .Select(photo => (Path: Path.Combine(directory.Path, photo.Name), photo.Stamp)))
            .ToDictionary(item => item.Path, item => item.Stamp, Paths);
        var failures = new List<CleanupFailure>();
        var moved = new HashSet<string>(Paths);
        using var recycleBin = new WindowsRecycleBin();
        foreach (var photo in selection)
        {
            try
            {
                if (stamps.GetValueOrDefault(photo.Path) is not { } stamp || stamp != FileStamp.Read(photo.Path))
                    throw new IOException("照片已变动或无法读取");
                recycleBin.Send(photo.Path);
                moved.Add(photo.Path);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or COMException)
            {
                failures.Add(new(photo.Path, error.Message));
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
