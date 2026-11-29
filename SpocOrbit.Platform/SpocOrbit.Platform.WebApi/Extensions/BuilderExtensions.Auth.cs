using System.Text;
using SpocOrbit.Platform.Infrastructure.Common.Configuration;
using SpocOrbit.Platform.Infrastructure.Compatibility;
using SpocOrbit.Platform.WebApi.Common;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace SpocOrbit.Platform.WebApi.Extensions;

/// <summary>Authentication/authorization side of the WebApi composition.</summary>
public static partial class BuilderExtensions
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

        // Cookie policy + writer (HttpOnly access/refresh cookies).
        services.Configure<AuthCookieOptions>(configuration.GetSection(AuthCookieOptions.SectionName));
        services.AddSingleton<AuthCookieWriter>();

        var accessCookieName = configuration.GetSection(AuthCookieOptions.SectionName)["AccessCookieName"] ?? "so_access";

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    // BE-REN-001: accept old + new issuer/audience for one release; tokens are only
                    // ever issued with the new values (JwtTokenService uses JwtOptions).
                    ValidIssuers = new[] { jwt.Issuer, LegacyBrand.OldIssuer },
                    ValidAudiences = new[] { jwt.Audience, LegacyBrand.OldAudience },
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(string.IsNullOrWhiteSpace(jwt.SigningKey)
                            ? new string('0', 32)
                            : jwt.SigningKey)),
                    ClockSkew = TimeSpan.FromMinutes(1)
                };

                // Read the access token from the HttpOnly cookie (falls back to the
                // Authorization header when present, e.g. for non-browser clients).
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        if (string.IsNullOrEmpty(context.Token) &&
                            context.Request.Cookies.TryGetValue(accessCookieName, out var cookieToken))
                        {
                            context.Token = cookieToken;
                        }
                        // BE-REN-001: pre-rename sessions still carry the old cookie.
                        if (string.IsNullOrEmpty(context.Token) &&
                            context.Request.Cookies.TryGetValue(LegacyBrand.OldAccessCookieName, out var legacyToken))
                        {
                            context.Token = legacyToken;
                        }
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorization(options =>
        {
            // DG-LAUNCH-001: secure-by-default. Without this, ASP.NET Core's default behavior is
            // the classic gotcha — an action with no [Authorize] anywhere in its chain is PUBLIC,
            // not protected. This makes authentication the default for every endpoint; [AllowAnonymous]
            // (already used explicitly by AuthController's login/register/refresh/etc.) still overrides
            // it as intended. A future controller that forgets [Authorize] is now safe by default
            // instead of silently exposed.
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();

            // Organization role policies (DG-AUTH-002). Roles come from the access token,
            // scoped to the user's active workspace.
            options.AddPolicy("OrgOwner", p => p.RequireRole("Owner"));
            options.AddPolicy("OrgAdmin", p => p.RequireRole("Owner", "Admin"));
            options.AddPolicy("OrgMember", p => p.RequireRole("Owner", "Admin", "Member"));
        });
        return services;
    }
}
