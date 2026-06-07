using GameLauncher.Core.Repositories;
using GameLauncher.Data.Database;

namespace GameLauncher.Data.Repositories;

public sealed class LaunchLogRepository(SqliteConnectionFactory connectionFactory) : ILaunchLogRepository
{
    public async Task AppendAsync(
        long gameId,
        string result,
        string launchType,
        string? target,
        string? message,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO launch_logs (
                game_id,
                launched_at,
                result,
                message,
                launch_type,
                target
            )
            VALUES (
                $game_id,
                $launched_at,
                $result,
                $message,
                $launch_type,
                $target
            );
            """;
        command.Parameters.AddWithValue("$game_id", gameId);
        command.Parameters.AddWithValue("$launched_at", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$result", result);
        command.Parameters.AddWithValue("$message", (object?)message ?? DBNull.Value);
        command.Parameters.AddWithValue("$launch_type", launchType);
        command.Parameters.AddWithValue("$target", (object?)target ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}
