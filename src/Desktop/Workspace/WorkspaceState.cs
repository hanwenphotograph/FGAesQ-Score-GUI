using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop.Workspace;

internal sealed partial class WorkspaceState
{
    private static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
    private readonly DirectoryEntry[] directories;

    private WorkspaceState(DirectoryEntry[] directories, WorkspaceSettings defaults)
    {
        this.directories = directories;
        Settings = directories.Select(directory => directory.Config?.Settings)
            .FirstOrDefault(settings => settings is not null) ?? defaults;
        Results = WorkspaceResults.Restore(directories.Select(directory => (directory.Photos, directory.Config?.Run)),
            Capture());
    }

    public WorkspaceSettings Settings { get; }
    public WorkspaceResults? Results { get; private set; }

    public static (WorkspaceState State, string? Warning) Open(IEnumerable<string> roots,
        IReadOnlyList<PhotoGroup> groups, WorkspaceSettings defaults, IReadOnlySet<string>? requiredConfigs = null)
    {
        var photosByDirectory = groups.SelectMany((group, index) => group.Paths.Select(path =>
                new WorkspacePhoto(path, group.Name, index, group.Paths[0])))
            .DistinctBy(photo => photo.Path, Paths)
            .ToLookup(photo => Path.GetDirectoryName(photo.Path)!, Paths);
        var rootsByPath = roots.Select(path => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)));
        var directories = rootsByPath.Concat(photosByDirectory.Select(group => group.Key))
            .Concat(requiredConfigs is null ? [] : requiredConfigs).Distinct(Paths)
            .Select(path => new DirectoryEntry(path, photosByDirectory[path].ToArray())).ToArray();

        var failures = new List<string>();
        foreach (var directory in directories)
        {
            if (requiredConfigs?.Contains(directory.Path) == true)
            {
                directory.Config = directory.SavedConfig = DirectoryStateFile.ReadRequired(directory.Path);
                continue;
            }

            try { directory.Config = directory.SavedConfig = DirectoryStateFile.Read(directory.Path); }
            catch (Exception error) when (DirectoryStateFile.IsStateError(error))
            {
                directory.Writable = false;
                failures.Add($"{directory.Path}（{error.Message}）");
            }
        }

        var workspace = new WorkspaceState(directories, defaults);
        foreach (var directory in directories.Where(directory => directory.Config is null && directory.Writable))
        {
            directory.Config = DirectoryStateFile.Create(workspace.Settings);
            try { directory.Config = directory.SavedConfig = DirectoryStateFile.Write(directory.Path, directory.Config, null); }
            catch (Exception error) when (DirectoryStateFile.IsStateError(error))
            {
                failures.Add($"{directory.Path}（{error.Message}）");
            }
        }
        return (workspace, Summarize(failures));
    }

    public Dictionary<string, FileStamp?> Capture() => directories.SelectMany(directory => directory.Photos)
        .ToDictionary(photo => photo.Path, photo => FileStamp.Read(photo.Path), Paths);

    public string? SaveSettings(WorkspaceSettings settings)
    {
        var changed = directories.Where(directory => directory.Config?.Settings != settings).ToArray();
        foreach (var directory in changed)
        {
            var config = directory.Config ?? DirectoryStateFile.Create(settings);
            directory.Config = config with { Settings = settings };
        }
        return Save(changed);
    }

    public string? SaveRanking(WorkspaceSettings settings, IReadOnlyList<RankRow> rows, int skipped,
        IReadOnlyDictionary<string, FileStamp?> stamps)
    {
        var ranks = rows.ToDictionary(row => row.Path, Paths);
        var id = Guid.NewGuid();
        var directoryCount = directories.Count(directory => directory.Photos.Length > 0);
        foreach (var directory in directories)
        {
            var previous = directory.SavedConfig?.Run?.Photos.ToLookup(photo => photo.Name, Paths);
            var photos = directory.Photos.Select(photo =>
            {
                ranks.TryGetValue(photo.Path, out var row);
                var name = Path.GetFileName(photo.Path);
                var stamp = stamps[photo.Path];
                var old = stamp is null ? null : previous?[name].FirstOrDefault(saved => saved.Stamp == stamp);
                return new SavedPhoto(name, stamp, settings.Mode == "series" ? photo.SeriesKey : null, row?.Rank, row?.Score,
                    old?.Candidate, old?.PreviousKeep, row?.Variance);
            }).ToArray();
            var run = photos.Length > 0 ? new SavedRun(id, settings.Mode, directoryCount, photos, RatingPasses: settings.RatingPasses) : null;
            directory.Config = DirectoryStateFile.Create(settings) with { Run = run };
        }
        Results = new(settings.Mode, rows.ToArray(), skipped) { RatingPasses = settings.RatingPasses };
        return Save(directories);
    }

    public string? RefreshMetadata(IReadOnlyDictionary<string, FileStamp?> before, IEnumerable<string> writtenPaths)
    {
        var written = writtenPaths.ToHashSet(Paths);
        var touched = UpdatePhotos((path, photo) =>
        {
            if (!written.Contains(path) || photo.Stamp is null || photo.Stamp != before.GetValueOrDefault(path))
                return photo;

            var after = FileStamp.Read(path);
            // ExifTool preserves the timestamp at the precision supported by its runtime.
            return after is not null && Math.Abs(after.LastWriteTicks - photo.Stamp.LastWriteTicks) <= TimeSpan.TicksPerMillisecond
                ? photo with { Stamp = after } : photo;
        });
        return Save(touched);
    }

    private List<DirectoryEntry> UpdatePhotos(Func<string, SavedPhoto, SavedPhoto> update)
    {
        var touched = new List<DirectoryEntry>();
        foreach (var directory in directories)
        {
            if (directory.Config?.Run is not { } run)
                continue;

            var photos = run.Photos.Select(photo => update(Path.Combine(directory.Path, photo.Name), photo)).ToArray();
            if (photos.SequenceEqual(run.Photos))
                continue;

            directory.Config = directory.Config with { Run = run with { Photos = photos } };
            touched.Add(directory);
        }
        return touched;
    }

    private static string? Save(IEnumerable<DirectoryEntry> directories)
    {
        var failures = new List<string>();
        foreach (var directory in directories)
        {
            try
            {
                if (!directory.Writable)
                    throw new IOException("现有配置无法读取，不能更新");
                directory.Config = directory.SavedConfig = DirectoryStateFile.Write(directory.Path, directory.Config!, directory.SavedConfig);
            }
            catch (Exception error) when (DirectoryStateFile.IsStateError(error))
            {
                failures.Add($"{directory.Path}（{error.Message}）");
            }
        }
        return Summarize(failures);
    }

    private static string? Summarize(List<string> failures) => failures.Count == 0 ? null :
        $"{failures.Count} 个工作目录的配置无法读取或保存 · {failures[0]}";

    private sealed class DirectoryEntry(string path, WorkspacePhoto[] photos)
    {
        public string Path { get; } = path;
        public WorkspacePhoto[] Photos { get; set; } = photos;
        public DirectoryConfig? Config { get; set; }
        public DirectoryConfig? SavedConfig { get; set; }
        public bool Writable { get; set; } = true;
    }
}
