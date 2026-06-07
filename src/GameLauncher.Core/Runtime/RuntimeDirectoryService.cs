using GameLauncher.Core.Configuration;

namespace GameLauncher.Core.Runtime;

public sealed class RuntimeDirectoryService(AppSettings settings) : IRuntimeDirectoryService
{
    public void EnsureCreated()
    {
        Directory.CreateDirectory(settings.DataRoot);
        Directory.CreateDirectory(settings.CoversPath);
        Directory.CreateDirectory(settings.LogsPath);
        Directory.CreateDirectory(settings.BackupsPath);
        Directory.CreateDirectory(settings.ImportPath);

        var databaseDirectory = Path.GetDirectoryName(settings.DatabasePath);
        if (!string.IsNullOrWhiteSpace(databaseDirectory))
        {
            Directory.CreateDirectory(databaseDirectory);
        }
    }
}

