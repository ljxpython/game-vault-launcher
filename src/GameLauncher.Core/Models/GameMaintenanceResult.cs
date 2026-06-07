namespace GameLauncher.Core.Models;

public sealed record GameMaintenanceResult(
    long GameId,
    bool Created,
    bool LaunchTargetUpdated,
    int LaunchCandidateCount,
    string Message);
