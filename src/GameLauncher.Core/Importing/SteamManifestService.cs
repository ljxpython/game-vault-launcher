using System.Text.RegularExpressions;
using GameLauncher.Core.Models;
using GameLauncher.Core.Utilities;

namespace GameLauncher.Core.Importing;

public sealed partial class SteamManifestService
{
    public async Task<IReadOnlyDictionary<string, SteamManifestEntry>> LoadByGamePathAsync(
        IEnumerable<string> scanRoots,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<string, SteamManifestEntry>(StringComparer.OrdinalIgnoreCase);
        var steamAppsPaths = ResolveSteamAppsPaths(scanRoots);

        foreach (var steamAppsPath in steamAppsPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!Directory.Exists(steamAppsPath))
            {
                continue;
            }

            foreach (var manifestPath in Directory.EnumerateFiles(steamAppsPath, "appmanifest_*.acf", SearchOption.TopDirectoryOnly))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var entry = await TryParseAsync(manifestPath, steamAppsPath, cancellationToken).ConfigureAwait(false);
                if (entry is null)
                {
                    continue;
                }

                result[PathNormalizer.NormalizePath(entry.FullGamePath)] = entry;
            }
        }

        return result;
    }

    private static IReadOnlyList<string> ResolveSteamAppsPaths(IEnumerable<string> scanRoots)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in scanRoots)
        {
            var normalized = PathNormalizer.NormalizePath(root);
            if (normalized.EndsWith(@"\STEAMAPPS\COMMON", StringComparison.OrdinalIgnoreCase))
            {
                var parent = Directory.GetParent(root);
                if (parent is not null)
                {
                    paths.Add(parent.FullName);
                }
            }
            else if (normalized.EndsWith(@"\STEAMAPPS", StringComparison.OrdinalIgnoreCase))
            {
                paths.Add(root);
            }
        }

        return paths.ToArray();
    }

    private static async Task<SteamManifestEntry?> TryParseAsync(
        string manifestPath,
        string steamAppsPath,
        CancellationToken cancellationToken)
    {
        string text;
        try
        {
            text = await File.ReadAllTextAsync(manifestPath, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            return null;
        }

        var appId = ReadAcfValue(text, "appid");
        var name = ReadAcfValue(text, "name") ?? string.Empty;
        var installDir = ReadAcfValue(text, "installdir");

        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(installDir))
        {
            return null;
        }

        var fullGamePath = Path.Combine(steamAppsPath, "common", installDir);
        return new SteamManifestEntry(appId, name, installDir, steamAppsPath, fullGamePath);
    }

    private static string? ReadAcfValue(string text, string key)
    {
        var match = AcfValueRegex(key).Match(text);
        return match.Success ? match.Groups["value"].Value : null;
    }

    private static Regex AcfValueRegex(string key)
    {
        return new Regex(
            $"\"{Regex.Escape(key)}\"\\s+\"(?<value>[^\"]*)\"",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);
    }
}

