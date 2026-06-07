using System.Windows;
using GameLauncher.App.Views;

namespace GameLauncher.App.Services;

public sealed class BackupRestoreDialogService : IBackupRestoreDialogService
{
    public Task<string?> ShowAsync(
        IReadOnlyList<string> backupPaths,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(backupPaths);

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            return Task.FromResult(ShowDialog(backupPaths));
        }

        return dispatcher.InvokeAsync(() => ShowDialog(backupPaths)).Task;
    }

    private static string? ShowDialog(IReadOnlyList<string> backupPaths)
    {
        var dialog = new BackupRestoreDialog(backupPaths);
        dialog.Owner = Application.Current?.MainWindow;
        return dialog.ShowDialog() == true ? dialog.SelectedBackupPath : null;
    }
}
