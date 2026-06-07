using System.Text.RegularExpressions;
using GameLauncher.Core.Models;
using GameLauncher.Core.Utilities;

namespace GameLauncher.Core.Importing;

public sealed partial class MarkdownImportService
{
    public async Task<IReadOnlyList<GameImportRecord>> ParseAsync(
        string markdownPath,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(markdownPath))
        {
            throw new FileNotFoundException("Markdown import source does not exist.", markdownPath);
        }

        var records = new List<GameImportRecord>();
        string? currentRoot = null;
        var inGameTable = false;

        await foreach (var line in ReadLinesAsync(markdownPath, cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var sectionMatch = RootSectionRegex().Match(line);
            if (sectionMatch.Success)
            {
                currentRoot = sectionMatch.Groups["root"].Value.Trim();
                inGameTable = false;
                continue;
            }

            var cells = TryReadTableCells(line);
            if (cells is null)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    inGameTable = false;
                }

                continue;
            }

            if (IsGameTableHeader(cells))
            {
                inGameTable = currentRoot is not null;
                continue;
            }

            if (!inGameTable || IsSeparatorRow(cells))
            {
                continue;
            }

            if (currentRoot is null || cells.Length < 3)
            {
                continue;
            }

            var folderName = cells[0].Trim();
            var displayName = cells[1].Trim();
            var category = cells[2].Trim();

            if (string.IsNullOrWhiteSpace(folderName))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                displayName = folderName;
            }

            if (string.IsNullOrWhiteSpace(category))
            {
                category = "未分类";
            }

            var fullPath = PathNormalizer.Combine(currentRoot, folderName);
            records.Add(new GameImportRecord(
                currentRoot,
                folderName,
                displayName,
                category,
                fullPath,
                PathNormalizer.CreateKey(currentRoot, folderName)));
        }

        return records;
    }

    private static async IAsyncEnumerable<string> ReadLinesAsync(
        string path,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(path);
        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            yield return line;
        }
    }

    private static string[]? TryReadTableCells(string line)
    {
        var trimmed = line.Trim();
        if (!trimmed.StartsWith('|') || !trimmed.EndsWith('|'))
        {
            return null;
        }

        return trimmed
            .Trim('|')
            .Split('|')
            .Select(static cell => cell.Trim())
            .ToArray();
    }

    private static bool IsGameTableHeader(IReadOnlyList<string> cells)
    {
        return cells.Count >= 3
            && cells[0] == "目录名"
            && cells[1] == "推测游戏名"
            && cells[2] == "分类";
    }

    private static bool IsSeparatorRow(IEnumerable<string> cells)
    {
        return cells.All(static cell => cell.Replace(":", string.Empty).Replace("-", string.Empty).Length == 0);
    }

    [GeneratedRegex(@"^##\s+(?<root>.+?)[（(]\d+[）)]\s*$")]
    private static partial Regex RootSectionRegex();
}

