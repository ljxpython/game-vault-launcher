using GameLauncher.Core.Configuration;
using GameLauncher.Core.Importing;
using GameLauncher.Core.Logging;
using GameLauncher.Core.Models;
using GameLauncher.Core.Repositories;
using GameLauncher.Core.Utilities;

namespace GameLauncher.Core.Services;

public sealed class GameCatalogImportService(
    AppSettings settings,
    MarkdownImportService markdownImportService,
    SteamManifestService steamManifestService,
    ExeScannerService exeScannerService,
    IGameRepository gameRepository,
    IImportRunRepository importRunRepository,
    IAppLogService logService)
{
    public async Task<ImportSummary> ImportMarkdownAsync(
        string markdownPath,
        CancellationToken cancellationToken = default)
    {
        var records = await markdownImportService.ParseAsync(markdownPath, cancellationToken)
            .ConfigureAwait(false);

        return await ImportRecordsAsync("markdown", markdownPath, records, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<ImportSummary> ImportRecordsAsync(
        string sourceType,
        string sourcePath,
        IReadOnlyList<GameImportRecord> records,
        CancellationToken cancellationToken = default)
    {
        var summary = new ImportSummary
        {
            SourcePath = sourcePath
        };

        var runId = await importRunRepository.StartAsync(sourceType, sourcePath, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            await logService.InformationAsync($"Import started: type='{sourceType}', source='{sourcePath}'.", cancellationToken)
                .ConfigureAwait(false);

            var steamEntries = await steamManifestService.LoadByGamePathAsync(settings.ScanRoots, cancellationToken)
                .ConfigureAwait(false);

            summary.TotalCount = records.Count;

            for (var index = 0; index < records.Count; index++)
            {
                var record = records[index];
                try
                {
                    var importResult = await ImportRecordAsync(record, steamEntries, cancellationToken)
                        .ConfigureAwait(false);

                    if (importResult.Created)
                    {
                        summary.CreatedCount++;
                    }
                    else
                    {
                        summary.UpdatedCount++;
                    }

                    summary.SteamMatchedCount += importResult.SteamMatched ? 1 : 0;
                    summary.ExeCandidateCount += importResult.ExeCandidateCount;
                    summary.AutoSelectedExeCount += importResult.AutoSelectedExe ? 1 : 0;
                }
                catch (Exception exception)
                {
                    summary.ErrorCount++;
                    await logService.ErrorAsync(
                            $"Failed to import record '{record.FolderName}' from '{record.RootPath}'.",
                            exception,
                            cancellationToken)
                        .ConfigureAwait(false);
                }

                if ((index + 1) % 25 == 0)
                {
                    await logService.InformationAsync(
                            $"Markdown import progress: {index + 1}/{records.Count}.",
                            cancellationToken)
                        .ConfigureAwait(false);
                }
            }

            await importRunRepository.CompleteAsync(runId, summary, cancellationToken).ConfigureAwait(false);
            await logService.InformationAsync(summary.ToLogMessage(), cancellationToken).ConfigureAwait(false);
            return summary;
        }
        catch
        {
            summary.ErrorCount++;
            await importRunRepository.CompleteAsync(runId, summary, cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<RecordImportResult> ImportRecordAsync(
        GameImportRecord record,
        IReadOnlyDictionary<string, SteamManifestEntry> steamEntries,
        CancellationToken cancellationToken)
    {
        var launchType = LaunchTypes.Unknown;
        string? steamAppId = null;
        string? exePath = null;
        string? workingDirectory = null;
        IReadOnlyList<ExeCandidate> candidates = [];
        var steamMatched = false;
        var autoSelectedExe = false;

        if (steamEntries.TryGetValue(PathNormalizer.NormalizePath(record.FullPath), out var steamEntry))
        {
            launchType = LaunchTypes.Steam;
            steamAppId = steamEntry.AppId;
            steamMatched = true;
        }
        else
        {
            candidates = await exeScannerService.ScanAsync(record, cancellationToken).ConfigureAwait(false);
            var selected = exeScannerService.SelectBest(candidates);
            if (selected is not null)
            {
                launchType = LaunchTypes.Exe;
                exePath = selected.ExePath;
                workingDirectory = Path.GetDirectoryName(selected.ExePath);
                autoSelectedExe = true;
            }
        }

        var game = new GameUpsertModel
        {
            DisplayName = record.DisplayName,
            FolderName = record.FolderName,
            Category = record.Category,
            RootPath = record.RootPath,
            FullPath = record.FullPath,
            NormalizedKey = record.NormalizedKey,
            LaunchType = launchType,
            SteamAppId = steamAppId,
            ExePath = exePath,
            WorkingDirectory = workingDirectory,
            LaunchArguments = null,
            IsRestricted = IsRestrictedCategory(record.Category)
        };

        var result = await gameRepository.UpsertAsync(game, cancellationToken).ConfigureAwait(false);

        if (candidates.Count > 0)
        {
            await gameRepository.ReplaceLaunchCandidatesAsync(result.GameId, candidates, cancellationToken)
                .ConfigureAwait(false);
        }

        return new RecordImportResult(
            result.Created,
            steamMatched,
            candidates.Count,
            autoSelectedExe);
    }

    private bool IsRestrictedCategory(string category)
    {
        return settings.Restricted.CategoryNames.Any(
            restrictedCategory => string.Equals(
                restrictedCategory,
                category,
                StringComparison.OrdinalIgnoreCase));
    }

    private sealed record RecordImportResult(
        bool Created,
        bool SteamMatched,
        int ExeCandidateCount,
        bool AutoSelectedExe);
}
