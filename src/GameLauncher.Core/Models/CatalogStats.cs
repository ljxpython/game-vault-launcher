namespace GameLauncher.Core.Models;

public sealed record CatalogStats(
    int GameCount,
    int SteamGameCount,
    int ExeGameCount,
    int UnknownLaunchCount,
    int RestrictedCount,
    int LaunchCandidateCount,
    int ImportRunCount)
{
    public string ToLogMessage()
    {
        return
            $"Catalog stats: games={GameCount}, steam={SteamGameCount}, exe={ExeGameCount}, " +
            $"unknown={UnknownLaunchCount}, restricted={RestrictedCount}, " +
            $"launchCandidates={LaunchCandidateCount}, importRuns={ImportRunCount}.";
    }
}

