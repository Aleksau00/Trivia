using Microsoft.IdentityModel.Tokens;

namespace DailyTrivia.Api.Auth;

/// <summary>Settings for the admin's sign-in token. The signing key comes from user secrets or the environment, never from source.</summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public string Issuer { get; set; } = "daily-trivia-api";

    public string Audience { get; set; } = "daily-trivia-app";

    /// <summary>Base64-encoded HMAC-SHA256 key of at least 32 bytes.</summary>
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>There is no refresh token; the admin signs in again after a working day.</summary>
    public TimeSpan AdminTokenLifetime { get; set; } = TimeSpan.FromHours(8);

    public bool HasValidSigningKey()
    {
        var buffer = new byte[256];
        return Convert.TryFromBase64String(SigningKey, buffer, out var length) && length >= 32;
    }

    public SymmetricSecurityKey CreateSigningKey() => new(Convert.FromBase64String(SigningKey));
}
