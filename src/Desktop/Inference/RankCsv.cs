using System.Globalization;
using System.Text;

namespace Fgaesq.Desktop.Inference;

internal static class RankCsv
{
    public static async Task WriteAsync(Stream stream, IEnumerable<RankRow> rows, CancellationToken cancellationToken = default)
    {
        await using var writer = new StreamWriter(stream, new UTF8Encoding(true), leaveOpen: true);
        await writer.WriteLineAsync("组别,名次,文件名,审美分,完整路径".AsMemory(), cancellationToken);
        foreach (var row in rows)
        {
            var line = string.Join(",", Escape(row.Group), row.Rank.ToString(CultureInfo.InvariantCulture),
                Escape(row.Name), row.Score.ToString("0.000000", CultureInfo.InvariantCulture), Escape(row.Path));
            await writer.WriteLineAsync(line.AsMemory(), cancellationToken);
        }
    }

    private static string Escape(string value)
    {
        if (value.Length > 0 && "=+-@\t\r\n".Contains(value[0]))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
