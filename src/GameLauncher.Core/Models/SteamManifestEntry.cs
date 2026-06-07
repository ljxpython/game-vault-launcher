namespace GameLauncher.Core.Models;

public sealed record SteamManifestEntry(
    string AppId,
    string Name,
    string InstallDir,
    string SteamAppsPath,
    string FullGamePath);

