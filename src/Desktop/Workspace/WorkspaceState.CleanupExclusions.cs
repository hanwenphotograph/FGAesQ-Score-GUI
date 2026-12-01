namespace Fgaesq.Desktop.Workspace;

internal sealed record CleanupExclusionUpdate(string[] UpdatedPaths, string? Warning);

internal sealed partial class WorkspaceState
{
    public HashSet<string> ReadCleanupExclusions() => ReadCleanupExclusions(directories.Where(directory => directory.Photos.Length > 0));

    private static HashSet<string> ReadCleanupExclusions(IEnumerable<DirectoryEntry> active) => active
        .SelectMany(directory => CleanupExclusionFile.Read(directory.Path).Select(name => Path.Combine(directory.Path, name)))
        .ToHashSet(Paths);

    public CleanupExclusionUpdate SaveCleanupExclusions(IReadOnlyList<string> paths, bool excluded)
    {
        var saved = new List<string>();
        var errors = new List<string>();
        foreach (var group in paths.GroupBy(path => Path.GetDirectoryName(path)!, Paths))
        {
            try
            {
                CleanupExclusionFile.Update(group.Key, group, excluded);
                saved.AddRange(group);
            }
            catch (Exception error) when (DirectoryStateFile.IsStateError(error))
            {
                errors.Add($"{group.Key}（{error.Message}）");
            }
        }
        return new(saved.ToArray(), Summarize(errors));
    }
}
