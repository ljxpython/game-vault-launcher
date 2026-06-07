namespace GameLauncher.App.Services;

public interface IRestrictedAccessDialogService
{
    Task<string?> ShowUnlockAsync(CancellationToken cancellationToken = default);

    Task<string?> ShowCurrentPasswordAsync(CancellationToken cancellationToken = default);

    Task<string?> ShowSetPasswordAsync(CancellationToken cancellationToken = default);
}
