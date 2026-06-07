using GameLauncher.Core.Models;

namespace GameLauncher.Core.Repositories;

public interface IGameRepository
{
    Task<IReadOnlyList<GameListItem>> SearchAsync(
        GameSearchCriteria criteria,
        CancellationToken cancellationToken = default);

    Task<GameListItem?> GetByIdAsync(
        long gameId,
        bool includeRestricted = true,
        CancellationToken cancellationToken = default);

    Task<GameListItem?> GetByNormalizedKeyAsync(
        string normalizedKey,
        bool includeRestricted = true,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<string>> GetAllNormalizedKeysAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CategorySummary>> GetCategoriesAsync(
        bool includeRestricted,
        CancellationToken cancellationToken = default);

    Task<GameUpsertResult> UpsertAsync(GameUpsertModel game, CancellationToken cancellationToken = default);

    Task ReplaceLaunchCandidatesAsync(
        long gameId,
        IReadOnlyList<ExeCandidate> candidates,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ExeCandidate>> GetLaunchCandidatesAsync(
        long gameId,
        CancellationToken cancellationToken = default);

    Task UpdateLaunchTargetAsync(
        long gameId,
        GameLaunchTargetUpdate update,
        CancellationToken cancellationToken = default);

    Task<long> CreateManualAsync(
        GameManualEntry game,
        CancellationToken cancellationToken = default);

    Task UpdateManualAsync(
        long gameId,
        GameManualEntry game,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        long gameId,
        CancellationToken cancellationToken = default);

    Task UpdateLastPlayedAsync(
        long gameId,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(CancellationToken cancellationToken = default);

    Task<CatalogStats> GetStatsAsync(
        bool includeRestricted = true,
        CancellationToken cancellationToken = default);
}
