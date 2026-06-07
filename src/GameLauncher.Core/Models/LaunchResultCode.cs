namespace GameLauncher.Core.Models;

public enum LaunchResultCode
{
    Success,
    BlockedRestricted,
    MissingDirectory,
    MissingExe,
    MissingSteamAppId,
    InvalidLaunchType,
    LaunchRequested,
    NeedsExecutableSelection,
    ProcessError,
    UserCancelled
}
