using System.IO;
using GameLauncher.Core.Configuration;
using GameLauncher.Core.Logging;
using GameLauncher.Core.Repositories;
using GameLauncher.Core.Services;

namespace GameLauncher.App.Commands;

public sealed class CommandLineModeService(
    AppSettings settings,
    GameCatalogImportService importService,
    IGameRepository gameRepository,
    IGameLaunchService gameLaunchService,
    IGameRootDiscoveryService gameRootDiscoveryService,
    IDatabaseBackupService databaseBackupService,
    IRestrictedAccessService restrictedAccessService,
    SteamInstallationService steamInstallationService,
    IAppLogService logService)
{
    public async Task<bool> TryRunAsync(
        string[] args,
        CancellationToken cancellationToken = default)
    {
        if (args.Any(static arg => string.Equals(arg, "--init-only", StringComparison.OrdinalIgnoreCase)))
        {
            await logService.InformationAsync("Init-only startup completed.", cancellationToken)
                .ConfigureAwait(false);
            return true;
        }

        var importIndex = Array.FindIndex(
            args,
            static arg => string.Equals(arg, "--import-markdown", StringComparison.OrdinalIgnoreCase));

        if (importIndex >= 0)
        {
            var markdownPath = importIndex + 1 < args.Length && !args[importIndex + 1].StartsWith("--", StringComparison.Ordinal)
                ? args[importIndex + 1]
                : settings.DefaultMarkdownPath;

            var summary = await importService.ImportMarkdownAsync(markdownPath, cancellationToken)
                .ConfigureAwait(false);
            await logService.InformationAsync(summary.ToLogMessage(), cancellationToken)
                .ConfigureAwait(false);
            return true;
        }

        if (args.Any(static arg => string.Equals(arg, "--catalog-stats", StringComparison.OrdinalIgnoreCase)))
        {
            var stats = await gameRepository
                .GetStatsAsync(restrictedAccessService.IsUnlocked, cancellationToken)
                .ConfigureAwait(false);
            await logService.InformationAsync(stats.ToLogMessage(), cancellationToken)
                .ConfigureAwait(false);
            return true;
        }

        if (args.Any(static arg => string.Equals(arg, "--list-discovery-roots", StringComparison.OrdinalIgnoreCase)))
        {
            var summaries = await gameRootDiscoveryService.GetRootSummariesAsync(cancellationToken).ConfigureAwait(false);
            var message = summaries.Count == 0
                ? "Discovery roots: count=0."
                : $"Discovery roots: count={summaries.Count}, items='{string.Join(" | ", summaries.Select(static summary => $"{summary.RootPath} [exists={summary.Exists}, total={summary.TotalFolderCount}, new={summary.NewFolderCount}, existing={summary.ExistingFolderCount}]"))}'.";

            await logService.InformationAsync(message, cancellationToken).ConfigureAwait(false);
            return true;
        }

        if (args.Any(static arg => string.Equals(arg, "--steam-diagnostics", StringComparison.OrdinalIgnoreCase)))
        {
            await logService.InformationAsync(steamInstallationService.BuildDiagnosticsMessage(), cancellationToken)
                .ConfigureAwait(false);
            return true;
        }

        var launchGameIndex = Array.FindIndex(
            args,
            static arg => string.Equals(arg, "--launch-game-id", StringComparison.OrdinalIgnoreCase));

        if (launchGameIndex >= 0)
        {
            if (launchGameIndex + 1 >= args.Length
                || args[launchGameIndex + 1].StartsWith("--", StringComparison.Ordinal)
                || !long.TryParse(args[launchGameIndex + 1], out var gameId))
            {
                throw new InvalidOperationException("使用 --launch-game-id 时必须提供有效的游戏 ID。");
            }

            var game = await gameRepository.GetByIdAsync(gameId, includeRestricted: true, cancellationToken)
                .ConfigureAwait(false);
            if (game is null)
            {
                await logService.WarningAsync($"Launch game by id failed: game {gameId} not found.", cancellationToken)
                    .ConfigureAwait(false);
                return true;
            }

            var result = await gameLaunchService.LaunchAsync(game, cancellationToken).ConfigureAwait(false);
            await logService.InformationAsync(
                    $"Launch game by id: id={gameId}, code={result.Code}, message='{result.Message}', target='{result.Target}'.",
                    cancellationToken)
                .ConfigureAwait(false);
            return true;
        }

        var launchLocalGameIndex = Array.FindIndex(
            args,
            static arg => string.Equals(arg, "--launch-local-game-id", StringComparison.OrdinalIgnoreCase));

        if (launchLocalGameIndex >= 0)
        {
            if (launchLocalGameIndex + 1 >= args.Length
                || args[launchLocalGameIndex + 1].StartsWith("--", StringComparison.Ordinal)
                || !long.TryParse(args[launchLocalGameIndex + 1], out var gameId))
            {
                throw new InvalidOperationException("使用 --launch-local-game-id 时必须提供有效的游戏 ID。");
            }

            var game = await gameRepository.GetByIdAsync(gameId, includeRestricted: true, cancellationToken)
                .ConfigureAwait(false);
            if (game is null)
            {
                await logService.WarningAsync($"Launch local game by id failed: game {gameId} not found.", cancellationToken)
                    .ConfigureAwait(false);
                return true;
            }

            var result = await gameLaunchService.LaunchLocalExecutableAsync(game, cancellationToken).ConfigureAwait(false);
            await logService.InformationAsync(
                    $"Launch local game by id: id={gameId}, code={result.Code}, message='{result.Message}', target='{result.Target}', candidates={result.LaunchCandidates.Count}.",
                    cancellationToken)
                .ConfigureAwait(false);
            return true;
        }

        var queryIndex = Array.FindIndex(
            args,
            static arg => string.Equals(arg, "--query-games", StringComparison.OrdinalIgnoreCase));

        if (queryIndex >= 0)
        {
            var searchText = queryIndex + 1 < args.Length && !args[queryIndex + 1].StartsWith("--", StringComparison.Ordinal)
                ? args[queryIndex + 1]
                : string.Empty;

            var games = await gameRepository.SearchAsync(
                    new GameLauncher.Core.Models.GameSearchCriteria
                    {
                        SearchText = searchText,
                        IncludeRestricted = restrictedAccessService.IsUnlocked
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            var sample = string.Join(
                " | ",
                games.Take(5).Select(static game => $"{game.DisplayName} [{game.FolderName}]"));

            await logService.InformationAsync(
                    $"Query games: text='{searchText}', count={games.Count}, sample='{sample}'.",
                    cancellationToken)
                .ConfigureAwait(false);
            return true;
        }

        if (args.Any(static arg => string.Equals(arg, "--backup-db", StringComparison.OrdinalIgnoreCase)))
        {
            var result = await databaseBackupService.CreateBackupAsync("manual", cancellationToken)
                .ConfigureAwait(false);
            await logService.InformationAsync(result.Message, cancellationToken)
                .ConfigureAwait(false);
            return true;
        }

        if (args.Any(static arg => string.Equals(arg, "--list-backups", StringComparison.OrdinalIgnoreCase)))
        {
            var backups = await databaseBackupService.ListBackupsAsync(cancellationToken).ConfigureAwait(false);
            var message = backups.Count == 0
                ? "Database backups: count=0."
                : $"Database backups: count={backups.Count}, items='{string.Join(" | ", backups.Select(Path.GetFileName))}'.";

            await logService.InformationAsync(message, cancellationToken).ConfigureAwait(false);
            return true;
        }

        var restoreIndex = Array.FindIndex(
            args,
            static arg => string.Equals(arg, "--restore-backup", StringComparison.OrdinalIgnoreCase));

        if (restoreIndex >= 0)
        {
            if (restoreIndex + 1 >= args.Length || args[restoreIndex + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("使用 --restore-backup 时必须提供备份文件路径。");
            }

            var result = await databaseBackupService
                .RestoreBackupAsync(args[restoreIndex + 1], cancellationToken)
                .ConfigureAwait(false);
            await logService.InformationAsync(result.Message, cancellationToken)
                .ConfigureAwait(false);
            return true;
        }

        return false;
    }
}
