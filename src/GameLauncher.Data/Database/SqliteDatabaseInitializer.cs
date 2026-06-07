using System.Text.Json;
using GameLauncher.Core.Configuration;
using GameLauncher.Core.Database;
using Microsoft.Data.Sqlite;

namespace GameLauncher.Data.Database;

public sealed class SqliteDatabaseInitializer(
    AppSettings settings,
    SqliteConnectionFactory connectionFactory) : IDatabaseInitializer
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var databaseDirectory = Path.GetDirectoryName(settings.DatabasePath);
        if (!string.IsNullOrWhiteSpace(databaseDirectory))
        {
            Directory.CreateDirectory(databaseDirectory);
        }

        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await ExecuteNonQueryAsync(connection, SchemaSql, cancellationToken).ConfigureAwait(false);
        await SeedSettingsAsync(connection, cancellationToken).ConfigureAwait(false);
    }

    private async Task SeedSettingsAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await UpsertSettingAsync(connection, "data.root", settings.DataRoot, cancellationToken)
            .ConfigureAwait(false);
        await UpsertSettingAsync(connection, "import.markdown.path", settings.DefaultMarkdownPath, cancellationToken)
            .ConfigureAwait(false);
        await UpsertSettingAsync(connection, "scan.roots", JsonSerializer.Serialize(settings.ScanRoots), cancellationToken)
            .ConfigureAwait(false);
        await UpsertSettingAsync(connection, "restricted.lock_on_startup", settings.Restricted.LockOnStartup.ToString(), cancellationToken)
            .ConfigureAwait(false);
        await UpsertSettingAsync(connection, "restricted.auto_lock_minutes", settings.Restricted.AutoLockMinutes.ToString(), cancellationToken)
            .ConfigureAwait(false);
        await UpsertSettingAsync(connection, "restricted.category_names", JsonSerializer.Serialize(settings.Restricted.CategoryNames), cancellationToken)
            .ConfigureAwait(false);
        await UpsertSettingAsync(connection, "ui.view_mode", settings.Ui.ViewMode, cancellationToken)
            .ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT OR IGNORE INTO restricted_settings (
                id,
                lock_on_startup,
                auto_lock_minutes,
                updated_at
            )
            VALUES (
                1,
                $lock_on_startup,
                $auto_lock_minutes,
                $updated_at
            );
            """;
        command.Parameters.AddWithValue("$lock_on_startup", settings.Restricted.LockOnStartup ? 1 : 0);
        command.Parameters.AddWithValue("$auto_lock_minutes", settings.Restricted.AutoLockMinutes);
        command.Parameters.AddWithValue("$updated_at", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task UpsertSettingAsync(
        SqliteConnection connection,
        string key,
        string value,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO settings (key, value, updated_at)
            VALUES ($key, $value, $updated_at)
            ON CONFLICT(key) DO UPDATE SET
                value = excluded.value,
                updated_at = excluded.updated_at;
            """;
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        command.Parameters.AddWithValue("$updated_at", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task ExecuteNonQueryAsync(
        SqliteConnection connection,
        string commandText,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private const string SchemaSql = """
        PRAGMA foreign_keys = ON;
        PRAGMA user_version = 1;

        CREATE TABLE IF NOT EXISTS games (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            display_name TEXT NOT NULL,
            folder_name TEXT NOT NULL,
            category TEXT NOT NULL DEFAULT '未分类',
            root_path TEXT NOT NULL,
            full_path TEXT NOT NULL,
            normalized_key TEXT NOT NULL UNIQUE,
            launch_type TEXT NOT NULL DEFAULT 'unknown',
            steam_app_id TEXT NULL,
            exe_path TEXT NULL,
            working_directory TEXT NULL,
            launch_arguments TEXT NULL,
            is_favorite INTEGER NOT NULL DEFAULT 0,
            is_restricted INTEGER NOT NULL DEFAULT 0,
            user_edited_launch INTEGER NOT NULL DEFAULT 0,
            custom_tags TEXT NULL,
            notes TEXT NULL,
            last_played_at TEXT NULL,
            created_at TEXT NOT NULL,
            updated_at TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS launch_candidates (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            game_id INTEGER NOT NULL,
            exe_path TEXT NOT NULL,
            file_name TEXT NOT NULL,
            score INTEGER NOT NULL DEFAULT 0,
            reason TEXT NULL,
            is_selected INTEGER NOT NULL DEFAULT 0,
            created_at TEXT NOT NULL,
            FOREIGN KEY (game_id) REFERENCES games(id) ON DELETE CASCADE
        );

        CREATE TABLE IF NOT EXISTS settings (
            key TEXT PRIMARY KEY,
            value TEXT NOT NULL,
            updated_at TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS restricted_settings (
            id INTEGER PRIMARY KEY CHECK (id = 1),
            password_hash TEXT NULL,
            password_salt TEXT NULL,
            kdf_type TEXT NULL,
            kdf_iterations INTEGER NULL,
            lock_on_startup INTEGER NOT NULL DEFAULT 1,
            auto_lock_minutes INTEGER NOT NULL DEFAULT 10,
            updated_at TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS launch_logs (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            game_id INTEGER NOT NULL,
            launched_at TEXT NOT NULL,
            result TEXT NOT NULL,
            message TEXT NULL,
            launch_type TEXT NOT NULL,
            target TEXT NULL,
            FOREIGN KEY (game_id) REFERENCES games(id) ON DELETE CASCADE
        );

        CREATE TABLE IF NOT EXISTS import_runs (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            source_type TEXT NOT NULL,
            source_path TEXT NOT NULL,
            started_at TEXT NOT NULL,
            finished_at TEXT NULL,
            total_count INTEGER NOT NULL DEFAULT 0,
            created_count INTEGER NOT NULL DEFAULT 0,
            updated_count INTEGER NOT NULL DEFAULT 0,
            skipped_count INTEGER NOT NULL DEFAULT 0,
            error_count INTEGER NOT NULL DEFAULT 0,
            status TEXT NOT NULL,
            summary TEXT NULL
        );

        CREATE INDEX IF NOT EXISTS idx_games_category ON games(category);
        CREATE INDEX IF NOT EXISTS idx_games_restricted ON games(is_restricted);
        CREATE INDEX IF NOT EXISTS idx_games_launch_type ON games(launch_type);
        CREATE INDEX IF NOT EXISTS idx_games_last_played ON games(last_played_at);
        CREATE INDEX IF NOT EXISTS idx_launch_logs_game_id ON launch_logs(game_id);
        """;
}
