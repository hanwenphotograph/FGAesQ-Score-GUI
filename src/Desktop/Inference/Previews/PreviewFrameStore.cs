namespace Fgaesq.Desktop.Inference.Previews;

internal sealed class PreviewFrameStore(long memoryLimit) : IDisposable
{
    private readonly object sync = new();
    private readonly LinkedList<Entry> memory = new();
    private FileStream? backingFile;
    private long memoryBytes;
    private long fileBytes;
    private bool disposed;

    public Entry Store(PreviewFrame frame)
    {
        lock (sync)
        {
            var entry = new Entry(frame.Width, frame.Height, frame.Bytes.Length);
            var spill = frame.Bytes.LongLength > memoryLimit;
            if (spill)
                SaveToDisk(entry, frame);
            else
                Remember(entry, frame);
            return entry;
        }
    }

    public PreviewFrame? Read(Entry entry)
    {
        lock (sync)
        {
            if (disposed)
                return null;
            if (entry.Frame is { } cached)
            {
                memory.Remove(entry.Node!);
                memory.AddFirst(entry.Node!);
                return cached;
            }

            var buffer = new byte[entry.Length];
            var read = 0;
            while (read < buffer.Length)
            {
                var length = RandomAccess.Read(backingFile!.SafeFileHandle, buffer.AsSpan(read), entry.Offset!.Value + read);
                if (length == 0)
                    throw new EndOfStreamException("预览缓存不完整。");
                read += length;
            }

            var frame = new PreviewFrame(entry.Width, entry.Height, buffer);
            if (buffer.LongLength <= memoryLimit)
            {
                try { Remember(entry, frame); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            }
            return frame;
        }
    }

    private void Remember(Entry entry, PreviewFrame frame)
    {
        while (memoryBytes + entry.Length > memoryLimit && memory.Last is { } oldest)
        {
            var previous = oldest.Value;
            if (previous.Offset is null)
                SaveToDisk(previous, previous.Frame!);
            memory.RemoveLast();
            memoryBytes -= previous.Length;
            previous.Frame = null;
            previous.Node = null;
        }

        entry.Frame = frame;
        entry.Node = memory.AddFirst(entry);
        memoryBytes += entry.Length;
    }

    private void SaveToDisk(Entry entry, PreviewFrame frame)
    {
        backingFile ??= new FileStream(Path.Combine(Path.GetTempPath(), $"FGAesQ-preview-{Guid.NewGuid():N}.cache"),
            FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read | FileShare.Delete,
            bufferSize: 1, FileOptions.RandomAccess | FileOptions.DeleteOnClose);
        RandomAccess.Write(backingFile.SafeFileHandle, frame.Bytes, fileBytes);
        entry.Offset = fileBytes;
        fileBytes += entry.Length;
    }

    public void Dispose()
    {
        lock (sync)
        {
            disposed = true;
            foreach (var entry in memory)
            {
                entry.Frame = null;
                entry.Node = null;
            }
            memory.Clear();
            backingFile?.Dispose();
        }
    }

    internal sealed class Entry(int width, int height, int length)
    {
        public int Width { get; } = width;
        public int Height { get; } = height;
        public int Length { get; } = length;
        public long? Offset { get; set; }
        public PreviewFrame? Frame { get; set; }
        public LinkedListNode<Entry>? Node { get; set; }
    }
}
