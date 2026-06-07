namespace GameLauncher.App.Services;

public interface IBackupRestoreDialogService
{
    Task<string?> ShowAsync(
        IReadOnlyList<string> backupPaths,
        CancellationToken cancellationToken = default);
}
