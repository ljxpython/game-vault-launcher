using System.Windows;
using GameLauncher.App.Views;
using GameLauncher.Core.Models;

namespace GameLauncher.App.Services;

public sealed class GameEditorDialogService : IGameEditorDialogService
{
    public Task<GameEditorInput?> ShowCreateAsync(
        IReadOnlyList<string> categories,
        CancellationToken cancellationToken = default)
    {
        return ShowAsync(() => new GameEditorDialog("新增游戏", categories, null));
    }

    public Task<GameEditorInput?> ShowEditAsync(
        GameListItem game,
        IReadOnlyList<string> categories,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);

        var initial = new GameEditorInput
        {
            DisplayName = game.DisplayName,
            FullPath = game.FullPath,
            Category = game.Category,
            LaunchType = game.LaunchType,
            SteamAppId = game.SteamAppId,
            ExePath = game.ExePath,
            WorkingDirectory = game.WorkingDirectory,
            LaunchArguments = game.LaunchArguments,
            IsFavorite = game.IsFavorite,
            IsRestricted = game.IsRestricted,
            CustomTags = game.CustomTags,
            Notes = game.Notes
        };

        return ShowAsync(() => new GameEditorDialog("编辑游戏", categories, initial));
    }

    private static Task<GameEditorInput?> ShowAsync(Func<GameEditorDialog> dialogFactory)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            return Task.FromResult(ShowDialog(dialogFactory));
        }

        return dispatcher.InvokeAsync(() => ShowDialog(dialogFactory)).Task;
    }

    private static GameEditorInput? ShowDialog(Func<GameEditorDialog> dialogFactory)
    {
        var dialog = dialogFactory();
        dialog.Owner = Application.Current?.MainWindow;
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }
}
