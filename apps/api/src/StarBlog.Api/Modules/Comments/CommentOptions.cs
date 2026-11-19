namespace StarBlog.Api.Modules.Comments;

/// <summary>评论限流与去重配置（Comments:RateLimit）。</summary>
public sealed class CommentOptions {
    public const string SectionName = "Comments";

    public CommentRateLimitOptions RateLimit { get; set; } = new();
}

/// <summary>按 IP（ForwardedHeaders 解析后）限流与重复内容窗口。</summary>
public sealed class CommentRateLimitOptions {
    public int PerMinute { get; set; } = 5;
    public int PerHour { get; set; } = 30;
    public int DuplicateWindowMinutes { get; set; } = 10;
}
