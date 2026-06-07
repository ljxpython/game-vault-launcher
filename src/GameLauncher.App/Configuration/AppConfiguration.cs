using System.Text.Json;
using System.IO;
using GameLauncher.Core.Configuration;
using Microsoft.Extensions.Configuration;

namespace GameLauncher.App.Configuration;

public static class AppConfiguration
{
    public static AppSettings LoadOrCreate()
    {
        var defaultSettings = new AppSettings();
        Directory.CreateDirectory(defaultSettings.DataRoot);

        var settingsPath = Path.Combine(defaultSettings.DataRoot, AppDefaults.SettingsFileName);
        if (!File.Exists(settingsPath))
        {
            var json = JsonSerializer.Serialize(
                defaultSettings,
                new JsonSerializerOptions
                {
                    WriteIndented = true
                });

            File.WriteAllText(settingsPath, json);
        }

        var configuration = new ConfigurationBuilder()
            .AddJsonFile(settingsPath, optional: false, reloadOnChange: true)
            .Build();

        var settings = new AppSettings();
        configuration.Bind(settings);
        settings.Normalize();

        return settings;
    }
}
