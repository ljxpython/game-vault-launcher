using GameLauncher.Core.Models;

namespace GameLauncher.Core.Services;

public interface IDatabaseBackupService
{
    Task<DatabaseBackupResult> CreateBackupAsync(
        string? reason = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> ListBackupsAsync(
        CancellationToken cancellationToken = default);

    Task<DatabaseRestoreResult> RestoreBackupAsync(
        string backupPath,
        CancellationToken cancellationToken = default);
}
