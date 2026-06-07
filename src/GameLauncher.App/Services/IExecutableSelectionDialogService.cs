using GameLauncher.Core.Models;

namespace GameLauncher.App.Services;

public interface IExecutableSelectionDialogService
{
    Task<ExeCandidate?> ShowAsync(
        GameListItem game,
        IReadOnlyList<ExeCandidate> candidates,
        CancellationToken cancellationToken = default);
}
