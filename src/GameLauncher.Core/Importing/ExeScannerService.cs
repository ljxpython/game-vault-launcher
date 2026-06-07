using GameLauncher.Core.Models;
using GameLauncher.Core.Utilities;

namespace GameLauncher.Core.Importing;

public sealed class ExeScannerService
{
    private static readonly string[] ExcludedDirectoryParts =
    [
        "_commonredist",
        "commonredist",
        "directx",
        "vc_redist",
        "vcredist",
        "dotnet",
        "redistributable",
        "redist",
        "support",
        "tools",
        "crashreporter"
    ];

    private static readonly string[] ExcludedFileParts =
    [
        "unins",
        "uninstall",
        "setup",
        "install",
        "installer",
        "redist",
        "vcredist",
        "dxsetup",
        "dotnet",
        "crash",
        "reporter",
        "benchmark",
        "config",
        "settings",
        "launcher_helper"
    ];

    public Task<IReadOnlyList<ExeCandidate>> ScanAsync(
        GameImportRecord record,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() => ScanInternal(record, cancellationToken), cancellationToken);
    }

    public ExeCandidate? SelectBest(IReadOnlyList<ExeCandidate> candidates)
    {
        if (candidates.Count == 0)
        {
            return null;
        }

        var ordered = candidates.OrderByDescending(static candidate => candidate.Score).ToArray();
        var best = ordered[0];
        var secondScore = ordered.Length > 1 ? ordered[1].Score : int.MinValue;

        return best.Score >= 50 && best.Score - secondScore >= 20
            ? best
            : null;
    }

    private static IReadOnlyList<ExeCandidate> ScanInternal(
        GameImportRecord record,
        CancellationToken cancellationToken)
    {
        if (!Directory.Exists(record.FullPath))
        {
            return [];
        }

        var candidates = new List<ExeCandidate>();

        foreach (var exePath in EnumerateExeFiles(record.FullPath, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (ShouldSkip(record.FullPath, exePath))
            {
                continue;
            }

            candidates.Add(Score(record, exePath));
        }

        var ordered = candidates
            .OrderByDescending(static candidate => candidate.Score)
            .ThenBy(static candidate => candidate.FileName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var selected = new ExeScannerService().SelectBest(ordered);
        if (selected is null)
        {
            return ordered;
        }

        return ordered
            .Select(candidate => candidate.ExePath == selected.ExePath
                ? candidate with { IsSelected = true }
                : candidate with { IsSelected = false })
            .ToArray();
    }

    private static IEnumerable<string> EnumerateExeFiles(string rootPath, CancellationToken cancellationToken)
    {
        var pending = new Stack<string>();
        pending.Push(rootPath);

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = pending.Pop();

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(current, "*.exe", SearchOption.TopDirectoryOnly).ToArray();
            }
            catch
            {
                files = [];
            }

            foreach (var file in files)
            {
                yield return file;
            }

            IEnumerable<string> directories;
            try
            {
                directories = Directory.EnumerateDirectories(current).ToArray();
            }
            catch
            {
                directories = [];
            }

            foreach (var directory in directories)
            {
                if (!IsExcludedDirectory(directory))
                {
                    pending.Push(directory);
                }
            }
        }
    }

    private static bool ShouldSkip(string rootPath, string exePath)
    {
        return IsExcludedDirectory(Path.GetDirectoryName(exePath) ?? string.Empty)
            || IsExcludedFile(Path.GetFileNameWithoutExtension(exePath))
            || PathNormalizer.ToRelativePath(rootPath, exePath).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(static part => ExcludedDirectoryParts.Contains(part.ToLowerInvariant()));
    }

    private static bool IsExcludedDirectory(string directoryPath)
    {
        return directoryPath
            .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(static part => ExcludedDirectoryParts.Contains(part.ToLowerInvariant()));
    }

    private static bool IsExcludedFile(string fileNameWithoutExtension)
    {
        var normalized = fileNameWithoutExtension.ToLowerInvariant();
        return ExcludedFileParts.Any(normalized.Contains);
    }

    private static ExeCandidate Score(GameImportRecord record, string exePath)
    {
        var score = 0;
        var reasons = new List<string>();
        var fileName = Path.GetFileName(exePath);
        var stem = Path.GetFileNameWithoutExtension(exePath);
        var normalizedStem = PathNormalizer.NormalizeToken(stem);
        var normalizedFolder = PathNormalizer.NormalizeToken(record.FolderName);
        var normalizedName = PathNormalizer.NormalizeToken(record.DisplayName);
        var relativePath = PathNormalizer.ToRelativePath(record.FullPath, exePath);

        AddIf(
            normalizedStem.Length > 0 && normalizedStem == normalizedFolder,
            50,
            "file name equals folder name");
        AddIf(
            normalizedStem.Length > 0 && normalizedStem == normalizedName,
            50,
            "file name equals display name");
        AddIf(
            normalizedStem.Length > 0 && normalizedFolder.Contains(normalizedStem, StringComparison.OrdinalIgnoreCase),
            20,
            "folder name contains file name");
        AddIf(
            string.Equals(Path.GetDirectoryName(exePath), record.FullPath, StringComparison.OrdinalIgnoreCase),
            30,
            "root directory");
        AddIf(
            relativePath.Contains(@"Binaries\Win64", StringComparison.OrdinalIgnoreCase)
                || relativePath.Contains(@"Binaries/Win64", StringComparison.OrdinalIgnoreCase),
            20,
            "Win64 binaries directory");
        AddIf(
            TryGetLength(exePath) > 5 * 1024 * 1024,
            10,
            "file larger than 5MB");
        AddIf(
            stem.Contains("game", StringComparison.OrdinalIgnoreCase),
            10,
            "contains game");
        AddIf(
            stem.Contains("launcher", StringComparison.OrdinalIgnoreCase),
            5,
            "contains launcher");
        AddIf(
            stem.Contains("server", StringComparison.OrdinalIgnoreCase),
            -20,
            "contains server");
        AddIf(
            stem.Contains("editor", StringComparison.OrdinalIgnoreCase),
            -20,
            "contains editor");
        AddIf(
            stem.Contains("tool", StringComparison.OrdinalIgnoreCase),
            -20,
            "contains tool");
        AddIf(
            TryGetLength(exePath) is > 0 and < 200 * 1024,
            -20,
            "file smaller than 200KB");

        return new ExeCandidate(
            exePath,
            fileName,
            score,
            reasons.Count == 0 ? "no strong signal" : string.Join("; ", reasons),
            IsSelected: false);

        void AddIf(bool condition, int delta, string reason)
        {
            if (!condition)
            {
                return;
            }

            score += delta;
            reasons.Add($"{reason} ({delta:+#;-#;0})");
        }
    }

    private static long TryGetLength(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch
        {
            return 0;
        }
    }
}

