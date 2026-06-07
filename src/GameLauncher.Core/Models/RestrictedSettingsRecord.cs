namespace GameLauncher.Core.Models;

public sealed record RestrictedSettingsRecord
{
    public string? PasswordHash { get; init; }

    public string? PasswordSalt { get; init; }

    public string? KdfType { get; init; }

    public int? KdfIterations { get; init; }

    public bool LockOnStartup { get; init; } = true;

    public int AutoLockMinutes { get; init; } = 10;

    public string? UpdatedAt { get; init; }

    public bool HasPasswordConfigured =>
        !string.IsNullOrWhiteSpace(PasswordHash)
        && !string.IsNullOrWhiteSpace(PasswordSalt)
        && !string.IsNullOrWhiteSpace(KdfType)
        && KdfIterations is > 0;
}
