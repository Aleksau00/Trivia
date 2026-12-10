using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace DailyTrivia.Api.Auth;

public sealed record AdminTokenDto(string AccessToken, DateTimeOffset ExpiresAt);

/// <summary>Issues the token for the single admin account (PRD §11.6).</summary>
public sealed class TokenService(IOptions<AuthOptions> options, TimeProvider time)
{
    private static readonly JsonWebTokenHandler Handler = new();

    public AdminTokenDto IssueAdminToken()
    {
        var settings = options.Value;
        var now = time.GetUtcNow();
        var expires = now + settings.AdminTokenLifetime;
        var token = Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, "admin"),
                new Claim(AuthPolicies.RoleClaim, AuthPolicies.AdminRole),
            ]),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(settings.CreateSigningKey(), SecurityAlgorithms.HmacSha256),
        });
        return new AdminTokenDto(token, expires);
    }
}
