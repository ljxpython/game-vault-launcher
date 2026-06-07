namespace GameLauncher.Core.Models;

public sealed record GameDeleteResult(
    long GameId,
    string DisplayName,
    string Message);
