using GameLauncher.Core.Models;

namespace GameLauncher.App.Services;

public interface IRootDiscoveryDialogService
{
    Task<RootDiscoveryDialogResult?> ShowAsync(
        IReadOnlyList<DiscoveryRootSummary> summaries,
        IReadOnlyList<string> categories,
        CancellationToken cancellationToken = default);
}
