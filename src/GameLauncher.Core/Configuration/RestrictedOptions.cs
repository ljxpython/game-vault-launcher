namespace GameLauncher.Core.Configuration;

public sealed class RestrictedOptions
{
    public bool LockOnStartup { get; set; } = true;

    public int AutoLockMinutes { get; set; } = 10;

    public List<string> CategoryNames { get; set; } = ["受限分类"];
}

