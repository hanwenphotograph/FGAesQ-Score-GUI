namespace Fgaesq.Desktop.Inference;

internal sealed record PackageLayout(string Root, string Python, string Worker, string Preview, string Checkpoint)
{
    public static PackageLayout Find()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        var source = Path.Combine(root.FullName, "inference");
        var installed = Directory.Exists(source);
        var rootMarker = installed ? "runtime" : Path.Combine("src", "Inference");
        while (root is not null && !Directory.Exists(Path.Combine(root.FullName, rootMarker)))
            root = root.Parent;

        if (root is null)
            throw new DirectoryNotFoundException("找不到运行目录，请将 app、runtime 和 models 放在同一目录下。");
        if (!installed)
            source = Path.Combine(root.FullName, "src", "Inference");

        var runtime = Path.Combine(root.FullName, "runtime");
        var python = Directory.Exists(runtime)
            ? Directory.EnumerateDirectories(runtime, "cpython-*-windows-x86_64-none")
                .Where(path => (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0)
                .Select(path => Path.Combine(path, "python.exe"))
                .FirstOrDefault(File.Exists)
            : null;
        if (python is null)
            throw new FileNotFoundException("整合包内的 Python 运行时缺失。");

        return new(root.FullName, python, Required(Path.Combine(source, "rank.py")),
            Required(Path.Combine(source, "preview.py")),
            Path.Combine(root.FullName, "models", "FGAesQ.pt"));
    }

    private static string Required(string path) => File.Exists(path)
        ? path
        : throw new FileNotFoundException($"整合包内缺少文件 {Path.GetFileName(path)}。", path);
}
