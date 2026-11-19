using System.ComponentModel.DataAnnotations;
using StarBlog.Api.Modules.Comments.Domain;

namespace StarBlog.Api.Modules.Comments;

/// <summary>评论对外契约。</summary>
public sealed class CommentResponse {
    public required string Id { get; init; }
    public string? ParentId { get; init; }
    public required string PostId { get; init; }
    public required string Content { get; init; }
    public bool Visible { get; init; }
    public bool IsNeedAudit { get; init; }
    public string? Reason { get; init; }
    public DateTime CreatedTime { get; init; }

    /// <summary>展示名快照。</summary>
    public required string DisplayName { get; init; }

    /// <summary>兼容旧客户端：等于 DisplayName。</summary>
    public string? AnonymousUserName { get; init; }

    public string? Url { get; init; }
    public required string AuthorKind { get; init; }
    public List<CommentResponse>? Comments { get; init; }

    public static CommentResponse From(Comment comment, bool includeReplies = false) {
        var displayName = !string.IsNullOrWhiteSpace(comment.DisplayName)
            ? comment.DisplayName
            : comment.AnonymousUser?.Name ?? "匿名";
        return new CommentResponse {
            Id = comment.Id,
            ParentId = comment.ParentId,
            PostId = comment.PostId,
            Content = comment.Content,
            Visible = comment.Visible,
            IsNeedAudit = comment.IsNeedAudit,
            Reason = comment.Reason,
            CreatedTime = comment.CreatedTime,
            DisplayName = displayName,
            AnonymousUserName = displayName,
            Url = comment.Url ?? comment.AnonymousUser?.Url,
            AuthorKind = string.IsNullOrWhiteSpace(comment.AuthorKind) ? CommentAuthorKinds.Guest : comment.AuthorKind,
            Comments = includeReplies ? comment.Replies.Select(reply => From(reply, true)).ToList() : null
        };
    }
}

/// <summary>发表评论。邮箱可选；勾选通知时邮箱必填。</summary>
public sealed class CommentCreateRequest {
    [Required]
    public string PostId { get; init; } = string.Empty;
    public string? ParentId { get; init; }

    [Required, StringLength(5000, MinimumLength = 1)]
    public string Content { get; init; } = string.Empty;

    /// <summary>昵称；服务端写入 DisplayName。</summary>
    [Required, StringLength(64, MinimumLength = 1)]
    public string UserName { get; init; } = string.Empty;

    [EmailAddress, StringLength(256)]
    public string? Email { get; init; }

    [StringLength(512)]
    public string? Url { get; init; }

    /// <summary>有回复时通知我；为 true 时必须提供合法 Email。</summary>
    public bool NotifyOnReply { get; init; }
}

/// <summary>单独创建或轮转确认邮件的订阅请求。</summary>
public sealed class CommentNotificationSubscribeRequest {
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; init; } = string.Empty;
}

/// <summary>确认回复通知订阅。</summary>
public sealed class CommentNotificationConfirmRequest {
    [Required, StringLength(64, MinimumLength = 8)]
    public string Token { get; init; } = string.Empty;
}

/// <summary>审核意见。</summary>
public sealed class CommentDecisionRequest {
    public string? Reason { get; init; }
}
