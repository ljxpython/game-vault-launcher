using GameLauncher.Core.Models;

namespace GameLauncher.Core.Repositories;

public interface IImportRunRepository
{
    Task<long> StartAsync(
        string sourceType,
        string sourcePath,
        CancellationToken cancellationToken = default);

    Task CompleteAsync(
        long runId,
        ImportSummary summary,
        CancellationToken cancellationToken = default);
}

