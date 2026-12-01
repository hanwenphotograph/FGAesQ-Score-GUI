using System.Text.Json;

namespace Fgaesq.Desktop.Workspace;

internal static class CleanupExclusionFile
{
    private const string FileName = ".fgaesq-cleanup.json";
    private const int Version = 1;
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static HashSet<string> Read(string directory)
    {
        var path = Path.Combine(directory, FileName);
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            var state = JsonSerializer.Deserialize<CleanupExclusions>(file, Json);
            if (state?.Version != Version || state.Excluded is null || state.Excluded.Any(name => !IsFileName(name)))
                throw new IOException("配置格式或版本不受支持");
            return state.Excluded.ToHashSet(Names);
        }
        catch (FileNotFoundException) { return new(Names); }
        catch (Exception error) when (DirectoryStateFile.IsStateError(error))
        {
            throw new IOException($"无法读取删除池排除记录 · {path}（{error.Message}）", error);
        }
    }

    public static void Update(string directory, IEnumerable<string> photos, bool excluded)
    {
        using var writeLock = DirectoryStateFile.AcquireWriteLock(directory);
        var names = Read(directory);
        var changed = false;
        foreach (var photo in photos)
            changed |= excluded ? names.Add(Path.GetFileName(photo)) : names.Remove(Path.GetFileName(photo));
        if (changed)
        {
            var updated = new CleanupExclusions(Version, names.Order(Names).ToArray());
            DirectoryStateFile.WriteAtomically(Path.Combine(directory, FileName), updated, Json, replace: true);
        }
    }

    private static bool IsFileName(string? name) => !string.IsNullOrWhiteSpace(name) && name is not ("." or "..") &&
        name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    private sealed record CleanupExclusions(int Version, string[] Excluded);
}
