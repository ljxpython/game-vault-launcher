namespace GameLauncher.Core.Models;

public sealed record GameListItem
{
    public long Id { get; init; }

    public string DisplayName { get; init; } = string.Empty;

    public string FolderName { get; init; } = string.Empty;

    public string Category { get; init; } = string.Empty;

    public string RootPath { get; init; } = string.Empty;

    public string FullPath { get; init; } = string.Empty;

    public string LaunchType { get; init; } = string.Empty;

    public string? SteamAppId { get; init; }

    public string? ExePath { get; init; }

    public string? WorkingDirectory { get; init; }

    public string? LaunchArguments { get; init; }

    public bool IsFavorite { get; init; }

    public bool IsRestricted { get; init; }

    public bool UserEditedLaunch { get; init; }

    public string? CustomTags { get; init; }

    public string? Notes { get; init; }

    public string? LastPlayedAt { get; init; }

    public string IconSource { get; init; } = "pack://application:,,,/Assets/Images/app-mark.png";

    public bool HasLaunchTarget =>
        LaunchType == "steam" && !string.IsNullOrWhiteSpace(SteamAppId)
        || LaunchType == "exe" && !string.IsNullOrWhiteSpace(ExePath)
        || LaunchType == "folder";

    public string LaunchLabel => LaunchType switch
    {
        "steam" => "Steam",
        "exe" => "本地 exe",
        "folder" => "打开目录",
        "emulator" => "模拟器",
        _ => "未配置"
    };

    public string LaunchTargetLabel => HasLaunchTarget ? "已配置" : "待配置";

    public string SourceLabel
    {
        get
        {
            if (RootPath.Contains("steamapps", StringComparison.OrdinalIgnoreCase)
                || RootPath.Contains("SteamLibrary", StringComparison.OrdinalIgnoreCase))
            {
                return "Steam 库";
            }

            return "本地目录";
        }
    }
}
