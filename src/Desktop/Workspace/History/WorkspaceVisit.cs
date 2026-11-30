using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop.Workspace;

internal sealed record WorkspaceVisit(string[] Folders, string[] Photos)
{
    private static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;

    public IReadOnlyList<PhotoGroup> SelectPhotos()
    {
        if (Folders.Length > 0)
            return PhotoSelection.FromFolders(Folders);

        var group = PhotoSelection.FromFiles(Photos);
        return group.Paths.Count > 0 ? [group] : [];
    }

    public string[] ConfigDirectories() =>
        (Folders.Length > 0
            ? Folders.Select(path => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)))
            : Photos.Select(path => Path.GetDirectoryName(path)!)).Distinct(Paths).ToArray();

    public bool HasValidPaths() =>
        Folders is not null && Photos is not null && (Folders.Length > 0) != (Photos.Length > 0) &&
        Folders.All(IsAbsolutePath) && Photos.All(IsAbsolutePath) &&
        Photos.All(path => !string.IsNullOrEmpty(Path.GetFileName(path)));

    public bool Matches(WorkspaceVisit other) =>
        Photos.SequenceEqual(other.Photos, Paths) &&
        ConfigDirectories().SequenceEqual(other.ConfigDirectories(), Paths);

    private static bool IsAbsolutePath(string? path) =>
        path is not null && !path.Contains('\0') && Path.IsPathFullyQualified(path);
}
