namespace Fgaesq.Desktop.Inference.Previews;

internal sealed partial class PreviewCache
{
    private readonly SemaphoreSlim dimensionsGate = new(1);

    public async Task<T> WithoutPreloadingAsync<T>(Func<Task<T>> action)
    {
        await previewReads.WaitAsync(lifetime).ConfigureAwait(false);
        try
        {
            await dimensionsGate.WaitAsync(lifetime).ConfigureAwait(false);
            try { return await action().ConfigureAwait(false); }
            finally { dimensionsGate.Release(); }
        }
        finally { previewReads.Release(); }
    }

    public async Task<double[]> GetAspectsAsync(string[] paths, CancellationToken token)
    {
        var selection = await Task.Run(() => paths.Select(path => FindOrQueue(path, priority: false)).ToArray(), token)
            .ConfigureAwait(false);
        await ReadMissingAspectsAsync(selection).WaitAsync(token).ConfigureAwait(false);
        lock (sync)
            return selection.Select(entry => entry?.Aspect ?? 0).ToArray();
    }

    private async Task ReadMissingAspectsAsync(CacheEntry?[] selection)
    {
        try { await dimensionsGate.WaitAsync(lifetime).ConfigureAwait(false); }
        catch (OperationCanceledException) { return; }

        try
        {
            CacheEntry[] missing;
            lock (sync)
                missing = selection.OfType<CacheEntry>().Where(entry => entry.Aspect is null).Distinct().ToArray();
            if (missing.Length == 0)
                return;

            var dimensions = await worker.ReadPhotoAspectsAsync(missing.Select(entry => entry.Path).ToArray(), lifetime)
                .ConfigureAwait(false);
            lock (sync)
                for (var i = 0; i < missing.Length; i++)
                    missing[i].Aspect ??= dimensions[i];
        }
        catch (Exception error) when (IsPreviewError(error) || error is OperationCanceledException) { }
        finally { dimensionsGate.Release(); }
    }
}
