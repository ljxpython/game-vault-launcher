using System.Diagnostics;
using GameLauncher.Core.Importing;
using GameLauncher.Core.Logging;
using GameLauncher.Core.Models;
using GameLauncher.Core.Repositories;
using GameLauncher.Core.Utilities;

namespace GameLauncher.Core.Services;

public sealed class GameLaunchService(
    IGameRepository gameRepository,
    ILaunchLogRepository launchLogRepository,
    IAppLogService logService,
    IRestrictedAccessService restrictedAccessService,
    SteamInstallationService steamInstallationService,
    ExeScannerService exeScannerService) : IGameLaunchService
{
    public async Task<GameLaunchResult> LaunchAsync(
        GameListItem game,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);

        var blockedResult = await EnsureRestrictedAccessAsync(game, game.LaunchType, cancellationToken).ConfigureAwait(false);
        if (blockedResult is not null)
        {
            return blockedResult;
        }

        return game.LaunchType switch
        {
            LaunchTypes.Steam => await LaunchSteamAsync(game, cancellationToken).ConfigureAwait(false),
            LaunchTypes.Exe => await LaunchExecutableAsync(game, cancellationToken).ConfigureAwait(false),
            LaunchTypes.Folder => await OpenDirectoryAsync(game, cancellationToken).ConfigureAwait(false),
            LaunchTypes.Unknown => await LaunchFallbackAsync(game, cancellationToken).ConfigureAwait(false),
            _ => await LaunchFallbackAsync(game, cancellationToken).ConfigureAwait(false)
        };
    }

    public async Task<GameLaunchResult> LaunchSelectedExecutableAsync(
        GameListItem game,
        IReadOnlyList<ExeCandidate> candidates,
        ExeCandidate selectedCandidate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(selectedCandidate);

        var blockedResult = await EnsureRestrictedAccessAsync(game, LaunchTypes.Exe, cancellationToken).ConfigureAwait(false);
        if (blockedResult is not null)
        {
            return blockedResult;
        }

        if (string.IsNullOrWhiteSpace(selectedCandidate.ExePath) || !File.Exists(selectedCandidate.ExePath))
        {
            var missing = $"选择的启动程序不存在: {selectedCandidate.ExePath}";
            await RecordAsync(game, LaunchResultCode.MissingExe, LaunchTypes.Exe, selectedCandidate.ExePath, missing, cancellationToken)
                .ConfigureAwait(false);
            await logService.WarningAsync($"Launch target missing for game {game.Id}.", cancellationToken).ConfigureAwait(false);
            return new GameLaunchResult(LaunchResultCode.MissingExe, missing, selectedCandidate.ExePath, candidates);
        }

        var exeDirectory = Path.GetDirectoryName(selectedCandidate.ExePath);
        var update = new GameLaunchTargetUpdate(
            LaunchTypes.Exe,
            SteamAppId: null,
            ExePath: selectedCandidate.ExePath,
            WorkingDirectory: exeDirectory ?? game.WorkingDirectory ?? game.FullPath,
            LaunchArguments: game.LaunchArguments,
            MarkUserEdited: true);

        await gameRepository.UpdateLaunchTargetAsync(game.Id, update, cancellationToken).ConfigureAwait(false);
        await gameRepository.ReplaceLaunchCandidatesAsync(
                game.Id,
                candidates.Select(candidate => candidate with { IsSelected = string.Equals(candidate.ExePath, selectedCandidate.ExePath, StringComparison.OrdinalIgnoreCase) }).ToArray(),
                cancellationToken)
            .ConfigureAwait(false);

        var refreshed = game with
        {
            LaunchType = LaunchTypes.Exe,
            SteamAppId = null,
            ExePath = selectedCandidate.ExePath,
            WorkingDirectory = update.WorkingDirectory,
            LaunchArguments = update.LaunchArguments
        };

        return await LaunchExecutableAsync(refreshed, cancellationToken).ConfigureAwait(false);
    }

    public async Task<GameLaunchResult> LaunchLocalExecutableAsync(
        GameListItem game,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);

        var blockedResult = await EnsureRestrictedAccessAsync(game, LaunchTypes.Exe, cancellationToken).ConfigureAwait(false);
        if (blockedResult is not null)
        {
            return blockedResult;
        }

        if (!string.IsNullOrWhiteSpace(game.ExePath) && File.Exists(game.ExePath))
        {
            return await StartAndRecordAsync(
                    game,
                    LaunchTypes.Exe,
                    game.ExePath,
                    BuildExeStartInfo(game),
                    updateLastPlayed: true,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        var candidates = await ResolveExecutableCandidatesAsync(game, cancellationToken).ConfigureAwait(false);
        if (candidates.Count == 0)
        {
            const string message = "未找到可直接本地启动的 exe。该游戏可能必须通过 Steam 启动。";
            await RecordAsync(game, LaunchResultCode.MissingExe, LaunchTypes.Exe, game.ExePath, message, cancellationToken)
                .ConfigureAwait(false);
            await logService.WarningAsync($"Local executable launch target missing for game {game.Id}.", cancellationToken).ConfigureAwait(false);
            return new GameLaunchResult(LaunchResultCode.MissingExe, message, game.ExePath);
        }

        var selected = candidates.FirstOrDefault(static candidate => candidate.IsSelected)
            ?? (candidates.Count == 1 ? candidates[0] : null);

        if (selected is null)
        {
            const string message = "请选择一个本地启动程序。";
            await RecordAsync(game, LaunchResultCode.NeedsExecutableSelection, LaunchTypes.Exe, null, message, cancellationToken)
                .ConfigureAwait(false);
            return new GameLaunchResult(LaunchResultCode.NeedsExecutableSelection, message, null, candidates);
        }

        return await LaunchSelectedLocalExecutableAsync(game, candidates, selected, cancellationToken).ConfigureAwait(false);
    }

    public async Task<GameLaunchResult> LaunchSelectedLocalExecutableAsync(
        GameListItem game,
        IReadOnlyList<ExeCandidate> candidates,
        ExeCandidate selectedCandidate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(selectedCandidate);

        var blockedResult = await EnsureRestrictedAccessAsync(game, LaunchTypes.Exe, cancellationToken).ConfigureAwait(false);
        if (blockedResult is not null)
        {
            return blockedResult;
        }

        if (string.IsNullOrWhiteSpace(selectedCandidate.ExePath) || !File.Exists(selectedCandidate.ExePath))
        {
            var missing = $"选择的本地启动程序不存在: {selectedCandidate.ExePath}";
            await RecordAsync(game, LaunchResultCode.MissingExe, LaunchTypes.Exe, selectedCandidate.ExePath, missing, cancellationToken)
                .ConfigureAwait(false);
            await logService.WarningAsync($"Local launch target missing for game {game.Id}.", cancellationToken).ConfigureAwait(false);
            return new GameLaunchResult(LaunchResultCode.MissingExe, missing, selectedCandidate.ExePath, candidates);
        }

        await gameRepository.ReplaceLaunchCandidatesAsync(
                game.Id,
                candidates.Select(candidate => candidate with { IsSelected = string.Equals(candidate.ExePath, selectedCandidate.ExePath, StringComparison.OrdinalIgnoreCase) }).ToArray(),
                cancellationToken)
            .ConfigureAwait(false);

        var exeDirectory = Path.GetDirectoryName(selectedCandidate.ExePath);
        var localGame = game with
        {
            LaunchType = LaunchTypes.Exe,
            ExePath = selectedCandidate.ExePath,
            WorkingDirectory = exeDirectory ?? game.WorkingDirectory ?? game.FullPath
        };

        return await StartAndRecordAsync(
                localGame,
                LaunchTypes.Exe,
                selectedCandidate.ExePath,
                BuildExeStartInfo(localGame),
                updateLastPlayed: true,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<GameLaunchResult> OpenDirectoryAsync(
        GameListItem game,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);

        var blockedResult = await EnsureRestrictedAccessAsync(game, LaunchTypes.Folder, cancellationToken).ConfigureAwait(false);
        if (blockedResult is not null)
        {
            return blockedResult;
        }

        if (string.IsNullOrWhiteSpace(game.FullPath) || !Directory.Exists(game.FullPath))
        {
            var message = $"游戏目录不存在: {game.FullPath}";
            await RecordAsync(game, LaunchResultCode.MissingDirectory, LaunchTypes.Folder, game.FullPath, message, cancellationToken)
                .ConfigureAwait(false);
            await logService.WarningAsync($"Open directory failed for game {game.Id}.", cancellationToken).ConfigureAwait(false);
            return new GameLaunchResult(LaunchResultCode.MissingDirectory, message, game.FullPath);
        }

        return await StartAndRecordAsync(
                game,
                LaunchTypes.Folder,
                game.FullPath,
                new ProcessStartInfo("explorer.exe", QuoteArgument(game.FullPath))
                {
                    UseShellExecute = true
                },
                updateLastPlayed: false,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<GameLaunchResult> LaunchSteamAsync(
        GameListItem game,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(game.SteamAppId))
        {
            var candidates = await ResolveExecutableCandidatesAsync(game, cancellationToken).ConfigureAwait(false);
            var message = "Steam AppId 缺失，无法直接启动。";
            await RecordAsync(game, LaunchResultCode.MissingSteamAppId, LaunchTypes.Steam, null, message, cancellationToken)
                .ConfigureAwait(false);

            if (candidates.Count > 0)
            {
                return new GameLaunchResult(LaunchResultCode.NeedsExecutableSelection, message, null, candidates);
            }

            await logService.WarningAsync($"Steam launch target missing for game {game.Id}.", cancellationToken).ConfigureAwait(false);
            return new GameLaunchResult(LaunchResultCode.MissingSteamAppId, message);
        }

        var steamExecutable = steamInstallationService.FindSteamExecutable(game);
        if (string.IsNullOrWhiteSpace(steamExecutable))
        {
            var steamMissingMessage = steamInstallationService.IsSteamProtocolRegistered()
                ? "未找到 steam.exe，只检测到 steam:// 协议。请修复 Steam 安装后重试。"
                : "未找到 Steam 客户端，且 steam:// 协议未注册。请先安装或修复 Steam。";
            await RecordAsync(game, LaunchResultCode.ProcessError, LaunchTypes.Steam, game.SteamAppId, steamMissingMessage, cancellationToken)
                .ConfigureAwait(false);
            await logService.WarningAsync($"Steam executable missing for game {game.Id}.", cancellationToken)
                .ConfigureAwait(false);
            return new GameLaunchResult(LaunchResultCode.ProcessError, steamMissingMessage, game.SteamAppId);
        }

        var target = $"{steamExecutable} -applaunch {game.SteamAppId}";
        var steamLaunchMessage = steamInstallationService.IsSteamProcessRunning()
            ? "已向 Steam 发送启动请求。如果 Steam 提示无法连接，请先确认 Steam 已登录且网络可用。"
            : "已启动 Steam 并发送游戏启动请求。如果 Steam 提示无法连接，请先登录 Steam 并确认网络可用。";
        return await StartAndRecordAsync(
                game,
                LaunchTypes.Steam,
                target,
                new ProcessStartInfo(steamExecutable)
                {
                    Arguments = $"-applaunch {game.SteamAppId}",
                    WorkingDirectory = Path.GetDirectoryName(steamExecutable),
                    UseShellExecute = true
                },
                updateLastPlayed: false,
                successCode: LaunchResultCode.LaunchRequested,
                successMessage: steamLaunchMessage,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<GameLaunchResult> LaunchExecutableAsync(
        GameListItem game,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(game.ExePath) && File.Exists(game.ExePath))
        {
            return await StartAndRecordAsync(
                    game,
                    LaunchTypes.Exe,
                    game.ExePath,
                    BuildExeStartInfo(game),
                    updateLastPlayed: true,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        var candidates = await ResolveExecutableCandidatesAsync(game, cancellationToken).ConfigureAwait(false);
        if (candidates.Count == 0)
        {
            var message = "未找到可用的启动程序。";
            await RecordAsync(game, LaunchResultCode.MissingExe, LaunchTypes.Exe, game.ExePath, message, cancellationToken)
                .ConfigureAwait(false);
            await logService.WarningAsync($"Executable launch target missing for game {game.Id}.", cancellationToken).ConfigureAwait(false);
            return new GameLaunchResult(LaunchResultCode.MissingExe, message, game.ExePath);
        }

        var selected = candidates.FirstOrDefault(candidate => candidate.IsSelected)
            ?? (candidates.Count == 1 ? candidates[0] : null);

        if (selected is null)
        {
            var message = "请选择一个启动程序。";
            await RecordAsync(game, LaunchResultCode.NeedsExecutableSelection, LaunchTypes.Exe, null, message, cancellationToken)
                .ConfigureAwait(false);
            return new GameLaunchResult(LaunchResultCode.NeedsExecutableSelection, message, null, candidates);
        }

        return await LaunchSelectedExecutableAsync(game, candidates, selected, cancellationToken).ConfigureAwait(false);
    }

    private async Task<GameLaunchResult> LaunchFallbackAsync(
        GameListItem game,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(game.SteamAppId))
        {
            return await LaunchSteamAsync(game, cancellationToken).ConfigureAwait(false);
        }

        if (!string.IsNullOrWhiteSpace(game.ExePath) && File.Exists(game.ExePath))
        {
            return await LaunchExecutableAsync(game, cancellationToken).ConfigureAwait(false);
        }

        return await LaunchExecutableAsync(game, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<ExeCandidate>> ResolveExecutableCandidatesAsync(
        GameListItem game,
        CancellationToken cancellationToken)
    {
        var persisted = await gameRepository.GetLaunchCandidatesAsync(game.Id, cancellationToken).ConfigureAwait(false);
        if (persisted.Count > 0 && persisted.Any(candidate => File.Exists(candidate.ExePath)))
        {
            return persisted;
        }

        var record = new GameImportRecord(
            game.RootPath,
            game.FolderName,
            game.DisplayName,
            game.Category,
            game.FullPath,
            PathNormalizer.CreateKey(game.RootPath, game.FolderName));

        var scanned = await exeScannerService.ScanAsync(record, cancellationToken).ConfigureAwait(false);
        await gameRepository.ReplaceLaunchCandidatesAsync(game.Id, scanned, cancellationToken).ConfigureAwait(false);
        return scanned;
    }

    private async Task<GameLaunchResult> StartAndRecordAsync(
        GameListItem game,
        string launchType,
        string? target,
        ProcessStartInfo startInfo,
        bool updateLastPlayed,
        CancellationToken cancellationToken,
        LaunchResultCode successCode = LaunchResultCode.Success,
        string successMessage = "启动成功。")
    {
        try
        {
            Process.Start(startInfo);
            if (updateLastPlayed)
            {
                await gameRepository.UpdateLastPlayedAsync(game.Id, cancellationToken).ConfigureAwait(false);
            }
            await RecordAsync(game, successCode, launchType, target, successMessage, cancellationToken)
                .ConfigureAwait(false);
            await logService.InformationAsync($"Game {game.Id} launch request sent via {launchType}.", cancellationToken)
                .ConfigureAwait(false);
            return new GameLaunchResult(successCode, successMessage, target);
        }
        catch (Exception exception)
        {
            var message = $"启动失败: {exception.Message}";
            await RecordAsync(game, LaunchResultCode.ProcessError, launchType, target, message, cancellationToken)
                .ConfigureAwait(false);
            await logService.ErrorAsync($"Game {game.Id} launch failed.", exception, cancellationToken)
                .ConfigureAwait(false);
            return new GameLaunchResult(LaunchResultCode.ProcessError, message, target);
        }
    }

    private static ProcessStartInfo BuildExeStartInfo(GameListItem game)
    {
        var exePath = game.ExePath!;
        var workingDirectory = !string.IsNullOrWhiteSpace(game.WorkingDirectory)
            ? game.WorkingDirectory!
            : Path.GetDirectoryName(exePath) ?? game.FullPath;

        return new ProcessStartInfo(exePath)
        {
            Arguments = game.LaunchArguments ?? string.Empty,
            WorkingDirectory = workingDirectory,
            UseShellExecute = true
        };
    }

    private async Task RecordAsync(
        GameListItem game,
        LaunchResultCode result,
        string launchType,
        string? target,
        string? message,
        CancellationToken cancellationToken)
    {
        await launchLogRepository.AppendAsync(
                game.Id,
                ToStorageValue(result),
                launchType,
                target,
                message,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<GameLaunchResult?> EnsureRestrictedAccessAsync(
        GameListItem game,
        string launchType,
        CancellationToken cancellationToken)
    {
        if (!game.IsRestricted || restrictedAccessService.IsUnlocked)
        {
            return null;
        }

        const string message = "当前项目已受限，解锁后才能访问。";
        await RecordAsync(game, LaunchResultCode.BlockedRestricted, launchType, null, message, cancellationToken)
            .ConfigureAwait(false);
        await logService.WarningAsync($"Restricted launch blocked for game {game.Id}.", cancellationToken)
            .ConfigureAwait(false);
        return new GameLaunchResult(LaunchResultCode.BlockedRestricted, message);
    }

    private static string ToStorageValue(LaunchResultCode code)
    {
        return code switch
        {
            LaunchResultCode.Success => "success",
            LaunchResultCode.BlockedRestricted => "blocked_restricted",
            LaunchResultCode.MissingDirectory => "missing_directory",
            LaunchResultCode.MissingExe => "missing_exe",
            LaunchResultCode.MissingSteamAppId => "missing_steam_app_id",
            LaunchResultCode.InvalidLaunchType => "invalid_launch_type",
            LaunchResultCode.LaunchRequested => "launch_requested",
            LaunchResultCode.NeedsExecutableSelection => "needs_executable_selection",
            LaunchResultCode.ProcessError => "process_error",
            LaunchResultCode.UserCancelled => "user_cancelled",
            _ => code.ToString().ToLowerInvariant()
        };
    }

    private static string QuoteArgument(string value)
    {
        return value.Contains(' ') ? $"\"{value}\"" : value;
    }
}
