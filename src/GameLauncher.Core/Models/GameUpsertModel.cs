namespace GameLauncher.Core.Models;

public sealed record GameUpsertModel
{
    public required string DisplayName { get; init; }

    public required string FolderName { get; init; }

    public required string Category { get; init; }

    public required string RootPath { get; init; }

    public required string FullPath { get; init; }

    public required string NormalizedKey { get; init; }

    public required string LaunchType { get; init; }

    public string? SteamAppId { get; init; }

    public string? ExePath { get; init; }

    public string? WorkingDirectory { get; init; }

    public string? LaunchArguments { get; init; }

    public bool IsRestricted { get; init; }
}

