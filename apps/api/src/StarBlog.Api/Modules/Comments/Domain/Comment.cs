namespace StarBlog.Api.Modules.Comments.Domain;

/// <summary>
/// 文章评论。展示名与联系邮箱快照在评论行上；新发表不再写入 anonymous_user。
/// </summary>
public sealed class Comment {
    public string Id { get; set; } = string.Empty;
    public string? ParentId { get; set; }
    public Comment? Parent { get; set; }
    public List<Comment> Replies { get; set; } = [];
    public string PostId { get; set; } = string.Empty;

    /// <summary>讨论根 ID。顶层等于自身 Id；回复等于祖先根 Id。</summary>
    public string ThreadRootId { get; set; } = string.Empty;

    /// <summary>遗留匿名用户 FK；新评论恒为 null。</summary>
    public string? AnonymousUserId { get; set; }
    public AnonymousUser? AnonymousUser { get; set; }

    /// <summary>登录用户 ID（PR5/PR6 写入）；PR2 建列。</summary>
    public string? UserId { get; set; }

    /// <summary>展示名快照；展示唯一来源。</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>可选联系邮箱；不做身份键。</summary>
    public string? ContactEmail { get; set; }

    /// <summary>可选个人主页（仅 http/https）。</summary>
    public string? Url { get; set; }

    /// <summary>作者种类：guest / blogger / author / ai。</summary>
    public string AuthorKind { get; set; } = CommentAuthorKinds.Guest;

    public string? UserAgent { get; set; }
    public string Content { get; set; } = string.Empty;
    public bool Visible { get; set; }
    public bool IsNeedAudit { get; set; }
    public string? Reason { get; set; }
    public DateTime CreatedTime { get; set; }
    public DateTime UpdatedTime { get; set; }
}

/// <summary>评论作者种类常量。</summary>
public static class CommentAuthorKinds {
    public const string Guest = "guest";
    public const string Blogger = "blogger";
    public const string Author = "author";
    public const string Ai = "ai";
}

/// <summary>
/// 遗留匿名评论用户。发表路径冻结写入；仅供历史 FK 与通知祖父读取。
/// </summary>
public sealed class AnonymousUser {
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Url { get; set; }
    public string? Ip { get; set; }
    public DateTime CreatedTime { get; set; }
    public DateTime UpdatedTime { get; set; }
}

/// <summary>
/// 回复邮件订阅。未确认不发回复通知。
/// </summary>
public sealed class CommentNotificationSubscription {
    public string Email { get; set; } = string.Empty;
    public string ConfirmToken { get; set; } = string.Empty;
    public DateTime? ConfirmedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
