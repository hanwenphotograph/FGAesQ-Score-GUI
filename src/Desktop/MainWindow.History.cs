using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Fgaesq.Desktop.Workspace;

namespace Fgaesq.Desktop;

internal sealed record WorkspaceHistoryItem(WorkspaceVisit Visit, string Name, string Tooltip, bool IsInvalid)
{
    public static WorkspaceHistoryItem Check(WorkspaceVisit visit)
    {
        var directories = visit.ConfigDirectories();
        var name = Path.GetFileName(directories[0]);
        if (string.IsNullOrEmpty(name))
            name = directories[0];

        try
        {
            foreach (var directory in directories)
                DirectoryStateFile.ReadRequired(directory);
        }
        catch (IOException error)
        {
            return new(visit, name, error.Message, IsInvalid: true);
        }

        return new(visit, name, string.Join(Environment.NewLine, directories), IsInvalid: false);
    }
}

public partial class MainWindow
{
    private readonly WorkspaceHistory workspaceHistory = WorkspaceHistory.ForCurrentUser();
    private int historyRefresh;

    private async void OnWorkspaceHistoryOpened(object? sender, EventArgs args)
    {
        if (sender is not FlyoutBase flyout)
            return;

        var refresh = ++historyRefresh;
        WorkspaceHistoryList.ItemsSource = null;
        WorkspaceHistoryMessage.Text = "正在检查历史工作区…";
        WorkspaceHistoryMessage.IsVisible = true;

        try
        {
            var entries = await Task.Run(() => workspaceHistory.Read().Select(WorkspaceHistoryItem.Check).ToArray());
            if (!flyout.IsOpen || refresh != historyRefresh)
                return;

            WorkspaceHistoryList.ItemsSource = entries;
            WorkspaceHistoryMessage.Text = "暂无历史工作区";
            WorkspaceHistoryMessage.IsVisible = entries.Length == 0;
        }
        catch (Exception error)
        {
            if (flyout.IsOpen && refresh == historyRefresh)
                WorkspaceHistoryMessage.Text = $"无法读取历史访问记录 · {error.Message}";
        }
    }

    private async void OnOpenWorkspaceHistory(object? sender, RoutedEventArgs args)
    {
        if (sender is not Button { CommandParameter: WorkspaceVisit visit } || !WorkspaceHistoryButton.IsEnabled)
            return;

        WorkspaceHistoryButton.Flyout?.Hide();
        try { await ImportAsync(visit, fromHistory: true); }
        catch (Exception error) { SetWorkspaceStatus($"无法打开历史工作区 · {error.Message}"); }
    }
}
