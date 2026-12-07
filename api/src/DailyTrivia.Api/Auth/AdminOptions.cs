using System.Security.Cryptography;
using System.Text;

namespace DailyTrivia.Api.Auth;

public static class AuthPolicies
{
    public const string Admin = "Admin";
    public const string RoleClaim = "role";
    public const string AdminRole = "admin";
}

/// <summary>
/// The single admin account (PRD §11.6). The email and password come from user secrets or the environment,
/// never from source. Without them, admin sign-in is switched off.
/// </summary>
public sealed class AdminOptions
{
    public const string SectionName = "Admin";

    public string Email { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Email) && !string.IsNullOrWhiteSpace(Password);

    /// <summary>Compares in constant time, so response timing reveals nothing about the stored values.</summary>
    public bool Matches(string? email, string? password)
    {
        if (!IsConfigured)
        {
            return false;
        }

        var emailMatches = FixedTimeEquals(Email.Trim().ToUpperInvariant(), (email ?? string.Empty).Trim().ToUpperInvariant());
        var passwordMatches = FixedTimeEquals(Password, password ?? string.Empty);
        return emailMatches & passwordMatches;
    }

    private static bool FixedTimeEquals(string expected, string actual) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)),
            SHA256.HashData(Encoding.UTF8.GetBytes(actual)));
}
