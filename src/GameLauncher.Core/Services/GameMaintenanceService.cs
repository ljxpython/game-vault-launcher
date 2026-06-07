using GameLauncher.Core.Configuration;
using GameLauncher.Core.Importing;
using GameLauncher.Core.Logging;
using GameLauncher.Core.Models;
using GameLauncher.Core.Repositories;
using GameLauncher.Core.Utilities;

namespace GameLauncher.Core.Services;

public sealed class GameMaintenanceService(
    AppSettings settings,
    SteamManifestService steamManifestService,
    ExeScannerService exeScannerService,
    IGameRepository gameRepository,
    IAppLogService logService) : IGameMaintenanceService
{
    public async Task<GameMaintenanceResult> CreateAsync(
        GameEditorInput input,
        CancellationToken cancellationToken = default)
    {
        var prepared = await PrepareEntryAsync(input, cancellationToken).ConfigureAwait(false);
        var duplicate = await gameRepository
            .GetByNormalizedKeyAsync(prepared.Entry.NormalizedKey, includeRestricted: true, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (duplicate is not null)
        {
            throw new InvalidOperationException("该目录已经存在于游戏库中，不能重复新增。");
        }

        var gameId = await gameRepository.CreateManualAsync(prepared.Entry, cancellationToken).ConfigureAwait(false);
        if (prepared.Candidates.Count > 0)
        {
            await gameRepository.ReplaceLaunchCandidatesAsync(gameId, prepared.Candidates, cancellationToken).ConfigureAwait(false);
        }

        await logService.InformationAsync($"Manual game created: id={gameId}, name='{prepared.Entry.DisplayName}'.", cancellationToken)
            .ConfigureAwait(false);

        return new GameMaintenanceResult(
            gameId,
            Created: true,
            LaunchTargetUpdated: prepared.LaunchTargetUpdated,
            LaunchCandidateCount: prepared.Candidates.Count,
            Message: BuildSaveMessage("已新增游戏", prepared));
    }

    public async Task<GameMaintenanceResult> UpdateAsync(
        long gameId,
        GameEditorInput input,
        CancellationToken cancellationToken = default)
    {
        var existing = await gameRepository.GetByIdAsync(gameId, includeRestricted: true, cancellationToken: cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("要编辑的游戏不存在。");

        var prepared = await PrepareEntryAsync(input, cancellationToken).ConfigureAwait(false);
        var duplicate = await gameRepository
            .GetByNormalizedKeyAsync(prepared.Entry.NormalizedKey, includeRestricted: true, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (duplicate is not null && duplicate.Id != gameId)
        {
            throw new InvalidOperationException("新的目录路径会和现有游戏冲突，请检查路径。");
        }

        await gameRepository.UpdateManualAsync(gameId, prepared.Entry, cancellationToken).ConfigureAwait(false);
        await gameRepository.ReplaceLaunchCandidatesAsync(gameId, prepared.Candidates, cancellationToken).ConfigureAwait(false);

        await logService.InformationAsync($"Manual game updated: id={gameId}, name='{existing.DisplayName}'.", cancellationToken)
            .ConfigureAwait(false);

        return new GameMaintenanceResult(
            gameId,
            Created: false,
            LaunchTargetUpdated: prepared.LaunchTargetUpdated,
            LaunchCandidateCount: prepared.Candidates.Count,
            Message: BuildSaveMessage("已保存修改", prepared));
    }

    public async Task<GameMaintenanceResult> RescanAsync(
        long gameId,
        CancellationToken cancellationToken = default)
    {
        var game = await gameRepository.GetByIdAsync(gameId, includeRestricted: true, cancellationToken: cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("要重扫的游戏不存在。");

        if (string.IsNullOrWhiteSpace(game.FullPath))
        {
            throw new InvalidOperationException("当前游戏没有目录路径，无法重扫。");
        }

        var candidates = await ScanCandidatesAsync(
                game.DisplayName,
                game.FolderName,
                game.Category,
                game.RootPath,
                game.FullPath,
                cancellationToken)
            .ConfigureAwait(false);

        await gameRepository.ReplaceLaunchCandidatesAsync(gameId, candidates, cancellationToken).ConfigureAwait(false);

        var updated = await TryUpdateLaunchTargetFromRescanAsync(game, candidates, cancellationToken).ConfigureAwait(false);
        await logService.InformationAsync(
                $"Game rescan completed: id={gameId}, candidates={candidates.Count}, updated={updated}.",
                cancellationToken)
            .ConfigureAwait(false);

        return new GameMaintenanceResult(
            gameId,
            Created: false,
            LaunchTargetUpdated: updated,
            LaunchCandidateCount: candidates.Count,
            Message: updated
                ? $"已重扫启动配置，发现 {candidates.Count} 个候选并更新启动方式。"
                : $"已重扫启动配置，发现 {candidates.Count} 个候选。");
    }

    public async Task<GameBatchMaintenanceResult> RescanManyAsync(
        IReadOnlyList<long> gameIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(gameIds);

        if (gameIds.Count == 0)
        {
            return new GameBatchMaintenanceResult(0, 0, 0, 0, 0, "当前列表没有可重扫的游戏。");
        }

        var succeededCount = 0;
        var failedCount = 0;
        var launchTargetsUpdatedCount = 0;
        var totalLaunchCandidateCount = 0;

        foreach (var gameId in gameIds.Distinct())
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var result = await RescanAsync(gameId, cancellationToken).ConfigureAwait(false);
                succeededCount++;
                totalLaunchCandidateCount += result.LaunchCandidateCount;
                launchTargetsUpdatedCount += result.LaunchTargetUpdated ? 1 : 0;
            }
            catch (Exception exception)
            {
                failedCount++;
                await logService.ErrorAsync(
                        $"Batch rescan failed for game {gameId}.",
                        exception,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        var message = failedCount == 0
            ? $"批量重扫完成，共处理 {succeededCount} 个游戏，更新 {launchTargetsUpdatedCount} 个启动目标。"
            : $"批量重扫完成，成功 {succeededCount} 个，失败 {failedCount} 个，更新 {launchTargetsUpdatedCount} 个启动目标。";

        await logService.InformationAsync(
                $"Batch rescan completed: requested={gameIds.Count}, succeeded={succeededCount}, failed={failedCount}, updated={launchTargetsUpdatedCount}, candidates={totalLaunchCandidateCount}.",
                cancellationToken)
            .ConfigureAwait(false);

        return new GameBatchMaintenanceResult(
            gameIds.Count,
            succeededCount,
            failedCount,
            launchTargetsUpdatedCount,
            totalLaunchCandidateCount,
            message);
    }

    public async Task<GameDeleteResult> DeleteAsync(
        long gameId,
        CancellationToken cancellationToken = default)
    {
        var game = await gameRepository.GetByIdAsync(gameId, includeRestricted: true, cancellationToken: cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("要删除的游戏不存在。");

        await gameRepository.DeleteAsync(gameId, cancellationToken).ConfigureAwait(false);
        await logService.InformationAsync(
                $"Game record deleted: id={gameId}, name='{game.DisplayName}'.",
                cancellationToken)
            .ConfigureAwait(false);

        return new GameDeleteResult(
            gameId,
            game.DisplayName,
            $"已删除记录：{game.DisplayName}。仅删除数据库记录，未删除磁盘文件。");
    }

    private async Task<PreparedEntry> PrepareEntryAsync(
        GameEditorInput input,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);

        var displayName = RequireValue(input.DisplayName, "游戏名称不能为空。");
        var category = RequireValue(input.Category, "分类不能为空。");
        var fullPath = NormalizeFullPath(input.FullPath);
        var folderName = Path.GetFileName(fullPath.TrimEnd('\\', '/'));
        if (string.IsNullOrWhiteSpace(folderName))
        {
            throw new InvalidOperationException("无法从目录路径中识别文件夹名称。");
        }

        var parent = Directory.GetParent(fullPath);
        if (parent is null)
        {
            throw new InvalidOperationException("目录路径必须至少包含一层父目录。");
        }

        var rootPath = parent.FullName;
        var normalizedKey = PathNormalizer.CreateKey(rootPath, folderName);
        var requestedLaunchType = NormalizeLaunchType(input.LaunchType);
        var steamAppId = NullIfWhiteSpace(input.SteamAppId);
        var exePath = NullIfWhiteSpace(input.ExePath);
        var workingDirectory = NullIfWhiteSpace(input.WorkingDirectory);
        var launchArguments = NullIfWhiteSpace(input.LaunchArguments);
        IReadOnlyList<ExeCandidate> candidates = [];
        var launchType = requestedLaunchType;

        var steamEntry = await TryResolveSteamEntryAsync(fullPath, cancellationToken).ConfigureAwait(false);
        if (launchType == LaunchTypes.Steam && string.IsNullOrWhiteSpace(steamAppId) && steamEntry is not null)
        {
            steamAppId = steamEntry.AppId;
        }
        else if (launchType == LaunchTypes.Unknown && steamEntry is not null)
        {
            launchType = LaunchTypes.Steam;
            steamAppId = steamEntry.AppId;
        }

        if (launchType is LaunchTypes.Unknown or LaunchTypes.Exe)
        {
            candidates = await ScanCandidatesAsync(displayName, folderName, category, rootPath, fullPath, cancellationToken)
                .ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(exePath))
            {
                var selected = candidates.FirstOrDefault(candidate => candidate.IsSelected) ?? exeScannerService.SelectBest(candidates);
                if (selected is not null)
                {
                    exePath = selected.ExePath;
                    workingDirectory ??= Path.GetDirectoryName(selected.ExePath);
                    if (launchType == LaunchTypes.Unknown)
                    {
                        launchType = LaunchTypes.Exe;
                    }
                }
            }
        }

        switch (launchType)
        {
            case LaunchTypes.Steam:
                exePath = null;
                workingDirectory = null;
                break;
            case LaunchTypes.Folder:
                steamAppId = null;
                exePath = null;
                workingDirectory = null;
                break;
            case LaunchTypes.Exe:
                steamAppId = null;
                workingDirectory ??= string.IsNullOrWhiteSpace(exePath) ? null : Path.GetDirectoryName(exePath);
                break;
            default:
                steamAppId = null;
                exePath = null;
                workingDirectory = null;
                launchType = LaunchTypes.Unknown;
                break;
        }

        var isRestricted = input.IsRestricted || IsRestrictedCategory(category);
        var userEditedLaunch = DetermineUserEditedLaunch(launchType, input, steamAppId, exePath);
        var entry = new GameManualEntry
        {
            DisplayName = displayName,
            FolderName = folderName,
            Category = category,
            RootPath = rootPath,
            FullPath = fullPath,
            NormalizedKey = normalizedKey,
            LaunchType = launchType,
            SteamAppId = steamAppId,
            ExePath = exePath,
            WorkingDirectory = workingDirectory,
            LaunchArguments = launchArguments,
            IsFavorite = input.IsFavorite,
            IsRestricted = isRestricted,
            UserEditedLaunch = userEditedLaunch,
            CustomTags = NullIfWhiteSpace(input.CustomTags),
            Notes = NullIfWhiteSpace(input.Notes)
        };

        var launchTargetUpdated = launchType != LaunchTypes.Unknown;
        return new PreparedEntry(entry, candidates, launchTargetUpdated);
    }

    private async Task<bool> TryUpdateLaunchTargetFromRescanAsync(
        GameListItem game,
        IReadOnlyList<ExeCandidate> candidates,
        CancellationToken cancellationToken)
    {
        var steamEntry = await TryResolveSteamEntryAsync(game.FullPath, cancellationToken).ConfigureAwait(false);

        if (game.UserEditedLaunch)
        {
            if (game.LaunchType == LaunchTypes.Steam && !string.IsNullOrWhiteSpace(game.SteamAppId))
            {
                return false;
            }

            if (game.LaunchType == LaunchTypes.Exe && !string.IsNullOrWhiteSpace(game.ExePath) && File.Exists(game.ExePath))
            {
                return false;
            }

            if (game.LaunchType == LaunchTypes.Folder && Directory.Exists(game.FullPath))
            {
                return false;
            }
        }

        if (steamEntry is not null)
        {
            await gameRepository.UpdateLaunchTargetAsync(
                    game.Id,
                    new GameLaunchTargetUpdate(
                        LaunchTypes.Steam,
                        steamEntry.AppId,
                        ExePath: null,
                        WorkingDirectory: null,
                        LaunchArguments: game.LaunchArguments,
                        MarkUserEdited: false),
                    cancellationToken)
                .ConfigureAwait(false);
            return true;
        }

        var selected = candidates.FirstOrDefault(candidate => candidate.IsSelected) ?? exeScannerService.SelectBest(candidates);
        if (selected is not null)
        {
            await gameRepository.UpdateLaunchTargetAsync(
                    game.Id,
                    new GameLaunchTargetUpdate(
                        LaunchTypes.Exe,
                        SteamAppId: null,
                        ExePath: selected.ExePath,
                        WorkingDirectory: Path.GetDirectoryName(selected.ExePath),
                        LaunchArguments: game.LaunchArguments,
                        MarkUserEdited: false),
                    cancellationToken)
                .ConfigureAwait(false);
            return true;
        }

        if (game.LaunchType == LaunchTypes.Unknown && Directory.Exists(game.FullPath))
        {
            await gameRepository.UpdateLaunchTargetAsync(
                    game.Id,
                    new GameLaunchTargetUpdate(
                        LaunchTypes.Folder,
                        SteamAppId: null,
                        ExePath: null,
                        WorkingDirectory: null,
                        LaunchArguments: null,
                        MarkUserEdited: false),
                    cancellationToken)
                .ConfigureAwait(false);
            return true;
        }

        return false;
    }

    private async Task<IReadOnlyList<ExeCandidate>> ScanCandidatesAsync(
        string displayName,
        string folderName,
        string category,
        string rootPath,
        string fullPath,
        CancellationToken cancellationToken)
    {
        var record = new GameImportRecord(
            rootPath,
            folderName,
            displayName,
            category,
            fullPath,
            PathNormalizer.CreateKey(rootPath, folderName));

        return await exeScannerService.ScanAsync(record, cancellationToken).ConfigureAwait(false);
    }

    private async Task<SteamManifestEntry?> TryResolveSteamEntryAsync(
        string fullPath,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return null;
        }

        var entries = await steamManifestService.LoadByGamePathAsync(settings.ScanRoots, cancellationToken).ConfigureAwait(false);
        return entries.TryGetValue(PathNormalizer.NormalizePath(fullPath), out var entry) ? entry : null;
    }

    private static string RequireValue(string? value, string message)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            throw new InvalidOperationException(message);
        }

        return trimmed;
    }

    private static string NormalizeFullPath(string? value)
    {
        var trimmed = RequireValue(value, "游戏目录不能为空。").Replace('/', '\\');
        try
        {
            return Path.GetFullPath(trimmed);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"游戏目录格式不正确: {exception.Message}");
        }
    }

    private static string NormalizeLaunchType(string? value)
    {
        var launchType = value?.Trim().ToLowerInvariant();
        return launchType switch
        {
            LaunchTypes.Steam => LaunchTypes.Steam,
            LaunchTypes.Exe => LaunchTypes.Exe,
            LaunchTypes.Folder => LaunchTypes.Folder,
            LaunchTypes.Emulator => LaunchTypes.Emulator,
            _ => LaunchTypes.Unknown
        };
    }

    private bool IsRestrictedCategory(string category)
    {
        return settings.Restricted.CategoryNames.Any(
            restrictedCategory => string.Equals(restrictedCategory, category, StringComparison.OrdinalIgnoreCase));
    }

    private static bool DetermineUserEditedLaunch(
        string launchType,
        GameEditorInput input,
        string? steamAppId,
        string? exePath)
    {
        return launchType != LaunchTypes.Unknown
            || !string.IsNullOrWhiteSpace(input.LaunchArguments)
            || !string.IsNullOrWhiteSpace(input.ExePath)
            || !string.IsNullOrWhiteSpace(input.WorkingDirectory)
            || !string.IsNullOrWhiteSpace(input.SteamAppId)
            || !string.IsNullOrWhiteSpace(steamAppId)
            || !string.IsNullOrWhiteSpace(exePath);
    }

    private static string? NullIfWhiteSpace(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string BuildSaveMessage(string prefix, PreparedEntry prepared)
    {
        return prepared.Candidates.Count > 0
            ? $"{prefix}，已记录 {prepared.Candidates.Count} 个启动候选。"
            : $"{prefix}。";
    }

    private sealed record PreparedEntry(
        GameManualEntry Entry,
        IReadOnlyList<ExeCandidate> Candidates,
        bool LaunchTargetUpdated);
}
