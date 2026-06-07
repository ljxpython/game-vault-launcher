namespace GameLauncher.Core.Models;

public sealed record DiscoveryRootSummary(
    string RootPath,
    bool Exists,
    int TotalFolderCount,
    int NewFolderCount,
    int ExistingFolderCount,
    IReadOnlyList<string> SampleNewFolders);
