using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop.Review;

internal sealed class ReviewPreview(FgaWorker? worker, Image image, TextBlock hint) : IDisposable
{
    private CancellationTokenSource? loading;

    public async Task ShowAsync(string? path)
    {
        Dispose();
        if (path is null || worker is null)
        {
            hint.Text = path is null ? "请选择照片" : "预览运行时不可用";
            return;
        }

        using var cancellation = new CancellationTokenSource();
        loading = cancellation;
        hint.Text = "正在加载…";
        try
        {
            using var stream = await worker.GetPreviewAsync(path, cancellation.Token);
            if (!cancellation.IsCancellationRequested)
            {
                image.Source = new Bitmap(stream);
                hint.Text = "";
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception)
        {
            if (!cancellation.IsCancellationRequested)
                hint.Text = "此照片无法预览";
        }
        finally
        {
            if (loading == cancellation)
                loading = null;
        }
    }

    public void Dispose()
    {
        loading?.Cancel();
        loading = null;
        var bitmap = image.Source as Bitmap;
        image.Source = null;
        bitmap?.Dispose();
    }
}
