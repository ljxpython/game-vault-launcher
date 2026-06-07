using System.Windows;
using GameLauncher.Core.Models;
using GameLauncher.App.Views;

namespace GameLauncher.App.Services;

public sealed class ExecutableSelectionDialogService : IExecutableSelectionDialogService
{
    public Task<ExeCandidate?> ShowAsync(
        GameListItem game,
        IReadOnlyList<ExeCandidate> candidates,
        CancellationToken cancellationToken = default)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            return Task.FromResult(ShowDialog(game, candidates));
        }

        return dispatcher.InvokeAsync(() => ShowDialog(game, candidates)).Task;
    }

    private static ExeCandidate? ShowDialog(GameListItem game, IReadOnlyList<ExeCandidate> candidates)
    {
        var dialog = new SelectExecutableDialog(game.DisplayName, candidates)
        {
            Owner = Application.Current?.MainWindow
        };

        return dialog.ShowDialog() == true ? dialog.SelectedCandidate : null;
    }
}
