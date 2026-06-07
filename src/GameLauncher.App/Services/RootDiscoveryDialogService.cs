using System.Windows;
using GameLauncher.App.Views;
using GameLauncher.Core.Models;

namespace GameLauncher.App.Services;

public sealed class RootDiscoveryDialogService : IRootDiscoveryDialogService
{
    public Task<RootDiscoveryDialogResult?> ShowAsync(
        IReadOnlyList<DiscoveryRootSummary> summaries,
        IReadOnlyList<string> categories,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(summaries);
        ArgumentNullException.ThrowIfNull(categories);

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            return Task.FromResult(ShowDialog(summaries, categories));
        }

        return dispatcher.InvokeAsync(() => ShowDialog(summaries, categories)).Task;
    }

    private static RootDiscoveryDialogResult? ShowDialog(
        IReadOnlyList<DiscoveryRootSummary> summaries,
        IReadOnlyList<string> categories)
    {
        var dialog = new RootDiscoveryDialog(summaries, categories);
        dialog.Owner = Application.Current?.MainWindow;
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }
}
