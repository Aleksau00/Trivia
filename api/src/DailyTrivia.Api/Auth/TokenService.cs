using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DailyTrivia.Domain.Players;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace DailyTrivia.Api.Auth;

/// <summary>A short-lived access token plus a rotating refresh token (PRD FR-A6).</summary>
public sealed record AuthTokensDto(
    Guid UserId,
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);

public sealed record AdminTokenDto(string AccessToken, DateTimeOffset ExpiresAt);

public sealed class TokenService(AppDbContext db, IOptions<AuthOptions> options, TimeProvider time)
{
    private static readonly JsonWebTokenHandler Handler = new();

    /// <summary>Issues a new token pair. Also saves any pending changes in <see cref="AppDbContext"/>, such as a new user.</summary>
    public async Task<AuthTokensDto> IssueAsync(Guid userId, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var (token, entity) = NewRefreshToken(userId, now);
        db.RefreshTokens.Add(entity);
        await db.SaveChangesAsync(ct);
        return Tokens(userId, now, token, entity);
    }

    /// <summary>Rotates a refresh token. Returns null when the token is unknown, expired or revoked.</summary>
    public async Task<AuthTokensDto?> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var hash = Hash(refreshToken);
        var stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null)
        {
            return null;
        }

        if (!stored.IsActive(now))
        {
            var rotatedRecently = stored.ReplacedByTokenId is not null
                && stored.RevokedAt is { } revokedAt
                && now - revokedAt <= options.Value.RefreshReuseGrace
                && now < stored.ExpiresAt;
            if (!rotatedRecently)
            {
                if (stored.ReplacedByTokenId is not null)
                {
                    // A rotated token was replayed long after rotation: treat it as stolen and end every session.
                    await db.RefreshTokens
                        .Where(t => t.UserId == stored.UserId && t.RevokedAt == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
                }

                return null;
            }
        }

        var (token, next) = NewRefreshToken(stored.UserId, now);
        db.RefreshTokens.Add(next);
        if (stored.RevokedAt is null)
        {
            stored.RevokedAt = now;
            stored.ReplacedByTokenId = next.Id;
        }

        await db.SaveChangesAsync(ct);
        return Tokens(stored.UserId, now, token, next);
    }

    /// <summary>A short session for the single admin account (PRD §11.6); it carries the admin role and no player id.</summary>
    public AdminTokenDto IssueAdminToken()
    {
        var now = time.GetUtcNow();
        var expires = now + options.Value.AdminTokenLifetime;
        var token = CreateJwt(
            [new Claim(JwtRegisteredClaimNames.Sub, "admin"), new Claim(AuthPolicies.RoleClaim, AuthPolicies.AdminRole)],
            now,
            expires);
        return new AdminTokenDto(token, expires);
    }

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private (string Token, RefreshToken Entity) NewRefreshToken(Guid userId, DateTimeOffset now)
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var entity = new RefreshToken
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            TokenHash = Hash(token),
            CreatedAt = now,
            ExpiresAt = now + options.Value.RefreshTokenLifetime,
        };
        return (token, entity);
    }

    private AuthTokensDto Tokens(Guid userId, DateTimeOffset now, string refreshToken, RefreshToken entity)
    {
        var expires = now + options.Value.AccessTokenLifetime;
        var accessToken = CreateJwt([new Claim(JwtRegisteredClaimNames.Sub, userId.ToString())], now, expires);
        return new AuthTokensDto(userId, accessToken, expires, refreshToken, entity.ExpiresAt);
    }

    private string CreateJwt(IEnumerable<Claim> claims, DateTimeOffset now, DateTimeOffset expires)
    {
        var settings = options.Value;
        return Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(settings.CreateSigningKey(), SecurityAlgorithms.HmacSha256),
        });
    }
}
