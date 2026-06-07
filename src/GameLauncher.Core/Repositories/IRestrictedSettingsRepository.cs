using GameLauncher.Core.Models;

namespace GameLauncher.Core.Repositories;

public interface IRestrictedSettingsRepository
{
    Task<RestrictedSettingsRecord> GetAsync(CancellationToken cancellationToken = default);

    Task UpsertAsync(RestrictedSettingsRecord settings, CancellationToken cancellationToken = default);
}
