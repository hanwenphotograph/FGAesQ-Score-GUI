using System.Text;
using Fgaesq.Desktop.Inference;
using Fgaesq.Desktop.Workspace;

namespace Fgaesq.Desktop.CommandLine;

internal static class CliEntryPoint
{
    private const string Help = """
        FGAesQ 照片排序 · Windows 命令行

        FGAesQ.cmd score <目录或照片>... [--mode single|series] [--device auto|cuda|cpu] [--rating-passes 1-10] [--rescore]
        FGAesQ.cmd status <目录或照片>...
        FGAesQ.cmd review <目录或照片>... [--group 组号] [--keep 照片编号,照片编号|none]
        FGAesQ.cmd export <目录或照片>... --output <CSV 路径>
        FGAesQ.cmd write-ratings <目录或照片>...

        带空格的路径请加双引号。目录会递归扫描，后续命令请使用与评分时相同的输入范围。
        score 默认每张评分 3 次并取平均。--rescore 重新评分并保留已保存的保留选择。
        review 用于查看相似组。使用 --group 和 --keep 保存指定组的保留选择。--keep none 表示全部不保留。
        write-ratings 将星级写入原片元数据。export 需要尚不存在的输出文件。
        所有命令均支持 --json。结果写入标准输出，进度和错误写入标准错误。
        """;

    public static async Task<int> RunAsync(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length == 0 || args[0] is "--help" or "-h" or "help" or "/?" ||
            (args.Length == 2 && args[1] is "--help" or "-h" or "/?"))
        {
            Console.WriteLine(Help);
            return 0;
        }

        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += cancel;
        try
        {
            var options = CliOptions.Parse(args);
            var (workspace, groups, warning) = OpenWorkspace(options.Paths);
            if (warning is not null)
            {
                if (options.Command is "score" or "write-ratings" || options.Keep is not null)
                    throw new IOException(warning);
                Console.Error.WriteLine(warning);
            }
            return await CliCommands.RunAsync(options, workspace, groups, cancellation.Token);
        }
        catch (CliUsageException error)
        {
            Console.Error.WriteLine(error.Message);
            Console.Error.WriteLine("运行 FGAesQ.cmd --help 查看用法。");
            return 2;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("命令已取消。");
            return 130;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"命令失败 · {error.Message}");
            return 1;
        }
        finally
        {
            Console.CancelKeyPress -= cancel;
        }
    }

    private static (WorkspaceState State, IReadOnlyList<PhotoGroup> Groups, string? Warning) OpenWorkspace(string[] inputs)
    {
        var paths = inputs.Select(path => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var directories = paths.Where(Directory.Exists).ToArray();
        IReadOnlyList<PhotoGroup> groups;
        if (directories.Length == paths.Length)
        {
            groups = PhotoSelection.FromFolders(directories);
        }
        else if (directories.Length == 0)
        {
            var group = PhotoSelection.FromFiles(paths);
            var invalid = paths.Except(group.Paths, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
            if (invalid is not null)
                throw new CliUsageException($"无法读取照片或格式不支持 · {invalid}");
            groups = [group];
        }
        else
        {
            throw new CliUsageException("请一次指定多个目录或多张照片。");
        }

        var (state, warning) = WorkspaceState.Open(directories, groups, new("single", "auto"));
        return (state, groups, warning);
    }
}
