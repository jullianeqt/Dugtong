namespace Dugtong.ViewModels.Admin;

/// <summary>Shown once, right after an admin resets a user's password.</summary>
public sealed class PasswordResetViewModel
{
    public required string FullName { get; init; }
    public string? Email { get; init; }
    public required string TemporaryPassword { get; init; }
}
