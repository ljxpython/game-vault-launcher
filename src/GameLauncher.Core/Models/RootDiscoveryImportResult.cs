namespace GameLauncher.Core.Models;

public sealed record RootDiscoveryImportResult(
    string RootPath,
    string Category,
    int ExistingFolderCount,
    ImportSummary Summary,
    string Message);
