namespace GameLauncher.Core.Repositories;

public interface ILaunchLogRepository
{
    Task AppendAsync(
        long gameId,
        string result,
        string launchType,
        string? target,
        string? message,
        CancellationToken cancellationToken = default);
}
