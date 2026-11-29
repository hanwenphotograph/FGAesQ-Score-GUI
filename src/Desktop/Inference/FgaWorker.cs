using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Fgaesq.Desktop.Metadata;
using Fgaesq.Desktop.Review;

namespace Fgaesq.Desktop.Inference;

public sealed record RankRow(string Group, int Rank, string Path, double Score)
{
    public string Name => System.IO.Path.GetFileName(Path);
    public string ScoreLabel => Score.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture);
}

internal sealed record WorkerEvent(
    string Type, string? Message, long Completed, long Total, RankRow[]? Rows,
    SimilarPhotoGroup[]? ReviewGroups, int Skipped);

internal sealed partial class FgaWorker(PackageLayout package)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<(RankRow[] Rows, int Skipped)> RankAsync(
        RankRequest request, Action<WorkerEvent> progress, CancellationToken cancellationToken)
    {
        var result = await RunAsync(JsonSerializer.Serialize(request, Json), progress, cancellationToken);
        return (result.Rows ?? throw new InvalidOperationException("推理进程未返回评分。"), result.Skipped);
    }

    public Task<WorkerEvent> RunJsonAsync(
        string request, Action<string> log, CancellationToken cancellationToken) =>
        RunAsync(request, message => log(JsonSerializer.Serialize(message, Json)), cancellationToken);

    public async Task<(SimilarPhotoGroup[] Groups, int Skipped)> CompareSimilarAsync(string device, IEnumerable<RankRow> rows,
        Action<WorkerEvent> progress, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var photos = PhotoRatingScale.FromRows(rows).GroupBy(photo => photo.Stars).Where(group => group.Skip(1).Any())
            .SelectMany(group => group).ToArray();
        if (photos.Length == 0)
            return ([], 0);

        var request = JsonSerializer.Serialize(new { operation = "review", device, photos }, Json);
        var result = await RunAsync(request, progress, cancellationToken);
        return (result.ReviewGroups ?? throw new InvalidOperationException("推理进程未返回相似照片组。"), result.Skipped);
    }

    private async Task<WorkerEvent> RunAsync(
        string request, Action<WorkerEvent> progress, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var start = MakeStartInfo(package.Worker, package.Checkpoint);
        start.RedirectStandardInput = true;
        start.StandardInputEncoding = new UTF8Encoding(false);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("无法启动推理进程。");
        using var registration = cancellationToken.Register(() => Stop(process));
        var errorTask = process.StandardError.ReadToEndAsync();
        var writeTask = SendRequestAsync(process, request, cancellationToken);
        WorkerEvent? result = null;
        string? error = null;

        try
        {
            while (await process.StandardOutput.ReadLineAsync(cancellationToken) is { } line)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var message = JsonSerializer.Deserialize<WorkerEvent>(line, Json);
                if (message is null)
                    continue;

                if (message.Type == "result")
                    result = message;
                else if (message.Type == "error")
                    error = message.Message;
                progress(message);
            }

            await process.WaitForExitAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var diagnostics = await errorTask;
            if (process.ExitCode != 0 || result is null)
                throw new InvalidOperationException(error ?? GetLastDiagnostic(diagnostics));
            await writeTask;
            return result;
        }
        finally
        {
            Stop(process);
            try { await writeTask; }
            catch (IOException) { }
            catch (OperationCanceledException) { }
        }
    }

    public async Task<MemoryStream> GetPreviewAsync(string path, CancellationToken cancellationToken)
    {
        using var process = Process.Start(MakeStartInfo(package.Preview, path))
            ?? throw new InvalidOperationException("无法打开预览。");
        using var registration = cancellationToken.Register(() => Stop(process));
        var errorTask = process.StandardError.ReadToEndAsync();
        var output = new MemoryStream();
        try
        {
            await process.StandardOutput.BaseStream.CopyToAsync(output, cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            var diagnostics = await errorTask;
            if (process.ExitCode != 0)
                throw new IOException(GetLastDiagnostic(diagnostics));
            output.Position = 0;
            return output;
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }

    private ProcessStartInfo MakeStartInfo(string script, string argument)
    {
        var start = new ProcessStartInfo(package.Python)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = package.Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        start.ArgumentList.Add("-I");
        start.ArgumentList.Add("-B");
        start.ArgumentList.Add("-u");
        start.ArgumentList.Add("-X");
        start.ArgumentList.Add("utf8");
        start.ArgumentList.Add(script);
        start.ArgumentList.Add(argument);
        return start;
    }

    private static async Task SendRequestAsync(Process process, string request, CancellationToken cancellationToken)
    {
        await using var input = process.StandardInput;
        await input.WriteAsync(request.AsMemory(), cancellationToken);
    }

    private static string GetLastDiagnostic(string error) =>
        error.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .LastOrDefault() ?? "推理进程未返回结果。";

    private static void Stop(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // The worker can exit between the check and the kill.
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Windows can report access denied for a process that just exited.
        }
    }
}
