namespace GameLauncher.Core.Models;

public sealed record GameSearchCriteria
{
    public string? SearchText { get; init; }

    public string? Category { get; init; }

    public string? LaunchType { get; init; }

    public bool FavoritesOnly { get; init; }

    public bool MissingLaunchOnly { get; init; }

    public bool IncludeRestricted { get; init; }
}

