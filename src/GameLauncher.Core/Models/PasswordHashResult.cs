namespace GameLauncher.Core.Models;

public sealed record PasswordHashResult(
    string Hash,
    string Salt,
    string KdfType,
    int Iterations);
