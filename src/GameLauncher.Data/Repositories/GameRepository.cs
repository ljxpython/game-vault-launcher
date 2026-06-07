using System.Text;
using GameLauncher.Core.Models;
using GameLauncher.Core.Repositories;
using Microsoft.Data.Sqlite;
using GameLauncher.Data.Database;

namespace GameLauncher.Data.Repositories;

public sealed class GameRepository(SqliteConnectionFactory connectionFactory) : IGameRepository
{
    public async Task<IReadOnlyList<GameListItem>> SearchAsync(
        GameSearchCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        var sql = new StringBuilder("""
            SELECT
                id,
                display_name,
                folder_name,
                category,
                root_path,
                full_path,
                launch_type,
                steam_app_id,
                exe_path,
                working_directory,
                launch_arguments,
                is_favorite,
                is_restricted,
                user_edited_launch,
                custom_tags,
                notes,
                last_played_at
            FROM games
            WHERE 1 = 1
            """);
        sql.AppendLine();

        if (!criteria.IncludeRestricted)
        {
            sql.AppendLine("AND is_restricted = 0");
        }

        if (!string.IsNullOrWhiteSpace(criteria.Category))
        {
            sql.AppendLine("AND category = $category");
            command.Parameters.AddWithValue("$category", criteria.Category);
        }

        if (!string.IsNullOrWhiteSpace(criteria.LaunchType))
        {
            sql.AppendLine("AND launch_type = $launch_type");
            command.Parameters.AddWithValue("$launch_type", criteria.LaunchType);
        }

        if (criteria.FavoritesOnly)
        {
            sql.AppendLine("AND is_favorite = 1");
        }

        if (criteria.MissingLaunchOnly)
        {
            sql.AppendLine("""
                AND (
                    launch_type = 'unknown'
                    OR (launch_type = 'steam' AND (steam_app_id IS NULL OR steam_app_id = ''))
                    OR (launch_type = 'exe' AND (exe_path IS NULL OR exe_path = ''))
                )
                """);
        }

        var keywords = SplitKeywords(criteria.SearchText);
        for (var i = 0; i < keywords.Count; i++)
        {
            var parameterName = $"$keyword_{i}";
            sql.AppendLine($"""
                AND (
                    display_name LIKE {parameterName}
                    OR folder_name LIKE {parameterName}
                    OR category LIKE {parameterName}
                    OR IFNULL(custom_tags, '') LIKE {parameterName}
                    OR IFNULL(notes, '') LIKE {parameterName}
                    OR root_path LIKE {parameterName}
                    OR full_path LIKE {parameterName}
                )
                """);
            command.Parameters.AddWithValue(parameterName, $"%{keywords[i]}%");
        }

        sql.AppendLine("""
            ORDER BY
                is_favorite DESC,
                CASE WHEN last_played_at IS NULL THEN 1 ELSE 0 END,
                last_played_at DESC,
                display_name COLLATE NOCASE ASC
            LIMIT 1000;
            """);

        command.CommandText = sql.ToString();

        var items = new List<GameListItem>();
        using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            items.Add(ReadGameListItem(reader));
        }

        return items;
    }

    public async Task<GameListItem?> GetByIdAsync(
        long gameId,
        bool includeRestricted = true,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT
                id,
                display_name,
                folder_name,
                category,
                root_path,
                full_path,
                launch_type,
                steam_app_id,
                exe_path,
                working_directory,
                launch_arguments,
                is_favorite,
                is_restricted,
                user_edited_launch,
                custom_tags,
                notes,
                last_played_at
            FROM games
            WHERE id = $id
            {(includeRestricted ? string.Empty : "AND is_restricted = 0")};
            """;
        command.Parameters.AddWithValue("$id", gameId);

        using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false)
            ? ReadGameListItem(reader)
            : null;
    }

    public async Task<GameListItem?> GetByNormalizedKeyAsync(
        string normalizedKey,
        bool includeRestricted = true,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT
                id,
                display_name,
                folder_name,
                category,
                root_path,
                full_path,
                launch_type,
                steam_app_id,
                exe_path,
                working_directory,
                launch_arguments,
                is_favorite,
                is_restricted,
                user_edited_launch,
                custom_tags,
                notes,
                last_played_at
            FROM games
            WHERE normalized_key = $normalized_key
            {(includeRestricted ? string.Empty : "AND is_restricted = 0")};
            """;
        command.Parameters.AddWithValue("$normalized_key", normalizedKey);

        using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false)
            ? ReadGameListItem(reader)
            : null;
    }

    public async Task<IReadOnlyCollection<string>> GetAllNormalizedKeysAsync(
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT normalized_key
            FROM games;
            """;

        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            keys.Add(reader.GetString(0));
        }

        return keys;
    }

    public async Task<IReadOnlyList<CategorySummary>> GetCategoriesAsync(
        bool includeRestricted,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = includeRestricted
            ? """
              SELECT category, COUNT(*)
              FROM games
              GROUP BY category
              ORDER BY category COLLATE NOCASE ASC;
              """
            : """
              SELECT category, COUNT(*)
              FROM games
              WHERE is_restricted = 0
              GROUP BY category
              ORDER BY category COLLATE NOCASE ASC;
              """;

        var categories = new List<CategorySummary>();
        using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            categories.Add(new CategorySummary(reader.GetString(0), reader.GetInt32(1)));
        }

        return categories;
    }

    public async Task<GameUpsertResult> UpsertAsync(
        GameUpsertModel game,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        var existing = await GetExistingAsync(connection, game.NormalizedKey, cancellationToken).ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow.ToString("O");

        if (existing is null)
        {
            var gameId = await InsertAsync(connection, game, now, cancellationToken).ConfigureAwait(false);
            return new GameUpsertResult(gameId, Created: true);
        }

        await UpdateAsync(connection, existing.Value.Id, game, now, cancellationToken).ConfigureAwait(false);
        return new GameUpsertResult(existing.Value.Id, Created: false);
    }

    public async Task ReplaceLaunchCandidatesAsync(
        long gameId,
        IReadOnlyList<ExeCandidate> candidates,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        using var transaction = connection.BeginTransaction();

        using (var delete = connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM launch_candidates WHERE game_id = $game_id;";
            delete.Parameters.AddWithValue("$game_id", gameId);
            await delete.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        foreach (var candidate in candidates)
        {
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO launch_candidates (
                    game_id,
                    exe_path,
                    file_name,
                    score,
                    reason,
                    is_selected,
                    created_at
                )
                VALUES (
                    $game_id,
                    $exe_path,
                    $file_name,
                    $score,
                    $reason,
                    $is_selected,
                    $created_at
                );
                """;
            insert.Parameters.AddWithValue("$game_id", gameId);
            insert.Parameters.AddWithValue("$exe_path", candidate.ExePath);
            insert.Parameters.AddWithValue("$file_name", candidate.FileName);
            insert.Parameters.AddWithValue("$score", candidate.Score);
            insert.Parameters.AddWithValue("$reason", candidate.Reason);
            insert.Parameters.AddWithValue("$is_selected", candidate.IsSelected ? 1 : 0);
            insert.Parameters.AddWithValue("$created_at", DateTimeOffset.UtcNow.ToString("O"));
            await insert.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        transaction.Commit();
    }

    public async Task<IReadOnlyList<ExeCandidate>> GetLaunchCandidatesAsync(
        long gameId,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT exe_path, file_name, score, reason, is_selected
            FROM launch_candidates
            WHERE game_id = $game_id
            ORDER BY is_selected DESC, score DESC, file_name COLLATE NOCASE ASC;
            """;
        command.Parameters.AddWithValue("$game_id", gameId);

        var candidates = new List<ExeCandidate>();
        using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            candidates.Add(
                new ExeCandidate(
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.GetInt32(2),
                    reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                    reader.GetInt32(4) == 1));
        }

        return candidates;
    }

    public async Task UpdateLaunchTargetAsync(
        long gameId,
        GameLaunchTargetUpdate update,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE games
            SET
                launch_type = $launch_type,
                steam_app_id = $steam_app_id,
                exe_path = $exe_path,
                working_directory = $working_directory,
                launch_arguments = $launch_arguments,
                user_edited_launch = CASE
                    WHEN $mark_user_edited = 1 THEN 1
                    ELSE user_edited_launch
                END,
                updated_at = $updated_at
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", gameId);
        command.Parameters.AddWithValue("$launch_type", update.LaunchType);
        command.Parameters.AddWithValue("$steam_app_id", (object?)update.SteamAppId ?? DBNull.Value);
        command.Parameters.AddWithValue("$exe_path", (object?)update.ExePath ?? DBNull.Value);
        command.Parameters.AddWithValue("$working_directory", (object?)update.WorkingDirectory ?? DBNull.Value);
        command.Parameters.AddWithValue("$launch_arguments", (object?)update.LaunchArguments ?? DBNull.Value);
        command.Parameters.AddWithValue("$mark_user_edited", update.MarkUserEdited ? 1 : 0);
        command.Parameters.AddWithValue("$updated_at", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<long> CreateManualAsync(
        GameManualEntry game,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO games (
                display_name,
                folder_name,
                category,
                root_path,
                full_path,
                normalized_key,
                launch_type,
                steam_app_id,
                exe_path,
                working_directory,
                launch_arguments,
                is_favorite,
                is_restricted,
                user_edited_launch,
                custom_tags,
                notes,
                created_at,
                updated_at
            )
            VALUES (
                $display_name,
                $folder_name,
                $category,
                $root_path,
                $full_path,
                $normalized_key,
                $launch_type,
                $steam_app_id,
                $exe_path,
                $working_directory,
                $launch_arguments,
                $is_favorite,
                $is_restricted,
                $user_edited_launch,
                $custom_tags,
                $notes,
                $created_at,
                $updated_at
            );
            SELECT last_insert_rowid();
            """;
        AddManualGameParameters(command, game);
        var now = DateTimeOffset.UtcNow.ToString("O");
        command.Parameters.AddWithValue("$created_at", now);
        command.Parameters.AddWithValue("$updated_at", now);

        var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(result);
    }

    public async Task UpdateManualAsync(
        long gameId,
        GameManualEntry game,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE games
            SET
                display_name = $display_name,
                folder_name = $folder_name,
                category = $category,
                root_path = $root_path,
                full_path = $full_path,
                normalized_key = $normalized_key,
                launch_type = $launch_type,
                steam_app_id = $steam_app_id,
                exe_path = $exe_path,
                working_directory = $working_directory,
                launch_arguments = $launch_arguments,
                is_favorite = $is_favorite,
                is_restricted = $is_restricted,
                user_edited_launch = $user_edited_launch,
                custom_tags = $custom_tags,
                notes = $notes,
                updated_at = $updated_at
            WHERE id = $id;
            """;
        AddManualGameParameters(command, game);
        command.Parameters.AddWithValue("$id", gameId);
        command.Parameters.AddWithValue("$updated_at", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(
        long gameId,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM games WHERE id = $id;";
        command.Parameters.AddWithValue("$id", gameId);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateLastPlayedAsync(
        long gameId,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE games
            SET
                last_played_at = $last_played_at,
                updated_at = $updated_at
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", gameId);
        command.Parameters.AddWithValue("$last_played_at", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$updated_at", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM games;";
        var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt32(result);
    }

    public async Task<CatalogStats> GetStatsAsync(
        bool includeRestricted = true,
        CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        using var command = connection.CreateCommand();
        var gameCountSql = includeRestricted
            ? "SELECT COUNT(*) FROM games"
            : "SELECT COUNT(*) FROM games WHERE is_restricted = 0";
        var visibilityClause = includeRestricted ? string.Empty : " AND is_restricted = 0";
        var restrictedCountSql = includeRestricted
            ? "(SELECT COUNT(*) FROM games WHERE is_restricted = 1)"
            : "0";
        var candidateCountSql = includeRestricted
            ? "(SELECT COUNT(*) FROM launch_candidates)"
            : """
              (
                  SELECT COUNT(*)
                  FROM launch_candidates candidates
                  INNER JOIN games ON games.id = candidates.game_id
                  WHERE games.is_restricted = 0
              )
              """;
        command.CommandText = $"""
            SELECT
                ({gameCountSql}) AS game_count,
                (SELECT COUNT(*) FROM games WHERE launch_type = 'steam'{visibilityClause}) AS steam_count,
                (SELECT COUNT(*) FROM games WHERE launch_type = 'exe'{visibilityClause}) AS exe_count,
                (SELECT COUNT(*) FROM games WHERE launch_type = 'unknown'{visibilityClause}) AS unknown_count,
                {restrictedCountSql} AS restricted_count,
                {candidateCountSql} AS candidate_count,
                (SELECT COUNT(*) FROM import_runs) AS import_run_count;
            """;

        using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return new CatalogStats(0, 0, 0, 0, 0, 0, 0);
        }

        return new CatalogStats(
            reader.GetInt32(0),
            reader.GetInt32(1),
            reader.GetInt32(2),
            reader.GetInt32(3),
            reader.GetInt32(4),
            reader.GetInt32(5),
            reader.GetInt32(6));
    }

    private static async Task<(long Id, bool UserEditedLaunch)?> GetExistingAsync(
        SqliteConnection connection,
        string normalizedKey,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, user_edited_launch
            FROM games
            WHERE normalized_key = $normalized_key;
            """;
        command.Parameters.AddWithValue("$normalized_key", normalizedKey);

        using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        return (reader.GetInt64(0), reader.GetInt32(1) == 1);
    }

    private static async Task<long> InsertAsync(
        SqliteConnection connection,
        GameUpsertModel game,
        string now,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO games (
                display_name,
                folder_name,
                category,
                root_path,
                full_path,
                normalized_key,
                launch_type,
                steam_app_id,
                exe_path,
                working_directory,
                launch_arguments,
                is_restricted,
                created_at,
                updated_at
            )
            VALUES (
                $display_name,
                $folder_name,
                $category,
                $root_path,
                $full_path,
                $normalized_key,
                $launch_type,
                $steam_app_id,
                $exe_path,
                $working_directory,
                $launch_arguments,
                $is_restricted,
                $created_at,
                $updated_at
            );
            SELECT last_insert_rowid();
            """;
        AddGameParameters(command, game);
        command.Parameters.AddWithValue("$created_at", now);
        command.Parameters.AddWithValue("$updated_at", now);

        var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(result);
    }

    private static async Task UpdateAsync(
        SqliteConnection connection,
        long gameId,
        GameUpsertModel game,
        string now,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE games
            SET
                display_name = $display_name,
                folder_name = $folder_name,
                category = $category,
                root_path = $root_path,
                full_path = $full_path,
                is_restricted = CASE
                    WHEN $is_restricted = 1 THEN 1
                    ELSE is_restricted
                END,
                launch_type = CASE
                    WHEN user_edited_launch = 0 THEN $launch_type
                    ELSE launch_type
                END,
                steam_app_id = CASE
                    WHEN user_edited_launch = 0 THEN $steam_app_id
                    ELSE steam_app_id
                END,
                exe_path = CASE
                    WHEN user_edited_launch = 0 THEN $exe_path
                    ELSE exe_path
                END,
                working_directory = CASE
                    WHEN user_edited_launch = 0 THEN $working_directory
                    ELSE working_directory
                END,
                launch_arguments = CASE
                    WHEN user_edited_launch = 0 THEN $launch_arguments
                    ELSE launch_arguments
                END,
                updated_at = $updated_at
            WHERE id = $id;
            """;
        AddGameParameters(command, game);
        command.Parameters.AddWithValue("$id", gameId);
        command.Parameters.AddWithValue("$updated_at", now);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void AddGameParameters(SqliteCommand command, GameUpsertModel game)
    {
        command.Parameters.AddWithValue("$display_name", game.DisplayName);
        command.Parameters.AddWithValue("$folder_name", game.FolderName);
        command.Parameters.AddWithValue("$category", game.Category);
        command.Parameters.AddWithValue("$root_path", game.RootPath);
        command.Parameters.AddWithValue("$full_path", game.FullPath);
        command.Parameters.AddWithValue("$normalized_key", game.NormalizedKey);
        command.Parameters.AddWithValue("$launch_type", game.LaunchType);
        command.Parameters.AddWithValue("$steam_app_id", (object?)game.SteamAppId ?? DBNull.Value);
        command.Parameters.AddWithValue("$exe_path", (object?)game.ExePath ?? DBNull.Value);
        command.Parameters.AddWithValue("$working_directory", (object?)game.WorkingDirectory ?? DBNull.Value);
        command.Parameters.AddWithValue("$launch_arguments", (object?)game.LaunchArguments ?? DBNull.Value);
        command.Parameters.AddWithValue("$is_restricted", game.IsRestricted ? 1 : 0);
    }

    private static GameListItem ReadGameListItem(SqliteDataReader reader)
    {
        return new GameListItem
        {
            Id = reader.GetInt64(0),
            DisplayName = reader.GetString(1),
            FolderName = reader.GetString(2),
            Category = reader.GetString(3),
            RootPath = reader.GetString(4),
            FullPath = reader.GetString(5),
            LaunchType = reader.GetString(6),
            SteamAppId = reader.IsDBNull(7) ? null : reader.GetString(7),
            ExePath = reader.IsDBNull(8) ? null : reader.GetString(8),
            WorkingDirectory = reader.IsDBNull(9) ? null : reader.GetString(9),
            LaunchArguments = reader.IsDBNull(10) ? null : reader.GetString(10),
            IsFavorite = reader.GetInt32(11) == 1,
            IsRestricted = reader.GetInt32(12) == 1,
            UserEditedLaunch = reader.GetInt32(13) == 1,
            CustomTags = reader.IsDBNull(14) ? null : reader.GetString(14),
            Notes = reader.IsDBNull(15) ? null : reader.GetString(15),
            LastPlayedAt = reader.IsDBNull(16) ? null : reader.GetString(16)
        };
    }

    private static void AddManualGameParameters(SqliteCommand command, GameManualEntry game)
    {
        command.Parameters.AddWithValue("$display_name", game.DisplayName);
        command.Parameters.AddWithValue("$folder_name", game.FolderName);
        command.Parameters.AddWithValue("$category", game.Category);
        command.Parameters.AddWithValue("$root_path", game.RootPath);
        command.Parameters.AddWithValue("$full_path", game.FullPath);
        command.Parameters.AddWithValue("$normalized_key", game.NormalizedKey);
        command.Parameters.AddWithValue("$launch_type", game.LaunchType);
        command.Parameters.AddWithValue("$steam_app_id", (object?)game.SteamAppId ?? DBNull.Value);
        command.Parameters.AddWithValue("$exe_path", (object?)game.ExePath ?? DBNull.Value);
        command.Parameters.AddWithValue("$working_directory", (object?)game.WorkingDirectory ?? DBNull.Value);
        command.Parameters.AddWithValue("$launch_arguments", (object?)game.LaunchArguments ?? DBNull.Value);
        command.Parameters.AddWithValue("$is_favorite", game.IsFavorite ? 1 : 0);
        command.Parameters.AddWithValue("$is_restricted", game.IsRestricted ? 1 : 0);
        command.Parameters.AddWithValue("$user_edited_launch", game.UserEditedLaunch ? 1 : 0);
        command.Parameters.AddWithValue("$custom_tags", (object?)game.CustomTags ?? DBNull.Value);
        command.Parameters.AddWithValue("$notes", (object?)game.Notes ?? DBNull.Value);
    }

    private static IReadOnlyList<string> SplitKeywords(string? searchText)
    {
        if (string.IsNullOrWhiteSpace(searchText))
        {
            return [];
        }

        return searchText
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(static keyword => !string.IsNullOrWhiteSpace(keyword))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
