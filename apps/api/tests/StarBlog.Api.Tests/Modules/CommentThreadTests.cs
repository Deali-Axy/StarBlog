using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StarBlog.Api.Infrastructure.Persistence;
using StarBlog.Api.Modules.Comments;
using StarBlog.Api.Modules.Comments.Domain;
using StarBlog.Api.Tests.Infrastructure;

namespace StarBlog.Api.Tests.Modules;

public sealed class CommentThreadTests {
    [Fact]
    public async Task By_post_returns_flat_replies_and_public_count() {
        await using var factory = new StarBlogApiFactory();
        await factory.SeedPublishedPostAsync();
        using var scope = factory.Services.CreateScope();
        var operations = scope.ServiceProvider.GetRequiredService<CommentOperations>();

        var root = await operations.AddAsync(new CommentCreateRequest {
            PostId = "testpost00000001",
            Content = "root comment",
            UserName = "Root"
        }, "127.0.0.1", "test");
        Assert.Null(root.Error);

        var reply = await operations.AddAsync(new CommentCreateRequest {
            PostId = "testpost00000001",
            ParentId = root.Comment!.Id,
            Content = "flat reply",
            UserName = "Child"
        }, "127.0.0.1", "test");
        Assert.Null(reply.Error);
        Assert.Equal(root.Comment.Id, reply.Comment!.ThreadRootId);
        Assert.Equal("Root", reply.Comment.ReplyToDisplayName);

        var nested = await operations.AddAsync(new CommentCreateRequest {
            PostId = "testpost00000001",
            ParentId = reply.Comment.Id,
            Content = "nested still flat",
            UserName = "Grand"
        }, "127.0.0.1", "test");
        Assert.Null(nested.Error);
        Assert.Equal(root.Comment.Id, nested.Comment!.ThreadRootId);

        var client = factory.CreateAnonymousClient();
        var response = await client.GetAsync("/api/v1/comments/by-post/testpost00000001?page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, body.GetProperty("publicCommentCount").GetInt32());
        Assert.Equal(1, body.GetProperty("totalCount").GetInt32());
        var thread = body.GetProperty("items")[0];
        Assert.Equal("root comment", thread.GetProperty("content").GetString());
        Assert.False(thread.GetProperty("placeholder").GetBoolean());
        Assert.Equal(2, thread.GetProperty("replyTotalCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, thread.GetProperty("comments").ValueKind);
        var replies = thread.GetProperty("replies");
        Assert.Equal(2, replies.GetArrayLength());
        Assert.Equal("flat reply", replies[0].GetProperty("content").GetString());
        Assert.Equal("nested still flat", replies[1].GetProperty("content").GetString());
        Assert.Equal("Child", replies[1].GetProperty("replyToDisplayName").GetString());
    }

    [Fact]
    public async Task Hidden_root_becomes_tombstone_but_visible_replies_remain() {
        await using var factory = new StarBlogApiFactory();
        await factory.SeedPublishedPostAsync();
        using var scope = factory.Services.CreateScope();
        var operations = scope.ServiceProvider.GetRequiredService<CommentOperations>();
        var db = scope.ServiceProvider.GetRequiredService<StarBlogDbContext>();

        var root = await operations.AddAsync(new CommentCreateRequest {
            PostId = "testpost00000001",
            Content = "will hide",
            UserName = "HiddenRoot"
        }, "127.0.0.1", "test");
        var reply = await operations.AddAsync(new CommentCreateRequest {
            PostId = "testpost00000001",
            ParentId = root.Comment!.Id,
            Content = "still visible",
            UserName = "Child"
        }, "127.0.0.1", "test");
        Assert.Null(reply.Error);

        await operations.RejectAsync(root.Comment.Id, "spam", CancellationToken.None);

        var client = factory.CreateAnonymousClient();
        var body = await client.GetFromJsonAsync<JsonElement>("/api/v1/comments/by-post/testpost00000001");
        Assert.Equal(1, body.GetProperty("publicCommentCount").GetInt32());
        Assert.Equal(1, body.GetProperty("totalCount").GetInt32());
        var thread = body.GetProperty("items")[0];
        Assert.True(thread.GetProperty("placeholder").GetBoolean());
        Assert.Equal(string.Empty, thread.GetProperty("content").GetString());
        Assert.Equal(1, thread.GetProperty("replies").GetArrayLength());
        Assert.Equal("still visible", thread.GetProperty("replies")[0].GetProperty("content").GetString());
        // Hidden parents keep DisplayName snapshot for reply-to labeling.
        Assert.Equal("HiddenRoot", thread.GetProperty("replies")[0].GetProperty("replyToDisplayName").GetString());

        Assert.False(await db.Comments.AsNoTracking().Where(item => item.Id == root.Comment.Id).Select(item => item.Visible).SingleAsync());
    }

    [Fact]
    public async Task Thread_replies_endpoint_paginates() {
        await using var factory = new StarBlogApiFactory();
        await factory.SeedPublishedPostAsync();
        using var scope = factory.Services.CreateScope();
        var operations = scope.ServiceProvider.GetRequiredService<CommentOperations>();

        var root = await operations.AddAsync(new CommentCreateRequest {
            PostId = "testpost00000001",
            Content = "root",
            UserName = "Root"
        }, "127.0.0.1", "test");
        for (var i = 0; i < 3; i++) {
            Assert.Null((await operations.AddAsync(new CommentCreateRequest {
                PostId = "testpost00000001",
                ParentId = root.Comment!.Id,
                Content = $"reply-{i}",
                UserName = $"U{i}"
            }, "127.0.0.1", "test")).Error);
        }

        var client = factory.CreateAnonymousClient();
        var page1 = await client.GetFromJsonAsync<JsonElement>($"/api/v1/comments/threads/{root.Comment!.Id}/replies?page=1&pageSize=2");
        Assert.Equal(3, page1.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, page1.GetProperty("items").GetArrayLength());
        var page2 = await client.GetFromJsonAsync<JsonElement>($"/api/v1/comments/threads/{root.Comment.Id}/replies?page=2&pageSize=2");
        Assert.Equal(1, page2.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Pending_reply_is_not_in_public_threads_or_count() {
        await using var factory = new StarBlogApiFactory {
            ConfigureTestServices = services => {
                foreach (var descriptor in services.Where(service => service.ServiceType == typeof(CommentFilter)).ToList()) {
                    services.Remove(descriptor);
                }

                services.AddSingleton(CommentFilter.FromWords(["badwordxyz"]));
            }
        };
        await factory.SeedPublishedPostAsync();
        using var scope = factory.Services.CreateScope();
        var operations = scope.ServiceProvider.GetRequiredService<CommentOperations>();

        var root = await operations.AddAsync(new CommentCreateRequest {
            PostId = "testpost00000001",
            Content = "root ok",
            UserName = "Root"
        }, "127.0.0.1", "test");
        var pending = await operations.AddAsync(new CommentCreateRequest {
            PostId = "testpost00000001",
            ParentId = root.Comment!.Id,
            Content = "contains badwordxyz",
            UserName = "Pending"
        }, "127.0.0.1", "test");
        Assert.Null(pending.Error);
        Assert.False(pending.Comment!.Visible);

        var client = factory.CreateAnonymousClient();
        var body = await client.GetFromJsonAsync<JsonElement>("/api/v1/comments/by-post/testpost00000001");
        Assert.Equal(1, body.GetProperty("publicCommentCount").GetInt32());
        Assert.Equal(0, body.GetProperty("items")[0].GetProperty("replyTotalCount").GetInt32());
    }
}
