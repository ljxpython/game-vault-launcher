namespace GameLauncher.Core.Models;

public sealed record GameImportRecord(
    string RootPath,
    string FolderName,
    string DisplayName,
    string Category,
    string FullPath,
    string NormalizedKey);

