using System.IO;
using System.Windows;
using GameLauncher.App.Commands;
using GameLauncher.App.Configuration;
using GameLauncher.App.Services;
using GameLauncher.App.ViewModels;
using GameLauncher.Core.Configuration;
using GameLauncher.Core.Database;
using GameLauncher.Core.Importing;
using GameLauncher.Core.Logging;
using GameLauncher.Core.Repositories;
using GameLauncher.Core.Runtime;
using GameLauncher.Core.Services;
using GameLauncher.Data.Database;
using GameLauncher.Data.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace GameLauncher.App;

public partial class App : System.Windows.Application
{
    private ServiceProvider? _serviceProvider;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            var settings = AppConfiguration.LoadOrCreate();

            var services = new ServiceCollection();
            ConfigureServices(services, settings);
            _serviceProvider = services.BuildServiceProvider();

            _serviceProvider.GetRequiredService<IRuntimeDirectoryService>().EnsureCreated();

            var log = _serviceProvider.GetRequiredService<IAppLogService>();
            await log.InformationAsync("Application starting.").ConfigureAwait(true);

            await _serviceProvider.GetRequiredService<IDatabaseInitializer>()
                .InitializeAsync()
                .ConfigureAwait(true);

            await log.InformationAsync("Database initialized.").ConfigureAwait(true);
            await _serviceProvider.GetRequiredService<IRestrictedAccessService>()
                .InitializeAsync()
                .ConfigureAwait(true);

            var commandLineMode = _serviceProvider.GetRequiredService<CommandLineModeService>();
            if (await commandLineMode.TryRunAsync(e.Args).ConfigureAwait(true))
            {
                Shutdown(0);
                return;
            }

            var window = _serviceProvider.GetRequiredService<MainWindow>();
            MainWindow = window;
            window.Show();
        }
        catch (Exception exception)
        {
            WriteStartupError(exception);

            MessageBox.Show(
                exception.Message,
                "GameLauncher startup failed",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection services, AppSettings settings)
    {
        services.AddSingleton(settings);
        services.AddSingleton<IRuntimeDirectoryService, RuntimeDirectoryService>();
        services.AddSingleton<IAppLogService, FileAppLogService>();
        services.AddSingleton<MarkdownImportService>();
        services.AddSingleton<SteamManifestService>();
        services.AddSingleton<ExeScannerService>();
        services.AddSingleton<GameCatalogImportService>();
        services.AddSingleton<IGameLaunchService, GameLaunchService>();
        services.AddSingleton<IGameMaintenanceService, GameMaintenanceService>();
        services.AddSingleton<IGameRootDiscoveryService, GameRootDiscoveryService>();
        services.AddSingleton<IDatabaseBackupService, DatabaseBackupService>();
        services.AddSingleton<PathHealthService>();
        services.AddSingleton<GameIconService>();
        services.AddSingleton<PasswordHashService>();
        services.AddSingleton<SteamInstallationService>();
        services.AddSingleton<IRestrictedAccessService, RestrictedAccessService>();
        services.AddSingleton<SqliteConnectionFactory>();
        services.AddSingleton<IDatabaseInitializer, SqliteDatabaseInitializer>();
        services.AddSingleton<IGameRepository, GameRepository>();
        services.AddSingleton<IImportRunRepository, ImportRunRepository>();
        services.AddSingleton<ILaunchLogRepository, LaunchLogRepository>();
        services.AddSingleton<IRestrictedSettingsRepository, RestrictedSettingsRepository>();
        services.AddSingleton<IExecutableSelectionDialogService, ExecutableSelectionDialogService>();
        services.AddSingleton<IRestrictedAccessDialogService, RestrictedAccessDialogService>();
        services.AddSingleton<IGameEditorDialogService, GameEditorDialogService>();
        services.AddSingleton<IBackupRestoreDialogService, BackupRestoreDialogService>();
        services.AddSingleton<IRootDiscoveryDialogService, RootDiscoveryDialogService>();
        services.AddSingleton<CommandLineModeService>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
    }

    private static void WriteStartupError(Exception exception)
    {
        try
        {
            var logsPath = Path.Combine(AppDefaults.DataRoot, "logs");
            Directory.CreateDirectory(logsPath);
            File.AppendAllText(
                Path.Combine(logsPath, "startup-error.log"),
                $"{DateTimeOffset.Now:O}{Environment.NewLine}{exception}{Environment.NewLine}");
        }
        catch
        {
            // Startup error logging must never throw a second exception.
        }
    }
}
