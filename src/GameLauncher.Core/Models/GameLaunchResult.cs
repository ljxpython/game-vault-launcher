namespace GameLauncher.Core.Models;

public sealed record GameLaunchResult(
    LaunchResultCode Code,
    string Message,
    string? Target = null,
    IReadOnlyList<ExeCandidate>? Candidates = null)
{
    public bool Success => Code is LaunchResultCode.Success or LaunchResultCode.LaunchRequested;

    public IReadOnlyList<ExeCandidate> LaunchCandidates => Candidates ?? [];
}
