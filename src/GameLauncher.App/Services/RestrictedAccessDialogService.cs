using System.Windows;
using GameLauncher.App.Views;

namespace GameLauncher.App.Services;

public sealed class RestrictedAccessDialogService : IRestrictedAccessDialogService
{
    public Task<string?> ShowUnlockAsync(CancellationToken cancellationToken = default)
    {
        return ShowAsync(static () => new UnlockDialog());
    }

    public Task<string?> ShowCurrentPasswordAsync(CancellationToken cancellationToken = default)
    {
        return ShowAsync(static () => new UnlockDialog(
            "验证当前密码",
            "修改访问密码前，需要先输入当前访问密码。",
            "验证"));
    }

    public Task<string?> ShowSetPasswordAsync(CancellationToken cancellationToken = default)
    {
        return ShowAsync(static () => new SetRestrictedPasswordDialog());
    }

    private static Task<string?> ShowAsync(Func<Window> windowFactory)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            return Task.FromResult(ShowDialog(windowFactory));
        }

        return dispatcher.InvokeAsync(() => ShowDialog(windowFactory)).Task;
    }

    private static string? ShowDialog(Func<Window> windowFactory)
    {
        var dialog = windowFactory();
        dialog.Owner = Application.Current?.MainWindow;

        return dialog.ShowDialog() == true
            ? dialog switch
            {
                UnlockDialog unlockDialog => unlockDialog.Password,
                SetRestrictedPasswordDialog setPasswordDialog => setPasswordDialog.Password,
                _ => null
            }
            : null;
    }
}
