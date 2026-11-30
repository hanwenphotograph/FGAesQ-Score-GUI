using System.Text.Json;

namespace Fgaesq.Desktop.Workspace;

internal sealed class WorkspaceHistory(string path)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static WorkspaceHistory ForCurrentUser() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FGAesQ", "workspace-history.json"));

    public WorkspaceVisit[] Read()
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            var visits = JsonSerializer.Deserialize<WorkspaceVisit[]>(file, Json);
            return visits?.Where(visit => visit?.HasValidPaths() == true).ToArray()
                ?? throw new JsonException("历史记录格式不受支持");
        }
        catch (IOException error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return [];
        }
    }

    public string? Remember(WorkspaceVisit visit)
    {
        if (!visit.HasValidPaths())
            return null;

        try
        {
            using var mutex = new Mutex(false, @"Local\FGAesQ-WorkspaceHistory");
            if (!WaitForWriter(mutex))
                return "另一个进程正在保存历史访问记录";

            try
            {
                var recent = Read();
                Write([visit, .. recent.Where(entry => !entry.Matches(visit))]);
            }
            finally { mutex.ReleaseMutex(); }
        }
        catch (Exception error) when (DirectoryStateFile.IsStateError(error))
        {
            return $"历史访问记录保存失败 · {error.Message}";
        }

        return null;
    }

    private static bool WaitForWriter(Mutex mutex)
    {
        try { return mutex.WaitOne(TimeSpan.FromSeconds(5)); }
        catch (AbandonedMutexException) { return true; }
    }

    private void Write(WorkspaceVisit[] visits)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew))
                JsonSerializer.Serialize(file, visits, Json);

            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}
