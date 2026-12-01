using Avalonia.Media.Imaging;

namespace Fgaesq.Desktop.Inference.Previews;

internal static class PreviewBitmap
{
    public static Bitmap Decode(PreviewFrame frame, int maxEdge)
    {
        using var stream = new MemoryStream(frame.Bytes, writable: false);
        if (Math.Max(frame.Width, frame.Height) <= maxEdge)
            return new Bitmap(stream);
        return frame.Width >= frame.Height ? Bitmap.DecodeToWidth(stream, maxEdge) : Bitmap.DecodeToHeight(stream, maxEdge);
    }
}
