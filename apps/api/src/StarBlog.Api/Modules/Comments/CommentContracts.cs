using System.ComponentModel.DataAnnotations;
using StarBlog.Api.Modules.Comments.Domain;

namespace StarBlog.Api.Modules.Comments;

/// <summary>评论对外契约（两级线程：根 + 扁平 replies）。</summary>
public sealed class CommentResponse {
    public required string Id { get; init; }
    public string? ParentId { get; init; }
    public required string ThreadRootId { get; init; }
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

    /// <summary>被回复评论 ID（等于 ParentId）。</summary>
    public string? ReplyToId { get; init; }

    /// <summary>被回复者展示名；父隐藏时为「已隐藏用户」。</summary>
    public string? ReplyToDisplayName { get; init; }

    /// <summary>父评论被隐藏时的墓碑占位。</summary>
    public bool Placeholder { get; init; }

    /// <summary>该根下可见回复总数（含未在本页展开的）。</summary>
    public int ReplyTotalCount { get; init; }

    /// <summary>是否还有更多回复可分页加载。</summary>
    public bool HasMoreReplies { get; init; }

    /// <summary>扁平回复列表（仅根节点填充）。</summary>
    public List<CommentResponse>? Replies { get; init; }

    /// <summary>已废弃的嵌套树字段；恒为 null。</summary>
    public List<CommentResponse>? Comments { get; init; }

    public static CommentResponse From(
        Comment comment,
        string? replyToDisplayName = null,
        bool placeholder = false,
        IEnumerable<CommentResponse>? replies = null,
        int replyTotalCount = 0,
        bool hasMoreReplies = false) {
        var displayName = placeholder
            ? "已隐藏评论"
            : !string.IsNullOrWhiteSpace(comment.DisplayName)
                ? comment.DisplayName
                : comment.AnonymousUser?.Name ?? "匿名";
        var threadRootId = string.IsNullOrWhiteSpace(comment.ThreadRootId) ? comment.Id : comment.ThreadRootId;
        return new CommentResponse {
            Id = comment.Id,
            ParentId = comment.ParentId,
            ThreadRootId = threadRootId,
            PostId = comment.PostId,
            Content = placeholder ? string.Empty : comment.Content,
            Visible = comment.Visible,
            IsNeedAudit = comment.IsNeedAudit,
            Reason = placeholder ? null : comment.Reason,
            CreatedTime = comment.CreatedTime,
            DisplayName = displayName,
            AnonymousUserName = displayName,
            Url = placeholder ? null : comment.Url ?? comment.AnonymousUser?.Url,
            AuthorKind = string.IsNullOrWhiteSpace(comment.AuthorKind) ? CommentAuthorKinds.Guest : comment.AuthorKind,
            ReplyToId = comment.ParentId,
            ReplyToDisplayName = replyToDisplayName,
            Placeholder = placeholder,
            ReplyTotalCount = replyTotalCount,
            HasMoreReplies = hasMoreReplies,
            Replies = replies?.ToList(),
            Comments = null
        };
    }
}

/// <summary>按文章拉取的两级线程分页结果。</summary>
public sealed class CommentThreadsResponse {
    public required IReadOnlyList<CommentResponse> Items { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }

    /// <summary>帖内 Visible==true 的评论行数（含墓碑线程下的可见回复）。</summary>
    public int PublicCommentCount { get; init; }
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
