using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StarBlog.Api.Infrastructure.Persistence;
using StarBlog.Api.Modules.Comments;
using StarBlog.Api.Modules.Comments.Domain;
using StarBlog.Api.Modules.Notifications.Domain;
using StarBlog.Api.Tests.Infrastructure;

namespace StarBlog.Api.Tests.Modules;

public sealed class CommentFeatureTests {
    [Fact]
    public async Task Guest_can_create_comment_without_otp() {
        await using var factory = new StarBlogApiFactory();
        await factory.SeedPublishedPostAsync();
        var client = factory.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/v1/comments", new {
            postId = "testpost00000001",
            content = "hello without otp",
            userName = "访客甲",
            email = (string?)null
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("访客甲", body.GetProperty("comment").GetProperty("displayName").GetString());
        Assert.Equal("访客甲", body.GetProperty("comment").GetProperty("anonymousUserName").GetString());
        Assert.Equal(CommentAuthorKinds.Guest, body.GetProperty("comment").GetProperty("authorKind").GetString());
        Assert.True(body.GetProperty("comment").GetProperty("visible").GetBoolean());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StarBlogDbContext>();
        Assert.Empty(db.AnonymousUsers);
        var comment = db.Comments.Single(item => item.Content == "hello without otp");
        Assert.Null(comment.AnonymousUserId);
        Assert.Equal("访客甲", comment.DisplayName);
        Assert.Null(comment.ContactEmail);
    }

    [Fact]
    public async Task Filling_same_email_does_not_mutate_prior_display_name() {
        await using var factory = new StarBlogApiFactory();
        await factory.SeedPublishedPostAsync();
        var client = factory.CreateAnonymousClient();

        await client.PostAsJsonAsync("/api/v1/comments", new {
            postId = "testpost00000001",
            content = "first",
            userName = "Alice",
            email = "shared@example.com"
        });
        await client.PostAsJsonAsync("/api/v1/comments", new {
            postId = "testpost00000001",
            content = "second",
            userName = "Bob",
            email = "shared@example.com"
        });

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StarBlogDbContext>();
        var names = db.Comments.AsNoTracking()
            .Where(item => item.ContactEmail == "shared@example.com")
            .OrderBy(item => item.CreatedTime)
            .Select(item => item.DisplayName)
            .ToList();
        Assert.Equal(["Alice", "Bob"], names);
        Assert.Empty(db.AnonymousUsers);
    }

    [Fact]
    public async Task Keyword_hit_goes_pending_not_public() {
        await using var factory = new StarBlogApiFactory {
            ConfigureTestServices = services => {
                foreach (var descriptor in services.Where(service => service.ServiceType == typeof(CommentFilter)).ToList()) {
                    services.Remove(descriptor);
                }

                services.AddSingleton(CommentFilter.FromWords(["badwordxyz"]));
            }
        };
        await factory.SeedPublishedPostAsync();
        var client = factory.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/v1/comments", new {
            postId = "testpost00000001",
            content = "contains badwordxyz in the middle",
            userName = "tester"
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("comment").GetProperty("visible").GetBoolean());
        Assert.True(body.GetProperty("comment").GetProperty("isNeedAudit").GetBoolean());
    }

    [Fact]
    public async Task Unconfirmed_email_does_not_enqueue_reply_notification() {
        await using var factory = new StarBlogApiFactory();
        await factory.SeedPublishedPostAsync();
        using var scope = factory.Services.CreateScope();
        var operations = scope.ServiceProvider.GetRequiredService<CommentOperations>();

        var parent = await operations.AddAsync(new CommentCreateRequest {
            PostId = "testpost00000001",
            Content = "parent needs notify later",
            UserName = "Parent",
            Email = "parent@example.com",
            NotifyOnReply = false
        }, "127.0.0.1", "test");
        Assert.Null(parent.Error);

        var reply = await operations.AddAsync(new CommentCreateRequest {
            PostId = "testpost00000001",
            ParentId = parent.Comment!.Id,
            Content = "child reply",
            UserName = "Child",
            Email = "child@example.com"
        }, "127.0.0.1", "test");
        Assert.Null(reply.Error);

        var db = scope.ServiceProvider.GetRequiredService<StarBlogDbContext>();
        Assert.DoesNotContain(db.OutboxMessages.AsNoTracking(), message => message.DedupKey == $"comment-reply:{reply.Comment!.Id}");
    }

    [Fact]
    public async Task Confirmed_subscription_enqueues_reply_notification() {
        await using var factory = new StarBlogApiFactory();
        await factory.SeedPublishedPostAsync();
        using var scope = factory.Services.CreateScope();
        var operations = scope.ServiceProvider.GetRequiredService<CommentOperations>();
        var db = scope.ServiceProvider.GetRequiredService<StarBlogDbContext>();

        var parent = await operations.AddAsync(new CommentCreateRequest {
            PostId = "testpost00000001",
            Content = "parent confirmed",
            UserName = "Parent",
            Email = "parent-ok@example.com",
            NotifyOnReply = true
        }, "127.0.0.1", "test");
        Assert.Null(parent.Error);

        var subscription = db.CommentNotificationSubscriptions.Single(item => item.Email == "parent-ok@example.com");
        Assert.Null(subscription.ConfirmedAt);
        var confirm = await operations.ConfirmSubscriptionAsync(subscription.ConfirmToken, CancellationToken.None);
        Assert.True(confirm.Ok);

        var reply = await operations.AddAsync(new CommentCreateRequest {
            PostId = "testpost00000001",
            ParentId = parent.Comment!.Id,
            Content = "child after confirm",
            UserName = "Child",
            Email = "child-ok@example.com"
        }, "127.0.0.1", "test");
        Assert.Null(reply.Error);

        var messages = db.OutboxMessages.AsNoTracking().ToList();
        Assert.Contains(messages, message => message.DedupKey == $"comment-reply:{reply.Comment!.Id}" && message.Status == OutboxStatus.Pending);
    }

    [Fact]
    public async Task Duplicate_content_returns_conflict() {
        await using var factory = new StarBlogApiFactory();
        await factory.SeedPublishedPostAsync();
        var client = factory.CreateAnonymousClient();
        var payload = new {
            postId = "testpost00000001",
            content = "same body twice",
            userName = "dup"
        };
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/comments", payload)).StatusCode);
        var second = await client.PostAsJsonAsync("/api/v1/comments", payload);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Confirm_endpoint_marks_subscription() {
        await using var factory = new StarBlogApiFactory();
        var client = factory.CreateAnonymousClient();
        var subscribe = await client.PostAsJsonAsync("/api/v1/comments/notification-subscription", new { email = "confirm-me@example.com" });
        Assert.Equal(HttpStatusCode.OK, subscribe.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StarBlogDbContext>();
        var token = db.CommentNotificationSubscriptions.Single(item => item.Email == "confirm-me@example.com").ConfirmToken;

        var confirm = await client.PostAsJsonAsync("/api/v1/comments/notification-subscription/confirm", new { token });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        Assert.NotNull(db.CommentNotificationSubscriptions.AsNoTracking().Single(item => item.Email == "confirm-me@example.com").ConfirmedAt);
    }
}
