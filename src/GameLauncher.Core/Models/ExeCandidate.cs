namespace GameLauncher.Core.Models;

public sealed record ExeCandidate(
    string ExePath,
    string FileName,
    int Score,
    string Reason,
    bool IsSelected);

