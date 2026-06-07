namespace GameLauncher.Core.Models;

public sealed class RestrictedAccessChangedEventArgs(
    bool isUnlocked,
    bool hasPasswordConfigured,
    bool wasAutoLocked) : EventArgs
{
    public bool IsUnlocked { get; } = isUnlocked;

    public bool HasPasswordConfigured { get; } = hasPasswordConfigured;

    public bool WasAutoLocked { get; } = wasAutoLocked;
}
