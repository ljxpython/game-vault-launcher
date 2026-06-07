namespace GameLauncher.Core.Models;

public sealed record GamePathHealth(
    string Summary,
    string Details,
    bool HasIssue);
