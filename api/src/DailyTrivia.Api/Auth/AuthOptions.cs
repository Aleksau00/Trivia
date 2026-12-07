using Microsoft.IdentityModel.Tokens;

namespace DailyTrivia.Api.Auth;

/// <summary>Player token settings (PRD FR-A6). The signing key comes from user secrets or the environment, never from source.</summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public string Issuer { get; set; } = "daily-trivia-api";

    public string Audience { get; set; } = "daily-trivia-app";

    /// <summary>Base64-encoded HMAC-SHA256 key of at least 32 bytes.</summary>
    public string SigningKey { get; set; } = string.Empty;

    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);

    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(60);

    /// <summary>Admin sessions have no refresh token; the curator signs in again after a working day.</summary>
    public TimeSpan AdminTokenLifetime { get; set; } = TimeSpan.FromHours(8);

    /// <summary>
    /// How long a just-rotated refresh token is still honored. Covers a lost refresh response, which would
    /// otherwise lock a guest out of an account they have no other way to recover.
    /// </summary>
    public TimeSpan RefreshReuseGrace { get; set; } = TimeSpan.FromMinutes(2);

    public bool HasValidSigningKey()
    {
        var buffer = new byte[256];
        return Convert.TryFromBase64String(SigningKey, buffer, out var length) && length >= 32;
    }

    public SymmetricSecurityKey CreateSigningKey() => new(Convert.FromBase64String(SigningKey));
}
