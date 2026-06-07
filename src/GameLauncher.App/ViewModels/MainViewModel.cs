using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using GameLauncher.App.Services;
using GameLauncher.Core.Logging;
using GameLauncher.Core.Models;
using GameLauncher.Core.Repositories;
using GameLauncher.Core.Services;

namespace GameLauncher.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly IGameRepository _gameRepository;
    private readonly IGameLaunchService _gameLaunchService;
    private readonly IGameMaintenanceService _gameMaintenanceService;
    private readonly IGameRootDiscoveryService _gameRootDiscoveryService;
    private readonly IDatabaseBackupService _databaseBackupService;
    private readonly PathHealthService _pathHealthService;
    private readonly GameIconService _gameIconService;
    private readonly IBackupRestoreDialogService _backupRestoreDialogService;
    private readonly IRootDiscoveryDialogService _rootDiscoveryDialogService;
    private readonly IExecutableSelectionDialogService _selectionDialogService;
    private readonly IRestrictedAccessDialogService _restrictedAccessDialogService;
    private readonly IGameEditorDialogService _gameEditorDialogService;
    private readonly IRestrictedAccessService _restrictedAccessService;
    private readonly IAppLogService _logService;
    private readonly AsyncRelayCommand _refreshCommand;
    private readonly RelayCommand _clearFiltersCommand;
    private readonly AsyncRelayCommand _launchSelectedGameCommand;
    private readonly AsyncRelayCommand _launchLocalExecutableCommand;
    private readonly AsyncRelayCommand _openDirectoryCommand;
    private readonly AsyncRelayCommand _toggleRestrictedAccessCommand;
    private readonly AsyncRelayCommand _changeRestrictedPasswordCommand;
    private readonly AsyncRelayCommand _addGameCommand;
    private readonly AsyncRelayCommand _discoverGamesCommand;
    private readonly AsyncRelayCommand _editSelectedGameCommand;
    private readonly AsyncRelayCommand _rescanSelectedGameCommand;
    private readonly AsyncRelayCommand _rescanVisibleGamesCommand;
    private readonly AsyncRelayCommand _backupDatabaseCommand;
    private readonly AsyncRelayCommand _restoreDatabaseCommand;
    private readonly AsyncRelayCommand _deleteSelectedGameCommand;
    private CancellationTokenSource? _reloadCts;
    private bool _isInitialized;
    private bool _suppressReload;
    private bool _isLoading;
    private string _searchText = string.Empty;
    private CategorySelectionItem? _selectedCategory;
    private bool _favoritesOnly;
    private bool _missingLaunchOnly;
    private bool _pathIssuesOnly;
    private string _statusText = "准备就绪";
    private string _summaryText = "尚未加载";
    private int _visibleCount;
    private int _totalCount;
    private GameListItem? _selectedGame;
    private string _detailsHint = "从列表中选择一个游戏查看详情";
    private string _selectedGameHealthSummary = "未选择游戏";
    private string _selectedGameHealthDetails = string.Empty;
    private bool _selectedGameHasHealthIssue;

    public MainViewModel(
        IGameRepository gameRepository,
        IGameLaunchService gameLaunchService,
        IGameMaintenanceService gameMaintenanceService,
        IGameRootDiscoveryService gameRootDiscoveryService,
        IDatabaseBackupService databaseBackupService,
        PathHealthService pathHealthService,
        GameIconService gameIconService,
        IBackupRestoreDialogService backupRestoreDialogService,
        IRootDiscoveryDialogService rootDiscoveryDialogService,
        IExecutableSelectionDialogService selectionDialogService,
        IRestrictedAccessDialogService restrictedAccessDialogService,
        IGameEditorDialogService gameEditorDialogService,
        IRestrictedAccessService restrictedAccessService,
        IAppLogService logService)
    {
        _gameRepository = gameRepository;
        _gameLaunchService = gameLaunchService;
        _gameMaintenanceService = gameMaintenanceService;
        _gameRootDiscoveryService = gameRootDiscoveryService;
        _databaseBackupService = databaseBackupService;
        _pathHealthService = pathHealthService;
        _gameIconService = gameIconService;
        _backupRestoreDialogService = backupRestoreDialogService;
        _rootDiscoveryDialogService = rootDiscoveryDialogService;
        _selectionDialogService = selectionDialogService;
        _restrictedAccessDialogService = restrictedAccessDialogService;
        _gameEditorDialogService = gameEditorDialogService;
        _restrictedAccessService = restrictedAccessService;
        _logService = logService;

        _refreshCommand = new AsyncRelayCommand(() => RefreshAllAsync(CancellationToken.None));
        _clearFiltersCommand = new RelayCommand(ClearFilters);
        _launchSelectedGameCommand = new AsyncRelayCommand(LaunchSelectedGameAsync, CanUseSelectedGame);
        _launchLocalExecutableCommand = new AsyncRelayCommand(LaunchLocalExecutableAsync, CanUseSelectedGame);
        _openDirectoryCommand = new AsyncRelayCommand(OpenSelectedDirectoryAsync, CanUseSelectedGame);
        _toggleRestrictedAccessCommand = new AsyncRelayCommand(ToggleRestrictedAccessAsync, () => !IsLoading);
        _changeRestrictedPasswordCommand = new AsyncRelayCommand(ChangeRestrictedPasswordAsync, () => !IsLoading);
        _addGameCommand = new AsyncRelayCommand(AddGameAsync, () => !IsLoading);
        _discoverGamesCommand = new AsyncRelayCommand(DiscoverGamesAsync, () => !IsLoading);
        _editSelectedGameCommand = new AsyncRelayCommand(EditSelectedGameAsync, CanUseSelectedGame);
        _rescanSelectedGameCommand = new AsyncRelayCommand(RescanSelectedGameAsync, CanUseSelectedGame);
        _rescanVisibleGamesCommand = new AsyncRelayCommand(RescanVisibleGamesAsync, CanRescanVisibleGames);
        _backupDatabaseCommand = new AsyncRelayCommand(BackupDatabaseAsync, () => !IsLoading);
        _restoreDatabaseCommand = new AsyncRelayCommand(RestoreDatabaseAsync, () => !IsLoading);
        _deleteSelectedGameCommand = new AsyncRelayCommand(DeleteSelectedGameAsync, CanUseSelectedGame);

        Categories = new ObservableCollection<CategorySelectionItem>();
        Games = new ObservableCollection<GameListItem>();

        _restrictedAccessService.AccessStateChanged += OnRestrictedAccessStateChanged;
    }

    public ObservableCollection<CategorySelectionItem> Categories { get; }

    public ObservableCollection<GameListItem> Games { get; }

    public AsyncRelayCommand RefreshCommand => _refreshCommand;

    public RelayCommand ClearFiltersCommand => _clearFiltersCommand;

    public AsyncRelayCommand LaunchSelectedGameCommand => _launchSelectedGameCommand;

    public AsyncRelayCommand LaunchLocalExecutableCommand => _launchLocalExecutableCommand;

    public AsyncRelayCommand OpenDirectoryCommand => _openDirectoryCommand;

    public AsyncRelayCommand ToggleRestrictedAccessCommand => _toggleRestrictedAccessCommand;

    public AsyncRelayCommand ChangeRestrictedPasswordCommand => _changeRestrictedPasswordCommand;

    public AsyncRelayCommand AddGameCommand => _addGameCommand;

    public AsyncRelayCommand DiscoverGamesCommand => _discoverGamesCommand;

    public AsyncRelayCommand EditSelectedGameCommand => _editSelectedGameCommand;

    public AsyncRelayCommand RescanSelectedGameCommand => _rescanSelectedGameCommand;

    public AsyncRelayCommand RescanVisibleGamesCommand => _rescanVisibleGamesCommand;

    public AsyncRelayCommand BackupDatabaseCommand => _backupDatabaseCommand;

    public AsyncRelayCommand RestoreDatabaseCommand => _restoreDatabaseCommand;

    public AsyncRelayCommand DeleteSelectedGameCommand => _deleteSelectedGameCommand;

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (!SetProperty(ref _isLoading, value))
            {
                return;
            }

            RaiseCommandState();
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (!SetProperty(ref _searchText, value))
            {
                return;
            }

            ScheduleReload();
            OnPropertyChanged(nameof(ActiveFiltersText));
        }
    }

    public CategorySelectionItem? SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (!SetProperty(ref _selectedCategory, value))
            {
                return;
            }

            ScheduleReload();
            OnPropertyChanged(nameof(ActiveFiltersText));
        }
    }

    public bool FavoritesOnly
    {
        get => _favoritesOnly;
        set
        {
            if (!SetProperty(ref _favoritesOnly, value))
            {
                return;
            }

            ScheduleReload();
            OnPropertyChanged(nameof(ActiveFiltersText));
        }
    }

    public bool MissingLaunchOnly
    {
        get => _missingLaunchOnly;
        set
        {
            if (!SetProperty(ref _missingLaunchOnly, value))
            {
                return;
            }

            ScheduleReload();
            OnPropertyChanged(nameof(ActiveFiltersText));
        }
    }

    public bool PathIssuesOnly
    {
        get => _pathIssuesOnly;
        set
        {
            if (!SetProperty(ref _pathIssuesOnly, value))
            {
                return;
            }

            ScheduleReload();
            OnPropertyChanged(nameof(ActiveFiltersText));
            OnPropertyChanged(nameof(MaintenanceViewText));
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

    public int VisibleCount
    {
        get => _visibleCount;
        private set => SetProperty(ref _visibleCount, value);
    }

    public int TotalCount
    {
        get => _totalCount;
        private set => SetProperty(ref _totalCount, value);
    }

    public GameListItem? SelectedGame
    {
        get => _selectedGame;
        set
        {
            if (!SetProperty(ref _selectedGame, value))
            {
                return;
            }

            DetailsHint = value is null ? "从列表中选择一个游戏查看详情" : string.Empty;
            UpdateSelectedGameHealth(value);
            RaiseCommandState();
        }
    }

    public string DetailsHint
    {
        get => _detailsHint;
        private set => SetProperty(ref _detailsHint, value);
    }

    public string SelectedGameHealthSummary
    {
        get => _selectedGameHealthSummary;
        private set => SetProperty(ref _selectedGameHealthSummary, value);
    }

    public string SelectedGameHealthDetails
    {
        get => _selectedGameHealthDetails;
        private set => SetProperty(ref _selectedGameHealthDetails, value);
    }

    public bool SelectedGameHasHealthIssue
    {
        get => _selectedGameHasHealthIssue;
        private set => SetProperty(ref _selectedGameHasHealthIssue, value);
    }

    public string RestrictedAccessStatusText =>
        _restrictedAccessService.IsUnlocked
            ? "访问控制：已解锁"
            : _restrictedAccessService.HasPasswordConfigured
                ? "访问控制：已锁定"
                : "访问控制：未设置密码";

    public string RestrictedAccessButtonText =>
        _restrictedAccessService.IsUnlocked
            ? "锁定"
            : _restrictedAccessService.HasPasswordConfigured
                ? "解锁"
                : "设置密码";

    public string RestrictedPasswordButtonText =>
        _restrictedAccessService.HasPasswordConfigured ? "修改密码" : "设置密码";

    public string RestrictedAccessHintText =>
        _restrictedAccessService.IsUnlocked
            ? "当前显示全部分类"
            : "当前已隐藏受限分类";

    public string MaintenanceViewText =>
        PathIssuesOnly
            ? "当前维护视图：路径异常"
            : "当前维护视图：标准列表";

    public string ActiveFiltersText
    {
        get
        {
            var parts = new List<string>
            {
                string.IsNullOrWhiteSpace(SearchText) ? "搜索：全部" : $"搜索：{SearchText.Trim()}",
                SelectedCategory?.IsAll == true || SelectedCategory is null
                    ? "分类：全部"
                    : $"分类：{SelectedCategory.DisplayName}"
            };

            if (FavoritesOnly)
            {
                parts.Add("收藏：仅收藏");
            }

            if (MissingLaunchOnly)
            {
                parts.Add("启动：未配置");
            }

            if (PathIssuesOnly)
            {
                parts.Add("维护：仅路径异常");
            }

            return string.Join(" | ", parts);
        }
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        _isInitialized = true;
        await RefreshAllAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task RefreshAllAsync(CancellationToken cancellationToken)
    {
        try
        {
            await RefreshCatalogContextAsync(cancellationToken).ConfigureAwait(false);
            await LoadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Refreshing main view failed.", exception, cancellationToken)
                .ConfigureAwait(false);
            await ExecuteOnUiAsync(() => StatusText = "刷新失败，请查看日志").ConfigureAwait(false);
        }
    }

    private async Task RefreshCatalogContextAsync(CancellationToken cancellationToken)
    {
        var includeRestricted = _restrictedAccessService.IsUnlocked;
        var stats = await _gameRepository.GetStatsAsync(includeRestricted, cancellationToken).ConfigureAwait(false);
        var categories = await _gameRepository.GetCategoriesAsync(includeRestricted, cancellationToken).ConfigureAwait(false);
        var previousCategory = SelectedCategory is { IsAll: false } ? SelectedCategory.CategoryName : null;

        await ExecuteOnUiAsync(() =>
        {
            _suppressReload = true;
            try
            {
                TotalCount = stats.GameCount;
                SummaryText = BuildSummaryText(stats, includeRestricted);
                StatusText = "正在加载分类和游戏列表...";

                Categories.Clear();
                Categories.Add(new CategorySelectionItem($"全部 ({stats.GameCount})", null, stats.GameCount, true));
                foreach (var category in categories)
                {
                    Categories.Add(new CategorySelectionItem($"{category.Name} ({category.Count})", category.Name, category.Count));
                }

                SelectedCategory = previousCategory is null
                    ? Categories.FirstOrDefault()
                    : Categories.FirstOrDefault(item => string.Equals(item.CategoryName, previousCategory, StringComparison.OrdinalIgnoreCase))
                        ?? Categories.FirstOrDefault();
            }
            finally
            {
                _suppressReload = false;
            }
        }).ConfigureAwait(false);
    }

    private async Task LoadAsync()
    {
        await LoadAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private async Task LoadAsync(CancellationToken cancellationToken, bool cancelExisting = true)
    {
        if (_suppressReload)
        {
            return;
        }

        if (cancelExisting)
        {
            _reloadCts?.Cancel();
            _reloadCts?.Dispose();
            _reloadCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        }

        _reloadCts ??= CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = _reloadCts.Token;

        try
        {
            await ExecuteOnUiAsync(() =>
            {
                IsLoading = true;
                StatusText = "正在查询游戏列表...";
            }).ConfigureAwait(false);

            var criteria = new GameSearchCriteria
            {
                SearchText = SearchText,
                Category = SelectedCategory is { IsAll: false } ? SelectedCategory.CategoryName : null,
                FavoritesOnly = FavoritesOnly,
                MissingLaunchOnly = MissingLaunchOnly,
                IncludeRestricted = _restrictedAccessService.IsUnlocked
            };

            var results = await _gameRepository.SearchAsync(criteria, token).ConfigureAwait(false);
            if (PathIssuesOnly)
            {
                results = results
                    .Where(item => _pathHealthService.Evaluate(item).HasIssue)
                    .ToArray();
            }

            results = await _gameIconService.AttachIconsAsync(results, token).ConfigureAwait(false);

            await ExecuteOnUiAsync(() =>
            {
                var selectedGameId = SelectedGame?.Id;

                Games.Clear();
                foreach (var item in results)
                {
                    Games.Add(item);
                }

                VisibleCount = Games.Count;
                SelectedGame = selectedGameId.HasValue
                    ? Games.FirstOrDefault(game => game.Id == selectedGameId.Value)
                    : Games.FirstOrDefault();

                DetailsHint = SelectedGame is null ? "当前筛选没有结果" : string.Empty;
                StatusText = $"{VisibleCount} / {TotalCount} 条可见";
                RaiseCommandState();
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Reloading game list failed.", exception, cancellationToken).ConfigureAwait(false);
            await ExecuteOnUiAsync(() => StatusText = "加载失败，请查看日志").ConfigureAwait(false);
        }
        finally
        {
            await ExecuteOnUiAsync(() => IsLoading = false).ConfigureAwait(false);
        }
    }

    private async Task ToggleRestrictedAccessAsync()
    {
        try
        {
            if (_restrictedAccessService.IsUnlocked)
            {
                _restrictedAccessService.Lock();
                await ExecuteOnUiAsync(() => StatusText = "受限分类已锁定").ConfigureAwait(false);
                return;
            }

            var unlocked = await EnsureRestrictedAccessAsync().ConfigureAwait(false);
            await ExecuteOnUiAsync(() =>
            {
                StatusText = unlocked
                    ? "受限分类已解锁"
                    : _restrictedAccessService.HasPasswordConfigured
                        ? "受限分类保持锁定"
                        : "受限分类尚未启用访问密码";
            }).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Toggling restricted access failed.", exception).ConfigureAwait(false);
            await ShowMessageAsync("访问控制操作失败，请查看日志。", "GameLauncher").ConfigureAwait(false);
        }
    }

    private async Task ChangeRestrictedPasswordAsync()
    {
        try
        {
            if (!_restrictedAccessService.HasPasswordConfigured)
            {
                var initialPassword = await _restrictedAccessDialogService.ShowSetPasswordAsync().ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(initialPassword))
                {
                    await ExecuteOnUiAsync(() => StatusText = "已取消设置访问密码").ConfigureAwait(false);
                    return;
                }

                await _restrictedAccessService.SetPasswordAsync(initialPassword).ConfigureAwait(false);
                await ExecuteOnUiAsync(() => StatusText = "访问密码已设置").ConfigureAwait(false);
                return;
            }

            var currentPassword = await _restrictedAccessDialogService.ShowCurrentPasswordAsync().ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(currentPassword))
            {
                await ExecuteOnUiAsync(() => StatusText = "已取消修改访问密码").ConfigureAwait(false);
                return;
            }

            var verified = await _restrictedAccessService.UnlockAsync(currentPassword).ConfigureAwait(false);
            if (!verified)
            {
                await ExecuteOnUiAsync(() => StatusText = "访问密码未修改").ConfigureAwait(false);
                await ShowMessageAsync("当前密码错误，请重试。", "修改访问密码").ConfigureAwait(false);
                return;
            }

            var newPassword = await _restrictedAccessDialogService.ShowSetPasswordAsync().ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(newPassword))
            {
                await ExecuteOnUiAsync(() => StatusText = "已取消修改访问密码").ConfigureAwait(false);
                return;
            }

            await _restrictedAccessService.SetPasswordAsync(newPassword).ConfigureAwait(false);
            await ExecuteOnUiAsync(() => StatusText = "访问密码已修改").ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Changing restricted access password failed.", exception).ConfigureAwait(false);
            await ShowMessageAsync("修改访问密码失败，请查看日志。", "修改访问密码").ConfigureAwait(false);
        }
    }

    private async Task AddGameAsync()
    {
        try
        {
            var input = await _gameEditorDialogService
                .ShowCreateAsync(BuildCategoryOptions())
                .ConfigureAwait(false);
            if (input is null)
            {
                return;
            }

            var result = await _gameMaintenanceService.CreateAsync(input).ConfigureAwait(false);
            await RefreshAndSelectGameAsync(result.GameId).ConfigureAwait(false);
            await ApplyMaintenanceStatusAsync(result).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Creating manual game failed.", exception).ConfigureAwait(false);
            await ShowMessageAsync(exception.Message, "新增游戏失败").ConfigureAwait(false);
        }
    }

    private async Task DiscoverGamesAsync()
    {
        try
        {
            await ExecuteOnUiAsync(() => StatusText = "正在分析扫描根目录...").ConfigureAwait(false);

            var summaries = await _gameRootDiscoveryService.GetRootSummariesAsync().ConfigureAwait(false);
            if (summaries.Count == 0)
            {
                await ShowMessageAsync("当前没有配置扫描根目录，无法执行自动发现。", "自动发现").ConfigureAwait(false);
                return;
            }

            var selection = await _rootDiscoveryDialogService
                .ShowAsync(summaries, BuildDiscoveryCategoryOptions())
                .ConfigureAwait(false);
            if (selection is null)
            {
                await ExecuteOnUiAsync(() => StatusText = "已取消自动发现").ConfigureAwait(false);
                return;
            }

            await ExecuteOnUiAsync(() => StatusText = $"正在导入 {selection.RootPath} 下的新发现目录...").ConfigureAwait(false);
            var result = await _gameRootDiscoveryService
                .ImportRootAsync(selection.RootPath, selection.Category)
                .ConfigureAwait(false);
            await RefreshAllAsync(CancellationToken.None).ConfigureAwait(false);
            await ExecuteOnUiAsync(() => StatusText = result.Message).ConfigureAwait(false);
            await ShowMessageAsync(result.Message, "自动发现").ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Running root discovery import failed.", exception).ConfigureAwait(false);
            await ShowMessageAsync(exception.Message, "自动发现失败").ConfigureAwait(false);
        }
    }

    private async Task EditSelectedGameAsync()
    {
        var game = SelectedGame;
        if (game is null)
        {
            return;
        }

        try
        {
            var input = await _gameEditorDialogService
                .ShowEditAsync(game, BuildCategoryOptions())
                .ConfigureAwait(false);
            if (input is null)
            {
                return;
            }

            var result = await _gameMaintenanceService.UpdateAsync(game.Id, input).ConfigureAwait(false);
            await RefreshAndSelectGameAsync(result.GameId).ConfigureAwait(false);
            await ApplyMaintenanceStatusAsync(result).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Editing game failed.", exception).ConfigureAwait(false);
            await ShowMessageAsync(exception.Message, "编辑游戏失败").ConfigureAwait(false);
        }
    }

    private async Task RescanSelectedGameAsync()
    {
        var game = SelectedGame;
        if (game is null)
        {
            return;
        }

        try
        {
            await ExecuteOnUiAsync(() => StatusText = $"正在重扫 {game.DisplayName} 的启动配置...").ConfigureAwait(false);
            var result = await _gameMaintenanceService.RescanAsync(game.Id).ConfigureAwait(false);
            await RefreshAndSelectGameAsync(result.GameId).ConfigureAwait(false);
            await ApplyMaintenanceStatusAsync(result).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Rescanning game launch targets failed.", exception).ConfigureAwait(false);
            await ShowMessageAsync(exception.Message, "重扫失败").ConfigureAwait(false);
        }
    }

    private async Task RescanVisibleGamesAsync()
    {
        if (Games.Count == 0)
        {
            return;
        }

        var confirmed = await ShowConfirmationAsync(
                $"将重扫当前列表中的 {Games.Count} 个游戏启动配置。该操作不会删除游戏文件。",
                "批量重扫",
                MessageBoxImage.Question)
            .ConfigureAwait(false);
        if (!confirmed)
        {
            return;
        }

        try
        {
            await ExecuteOnUiAsync(() => StatusText = $"正在批量重扫 {Games.Count} 个游戏...").ConfigureAwait(false);
            var gameIds = Games.Select(static game => game.Id).ToArray();
            var result = await _gameMaintenanceService.RescanManyAsync(gameIds).ConfigureAwait(false);
            await RefreshAllAsync(CancellationToken.None).ConfigureAwait(false);
            await ExecuteOnUiAsync(() => StatusText = result.Message).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Batch rescanning visible games failed.", exception).ConfigureAwait(false);
            await ShowMessageAsync(exception.Message, "批量重扫失败").ConfigureAwait(false);
        }
    }

    private async Task BackupDatabaseAsync()
    {
        try
        {
            await ExecuteOnUiAsync(() => StatusText = "正在创建数据库备份...").ConfigureAwait(false);
            var result = await _databaseBackupService.CreateBackupAsync("manual").ConfigureAwait(false);
            await ExecuteOnUiAsync(() => StatusText = result.Message).ConfigureAwait(false);
            await ShowMessageAsync(result.Message, "数据库备份").ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Creating database backup failed.", exception).ConfigureAwait(false);
            await ShowMessageAsync(exception.Message, "数据库备份失败").ConfigureAwait(false);
        }
    }

    private async Task RestoreDatabaseAsync()
    {
        try
        {
            var backups = await _databaseBackupService.ListBackupsAsync().ConfigureAwait(false);
            if (backups.Count == 0)
            {
                await ShowMessageAsync("当前还没有可恢复的数据库备份。", "恢复数据库").ConfigureAwait(false);
                return;
            }

            var selectedBackupPath = await _backupRestoreDialogService.ShowAsync(backups).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(selectedBackupPath))
            {
                return;
            }

            var confirmed = await ShowConfirmationAsync(
                    $"确认使用备份《{Path.GetFileName(selectedBackupPath)}》覆盖当前数据库吗？\n\n恢复前会自动创建一份安全备份，恢复不会删除磁盘上的游戏目录或安装文件。",
                    "恢复数据库",
                    MessageBoxImage.Warning)
                .ConfigureAwait(false);
            if (!confirmed)
            {
                return;
            }

            await ExecuteOnUiAsync(() => StatusText = "正在恢复数据库备份...").ConfigureAwait(false);
            var result = await _databaseBackupService.RestoreBackupAsync(selectedBackupPath).ConfigureAwait(false);
            await RefreshAllAsync(CancellationToken.None).ConfigureAwait(false);
            await ExecuteOnUiAsync(() => StatusText = result.Message).ConfigureAwait(false);
            await ShowMessageAsync(result.Message, "恢复数据库").ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Restoring database backup failed.", exception).ConfigureAwait(false);
            await ShowMessageAsync(exception.Message, "恢复数据库失败").ConfigureAwait(false);
        }
    }

    private async Task DeleteSelectedGameAsync()
    {
        var game = SelectedGame;
        if (game is null)
        {
            return;
        }

        var confirmed = await ShowConfirmationAsync(
                $"确认删除《{game.DisplayName}》的数据库记录吗？\n\n该操作只删除应用中的记录，不会删除磁盘上的游戏目录或 Steam 游戏文件。",
                "删除记录",
                MessageBoxImage.Warning)
            .ConfigureAwait(false);
        if (!confirmed)
        {
            return;
        }

        try
        {
            var result = await _gameMaintenanceService.DeleteAsync(game.Id).ConfigureAwait(false);
            await RefreshCatalogContextAsync(CancellationToken.None).ConfigureAwait(false);
            await LoadAsync(CancellationToken.None).ConfigureAwait(false);
            await ExecuteOnUiAsync(() => StatusText = result.Message).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Deleting game record failed.", exception).ConfigureAwait(false);
            await ShowMessageAsync(exception.Message, "删除记录失败").ConfigureAwait(false);
        }
    }

    private async Task LaunchSelectedGameAsync()
    {
        var game = SelectedGame;
        if (game is null)
        {
            return;
        }

        await ExecuteOnUiAsync(() =>
        {
            StatusText = $"正在启动 {game.DisplayName}...";
            DetailsHint = string.Empty;
        }).ConfigureAwait(false);

        try
        {
            var result = await ExecuteRestrictedLaunchAsync(() => _gameLaunchService.LaunchAsync(game))
                .ConfigureAwait(false);

            if (result.Code == LaunchResultCode.NeedsExecutableSelection && result.LaunchCandidates.Count > 0)
            {
                var selectedCandidate = await _selectionDialogService.ShowAsync(game, result.LaunchCandidates).ConfigureAwait(false);
                if (selectedCandidate is null)
                {
                    await ExecuteOnUiAsync(() => StatusText = "已取消选择启动程序").ConfigureAwait(false);
                    return;
                }

                result = await ExecuteRestrictedLaunchAsync(
                        () => _gameLaunchService.LaunchSelectedExecutableAsync(game, result.LaunchCandidates, selectedCandidate))
                    .ConfigureAwait(false);
            }

            await ExecuteOnUiAsync(() => StatusText = result.Message).ConfigureAwait(false);
            if (result.Success)
            {
                ScheduleReload();
            }
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Launching game failed.", exception).ConfigureAwait(false);
            await ExecuteOnUiAsync(() => StatusText = "启动失败，请查看日志").ConfigureAwait(false);
        }
    }

    private async Task LaunchLocalExecutableAsync()
    {
        var game = SelectedGame;
        if (game is null)
        {
            return;
        }

        await ExecuteOnUiAsync(() =>
        {
            StatusText = $"正在本地启动 {game.DisplayName}...";
            DetailsHint = string.Empty;
        }).ConfigureAwait(false);

        try
        {
            var result = await ExecuteRestrictedLaunchAsync(() => _gameLaunchService.LaunchLocalExecutableAsync(game))
                .ConfigureAwait(false);

            if (result.Code == LaunchResultCode.NeedsExecutableSelection && result.LaunchCandidates.Count > 0)
            {
                var selectedCandidate = await _selectionDialogService.ShowAsync(game, result.LaunchCandidates).ConfigureAwait(false);
                if (selectedCandidate is null)
                {
                    await ExecuteOnUiAsync(() => StatusText = "已取消选择本地启动程序").ConfigureAwait(false);
                    return;
                }

                result = await ExecuteRestrictedLaunchAsync(
                        () => _gameLaunchService.LaunchSelectedLocalExecutableAsync(game, result.LaunchCandidates, selectedCandidate))
                    .ConfigureAwait(false);
            }

            await ExecuteOnUiAsync(() => StatusText = result.Message).ConfigureAwait(false);
            if (result.Success)
            {
                ScheduleReload();
            }
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Launching local executable failed.", exception).ConfigureAwait(false);
            await ExecuteOnUiAsync(() => StatusText = "本地启动失败，请查看日志").ConfigureAwait(false);
        }
    }

    private async Task OpenSelectedDirectoryAsync()
    {
        var game = SelectedGame;
        if (game is null)
        {
            return;
        }

        await ExecuteOnUiAsync(() => StatusText = $"正在打开 {game.DisplayName} 目录...").ConfigureAwait(false);

        try
        {
            var result = await ExecuteRestrictedLaunchAsync(() => _gameLaunchService.OpenDirectoryAsync(game))
                .ConfigureAwait(false);
            await ExecuteOnUiAsync(() => StatusText = result.Message).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await _logService.ErrorAsync("Opening game directory failed.", exception).ConfigureAwait(false);
            await ExecuteOnUiAsync(() => StatusText = "打开目录失败，请查看日志").ConfigureAwait(false);
        }
    }

    private async Task<GameLaunchResult> ExecuteRestrictedLaunchAsync(Func<Task<GameLaunchResult>> action)
    {
        var result = await action().ConfigureAwait(false);
        if (result.Code != LaunchResultCode.BlockedRestricted)
        {
            return result;
        }

        var unlocked = await EnsureRestrictedAccessAsync().ConfigureAwait(false);
        if (!unlocked)
        {
            return result;
        }

        return await action().ConfigureAwait(false);
    }

    private async Task<bool> EnsureRestrictedAccessAsync()
    {
        if (_restrictedAccessService.IsUnlocked)
        {
            _restrictedAccessService.Touch();
            return true;
        }

        if (!_restrictedAccessService.HasPasswordConfigured)
        {
            var newPassword = await _restrictedAccessDialogService.ShowSetPasswordAsync().ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(newPassword))
            {
                return false;
            }

            await _restrictedAccessService.SetPasswordAsync(newPassword).ConfigureAwait(false);
            return true;
        }

        var password = await _restrictedAccessDialogService.ShowUnlockAsync().ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(password))
        {
            return false;
        }

        var unlocked = await _restrictedAccessService.UnlockAsync(password).ConfigureAwait(false);
        if (!unlocked)
        {
            await ShowMessageAsync("密码错误，请重试。", "访问控制").ConfigureAwait(false);
        }

        return unlocked;
    }

    private void ScheduleReload()
    {
        if (!_isInitialized || _suppressReload)
        {
            return;
        }

        _reloadCts?.Cancel();
        _reloadCts?.Dispose();
        _reloadCts = new CancellationTokenSource();
        var token = _reloadCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(180, token).ConfigureAwait(false);
                await LoadAsync(token, cancelExisting: false).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }, token);
    }

    private void ClearFilters()
    {
        _suppressReload = true;
        try
        {
            SearchText = string.Empty;
            FavoritesOnly = false;
            MissingLaunchOnly = false;
            PathIssuesOnly = false;
            SelectedCategory = Categories.FirstOrDefault();
        }
        finally
        {
            _suppressReload = false;
        }

        ScheduleReload();
    }

    private bool CanUseSelectedGame()
    {
        return SelectedGame is not null && !IsLoading;
    }

    private bool CanRescanVisibleGames()
    {
        return Games.Count > 0 && !IsLoading;
    }

    private void RaiseCommandState()
    {
        _launchSelectedGameCommand.RaiseCanExecuteChanged();
        _launchLocalExecutableCommand.RaiseCanExecuteChanged();
        _openDirectoryCommand.RaiseCanExecuteChanged();
        _toggleRestrictedAccessCommand.RaiseCanExecuteChanged();
        _changeRestrictedPasswordCommand.RaiseCanExecuteChanged();
        _addGameCommand.RaiseCanExecuteChanged();
        _discoverGamesCommand.RaiseCanExecuteChanged();
        _editSelectedGameCommand.RaiseCanExecuteChanged();
        _rescanSelectedGameCommand.RaiseCanExecuteChanged();
        _rescanVisibleGamesCommand.RaiseCanExecuteChanged();
        _backupDatabaseCommand.RaiseCanExecuteChanged();
        _restoreDatabaseCommand.RaiseCanExecuteChanged();
        _deleteSelectedGameCommand.RaiseCanExecuteChanged();
    }

    private void OnRestrictedAccessStateChanged(object? sender, RestrictedAccessChangedEventArgs eventArgs)
    {
        _ = HandleRestrictedAccessStateChangedAsync(eventArgs);
    }

    private async Task HandleRestrictedAccessStateChangedAsync(RestrictedAccessChangedEventArgs eventArgs)
    {
        await ExecuteOnUiAsync(() =>
        {
            OnPropertyChanged(nameof(RestrictedAccessStatusText));
            OnPropertyChanged(nameof(RestrictedAccessButtonText));
            OnPropertyChanged(nameof(RestrictedPasswordButtonText));
            OnPropertyChanged(nameof(RestrictedAccessHintText));
        }).ConfigureAwait(false);

        if (!_isInitialized)
        {
            return;
        }

        await RefreshCatalogContextAsync(CancellationToken.None).ConfigureAwait(false);
        await LoadAsync(CancellationToken.None).ConfigureAwait(false);
        await ExecuteOnUiAsync(() =>
        {
            StatusText = eventArgs.IsUnlocked
                ? "受限分类已解锁"
                : eventArgs.WasAutoLocked
                    ? "受限分类已自动锁定"
                    : "受限分类已锁定";
        }).ConfigureAwait(false);
    }

    private void UpdateSelectedGameHealth(GameListItem? game)
    {
        var health = _pathHealthService.Evaluate(game);
        SelectedGameHealthSummary = health.Summary;
        SelectedGameHealthDetails = health.Details;
        SelectedGameHasHealthIssue = health.HasIssue;
    }

    private IReadOnlyList<string> BuildCategoryOptions()
    {
        var categories = Categories
            .Where(static item => !item.IsAll && !string.IsNullOrWhiteSpace(item.CategoryName))
            .Select(static item => item.CategoryName!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static item => item, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (SelectedGame is not null && !categories.Contains(SelectedGame.Category, StringComparer.OrdinalIgnoreCase))
        {
            categories.Add(SelectedGame.Category);
        }

        return categories;
    }

    private IReadOnlyList<string> BuildDiscoveryCategoryOptions()
    {
        var categories = BuildCategoryOptions().ToList();

        if (!categories.Contains("待整理", StringComparer.OrdinalIgnoreCase))
        {
            categories.Insert(0, "待整理");
        }

        if (!categories.Contains("未分类", StringComparer.OrdinalIgnoreCase))
        {
            categories.Add("未分类");
        }

        return categories;
    }

    private async Task RefreshAndSelectGameAsync(long gameId)
    {
        await RefreshCatalogContextAsync(CancellationToken.None).ConfigureAwait(false);
        await LoadAsync(CancellationToken.None).ConfigureAwait(false);
        await ExecuteOnUiAsync(() =>
        {
            SelectedGame = Games.FirstOrDefault(game => game.Id == gameId);
        }).ConfigureAwait(false);
    }

    private async Task ApplyMaintenanceStatusAsync(GameMaintenanceResult result)
    {
        await ExecuteOnUiAsync(() =>
        {
            StatusText = SelectedGame?.Id == result.GameId
                ? result.Message
                : $"{result.Message} 当前锁定状态或筛选条件下该条目不可见。";
        }).ConfigureAwait(false);
    }

    private static string BuildSummaryText(CatalogStats stats, bool includeRestricted)
    {
        return includeRestricted
            ? $"总计 {stats.GameCount} 条 | Steam {stats.SteamGameCount} 条 | 本地 exe {stats.ExeGameCount} 条 | 受限内容已解锁"
            : $"当前可见 {stats.GameCount} 条 | Steam {stats.SteamGameCount} 条 | 本地 exe {stats.ExeGameCount} 条";
    }

    private static Task ExecuteOnUiAsync(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
            return Task.CompletedTask;
        }

        return dispatcher.InvokeAsync(action).Task;
    }

    private static Task ShowMessageAsync(string message, string title)
    {
        return ExecuteOnUiAsync(() =>
            MessageBox.Show(
                message,
                title,
                MessageBoxButton.OK,
                MessageBoxImage.Information));
    }

    private static Task<bool> ShowConfirmationAsync(string message, string title, MessageBoxImage image)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            return Task.FromResult(
                MessageBox.Show(
                    message,
                    title,
                    MessageBoxButton.YesNo,
                    image) == MessageBoxResult.Yes);
        }

        return dispatcher.InvokeAsync(() =>
            MessageBox.Show(
                message,
                title,
                MessageBoxButton.YesNo,
                image) == MessageBoxResult.Yes).Task;
    }
}
