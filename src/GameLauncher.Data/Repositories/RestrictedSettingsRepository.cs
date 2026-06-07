using GameLauncher.Core.Configuration;
using GameLauncher.Core.Models;
using GameLauncher.Core.Repositories;
using GameLauncher.Data.Database;

namespace GameLauncher.Data.Repositories;

public sealed class RestrictedSettingsRepository(
    AppSettings appSettings,
    SqliteConnectionFactory connectionFactory) : IRestrictedSettingsRepository
{
    public async Task<RestrictedSettingsRecord> GetAsync(CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                password_hash,
                password_salt,
                kdf_type,
                kdf_iterations,
                lock_on_startup,
                auto_lock_minutes,
                updated_at
            FROM restricted_settings
            WHERE id = 1;
            """;

        using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return CreateDefault();
        }

        return new RestrictedSettingsRecord
        {
            PasswordHash = reader.IsDBNull(0) ? null : reader.GetString(0),
            PasswordSalt = reader.IsDBNull(1) ? null : reader.GetString(1),
            KdfType = reader.IsDBNull(2) ? null : reader.GetString(2),
            KdfIterations = reader.IsDBNull(3) ? null : reader.GetInt32(3),
            LockOnStartup = reader.GetInt32(4) == 1,
            AutoLockMinutes = reader.GetInt32(5),
            UpdatedAt = reader.IsDBNull(6) ? null : reader.GetString(6)
        };
    }

    public async Task UpsertAsync(RestrictedSettingsRecord settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO restricted_settings (
                id,
                password_hash,
                password_salt,
                kdf_type,
                kdf_iterations,
                lock_on_startup,
                auto_lock_minutes,
                updated_at
            )
            VALUES (
                1,
                $password_hash,
                $password_salt,
                $kdf_type,
                $kdf_iterations,
                $lock_on_startup,
                $auto_lock_minutes,
                $updated_at
            )
            ON CONFLICT(id) DO UPDATE SET
                password_hash = excluded.password_hash,
                password_salt = excluded.password_salt,
                kdf_type = excluded.kdf_type,
                kdf_iterations = excluded.kdf_iterations,
                lock_on_startup = excluded.lock_on_startup,
                auto_lock_minutes = excluded.auto_lock_minutes,
                updated_at = excluded.updated_at;
            """;
        command.Parameters.AddWithValue("$password_hash", (object?)settings.PasswordHash ?? DBNull.Value);
        command.Parameters.AddWithValue("$password_salt", (object?)settings.PasswordSalt ?? DBNull.Value);
        command.Parameters.AddWithValue("$kdf_type", (object?)settings.KdfType ?? DBNull.Value);
        command.Parameters.AddWithValue("$kdf_iterations", settings.KdfIterations is null ? DBNull.Value : settings.KdfIterations.Value);
        command.Parameters.AddWithValue("$lock_on_startup", settings.LockOnStartup ? 1 : 0);
        command.Parameters.AddWithValue("$auto_lock_minutes", Math.Max(0, settings.AutoLockMinutes));
        command.Parameters.AddWithValue("$updated_at", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private RestrictedSettingsRecord CreateDefault()
    {
        return new RestrictedSettingsRecord
        {
            LockOnStartup = appSettings.Restricted.LockOnStartup,
            AutoLockMinutes = appSettings.Restricted.AutoLockMinutes
        };
    }
}
