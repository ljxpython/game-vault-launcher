using System.Security.Cryptography;
using System.Text;
using GameLauncher.Core.Models;

namespace GameLauncher.Core.Services;

public sealed class PasswordHashService
{
    public const string SupportedKdfType = "pbkdf2-sha256";
    public const int DefaultIterations = 310_000;
    public const int MinimumPasswordLength = 6;

    private const int SaltSize = 16;
    private const int HashSize = 32;

    public PasswordHashResult HashPassword(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        var normalized = NormalizePassword(password);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            normalized,
            salt,
            DefaultIterations,
            HashAlgorithmName.SHA256,
            HashSize);

        return new PasswordHashResult(
            Convert.ToBase64String(hash),
            Convert.ToBase64String(salt),
            SupportedKdfType,
            DefaultIterations);
    }

    public bool VerifyPassword(string password, RestrictedSettingsRecord settings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        ArgumentNullException.ThrowIfNull(settings);

        if (!settings.HasPasswordConfigured
            || !string.Equals(settings.KdfType, SupportedKdfType, StringComparison.OrdinalIgnoreCase)
            || settings.KdfIterations is null or <= 0)
        {
            return false;
        }

        try
        {
            var normalized = NormalizePassword(password);
            var salt = Convert.FromBase64String(settings.PasswordSalt!);
            var expectedHash = Convert.FromBase64String(settings.PasswordHash!);
            var actualHash = Rfc2898DeriveBytes.Pbkdf2(
                normalized,
                salt,
                settings.KdfIterations.Value,
                HashAlgorithmName.SHA256,
                expectedHash.Length);

            return CryptographicOperations.FixedTimeEquals(expectedHash, actualHash);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static byte[] NormalizePassword(string password)
    {
        return Encoding.UTF8.GetBytes(password.Trim());
    }
}
