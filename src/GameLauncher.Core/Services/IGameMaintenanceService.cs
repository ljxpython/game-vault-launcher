using GameLauncher.Core.Models;

namespace GameLauncher.Core.Services;

public interface IGameMaintenanceService
{
    Task<GameMaintenanceResult> CreateAsync(
        GameEditorInput input,
        CancellationToken cancellationToken = default);

    Task<GameMaintenanceResult> UpdateAsync(
        long gameId,
        GameEditorInput input,
        CancellationToken cancellationToken = default);

    Task<GameMaintenanceResult> RescanAsync(
        long gameId,
        CancellationToken cancellationToken = default);

    Task<GameBatchMaintenanceResult> RescanManyAsync(
        IReadOnlyList<long> gameIds,
        CancellationToken cancellationToken = default);

    Task<GameDeleteResult> DeleteAsync(
        long gameId,
        CancellationToken cancellationToken = default);
}
