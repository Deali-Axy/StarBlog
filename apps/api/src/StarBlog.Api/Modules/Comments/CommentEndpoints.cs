using Microsoft.AspNetCore.Mvc;
using StarBlog.Api.Hosting.Authentication;
using StarBlog.Api.Shared;

namespace StarBlog.Api.Modules.Comments;

/// <summary>
/// 公开评论、回复通知订阅与管理端审核。
/// </summary>
public static class CommentEndpoints {
    public static IEndpointRouteBuilder MapCommentEndpoints(this IEndpointRouteBuilder endpoints) {
        var comments = endpoints.MapGroup("/api/v1/comments").WithTags("comment").WithGroupName("comment");
        comments.MapGet("/", ListPublic).AllowAnonymous();
        comments.MapGet("/by-post/{postId}", ThreadsByPost).AllowAnonymous();
        comments.MapGet("/threads/{rootId}/replies", ThreadReplies).AllowAnonymous();
        comments.MapPost("/", Create).AllowAnonymous();
        comments.MapPost("/notification-subscription", Subscribe).AllowAnonymous();
        comments.MapPost("/notification-subscription/confirm", ConfirmSubscription).AllowAnonymous();

        var admin = endpoints.MapGroup("/api/v1/admin/comments")
            .RequireAuthorization(AuthPolicies.Admin)
            .WithTags("comment")
            .WithGroupName("comment");
        admin.MapGet("/", ListAdmin);
        admin.MapPatch("/{id}/approval", Accept);
        admin.MapPatch("/{id}/rejection", Reject);
        return endpoints;
    }

    private static Task<PageResult<CommentResponse>> ListPublic(
        CommentOperations operations,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? postId = null,
        CancellationToken cancellationToken = default) =>
        operations.GetPagedAsync(page, pageSize, postId, adminMode: false, cancellationToken);

    private static Task<PageResult<CommentResponse>> ListAdmin(
        CommentOperations operations,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? postId = null,
        CancellationToken cancellationToken = default) =>
        operations.GetPagedAsync(page, pageSize, postId, adminMode: true, cancellationToken);

    private static Task<CommentThreadsResponse> ThreadsByPost(
        string postId,
        CommentOperations operations,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] int replyLimit = CommentOperations.DefaultReplyPreviewLimit,
        CancellationToken cancellationToken = default) =>
        operations.GetThreadsByPostAsync(postId, page, pageSize, replyLimit, cancellationToken);

    private static async Task<IResult> ThreadReplies(
        string rootId,
        CommentOperations operations,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) {
        var result = await operations.GetThreadRepliesAsync(rootId, page, pageSize, cancellationToken);
        return result == null ? HttpErrors.NotFound($"讨论 {rootId} 不存在") : Results.Ok(result);
    }

    private static async Task<IResult> Create(
        [FromBody] CommentCreateRequest request,
        HttpContext context,
        CommentOperations operations,
        CancellationToken cancellationToken) {
        var ip = context.Connection.RemoteIpAddress?.ToString();
        var (comment, error, statusCode, message) = await operations.AddAsync(
            request,
            ip,
            context.Request.Headers.UserAgent,
            userId: null,
            cancellationToken);
        if (error != null) {
            return statusCode switch {
                StatusCodes.Status409Conflict => HttpErrors.Conflict(error),
                StatusCodes.Status429TooManyRequests => HttpErrors.TooManyRequests(error),
                _ => HttpErrors.BadRequest(error)
            };
        }

        return Results.Ok(new { comment, message });
    }

    private static async Task<IResult> Subscribe(
        [FromBody] CommentNotificationSubscribeRequest request,
        CommentOperations operations,
        CancellationToken cancellationToken) {
        var (ok, message) = await operations.SubscribeAsync(request.Email, cancellationToken);
        return ok ? Results.Ok(new { message }) : HttpErrors.BadRequest(message);
    }

    private static async Task<IResult> ConfirmSubscription(
        [FromBody] CommentNotificationConfirmRequest request,
        CommentOperations operations,
        CancellationToken cancellationToken) {
        var (ok, message) = await operations.ConfirmSubscriptionAsync(request.Token, cancellationToken);
        return ok ? Results.Ok(new { message }) : HttpErrors.BadRequest(message);
    }

    private static async Task<IResult> Accept(string id, [FromBody] CommentDecisionRequest? request, CommentOperations operations, CancellationToken cancellationToken) {
        var comment = await operations.AcceptAsync(id, request?.Reason, cancellationToken);
        return comment == null ? HttpErrors.NotFound($"评论 {id} 不存在") : Results.Ok(comment);
    }

    private static async Task<IResult> Reject(string id, [FromBody] CommentDecisionRequest? request, CommentOperations operations, CancellationToken cancellationToken) {
        var comment = await operations.RejectAsync(id, request?.Reason, cancellationToken);
        return comment == null ? HttpErrors.NotFound($"评论 {id} 不存在") : Results.Ok(comment);
    }
}
