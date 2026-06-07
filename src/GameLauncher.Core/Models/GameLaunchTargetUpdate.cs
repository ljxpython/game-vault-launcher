namespace GameLauncher.Core.Models;

public sealed record GameLaunchTargetUpdate(
    string LaunchType,
    string? SteamAppId,
    string? ExePath,
    string? WorkingDirectory,
    string? LaunchArguments,
    bool MarkUserEdited);
