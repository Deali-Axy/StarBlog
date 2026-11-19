using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StarBlog.Api.Hosting.Authentication;
using StarBlog.Api.Tests.Infrastructure;

namespace StarBlog.Api.Tests.Modules;

/// <summary>
/// Admin vs Reader 授权矩阵：读者不能访问管理接口；管理员可以；匿名 401。
/// </summary>
public sealed class AuthorizationPolicyTests {
    [Fact]
    public async Task Admin_role_can_access_admin_comments_and_create_post() {
        await using var factory = new StarBlogApiFactory();
        await factory.SeedPublishedPostAsync();
        var client = factory.CreateClientWithRole(UserRoles.Admin);

        var comments = await client.GetAsync("/api/v1/admin/comments?page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, comments.StatusCode);

        var create = await client.PostAsJsonAsync("/api/v1/posts", new {
            title = "Auth Matrix Post",
            content = "body",
            categoryId = 1,
            isPublish = false
        });
        Assert.True(
            create.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created,
            $"unexpected status {(int)create.StatusCode}: {await create.Content.ReadAsStringAsync()}");
    }

    [Fact]
    public async Task Reader_role_is_forbidden_on_admin_routes() {
        await using var factory = new StarBlogApiFactory();
        await factory.SeedPublishedPostAsync();
        var client = factory.CreateClientWithRole(UserRoles.Reader);

        var comments = await client.GetAsync("/api/v1/admin/comments?page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.Forbidden, comments.StatusCode);

        var create = await client.PostAsJsonAsync("/api/v1/posts", new {
            title = "Reader Should Fail",
            content = "body",
            categoryId = 1,
            isPublish = false
        });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task Anonymous_is_unauthorized_on_admin_routes() {
        await using var factory = new StarBlogApiFactory();
        var client = factory.CreateAnonymousClient();

        var comments = await client.GetAsync("/api/v1/admin/comments?page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.Unauthorized, comments.StatusCode);
    }

    [Fact]
    public async Task Users_me_returns_role_for_authenticated_admin_and_reader() {
        await using var factory = new StarBlogApiFactory();

        var adminClient = factory.CreateClientWithRole(UserRoles.Admin);
        var adminMe = await adminClient.GetFromJsonAsync<JsonElement>("/api/v1/users/me");
        Assert.Equal(UserRoles.Admin, adminMe.GetProperty("role").GetString());

        var readerClient = factory.CreateClientWithRole(UserRoles.Reader);
        var readerMe = await readerClient.GetFromJsonAsync<JsonElement>("/api/v1/users/me");
        Assert.Equal(UserRoles.Reader, readerMe.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Login_jwt_contains_admin_role_claim() {
        await using var factory = new StarBlogApiFactory();
        var client = factory.CreateAnonymousClient();
        await client.PostAsJsonAsync("/api/v1/site/initialization", new {
            username = "admin",
            password = "password123",
            host = "http://localhost",
            defaultRender = "frontend"
        });

        var login = await client.PostAsJsonAsync("/api/v1/auth/tokens", new { username = "admin", password = "password123" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        var token = body.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.Equal(UserRoles.Admin, jwt.Claims.First(claim => claim.Type == AuthClaimTypes.Role).Value);
    }

    [Fact]
    public async Task Real_admin_jwt_can_access_admin_comments() {
        await using var factory = new StarBlogApiFactory { UseJwtAuthentication = true };
        var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/v1/site/initialization", new {
            username = "admin",
            password = "password123",
            host = "http://localhost",
            defaultRender = "frontend"
        });
        var login = await client.PostAsJsonAsync("/api/v1/auth/tokens", new { username = "admin", password = "password123" });
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        var comments = await client.GetAsync("/api/v1/admin/comments?page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, comments.StatusCode);
    }
}
