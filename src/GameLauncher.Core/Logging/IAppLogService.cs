namespace GameLauncher.Core.Logging;

public interface IAppLogService
{
    Task InformationAsync(string message, CancellationToken cancellationToken = default);

    Task WarningAsync(string message, CancellationToken cancellationToken = default);

    Task ErrorAsync(string message, Exception? exception = null, CancellationToken cancellationToken = default);
}

