using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using GameLauncher.Core.Configuration;
using GameLauncher.Core.Logging;
using GameLauncher.Core.Models;
using GameLauncher.Core.Repositories;

namespace GameLauncher.App.Services;

public sealed class GameIconService(
    AppSettings settings,
    IGameRepository gameRepository,
    IAppLogService logService)
{
    public const string PackagedDefaultIconSource = "pack://application:,,,/Assets/Images/app-mark.png";

    private const int MaxConcurrentIconJobs = 4;
    private readonly SemaphoreSlim _iconJobs = new(MaxConcurrentIconJobs, MaxConcurrentIconJobs);
    private readonly string _iconsPath = Path.Combine(settings.CoversPath, "icons");

    public async Task<IReadOnlyList<GameListItem>> AttachIconsAsync(
        IReadOnlyList<GameListItem> games,
        CancellationToken cancellationToken = default)
    {
        if (games.Count == 0)
        {
            return games;
        }

        Directory.CreateDirectory(_iconsPath);

        var tasks = games
            .Select(game => AttachIconAsync(game, cancellationToken))
            .ToArray();

        return await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    private async Task<GameListItem> AttachIconAsync(
        GameListItem game,
        CancellationToken cancellationToken)
    {
        await _iconJobs.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var iconSource = await ResolveIconSourceAsync(game, cancellationToken).ConfigureAwait(false);
            return game with { IconSource = iconSource };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            await logService.ErrorAsync($"Resolving game icon failed. gameId={game.Id}", exception, cancellationToken)
                .ConfigureAwait(false);
            return game with { IconSource = ResolveDefaultIconSource() };
        }
        finally
        {
            _iconJobs.Release();
        }
    }

    private async Task<string> ResolveIconSourceAsync(
        GameListItem game,
        CancellationToken cancellationToken)
    {
        var customIconPath = GetCustomIconPath(game.Id);
        if (IsUsableImage(customIconPath))
        {
            return ToFileUri(customIconPath);
        }

        var cachedIconPath = GetCachedIconPath(game.Id);
        var executablePath = await ResolveExecutablePathAsync(game, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(executablePath))
        {
            await EnsureExtractedIconAsync(executablePath, cachedIconPath, cancellationToken).ConfigureAwait(false);
        }

        if (IsUsableImage(cachedIconPath))
        {
            return ToFileUri(cachedIconPath);
        }

        return ResolveDefaultIconSource();
    }

    private async Task<string?> ResolveExecutablePathAsync(
        GameListItem game,
        CancellationToken cancellationToken)
    {
        if (IsUsableExecutable(game.ExePath))
        {
            return game.ExePath;
        }

        var candidates = await gameRepository.GetLaunchCandidatesAsync(game.Id, cancellationToken)
            .ConfigureAwait(false);

        return candidates
            .Select(static candidate => candidate.ExePath)
            .FirstOrDefault(IsUsableExecutable);
    }

    private async Task EnsureExtractedIconAsync(
        string executablePath,
        string cachedIconPath,
        CancellationToken cancellationToken)
    {
        if (IsUsableImage(cachedIconPath)
            && File.GetLastWriteTimeUtc(cachedIconPath) >= File.GetLastWriteTimeUtc(executablePath))
        {
            return;
        }

        await Task.Run(
                () => ExtractAssociatedIcon(executablePath, cachedIconPath, cancellationToken),
                cancellationToken)
            .ConfigureAwait(false);
    }

    private void ExtractAssociatedIcon(
        string executablePath,
        string cachedIconPath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(_iconsPath);

        var temporaryPath = $"{cachedIconPath}.tmp";
        try
        {
            using var icon = Icon.ExtractAssociatedIcon(executablePath);
            if (icon is null)
            {
                return;
            }

            using var bitmap = icon.ToBitmap();
            bitmap.Save(temporaryPath, ImageFormat.Png);
            File.Move(temporaryPath, cachedIconPath, overwrite: true);
        }
        finally
        {
            TryDelete(temporaryPath);
        }
    }

    private string ResolveDefaultIconSource()
    {
        var defaultIconPath = Path.Combine(_iconsPath, "default-game-icon.png");
        return IsUsableImage(defaultIconPath)
            ? ToFileUri(defaultIconPath)
            : PackagedDefaultIconSource;
    }

    private string GetCustomIconPath(long gameId)
    {
        return Path.Combine(_iconsPath, $"custom-game-{gameId}.png");
    }

    private string GetCachedIconPath(long gameId)
    {
        return Path.Combine(_iconsPath, $"game-{gameId}.png");
    }

    private static bool IsUsableExecutable(string? path)
    {
        return !string.IsNullOrWhiteSpace(path)
            && string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase)
            && File.Exists(path);
    }

    private static bool IsUsableImage(string path)
    {
        try
        {
            return File.Exists(path) && new FileInfo(path).Length > 0;
        }
        catch
        {
            return false;
        }
    }

    private static string ToFileUri(string path)
    {
        return new Uri(path).AbsoluteUri;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best-effort cleanup only.
        }
    }
}
