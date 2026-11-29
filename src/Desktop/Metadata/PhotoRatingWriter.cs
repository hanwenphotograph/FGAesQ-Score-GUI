using System.Diagnostics;
using System.Text;

namespace Fgaesq.Desktop.Metadata;

internal sealed record PhotoRating(string Path, int Stars);
internal sealed record RatingFailure(string Path, string Reason);
internal sealed record RatingResult(int Written, int Unchanged, IReadOnlyList<RatingFailure> Failures);

internal sealed class PhotoRatingWriter(string executable)
{
    private static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly int[] RatingPercent = { 0, 1, 25, 50, 75, 99 };

    public static bool CanWrite(string path) =>
        HasExifRating(path) || Path.GetExtension(path).ToLowerInvariant() is ".png" or ".webp";

    private static bool HasExifRating(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg" or ".tif" or ".tiff";

    public async Task<RatingResult> WriteAsync(IReadOnlyList<PhotoRating> photos)
    {
        var failures = new List<RatingFailure>();
        var writable = new List<PhotoRating>();
        foreach (var photo in photos)
        {
            if (CanWrite(photo.Path))
                writable.Add(photo);
            else
                failures.Add(new(photo.Path, "此格式不支持写入分级"));
        }

        var written = 0;
        var unchanged = 0;
        foreach (var batch in writable.GroupBy(photo => (photo.Stars, Exif: HasExifRating(photo.Path))))
        {
            var result = await WriteBatchAsync(batch, batch.Key.Stars, batch.Key.Exif);
            written += result.Written;
            unchanged += result.Unchanged;
            failures.AddRange(result.Failures);
        }

        return new(written, unchanged, failures);
    }

    private async Task<RatingResult> WriteBatchAsync(IEnumerable<PhotoRating> batch, int stars, bool exif)
    {
        var logDirectory = Directory.CreateTempSubdirectory("FGAesQ-rating-");
        var updatedLog = Path.Combine(logDirectory.FullName, "updated.txt");
        var unchangedLog = Path.Combine(logDirectory.FullName, "unchanged.txt");
        try
        {
            var percent = RatingPercent[stars];
            var options = new List<string>
            {
                "-overwrite_original", "-P", "-efile8", updatedLog, "-efile2", unchangedLog,
                "-efile4", unchangedLog, "-f",
                $"-XMP-xmp:Rating={stars}", $"-XMP-microsoft:RatingPercent={percent}"
            };
            var matches = new List<string> { Matches("XMP-xmp:Rating", stars), Matches("XMP-microsoft:RatingPercent", percent) };
            if (exif)
            {
                options.Add($"-IFD0:Rating={stars}");
                options.Add($"-IFD0:RatingPercent={percent}");
                matches.Add(Matches("IFD0:Rating", stars));
                matches.Add(Matches("IFD0:RatingPercent", percent));
            }
            options.Add("-if");
            options.Add($"not ({string.Join(" and ", matches)})");

            var errors = await RunAsync(options.Concat(batch.Select(photo => photo.Path)));
            var updated = ReadLog(updatedLog);
            var unchanged = ReadLog(unchangedLog);
            var failures = batch.Where(photo => !updated.Contains(photo.Path) && !unchanged.Contains(photo.Path))
                .Select(photo => new RatingFailure(photo.Path, FindError(errors, photo.Path))).ToArray();
            return new(updated.Count, unchanged.Count, failures);
        }
        finally
        {
            File.Delete(unchangedLog);
            File.Delete(updatedLog);
            logDirectory.Delete();
        }
    }

    private static string Matches(string tag, int value) => "${" + tag + "#} eq '" + value + "'";

    private async Task<string[]> RunAsync(IEnumerable<string> arguments)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8
        };
        startInfo.Environment["LC_ALL"] = "C";
        foreach (var option in new[] { "-charset", "filename=UTF8", "-@", "-" })
            startInfo.ArgumentList.Add(option);

        using var process = Process.Start(startInfo) ?? throw new IOException("ExifTool 启动失败");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        foreach (var argument in arguments)
            await process.StandardInput.WriteLineAsync(argument);
        process.StandardInput.Close();
        await process.WaitForExitAsync();
        await stdout;
        return (await stderr).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static HashSet<string> ReadLog(string path) => File.Exists(path)
        ? File.ReadLines(path, Utf8).Select(Path.GetFullPath).ToHashSet(Paths) : new(Paths);

    private static string FindError(string[] errors, string path)
    {
        var filename = Path.GetFileName(path);
        return errors.FirstOrDefault(line => line.EndsWith(filename, StringComparison.OrdinalIgnoreCase))
            ?? errors.FirstOrDefault(line => line.StartsWith("Error", StringComparison.OrdinalIgnoreCase))
            ?? "ExifTool 未确认写入";
    }
}
