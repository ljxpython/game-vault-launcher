using GameLauncher.Core.Models;

namespace GameLauncher.Core.Services;

public interface IRestrictedAccessService
{
    event EventHandler<RestrictedAccessChangedEventArgs>? AccessStateChanged;

    bool IsUnlocked { get; }

    bool HasPasswordConfigured { get; }

    bool LockOnStartup { get; }

    int AutoLockMinutes { get; }

    Task InitializeAsync(CancellationToken cancellationToken = default);

    Task<bool> UnlockAsync(string password, CancellationToken cancellationToken = default);

    Task SetPasswordAsync(string password, CancellationToken cancellationToken = default);

    void Lock();

    void Touch();
}
