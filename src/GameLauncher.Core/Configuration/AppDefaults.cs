namespace GameLauncher.Core.Configuration;

public static class AppDefaults
{
    private const string DataRootEnvironmentVariable = "GAMEVAULT_DATA_ROOT";

    public static string DataRoot { get; } =
        ResolveDataRoot();

    public const string DatabaseFileName = "games.db";
    public const string SettingsFileName = "appsettings.json";
    public const string DefaultMarkdownPath = "";

    public static IReadOnlyList<string> ScanRoots { get; } = [];

    private static string ResolveDataRoot()
    {
        var overridePath = Environment.GetEnvironmentVariable(DataRootEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            return overridePath;
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GameVaultLauncher");
    }
}
