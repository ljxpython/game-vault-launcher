using System.Text;
using GameLauncher.Core.Configuration;

namespace GameLauncher.Core.Logging;

public sealed class FileAppLogService(AppSettings settings) : IAppLogService
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public Task InformationAsync(string message, CancellationToken cancellationToken = default)
    {
        return WriteAsync("Information", message, null, cancellationToken);
    }

    public Task WarningAsync(string message, CancellationToken cancellationToken = default)
    {
        return WriteAsync("Warning", message, null, cancellationToken);
    }

    public Task ErrorAsync(string message, Exception? exception = null, CancellationToken cancellationToken = default)
    {
        return WriteAsync("Error", message, exception, cancellationToken);
    }

    private async Task WriteAsync(
        string level,
        string message,
        Exception? exception,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(settings.LogsPath);

        var logPath = Path.Combine(settings.LogsPath, $"app-{DateTime.Now:yyyyMMdd}.log");
        var builder = new StringBuilder()
            .Append('[')
            .Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz"))
            .Append("] [")
            .Append(level)
            .Append("] ")
            .AppendLine(message);

        if (exception is not null)
        {
            builder.AppendLine(exception.ToString());
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await File.AppendAllTextAsync(logPath, builder.ToString(), Encoding.UTF8, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }
}

