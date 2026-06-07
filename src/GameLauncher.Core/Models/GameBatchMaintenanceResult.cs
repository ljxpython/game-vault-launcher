namespace GameLauncher.Core.Models;

public sealed record GameBatchMaintenanceResult(
    int RequestedCount,
    int SucceededCount,
    int FailedCount,
    int LaunchTargetsUpdatedCount,
    int TotalLaunchCandidateCount,
    string Message);
