using GameLauncher.Core.Configuration;
using GameLauncher.Core.Logging;
using GameLauncher.Core.Models;

namespace GameLauncher.Core.Services;

public sealed class DatabaseBackupService(
    AppSettings settings,
    IAppLogService logService) : IDatabaseBackupService
{
    public Task<IReadOnlyList<string>> ListBackupsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Directory.CreateDirectory(settings.BackupsPath);

        IReadOnlyList<string> backups = Directory
            .EnumerateFiles(settings.BackupsPath, "*.db", SearchOption.TopDirectoryOnly)
            .OrderByDescending(static path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return Task.FromResult(backups);
    }

    public async Task<DatabaseBackupResult> CreateBackupAsync(
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(settings.DatabasePath) || !File.Exists(settings.DatabasePath))
        {
            throw new InvalidOperationException("当前数据库文件不存在，无法创建备份。");
        }

        Directory.CreateDirectory(settings.BackupsPath);

        var timestamp = DateTimeOffset.Now.ToString("yyyyMMdd_HHmmss");
        var suffix = string.IsNullOrWhiteSpace(reason)
            ? string.Empty
            : $"_{Sanitize(reason)}";
        var backupPath = Path.Combine(settings.BackupsPath, $"games_{timestamp}{suffix}.db");

        await using (var source = new FileStream(
                         settings.DatabasePath,
                         FileMode.Open,
                         FileAccess.Read,
                         FileShare.ReadWrite))
        await using (var destination = new FileStream(
                         backupPath,
                         FileMode.CreateNew,
                         FileAccess.Write,
                         FileShare.None))
        {
            await source.CopyToAsync(destination, cancellationToken).ConfigureAwait(false);
        }

        var fileSizeBytes = new FileInfo(backupPath).Length;
        var message = $"数据库备份已创建：{backupPath}";

        await logService.InformationAsync(
                $"Database backup created: path='{backupPath}', size={fileSizeBytes}.",
                cancellationToken)
            .ConfigureAwait(false);

        return new DatabaseBackupResult(backupPath, fileSizeBytes, message);
    }

    public async Task<DatabaseRestoreResult> RestoreBackupAsync(
        string backupPath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(backupPath))
        {
            throw new ArgumentException("必须提供要恢复的备份文件路径。", nameof(backupPath));
        }

        var sourceBackupPath = Path.GetFullPath(backupPath);
        if (!File.Exists(sourceBackupPath))
        {
            throw new FileNotFoundException("指定的备份文件不存在。", sourceBackupPath);
        }

        var databaseDirectory = Path.GetDirectoryName(settings.DatabasePath);
        if (string.IsNullOrWhiteSpace(databaseDirectory))
        {
            throw new InvalidOperationException("当前数据库目录无效，无法执行恢复。");
        }

        Directory.CreateDirectory(databaseDirectory);

        string? safetyBackupPath = null;
        if (File.Exists(settings.DatabasePath))
        {
            var safetyBackup = await CreateBackupAsync("pre_restore", cancellationToken).ConfigureAwait(false);
            safetyBackupPath = safetyBackup.BackupPath;
        }

        var tempRestorePath = Path.Combine(
            databaseDirectory,
            $"{Path.GetFileName(settings.DatabasePath)}.restore_{Guid.NewGuid():N}.tmp");

        try
        {
            await using (var source = new FileStream(
                             sourceBackupPath,
                             FileMode.Open,
                             FileAccess.Read,
                             FileShare.Read))
            await using (var destination = new FileStream(
                             tempRestorePath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None))
            {
                await source.CopyToAsync(destination, cancellationToken).ConfigureAwait(false);
            }

            if (File.Exists(settings.DatabasePath))
            {
                File.Replace(tempRestorePath, settings.DatabasePath, destinationBackupFileName: null, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tempRestorePath, settings.DatabasePath);
            }

            var fileSizeBytes = new FileInfo(settings.DatabasePath).Length;
            var message = safetyBackupPath is null
                ? $"数据库已从备份恢复：{sourceBackupPath}"
                : $"数据库已从备份恢复：{sourceBackupPath}，恢复前备份：{safetyBackupPath}";

            await logService.InformationAsync(
                    $"Database restored: source='{sourceBackupPath}', destination='{settings.DatabasePath}', safetyBackup='{safetyBackupPath ?? string.Empty}', size={fileSizeBytes}.",
                    cancellationToken)
                .ConfigureAwait(false);

            return new DatabaseRestoreResult(
                sourceBackupPath,
                settings.DatabasePath,
                safetyBackupPath,
                fileSizeBytes,
                message);
        }
        finally
        {
            if (File.Exists(tempRestorePath))
            {
                File.Delete(tempRestorePath);
            }
        }
    }

    private static string Sanitize(string value)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var normalized = value.Trim();
        var chars = normalized
            .Select(character => invalidChars.Contains(character) || char.IsWhiteSpace(character) ? '_' : character)
            .ToArray();

        return new string(chars).Trim('_');
    }
}
