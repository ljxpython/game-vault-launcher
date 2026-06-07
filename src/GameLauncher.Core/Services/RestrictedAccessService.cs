using GameLauncher.Core.Logging;
using GameLauncher.Core.Models;
using GameLauncher.Core.Repositories;

namespace GameLauncher.Core.Services;

public sealed class RestrictedAccessService : IRestrictedAccessService, IDisposable
{
    private readonly IRestrictedSettingsRepository _restrictedSettingsRepository;
    private readonly PasswordHashService _passwordHashService;
    private readonly IAppLogService _logService;
    private readonly object _syncRoot = new();
    private readonly Timer _autoLockTimer;
    private bool _isInitialized;
    private bool _isUnlocked;
    private bool _hasPasswordConfigured;
    private bool _lockOnStartup = true;
    private int _autoLockMinutes = 10;

    public RestrictedAccessService(
        IRestrictedSettingsRepository restrictedSettingsRepository,
        PasswordHashService passwordHashService,
        IAppLogService logService)
    {
        _restrictedSettingsRepository = restrictedSettingsRepository;
        _passwordHashService = passwordHashService;
        _logService = logService;
        _autoLockTimer = new Timer(_ => OnAutoLockTimerElapsed());
    }

    public event EventHandler<RestrictedAccessChangedEventArgs>? AccessStateChanged;

    public bool IsUnlocked
    {
        get
        {
            lock (_syncRoot)
            {
                return _isUnlocked;
            }
        }
    }

    public bool HasPasswordConfigured
    {
        get
        {
            lock (_syncRoot)
            {
                return _hasPasswordConfigured;
            }
        }
    }

    public bool LockOnStartup
    {
        get
        {
            lock (_syncRoot)
            {
                return _lockOnStartup;
            }
        }
    }

    public int AutoLockMinutes
    {
        get
        {
            lock (_syncRoot)
            {
                return _autoLockMinutes;
            }
        }
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _restrictedSettingsRepository.GetAsync(cancellationToken).ConfigureAwait(false);

        bool isUnlocked;
        bool hasPassword;
        bool lockOnStartup;
        int autoLockMinutes;

        lock (_syncRoot)
        {
            _isInitialized = true;
            _hasPasswordConfigured = settings.HasPasswordConfigured;
            _lockOnStartup = settings.LockOnStartup;
            _autoLockMinutes = Math.Max(0, settings.AutoLockMinutes);
            _isUnlocked = _hasPasswordConfigured && !_lockOnStartup;

            isUnlocked = _isUnlocked;
            hasPassword = _hasPasswordConfigured;
            lockOnStartup = _lockOnStartup;
            autoLockMinutes = _autoLockMinutes;
        }

        ResetAutoLockTimer();

        await _logService.InformationAsync(
                $"Restricted access initialized. unlocked={isUnlocked}, hasPassword={hasPassword}, lockOnStartup={lockOnStartup}, autoLockMinutes={autoLockMinutes}.",
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> UnlockAsync(string password, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);

        var settings = await _restrictedSettingsRepository.GetAsync(cancellationToken).ConfigureAwait(false);
        var verified = _passwordHashService.VerifyPassword(password, settings);
        if (!verified)
        {
            await _logService.WarningAsync("Restricted content unlock failed due to invalid password.", cancellationToken)
                .ConfigureAwait(false);
            return false;
        }

        bool changed;
        lock (_syncRoot)
        {
            changed = !_isUnlocked || !_hasPasswordConfigured;
            _hasPasswordConfigured = settings.HasPasswordConfigured;
            _lockOnStartup = settings.LockOnStartup;
            _autoLockMinutes = Math.Max(0, settings.AutoLockMinutes);
            _isUnlocked = true;
        }

        ResetAutoLockTimer();

        if (changed)
        {
            RaiseAccessStateChanged(wasAutoLocked: false);
        }

        await _logService.InformationAsync("Restricted content unlocked.", cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    public async Task SetPasswordAsync(string password, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);

        var hashed = _passwordHashService.HashPassword(password);
        var current = await _restrictedSettingsRepository.GetAsync(cancellationToken).ConfigureAwait(false);
        var updated = current with
        {
            PasswordHash = hashed.Hash,
            PasswordSalt = hashed.Salt,
            KdfType = hashed.KdfType,
            KdfIterations = hashed.Iterations
        };

        await _restrictedSettingsRepository.UpsertAsync(updated, cancellationToken).ConfigureAwait(false);

        lock (_syncRoot)
        {
            _hasPasswordConfigured = true;
            _lockOnStartup = updated.LockOnStartup;
            _autoLockMinutes = Math.Max(0, updated.AutoLockMinutes);
            _isUnlocked = true;
        }

        ResetAutoLockTimer();
        RaiseAccessStateChanged(wasAutoLocked: false);

        await _logService.InformationAsync("Restricted content password configured.", cancellationToken)
            .ConfigureAwait(false);
    }

    public void Lock()
    {
        if (!LockInternal(wasAutoLocked: false))
        {
            return;
        }

        _ = _logService.InformationAsync("Restricted content locked.");
    }

    public void Touch()
    {
        lock (_syncRoot)
        {
            if (!_isUnlocked || _autoLockMinutes <= 0)
            {
                return;
            }
        }

        ResetAutoLockTimer();
    }

    public void Dispose()
    {
        _autoLockTimer.Dispose();
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        lock (_syncRoot)
        {
            if (_isInitialized)
            {
                return;
            }
        }

        await InitializeAsync(cancellationToken).ConfigureAwait(false);
    }

    private void OnAutoLockTimerElapsed()
    {
        if (!LockInternal(wasAutoLocked: true))
        {
            return;
        }

        _ = _logService.InformationAsync("Restricted content auto-locked.");
    }

    private bool LockInternal(bool wasAutoLocked)
    {
        bool changed;
        bool hasPassword;

        lock (_syncRoot)
        {
            changed = _isUnlocked;
            _isUnlocked = false;
            hasPassword = _hasPasswordConfigured;
        }

        if (!changed)
        {
            return false;
        }

        _autoLockTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        AccessStateChanged?.Invoke(this, new RestrictedAccessChangedEventArgs(false, hasPassword, wasAutoLocked));
        return true;
    }

    private void RaiseAccessStateChanged(bool wasAutoLocked)
    {
        bool isUnlocked;
        bool hasPassword;

        lock (_syncRoot)
        {
            isUnlocked = _isUnlocked;
            hasPassword = _hasPasswordConfigured;
        }

        AccessStateChanged?.Invoke(this, new RestrictedAccessChangedEventArgs(isUnlocked, hasPassword, wasAutoLocked));
    }

    private void ResetAutoLockTimer()
    {
        lock (_syncRoot)
        {
            if (!_isUnlocked || _autoLockMinutes <= 0)
            {
                _autoLockTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                return;
            }

            _autoLockTimer.Change(TimeSpan.FromMinutes(_autoLockMinutes), Timeout.InfiniteTimeSpan);
        }
    }
}
