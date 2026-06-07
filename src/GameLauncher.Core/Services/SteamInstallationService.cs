using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;
using GameLauncher.Core.Models;

namespace GameLauncher.Core.Services;

public sealed class SteamInstallationService
{
    public string? FindSteamExecutable(GameListItem? game = null)
    {
        return EnumerateSteamExecutableCandidates(game)
            .FirstOrDefault(static path => !string.IsNullOrWhiteSpace(path) && File.Exists(path));
    }

    public bool IsSteamProcessRunning()
    {
        try
        {
            return Process.GetProcessesByName("steam").Length > 0;
        }
        catch
        {
            return false;
        }
    }

    public bool IsSteamProtocolRegistered()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            using var classesRoot = Registry.ClassesRoot.OpenSubKey(@"steam\shell\open\command");
            if (classesRoot is not null)
            {
                return true;
            }

            using var currentUser = Registry.CurrentUser.OpenSubKey(@"Software\Classes\steam\shell\open\command");
            return currentUser is not null;
        }
        catch
        {
            return false;
        }
    }

    public string BuildDiagnosticsMessage()
    {
        var steamExe = FindSteamExecutable();
        var processRunning = IsSteamProcessRunning();
        var protocolRegistered = IsSteamProtocolRegistered();

        return $"Steam diagnostics: exe='{steamExe ?? "<not found>"}', " +
               $"processRunning={processRunning}, protocolRegistered={protocolRegistered}.";
    }

    private static IEnumerable<string> EnumerateSteamExecutableCandidates(GameListItem? game)
    {
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        AddManifestLauncherPath(candidates, game);
        AddRegistryCandidates(candidates);
        AddKnownInstallCandidates(candidates);

        return candidates;
    }

    private static void AddManifestLauncherPath(HashSet<string> candidates, GameListItem? game)
    {
        if (game is null
            || string.IsNullOrWhiteSpace(game.SteamAppId)
            || string.IsNullOrWhiteSpace(game.FullPath))
        {
            return;
        }

        try
        {
            var gameDirectory = new DirectoryInfo(game.FullPath);
            var commonDirectory = gameDirectory.Parent;
            var steamAppsDirectory = commonDirectory?.Parent;
            if (steamAppsDirectory is null)
            {
                return;
            }

            var manifestPath = Path.Combine(steamAppsDirectory.FullName, $"appmanifest_{game.SteamAppId}.acf");
            if (!File.Exists(manifestPath))
            {
                return;
            }

            foreach (var line in File.ReadLines(manifestPath))
            {
                var launcherPath = TryReadAcfValue(line, "LauncherPath");
                if (!string.IsNullOrWhiteSpace(launcherPath))
                {
                    AddCandidate(candidates, launcherPath);
                    return;
                }
            }
        }
        catch
        {
            // Manifest LauncherPath is only a best-effort hint.
        }
    }

    private static void AddRegistryCandidates(HashSet<string> candidates)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        AddWindowsRegistryCandidates(candidates, Registry.CurrentUser, @"Software\Valve\Steam");
        AddWindowsRegistryCandidates(candidates, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam");
        AddWindowsRegistryCandidates(candidates, Registry.LocalMachine, @"SOFTWARE\Valve\Steam");
    }

    [SupportedOSPlatform("windows")]
    private static void AddWindowsRegistryCandidates(HashSet<string> candidates, RegistryKey root, string keyPath)
    {
        try
        {
            using var key = root.OpenSubKey(keyPath);
            if (key is null)
            {
                return;
            }

            AddCandidate(candidates, key.GetValue("SteamExe") as string);
            AddSteamPathCandidate(candidates, key.GetValue("SteamPath") as string);
            AddSteamPathCandidate(candidates, key.GetValue("InstallPath") as string);
        }
        catch
        {
            // Registry probing must not break launch.
        }
    }

    private static void AddKnownInstallCandidates(HashSet<string> candidates)
    {
        AddSteamPathCandidate(candidates, Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            "Steam"));
        AddSteamPathCandidate(candidates, Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "Steam"));
    }

    private static void AddSteamPathCandidate(HashSet<string> candidates, string? steamPath)
    {
        if (string.IsNullOrWhiteSpace(steamPath))
        {
            return;
        }

        AddCandidate(candidates, Path.Combine(steamPath, "steam.exe"));
    }

    private static void AddCandidate(HashSet<string> candidates, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        candidates.Add(path.Trim().Trim('"').Replace('/', Path.DirectorySeparatorChar));
    }

    private static string? TryReadAcfValue(string line, string key)
    {
        var trimmed = line.Trim();
        var prefix = $"\"{key}\"";
        if (!trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var start = trimmed.IndexOf('"', prefix.Length);
        if (start < 0)
        {
            return null;
        }

        var end = trimmed.IndexOf('"', start + 1);
        return end > start ? trimmed[(start + 1)..end] : null;
    }
}
