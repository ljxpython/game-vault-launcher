using GameLauncher.Core.Models;

namespace GameLauncher.Core.Services;

public interface IGameRootDiscoveryService
{
    Task<IReadOnlyList<DiscoveryRootSummary>> GetRootSummariesAsync(
        CancellationToken cancellationToken = default);

    Task<RootDiscoveryImportResult> ImportRootAsync(
        string rootPath,
        string category,
        CancellationToken cancellationToken = default);
}
