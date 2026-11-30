using System.Globalization;
using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop.CommandLine;

internal sealed record CliOptions(string Command, string[] Paths, string? Mode, string? Device, bool Rescore,
    bool Json, int? Group, int[]? Keep, string? Output, int? RatingPasses)
{
    public static CliOptions Parse(string[] args)
    {
        var command = args[0];
        if (command is not ("score" or "status" or "review" or "export" or "write-ratings"))
            throw new CliUsageException($"未知命令 {command}。");

        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string? mode = null, device = null, output = null;
        int? group = null, ratingPasses = null;
        int[]? keep = null;
        var rescore = false;
        var json = false;
        var pathsOnly = false;
        for (var index = 1; index < args.Length; index++)
        {
            var argument = args[index];
            if (!pathsOnly && argument == "--")
            {
                pathsOnly = true;
                continue;
            }
            if (pathsOnly || !argument.StartsWith("--", StringComparison.Ordinal))
            {
                paths.Add(argument);
                continue;
            }
            if (!seen.Add(argument))
                throw new CliUsageException($"参数 {argument} 重复出现。");

            switch (argument)
            {
                case "--json":
                    json = true;
                    break;
                case "--mode" when command == "score":
                    mode = ReadValue(args, ref index);
                    if (mode is not ("single" or "series"))
                        throw new CliUsageException("--mode 只接受 single 或 series。");
                    break;
                case "--device" when command == "score":
                    device = ReadValue(args, ref index);
                    if (device is not ("auto" or "cuda" or "cpu"))
                        throw new CliUsageException("--device 只接受 auto、cuda 或 cpu。");
                    break;
                case "--rescore" when command == "score":
                    rescore = true;
                    break;
                case "--rating-passes" when command == "score":
                    var value = ReadValue(args, ref index);
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var passes) || !RatingSampling.IsValid(passes))
                        throw new CliUsageException($"--rating-passes 需要 1 至 {RatingSampling.MaximumPasses} 的整数。");
                    ratingPasses = passes;
                    break;
                case "--group" when command == "review":
                    group = ReadNumber(ReadValue(args, ref index), argument);
                    break;
                case "--keep" when command == "review":
                    var selection = ReadValue(args, ref index);
                    keep = selection.Equals("none", StringComparison.OrdinalIgnoreCase) ? [] : selection.Split(',')
                        .Select(value => ReadNumber(value.Trim(), argument)).Distinct().ToArray();
                    break;
                case "--output" when command == "export":
                    output = ReadValue(args, ref index);
                    break;
                default:
                    throw new CliUsageException($"命令 {command} 不支持参数 {argument}。");
            }
        }

        if (paths.Count == 0)
            throw new CliUsageException("请指定照片文件夹或照片文件。");
        if (keep is not null && group is null)
            throw new CliUsageException("使用 --keep 时请用 --group 指定相似组。");
        if (command == "export" && output is null)
            throw new CliUsageException("请用 --output 指定 CSV 文件路径。");

        return new(command, paths.ToArray(), mode, device, rescore, json, group, keep, output, ratingPasses);
    }

    private static string ReadValue(string[] args, ref int index)
    {
        var option = args[index++];
        if (index == args.Length || string.IsNullOrWhiteSpace(args[index]) || args[index].StartsWith("--", StringComparison.Ordinal))
            throw new CliUsageException($"参数 {option} 缺少值。");
        return args[index];
    }

    private static int ReadNumber(string value, string option) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0
            ? number : throw new CliUsageException($"参数 {option} 需要正整数编号。");
}

internal sealed class CliUsageException(string message) : Exception(message);
