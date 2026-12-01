using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Metadata;

namespace Fgaesq.Desktop.Workspace;

internal sealed record WorkspaceSettings(string Mode, string Device, int RatingPasses = RatingSampling.DefaultPasses);
internal sealed record SavedCandidate(int Group, int Stars, int? Rank, double? Score,
    bool? Keep = null, Guid? DecisionId = null, double? Variance = null);
internal sealed record SavedPhoto(string Name, FileStamp? Stamp, string? SeriesKey, int? Rank, double? Score,
    SavedCandidate? Candidate = null, bool? PreviousKeep = null, double? Variance = null)
{
    public bool? GetKeepChoice() => Candidate?.Keep ?? PreviousKeep;
}
internal sealed record SavedRun(Guid Id, string Mode, int DirectoryCount, SavedPhoto[] Photos,
    bool SimilarityComplete = false, int SimilaritySkipped = 0, Guid? SimilarityId = null, int RatingPasses = 1,
    PhotoRatingRange? RatingRange = null, int SimilarityVersion = 0)
{
    public const int CurrentSimilarityVersion = 1;
}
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
            if (state?.Version != Version ||
                state.Settings is not { Mode: "single" or "series", Device: "auto" or "cuda" or "cpu" } ||
                !RatingSampling.IsValid(state.Settings.RatingPasses) ||
                (state.Run is { } run && (run.Mode is not ("single" or "series") ||
                    !RatingSampling.IsValid(run.RatingPasses) || run.Photos is null || run.Photos.Any(photo => photo?.Name is null) ||
                    (run.RatingRange is { } range && (!double.IsFinite(range.Minimum) || !double.IsFinite(range.Maximum) ||
                        range.Minimum > range.Maximum)))))
                throw new IOException("配置格式或版本不受支持");

            return state;
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    public static DirectoryConfig ReadRequired(string directory)
    {
        try
        {
            return Read(directory) ?? throw new FileNotFoundException("配置文件不存在");
        }
        catch (Exception error) when (IsStateError(error))
        {
            throw new IOException($"{directory}（{error.Message}）", error);
        }
    }

    public static bool IsStateError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException;

    public static DirectoryConfig Write(string directory, DirectoryConfig state, DirectoryConfig? saved)
    {
        using var writeLock = AcquireWriteLock(directory);
        RequireUnchanged(directory, saved);
        var updated = state with { Revision = Guid.NewGuid() };
        WriteAtomically(Path.Combine(directory, FileName), updated, Json, replace: saved is not null);
        return updated;
    }

    public static void RequireUnchanged(string directory, DirectoryConfig? saved)
    {
        var current = Read(directory);
        if ((current is null) != (saved is null) || current?.Revision != saved?.Revision)
            throw new IOException("配置已被其他进程修改，请重新导入工作目录");
    }

    public static IDisposable AcquireWriteLock(string directory)
    {
        var identity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(directory.ToUpperInvariant())));
        var mutex = new Mutex(false, $"Local\\FGAesQ-{identity}");
        try
        {
            if (!WaitForWriter(mutex))
                throw new IOException("另一个进程正在保存此工作目录");
            return new DirectoryWriteLock(mutex);
        }
        catch
        {
            mutex.Dispose();
            throw;
        }
    }

    private sealed class DirectoryWriteLock(Mutex mutex) : IDisposable
    {
        public void Dispose()
        {
            mutex.ReleaseMutex();
            mutex.Dispose();
        }
    }

    private static bool WaitForWriter(Mutex mutex)
    {
        try { return mutex.WaitOne(TimeSpan.FromSeconds(5)); }
        catch (AbandonedMutexException) { return true; }
    }

    internal static void WriteAtomically<T>(string path, T state, JsonSerializerOptions options, bool replace)
    {
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew))
            {
                JsonSerializer.Serialize(file, state, options);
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
