using System.Reflection;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace DailyTrivia.Api.Auth;

public static class AuthServiceCollectionExtensions
{
    // One temporary key per process, so every component that signs or validates tokens agrees on it.
    private static readonly Lazy<string> DevelopmentSigningKey =
        new(() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));

    public static IServiceCollection AddPlayerAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var authOptions = services.AddOptions<AuthOptions>()
            .Bind(configuration.GetSection(AuthOptions.SectionName))
            .PostConfigure<IHostEnvironment, ILoggerFactory>((options, environment, loggers) =>
            {
                if (string.IsNullOrWhiteSpace(options.SigningKey) && environment.IsDevelopment())
                {
                    options.SigningKey = DevelopmentSigningKey.Value;
                    loggers.CreateLogger("DailyTrivia.Api.Auth").LogWarning(
                        "Auth:SigningKey is not set, so a temporary key is used. Access tokens stop working when the API restarts; "
                        + "the app recovers by refreshing. Set a key with 'dotnet user-secrets set Auth:SigningKey <base64>'.");
                }
            })
            .Validate(options => options.HasValidSigningKey(), "Auth:SigningKey must be a base64 string of at least 32 bytes.");

        // Fail fast on a missing key, except while the build generates the OpenAPI document: that tool starts the
        // app in Production without secrets and never issues a token.
        if (Assembly.GetEntryAssembly()?.GetName().Name != "GetDocument.Insider")
        {
            authOptions.ValidateOnStart();
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<AuthOptions>, TimeProvider>((jwt, auth, time) =>
            {
                var options = auth.Value;
                var skew = TimeSpan.FromSeconds(30);
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = options.Issuer,
                    ValidAudience = options.Audience,
                    IssuerSigningKey = options.CreateSigningKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    ClockSkew = skew,

                    // Check token lifetimes against the app's clock, the same one that issues them.
                    LifetimeValidator = (notBefore, expires, _, _) =>
                    {
                        var now = time.GetUtcNow().UtcDateTime;
                        return (notBefore is null || notBefore.Value <= now + skew)
                            && expires is not null && expires.Value > now - skew;
                    },
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(AuthPolicies.Admin, policy => policy.RequireClaim(AuthPolicies.RoleClaim, AuthPolicies.AdminRole));
        services.AddOptions<AdminOptions>().Bind(configuration.GetSection(AdminOptions.SectionName));
        services.AddScoped<TokenService>();
        return services;
    }
}
