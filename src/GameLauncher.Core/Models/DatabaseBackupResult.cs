namespace GameLauncher.Core.Models;

public sealed record DatabaseBackupResult(
    string BackupPath,
    long FileSizeBytes,
    string Message);
