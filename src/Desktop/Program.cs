using System.Text;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Fgaesq.Desktop.CommandLine;
using Fgaesq.Desktop.Inference;

namespace Fgaesq.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (string.Equals(Path.GetFileName(Environment.ProcessPath), "FGAesQ.Cli.exe", StringComparison.OrdinalIgnoreCase))
            return CliEntryPoint.RunAsync(args).GetAwaiter().GetResult();
        if (args.FirstOrDefault() == "--cli")
            return CliEntryPoint.RunAsync(args[1..]).GetAwaiter().GetResult();

        if (args.Length == 3 && args[0] == "--verify")
        {
            // Run the exact desktop-to-worker path without opening a window.
            return VerifyAsync(args[1], args[2]).GetAwaiter().GetResult();
        }

        return AppBuilder.Configure<PhotoApplication>()
            .UsePlatformDetect()
            .StartWithClassicDesktopLifetime(args);
    }

    private static async Task<int> VerifyAsync(string requestFile, string reportFile)
    {
        var log = new StringBuilder();
        var exitCode = 0;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            var worker = new FgaWorker(PackageLayout.Find());
            var results = await worker.RunJsonAsync(
                await File.ReadAllTextAsync(requestFile, timeout.Token),
                message => log.AppendLine(message),
                timeout.Token);
            if (results.Rows is { } rows)
                log.AppendLine($"Verified {rows.Length} photos.");
            else if (results.ReviewGroups is { } groups)
                log.AppendLine($"Verified {groups.Length} review groups.");
            else
                throw new InvalidOperationException("The worker returned no results.");
        }
        catch (Exception exception)
        {
            log.AppendLine(exception.ToString());
            exitCode = 1;
        }

        await File.WriteAllTextAsync(reportFile, log.ToString());
        return exitCode;
    }
}

public sealed class PhotoApplication : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        var accent = Color.Parse("#ACE2CA");
        var theme = new FluentTheme();
        theme.Palettes.Add(ThemeVariant.Dark, new ColorPaletteResources { Accent = accent });
        Resources["PhotoAccentBrush"] = new SolidColorBrush(accent);
        Styles.Add(theme);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();

        base.OnFrameworkInitializationCompleted();
    }
}
