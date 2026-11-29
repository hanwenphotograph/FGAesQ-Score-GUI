using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Fgaesq.Desktop.Inference;

internal sealed record PreviewFrame(int Width, int Height, byte[] Bytes);

internal sealed partial class FgaWorker
{
    public async Task PreloadPreviewsAsync(string[] paths, Action<int, PreviewFrame?> receive,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var start = MakeStartInfo(package.Preview, "--batch");
        start.RedirectStandardInput = true;
        start.StandardInputEncoding = new UTF8Encoding(false);
        using var process = Process.Start(start) ?? throw new IOException("无法启动照片预加载。");
        using var registration = cancellationToken.Register(() => Stop(process));
        var errorTask = process.StandardError.ReadToEndAsync();
        var writeTask = SendRequestAsync(process, JsonSerializer.Serialize(paths, Json), cancellationToken);

        try
        {
            var output = process.StandardOutput.BaseStream;
            var header = new byte[12];
            for (var index = 0; index < paths.Length; index++)
            {
                await output.ReadExactlyAsync(header, cancellationToken);
                var length = BinaryPrimitives.ReadInt32LittleEndian(header);
                var width = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
                var height = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(8));
                if (length == 0)
                {
                    receive(index, null);
                    continue;
                }
                if (length < 0 || length > 64 * 1024 * 1024 || width <= 0 || height <= 0)
                    throw new IOException("预加载返回的照片数据无效。");

                var bytes = new byte[length];
                await output.ReadExactlyAsync(bytes, cancellationToken);
                receive(index, new(width, height, bytes));
            }
            await process.WaitForExitAsync(cancellationToken);
            var diagnostics = await errorTask;
            if (process.ExitCode != 0)
                throw new IOException(GetLastDiagnostic(diagnostics));
            await writeTask;
        }
        finally
        {
            Stop(process);
            try { await writeTask; }
            catch (IOException) { }
            catch (OperationCanceledException) { }
        }
    }
}
