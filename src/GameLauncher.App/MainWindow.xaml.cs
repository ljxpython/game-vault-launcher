using System.Windows;
using System.Windows.Input;
using GameLauncher.App.ViewModels;
using GameLauncher.Core.Services;

namespace GameLauncher.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly IRestrictedAccessService _restrictedAccessService;

    public MainWindow(MainViewModel viewModel, IRestrictedAccessService restrictedAccessService)
    {
        InitializeComponent();

        _viewModel = viewModel;
        _restrictedAccessService = restrictedAccessService;
        DataContext = _viewModel;

        Loaded += OnLoaded;
        PreviewMouseDown += OnUserActivity;
        PreviewKeyDown += OnUserActivity;
        Activated += OnWindowActivated;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await _viewModel.InitializeAsync().ConfigureAwait(true);
    }

    private void OnGameListDoubleClick(object sender, MouseButtonEventArgs e)
    {
        _restrictedAccessService.Touch();

        if (_viewModel.LaunchSelectedGameCommand.CanExecute(null))
        {
            _viewModel.LaunchSelectedGameCommand.Execute(null);
        }
    }

    private void OnUserActivity(object sender, InputEventArgs e)
    {
        _restrictedAccessService.Touch();
    }

    private void OnWindowActivated(object? sender, EventArgs e)
    {
        _restrictedAccessService.Touch();
    }
}
