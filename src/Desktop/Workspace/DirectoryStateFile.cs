using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fgaesq.Desktop.Workspace;

internal sealed record WorkspaceSettings(string Mode, string Device);
internal sealed record SavedCandidate(int Group, int Stars, int? Rank, double? Score,
    bool? Keep = null, Guid? DecisionId = null);
internal sealed record SavedPhoto(string Name, FileStamp? Stamp, string? SeriesKey, int? Rank, double? Score,
    SavedCandidate? Candidate = null);
internal sealed record SavedRun(Guid Id, string Mode, int DirectoryCount, SavedPhoto[] Photos,
    bool SimilarityComplete = false, int SimilaritySkipped = 0);
internal sealed record DirectoryConfig(int Version, WorkspaceSettings Settings, SavedRun? Run = null, Guid? Revision = null);

internal sealed record FileStamp(long Length, long LastWriteTicks)
{
    public static FileStamp? Read(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return new(file.Length, file.LastWriteTimeUtc.Ticks);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

internal static class DirectoryStateFile
{
    private const string FileName = ".fgaesq.json";
    private const int Version = 1;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static DirectoryConfig Create(WorkspaceSettings settings) => new(Version, settings);

    public static DirectoryConfig? Read(string directory)
    {
        try
        {
            using var file = new FileStream(Path.Combine(directory, FileName), FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete);
            var state = JsonSerializer.Deserialize<DirectoryConfig>(file, Json);
            if (state?.Version != Version || state.Settings is null ||
                (state.Run is { } run && (run.Photos is null || run.Photos.Any(photo => photo?.Name is null))))
                throw new IOException("配置格式或版本不受支持");

            return state;
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    public static DirectoryConfig Write(string directory, DirectoryConfig state, DirectoryConfig? saved)
    {
        var identity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(directory.ToUpperInvariant())));
        using var mutex = new Mutex(false, $"Local\\FGAesQ-{identity}");
        if (!WaitForWriter(mutex))
            throw new IOException("另一个进程正在保存此工作目录");

        try
        {
            var current = Read(directory);
            if ((current is null) != (saved is null) || current?.Revision != saved?.Revision)
                throw new IOException("配置已被其他进程修改，请重新导入工作目录");

            var updated = state with { Revision = Guid.NewGuid() };
            WriteAtomically(directory, updated, replace: current is not null);
            return updated;
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    private static bool WaitForWriter(Mutex mutex)
    {
        try { return mutex.WaitOne(TimeSpan.FromSeconds(5)); }
        catch (AbandonedMutexException) { return true; }
    }

    private static void WriteAtomically(string directory, DirectoryConfig state, bool replace)
    {
        var path = Path.Combine(directory, FileName);
        var temporary = Path.Combine(directory, $"{FileName}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew))
            {
                JsonSerializer.Serialize(file, state, Json);
                file.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: replace);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }
}
