namespace GameLauncher.Core.Models;

public sealed record DatabaseRestoreResult(
    string BackupPath,
    string DatabasePath,
    string? SafetyBackupPath,
    long FileSizeBytes,
    string Message);
