using System.Text.Json.Serialization;

namespace GameLauncher.Core.Configuration;

public sealed class AppSettings
{
    public string DataRoot { get; set; } = AppDefaults.DataRoot;

    public string DatabasePath { get; set; } = Path.Combine(AppDefaults.DataRoot, AppDefaults.DatabaseFileName);

    public string DefaultMarkdownPath { get; set; } = AppDefaults.DefaultMarkdownPath;

    public List<string> ScanRoots { get; set; } = [.. AppDefaults.ScanRoots];

    public RestrictedOptions Restricted { get; set; } = new();

    public UiOptions Ui { get; set; } = new();

    [JsonIgnore]
    public string SettingsPath => Path.Combine(DataRoot, AppDefaults.SettingsFileName);

    [JsonIgnore]
    public string CoversPath => Path.Combine(DataRoot, "covers");

    [JsonIgnore]
    public string LogsPath => Path.Combine(DataRoot, "logs");

    [JsonIgnore]
    public string BackupsPath => Path.Combine(DataRoot, "backups");

    [JsonIgnore]
    public string ImportPath => Path.Combine(DataRoot, "import");

    public void Normalize()
    {
        if (string.IsNullOrWhiteSpace(DataRoot))
        {
            DataRoot = AppDefaults.DataRoot;
        }

        if (string.IsNullOrWhiteSpace(DatabasePath))
        {
            DatabasePath = Path.Combine(DataRoot, AppDefaults.DatabaseFileName);
        }

        if (string.IsNullOrWhiteSpace(DefaultMarkdownPath))
        {
            DefaultMarkdownPath = AppDefaults.DefaultMarkdownPath;
        }

        if (ScanRoots.Count == 0)
        {
            ScanRoots.AddRange(AppDefaults.ScanRoots);
        }
    }
}

