using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StarBlog.Api.Hosting.Authentication;

namespace StarBlog.Api.Tests.Infrastructure;

/// <summary>
/// 集成测试用的认证方案。默认以 test-user + role=admin 通过；可用 X-Test-Role 切换角色，X-Test-Anonymous 跳过认证。
/// </summary>
public sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions> {
    public const string SchemeName = "Test";
    public const string RoleHeaderName = "X-Test-Role";
    public const string AnonymousHeaderName = "X-Test-Anonymous";

    public TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : base(options, logger, encoder) {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() {
        if (Request.Headers.ContainsKey(AnonymousHeaderName)) {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var role = UserRoles.Admin;
        if (Request.Headers.TryGetValue(RoleHeaderName, out var roleValues)) {
            var requested = roleValues.ToString().Trim();
            if (!string.IsNullOrEmpty(requested)) {
                role = requested;
            }
        }

        var claims = new[] {
            new Claim("user_id", "test-user"),
            new Claim("user_name", "test-user"),
            new Claim(AuthClaimTypes.Role, role),
            new Claim(ClaimTypes.NameIdentifier, "test-user"),
            new Claim(ClaimTypes.Name, "test-user")
        };
        var identity = new ClaimsIdentity(claims, SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
