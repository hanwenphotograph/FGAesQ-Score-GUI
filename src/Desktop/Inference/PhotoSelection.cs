namespace Fgaesq.Desktop.Inference;

internal sealed record PhotoGroup(string Name, IReadOnlyList<string> Paths);
internal sealed record RankRequest(string Mode, string Device, IReadOnlyList<PhotoGroup> Groups,
    int RatingPasses = RatingSampling.DefaultPasses);

internal static class PhotoSelection
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".bmp", ".tif", ".tiff"
    };

    private static readonly EnumerationOptions SafeEnumeration = new()
    {
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = true
    };

    public static PhotoGroup FromFiles(IEnumerable<string> paths) =>
        new("手动选片", Filter(paths));

    public static IReadOnlyList<PhotoGroup> FromFolders(IEnumerable<string> folders)
    {
        var groups = new List<PhotoGroup>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in folders)
        {
            foreach (var path in EnumerateTree(folder))
            {
                if (!seen.Add(path))
                    continue;

                var photos = Filter(Directory.EnumerateFiles(path, "*", SafeEnumeration));
                if (photos.Count == 0)
                    continue;

                var parent = Path.GetDirectoryName(folder);
                var name = parent is null ? path : Path.GetRelativePath(parent, path);
                groups.Add(new(name, photos));
            }
        }

        return groups;
    }

    private static IEnumerable<string> EnumerateTree(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.TryPop(out var folder))
        {
            yield return folder;
            foreach (var child in Directory.EnumerateDirectories(folder, "*", SafeEnumeration)
                .OrderByDescending(path => path, StringComparer.OrdinalIgnoreCase))
                pending.Push(child);
        }
    }

    private static IReadOnlyList<string> Filter(IEnumerable<string> paths) =>
        paths.Where(path => Extensions.Contains(Path.GetExtension(path)) && File.Exists(path))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public static long WorkCount(IEnumerable<PhotoGroup> groups, bool series) =>
        groups.Sum(group => series && group.Paths.Count > 1
            ? (long)group.Paths.Count * (group.Paths.Count - 1) / 2
            : group.Paths.Count);
}
