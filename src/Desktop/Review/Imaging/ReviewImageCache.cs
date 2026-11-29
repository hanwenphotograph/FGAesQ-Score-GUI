using Avalonia.Media.Imaging;
using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop.Review.Imaging;

internal sealed class ReviewImageCache : IDisposable
{
    private readonly Dictionary<string, TaskCompletionSource<PreviewFrame?>> images;
    private readonly CancellationTokenSource cancellation = new();
    private readonly Task loading;
    private bool disposed;

    public ReviewImageCache(FgaWorker worker, IEnumerable<SimilarPhotoGroup> groups)
    {
        var paths = groups.SelectMany(group => group.Photos).Select(photo => photo.Path)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var slots = paths.Select(_ => new TaskCompletionSource<PreviewFrame?>(TaskCreationOptions.RunContinuationsAsynchronously))
            .ToArray();
        images = paths.Select((path, index) => (path, slot: slots[index]))
            .ToDictionary(item => item.path, item => item.slot, StringComparer.OrdinalIgnoreCase);
        loading = Task.Run(async () =>
        {
            try
            {
                await worker.PreloadPreviewsAsync(paths, (index, image) => slots[index].TrySetResult(image), cancellation.Token);
            }
            catch (Exception error) when (error is IOException or InvalidOperationException or
                System.ComponentModel.Win32Exception or OperationCanceledException)
            {
                // Available images remain usable if the worker exits during preloading.
            }
            finally
            {
                foreach (var slot in slots)
                    slot.TrySetResult(null);
            }
        });
    }

    public Task<PreviewFrame?> GetAsync(string path, CancellationToken token) =>
        images.TryGetValue(path, out var image) ? image.Task.WaitAsync(token) : Task.FromResult<PreviewFrame?>(null);

    public static Bitmap Decode(PreviewFrame frame, int maxEdge)
    {
        using var stream = new MemoryStream(frame.Bytes, writable: false);
        if (Math.Max(frame.Width, frame.Height) <= maxEdge)
            return new Bitmap(stream);
        return frame.Width >= frame.Height ? Bitmap.DecodeToWidth(stream, maxEdge) : Bitmap.DecodeToHeight(stream, maxEdge);
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        cancellation.Cancel();
        images.Clear();
        _ = loading.ContinueWith(_ => cancellation.Dispose(), TaskScheduler.Default);
    }
}
