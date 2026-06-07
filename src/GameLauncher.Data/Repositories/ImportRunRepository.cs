using System.Text.Json;
using GameLauncher.Core.Models;
using GameLauncher.Core.Repositories;
using GameLauncher.Data.Database;

namespace GameLauncher.Data.Repositories;

public sealed class ImportRunRepository(SqliteConnectionFactory connectionFactory) : IImportRunRepository
{
    public async Task<long> StartAsync(
        string sourceType,
        string sourcePath,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO import_runs (
                source_type,
                source_path,
                started_at,
                status
            )
            VALUES (
                $source_type,
                $source_path,
                $started_at,
                'running'
            );
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$source_type", sourceType);
        command.Parameters.AddWithValue("$source_path", sourcePath);
        command.Parameters.AddWithValue("$started_at", DateTimeOffset.UtcNow.ToString("O"));

        var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(result);
    }

    public async Task CompleteAsync(
        long runId,
        ImportSummary summary,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE import_runs
            SET
                finished_at = $finished_at,
                total_count = $total_count,
                created_count = $created_count,
                updated_count = $updated_count,
                skipped_count = $skipped_count,
                error_count = $error_count,
                status = $status,
                summary = $summary
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", runId);
        command.Parameters.AddWithValue("$finished_at", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$total_count", summary.TotalCount);
        command.Parameters.AddWithValue("$created_count", summary.CreatedCount);
        command.Parameters.AddWithValue("$updated_count", summary.UpdatedCount);
        command.Parameters.AddWithValue("$skipped_count", summary.SkippedCount);
        command.Parameters.AddWithValue("$error_count", summary.ErrorCount);
        command.Parameters.AddWithValue("$status", summary.Status);
        command.Parameters.AddWithValue("$summary", JsonSerializer.Serialize(summary));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}

