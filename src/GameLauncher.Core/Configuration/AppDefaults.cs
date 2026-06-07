namespace GameLauncher.Core.Configuration;

public static class AppDefaults
{
    public static string DataRoot { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GameVaultLauncher");

    public const string DatabaseFileName = "games.db";
    public const string SettingsFileName = "appsettings.json";
    public const string DefaultMarkdownPath = "";

    public static IReadOnlyList<string> ScanRoots { get; } = [];
}
