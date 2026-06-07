using GameLauncher.Core.Models;

namespace GameLauncher.App.Services;

public interface IGameEditorDialogService
{
    Task<GameEditorInput?> ShowCreateAsync(
        IReadOnlyList<string> categories,
        CancellationToken cancellationToken = default);

    Task<GameEditorInput?> ShowEditAsync(
        GameListItem game,
        IReadOnlyList<string> categories,
        CancellationToken cancellationToken = default);
}
