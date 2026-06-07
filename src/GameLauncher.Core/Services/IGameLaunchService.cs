using GameLauncher.Core.Models;

namespace GameLauncher.Core.Services;

public interface IGameLaunchService
{
    Task<GameLaunchResult> LaunchAsync(GameListItem game, CancellationToken cancellationToken = default);

    Task<GameLaunchResult> LaunchSelectedExecutableAsync(
        GameListItem game,
        IReadOnlyList<ExeCandidate> candidates,
        ExeCandidate selectedCandidate,
        CancellationToken cancellationToken = default);

    Task<GameLaunchResult> LaunchLocalExecutableAsync(GameListItem game, CancellationToken cancellationToken = default);

    Task<GameLaunchResult> LaunchSelectedLocalExecutableAsync(
        GameListItem game,
        IReadOnlyList<ExeCandidate> candidates,
        ExeCandidate selectedCandidate,
        CancellationToken cancellationToken = default);

    Task<GameLaunchResult> OpenDirectoryAsync(GameListItem game, CancellationToken cancellationToken = default);
}
