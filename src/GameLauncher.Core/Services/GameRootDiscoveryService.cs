using GameLauncher.Core.Configuration;
using GameLauncher.Core.Logging;
using GameLauncher.Core.Models;
using GameLauncher.Core.Repositories;
using GameLauncher.Core.Utilities;

namespace GameLauncher.Core.Services;

public sealed class GameRootDiscoveryService(
    AppSettings settings,
    IGameRepository gameRepository,
    GameCatalogImportService gameCatalogImportService,
    IAppLogService logService) : IGameRootDiscoveryService
{
    private static readonly string[] IgnoredDirectoryNames =
    [
        "_commonredist",
        "commonredist",
        "steamworks shared",
        "steam controller configs",
        "directx",
        "support",
        "tools",
        "redistributable",
        "redist",
        "dotnet"
    ];

    public async Task<IReadOnlyList<DiscoveryRootSummary>> GetRootSummariesAsync(
        CancellationToken cancellationToken = default)
    {
        var existingKeys = await LoadExistingKeysAsync(cancellationToken).ConfigureAwait(false);
        var summaries = new List<DiscoveryRootSummary>();

        foreach (var rootPath in GetDistinctRoots())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!Directory.Exists(rootPath))
            {
                summaries.Add(new DiscoveryRootSummary(rootPath, Exists: false, 0, 0, 0, []));
                continue;
            }

            var folders = EnumerateCandidateDirectories(rootPath).ToArray();
            var newFolders = folders
                .Where(folder => !existingKeys.Contains(PathNormalizer.CreateKey(rootPath, Path.GetFileName(folder))))
                .Select(static folder => Path.GetFileName(folder))
                .Where(static folderName => !string.IsNullOrWhiteSpace(folderName))
                .Cast<string>()
                .OrderBy(static folderName => folderName, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            summaries.Add(new DiscoveryRootSummary(
                rootPath,
                Exists: true,
                TotalFolderCount: folders.Length,
                NewFolderCount: newFolders.Length,
                ExistingFolderCount: folders.Length - newFolders.Length,
                SampleNewFolders: newFolders.Take(12).ToArray()));
        }

        return summaries;
    }

    public async Task<RootDiscoveryImportResult> ImportRootAsync(
        string rootPath,
        string category,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            throw new ArgumentException("必须提供要发现的根目录。", nameof(rootPath));
        }

        var normalizedRootPath = Path.GetFullPath(rootPath.Trim());
        if (!Directory.Exists(normalizedRootPath))
        {
            throw new DirectoryNotFoundException($"自动发现根目录不存在：{normalizedRootPath}");
        }

        var normalizedCategory = string.IsNullOrWhiteSpace(category)
            ? "待整理"
            : category.Trim();

        var existingKeys = await LoadExistingKeysAsync(cancellationToken).ConfigureAwait(false);
        var folders = EnumerateCandidateDirectories(normalizedRootPath).ToArray();
        var newRecords = folders
            .Select(folder => CreateRecord(normalizedRootPath, normalizedCategory, folder))
            .Where(record => !existingKeys.Contains(record.NormalizedKey))
            .ToArray();

        if (newRecords.Length == 0)
        {
            var emptySummary = new ImportSummary
            {
                SourcePath = normalizedRootPath,
                TotalCount = 0,
                SkippedCount = folders.Length
            };

            return new RootDiscoveryImportResult(
                normalizedRootPath,
                normalizedCategory,
                ExistingFolderCount: folders.Length,
                emptySummary,
                $"自动发现完成：{normalizedRootPath} 下没有新的游戏目录可导入。");
        }

        var summary = await gameCatalogImportService
            .ImportRecordsAsync("root-discovery", normalizedRootPath, newRecords, cancellationToken)
            .ConfigureAwait(false);
        var existingFolderCount = folders.Length - newRecords.Length;
        var message = summary.ErrorCount == 0
            ? $"自动发现完成：新增 {summary.CreatedCount} 个，更新 {summary.UpdatedCount} 个，已跳过 {existingFolderCount} 个已存在目录。"
            : $"自动发现完成：新增 {summary.CreatedCount} 个，更新 {summary.UpdatedCount} 个，失败 {summary.ErrorCount} 个，已跳过 {existingFolderCount} 个已存在目录。";

        await logService.InformationAsync(
                $"Root discovery import completed: root='{normalizedRootPath}', category='{normalizedCategory}', created={summary.CreatedCount}, updated={summary.UpdatedCount}, existing={existingFolderCount}, errors={summary.ErrorCount}.",
                cancellationToken)
            .ConfigureAwait(false);

        return new RootDiscoveryImportResult(
            normalizedRootPath,
            normalizedCategory,
            existingFolderCount,
            summary,
            message);
    }

    private async Task<HashSet<string>> LoadExistingKeysAsync(CancellationToken cancellationToken)
    {
        var keys = await gameRepository
            .GetAllNormalizedKeysAsync(cancellationToken)
            .ConfigureAwait(false);

        return keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private IEnumerable<string> GetDistinctRoots()
    {
        return settings.ScanRoots
            .Where(static root => !string.IsNullOrWhiteSpace(root))
            .Select(static root => Path.GetFullPath(root.Trim()))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static root => root, StringComparer.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> EnumerateCandidateDirectories(string rootPath)
    {
        IEnumerable<string> directories;
        try
        {
            directories = Directory.EnumerateDirectories(rootPath, "*", SearchOption.TopDirectoryOnly).ToArray();
        }
        catch
        {
            yield break;
        }

        foreach (var directory in directories)
        {
            if (ShouldSkipDirectory(directory))
            {
                continue;
            }

            yield return directory;
        }
    }

    private static bool ShouldSkipDirectory(string directoryPath)
    {
        var name = Path.GetFileName(directoryPath);
        if (string.IsNullOrWhiteSpace(name))
        {
            return true;
        }

        if (IgnoredDirectoryNames.Contains(name.Trim().ToLowerInvariant()))
        {
            return true;
        }

        try
        {
            var attributes = File.GetAttributes(directoryPath);
            return attributes.HasFlag(FileAttributes.Hidden) || attributes.HasFlag(FileAttributes.System);
        }
        catch
        {
            return false;
        }
    }

    private static GameImportRecord CreateRecord(string rootPath, string category, string fullPath)
    {
        var folderName = Path.GetFileName(fullPath.TrimEnd('\\', '/'));
        return new GameImportRecord(
            rootPath,
            folderName,
            folderName,
            category,
            fullPath,
            PathNormalizer.CreateKey(rootPath, folderName));
    }
}
