using Fgaesq.Desktop.Workspace;

namespace Fgaesq.Desktop.Inference.Previews;

internal sealed partial class PreviewCache : IDisposable
{
    private const int BatchSize = 16;
    private readonly FgaWorker worker;
    private readonly object sync = new();
    private readonly Dictionary<string, CacheEntry> entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<CacheEntry> pending = new();
    private readonly SemaphoreSlim available = new(0, 1);
    private readonly SemaphoreSlim previewReads = new(1);
    private readonly CancellationTokenSource stop = new();
    private readonly CancellationToken lifetime;
    private readonly PreviewFrameStore store;
    private readonly Task loading;
    private bool disposed;

    public PreviewCache(FgaWorker worker, long memoryLimit = 128L * 1024 * 1024)
    {
        this.worker = worker;
        store = new PreviewFrameStore(memoryLimit);
        lifetime = stop.Token;
        loading = Task.Run(LoadQueueAsync);
    }

    public void Preload(IEnumerable<string> paths) => _ = Task.Run(() =>
    {
        foreach (var path in paths)
        {
            if (lifetime.IsCancellationRequested)
                return;
            FindOrQueue(path, priority: false);
        }
    });

    public async Task<PreviewFrame?> GetAsync(string path, CancellationToken token)
    {
        var entry = await Task.Run(() => FindOrQueue(path, priority: true), token).ConfigureAwait(false);
        if (entry is null)
            return null;

        var image = await entry.Ready.Task.WaitAsync(token).ConfigureAwait(false);
        return image is null ? null : await Task.Run(() => store.Read(image), token).ConfigureAwait(false);
    }

    private CacheEntry? FindOrQueue(string path, bool priority)
    {
        path = Path.GetFullPath(path);
        lock (sync)
        {
            if (disposed || FileStamp.Read(path) is not { } stamp)
                return null;
            if (entries.TryGetValue(path, out var entry))
            {
                if (entry.Stamp == stamp)
                {
                    if (priority && entry.Waiting is { } waiting)
                    {
                        pending.Remove(waiting);
                        pending.AddFirst(waiting);
                    }
                    return entry;
                }

                if (entry.Waiting is { } previous)
                    pending.Remove(previous);
                entry.Ready.TrySetResult(null);
            }

            entry = new CacheEntry(path, stamp);
            entries[path] = entry;
            entry.Waiting = priority ? pending.AddFirst(entry) : pending.AddLast(entry);
            if (available.CurrentCount == 0)
                available.Release();
            return entry;
        }
    }

    private async Task LoadQueueAsync()
    {
        try
        {
            while (true)
            {
                await available.WaitAsync(lifetime).ConfigureAwait(false);
                while (true)
                {
                    await previewReads.WaitAsync(lifetime).ConfigureAwait(false);
                    try
                    {
                        if (TakeBatch() is not { Length: > 0 } batch)
                            break;
                        await LoadBatchAsync(batch).ConfigureAwait(false);
                    }
                    finally { previewReads.Release(); }
                }
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
    }

    private CacheEntry[] TakeBatch()
    {
        lock (sync)
        {
            if (disposed)
                return [];
            var result = new CacheEntry[Math.Min(pending.Count, BatchSize)];
            for (var i = 0; i < result.Length; i++)
            {
                var entry = pending.First!.Value;
                pending.RemoveFirst();
                entry.Waiting = null;
                result[i] = entry;
            }
            return result;
        }
    }

    private async Task LoadBatchAsync(CacheEntry[] batch)
    {
        try
        {
            await worker.PreloadPreviewsAsync(batch.Select(entry => entry.Path).ToArray(),
                (index, frame) => Complete(batch[index], frame), lifetime).ConfigureAwait(false);
        }
        catch (Exception error) when (IsPreviewError(error) || error is OperationCanceledException) { }
        finally
        {
            lock (sync)
                foreach (var entry in batch)
                    if (entry.Ready.TrySetResult(null) && entries.GetValueOrDefault(entry.Path) == entry)
                        entries.Remove(entry.Path);
        }
    }

    private void Complete(CacheEntry entry, PreviewFrame? frame)
    {
        if (entry.Ready.Task.IsCompleted || lifetime.IsCancellationRequested || FileStamp.Read(entry.Path) != entry.Stamp)
            return;

        PreviewFrameStore.Entry? image = null;
        try { if (frame is not null) image = store.Store(frame); }
        catch (Exception error) when (IsPreviewError(error)) { }

        lock (sync)
        {
            entry.Aspect ??= frame is null ? 0 : (double)frame.Width / frame.Height;
            entry.Ready.TrySetResult(image);
        }
    }

    private static bool IsPreviewError(Exception error) => error is IOException or InvalidOperationException or
        UnauthorizedAccessException or System.ComponentModel.Win32Exception;

    public void Dispose()
    {
        lock (sync)
        {
            if (disposed)
                return;
            disposed = true;
            foreach (var entry in entries.Values)
                entry.Ready.TrySetResult(null);
            entries.Clear();
            pending.Clear();
        }
        stop.Cancel();
        _ = CloseAsync();
    }

    private async Task CloseAsync()
    {
        try { await loading.ConfigureAwait(false); }
        finally
        {
            await dimensionsGate.WaitAsync().ConfigureAwait(false);
            dimensionsGate.Release();
            store.Dispose();
            available.Dispose();
            stop.Dispose();
        }
    }

    private sealed class CacheEntry(string path, FileStamp stamp)
    {
        public string Path { get; } = path;
        public FileStamp Stamp { get; } = stamp;
        public LinkedListNode<CacheEntry>? Waiting { get; set; }
        public double? Aspect { get; set; }
        public TaskCompletionSource<PreviewFrameStore.Entry?> Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
