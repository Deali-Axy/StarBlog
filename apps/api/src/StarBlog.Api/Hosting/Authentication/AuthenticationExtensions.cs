using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace StarBlog.Api.Hosting.Authentication;

/// <summary>
/// 注册 JWT Bearer 认证与 Admin/Reader 授权策略。
/// </summary>
public static class AuthenticationExtensions {
    /// <summary>按 Auth:Jwt 配置校验签发者、受众、签名和过期时间；注册角色策略。</summary>
    public static IServiceCollection AddStarBlogAuthentication(this IServiceCollection services, IConfiguration configuration) {
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));
        var auth = configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();

        services.AddAuthentication(options => {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options => {
                // Keep JWT claim types as issued (e.g. "role", not ClaimTypes.Role) so AuthPolicies match.
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters {
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuer = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = auth.Jwt.Issuer,
                    ValidAudience = auth.Jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(auth.Jwt.Key)),
                    ClockSkew = TimeSpan.Zero,
                    RoleClaimType = AuthClaimTypes.Role,
                    NameClaimType = "user_name"
                };
            });

        services.AddAuthorization(options => {
            options.AddPolicy(AuthPolicies.Admin, policy =>
                policy.RequireAuthenticatedUser()
                    .RequireClaim(AuthClaimTypes.Role, UserRoles.Admin));
            options.AddPolicy(AuthPolicies.Reader, policy =>
                policy.RequireAuthenticatedUser()
                    .RequireClaim(AuthClaimTypes.Role, UserRoles.Admin, UserRoles.Reader));
        });
        return services;
    }
}
