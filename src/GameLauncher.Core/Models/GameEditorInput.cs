namespace GameLauncher.Core.Models;

public sealed record GameEditorInput
{
    public string DisplayName { get; init; } = string.Empty;

    public string FullPath { get; init; } = string.Empty;

    public string Category { get; init; } = string.Empty;

    public string LaunchType { get; init; } = string.Empty;

    public string? SteamAppId { get; init; }

    public string? ExePath { get; init; }

    public string? WorkingDirectory { get; init; }

    public string? LaunchArguments { get; init; }

    public bool IsFavorite { get; init; }

    public bool IsRestricted { get; init; }

    public string? CustomTags { get; init; }

    public string? Notes { get; init; }
}
