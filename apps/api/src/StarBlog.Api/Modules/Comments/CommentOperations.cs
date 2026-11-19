using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using StarBlog.Api.Infrastructure.Persistence;
using StarBlog.Api.Infrastructure.Time;
using StarBlog.Api.Modules.Comments.Domain;
using StarBlog.Api.Modules.Configuration;
using StarBlog.Api.Modules.Content;
using StarBlog.Api.Modules.Notifications;
using StarBlog.Api.Shared;

namespace StarBlog.Api.Modules.Comments;

/// <summary>
/// 评论发表、订阅确认、审核与回复通知。不再使用邮箱 OTP；发表路径不写入 anonymous_user。
/// </summary>
public sealed class CommentOperations {
    private static readonly Regex EmailPattern = new(@"[^@ \t\r\n]+@[^@ \t\r\n]+\.[^@ \t\r\n]+", RegexOptions.Compiled);
    private static readonly Regex UrlSchemePattern = new(@"^https?://", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DisplayNameUrlPattern = new(@"https?://", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly StarBlogDbContext _db;
    private readonly INotificationOutbox _outbox;
    private readonly IPublishedContentQueries _posts;
    private readonly ISiteConfiguration _configuration;
    private readonly CommentFilter _filter;
    private readonly CommentRateLimiter _rateLimiter;
    private readonly IClock _clock;

    public CommentOperations(
        StarBlogDbContext db,
        INotificationOutbox outbox,
        IPublishedContentQueries posts,
        ISiteConfiguration configuration,
        CommentFilter filter,
        CommentRateLimiter rateLimiter,
        IClock clock) {
        _db = db;
        _outbox = outbox;
        _posts = posts;
        _configuration = configuration;
        _filter = filter;
        _rateLimiter = rateLimiter;
        _clock = clock;
    }

    public static bool IsValidEmail(string? email) =>
        !string.IsNullOrWhiteSpace(email) && email.Length >= 7 && email.Length <= 256 && EmailPattern.IsMatch(email);

    public static string? NormalizeEmail(string? email) {
        if (string.IsNullOrWhiteSpace(email)) return null;
        var normalized = email.Trim().ToLowerInvariant();
        return IsValidEmail(normalized) ? normalized : null;
    }

    public async Task<PageResult<CommentResponse>> GetPagedAsync(int page, int pageSize, string? postId, bool adminMode, CancellationToken cancellationToken) {
        page = Paging.NormalizePage(page);
        pageSize = Paging.NormalizePageSize(pageSize);
        var query = _db.Comments.AsNoTracking().Include(comment => comment.AnonymousUser).AsQueryable();
        if (!adminMode) query = query.Where(comment => comment.Visible);
        if (!string.IsNullOrWhiteSpace(postId)) query = query.Where(comment => comment.PostId == postId);
        query = query.OrderByDescending(comment => comment.CreatedTime);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PageResult<CommentResponse> {
            Items = items.Select(comment => CommentResponse.From(comment)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    public const int DefaultReplyPreviewLimit = 20;

    /// <summary>按文章拉取两级线程（根分页 + 每根预览扁平 replies + 墓碑）。</summary>
    public async Task<CommentThreadsResponse> GetThreadsByPostAsync(
        string postId,
        int page,
        int pageSize,
        int replyLimit = DefaultReplyPreviewLimit,
        CancellationToken cancellationToken = default) {
        page = Paging.NormalizePage(page);
        pageSize = Paging.NormalizePageSize(pageSize);
        replyLimit = Math.Clamp(replyLimit, 1, 100);

        var publicCommentCount = await _db.Comments.AsNoTracking()
            .CountAsync(comment => comment.PostId == postId && comment.Visible, cancellationToken);

        var visibles = await _db.Comments.AsNoTracking()
            .Where(comment => comment.PostId == postId && comment.Visible)
            .OrderBy(comment => comment.CreatedTime)
            .ToListAsync(cancellationToken);

        var neededRootIds = visibles
            .Select(comment => string.IsNullOrWhiteSpace(comment.ThreadRootId) ? comment.Id : comment.ThreadRootId)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var roots = neededRootIds.Count == 0
            ? []
            : await _db.Comments.AsNoTracking()
                .Where(comment => neededRootIds.Contains(comment.Id))
                .ToListAsync(cancellationToken);

        var missingRootIds = neededRootIds.Except(roots.Select(root => root.Id), StringComparer.Ordinal).ToList();
        foreach (var missingId in missingRootIds) {
            // Orphaned visible reply whose root row is gone: synthesize a tombstone shell.
            roots.Add(new Comment {
                Id = missingId,
                ThreadRootId = missingId,
                PostId = postId,
                DisplayName = "已隐藏评论",
                Visible = false,
                CreatedTime = visibles.Where(item => item.ThreadRootId == missingId).Select(item => item.CreatedTime).DefaultIfEmpty(_clock.Now).Min()
            });
        }

        var parentIds = visibles
            .Select(comment => comment.ParentId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Cast<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var lookupIds = parentIds.Concat(neededRootIds).Distinct(StringComparer.Ordinal).ToList();
        var nameLookup = await _db.Comments.AsNoTracking()
            .Where(comment => lookupIds.Contains(comment.Id))
            .Select(comment => new { comment.Id, comment.DisplayName, comment.Visible })
            .ToListAsync(cancellationToken);
        var displayNames = nameLookup.ToDictionary(
            item => item.Id,
            item => string.IsNullOrWhiteSpace(item.DisplayName)
                ? (item.Visible ? "匿名" : "已隐藏用户")
                : item.DisplayName,
            StringComparer.Ordinal);
        foreach (var visible in visibles) {
            displayNames[visible.Id] = string.IsNullOrWhiteSpace(visible.DisplayName) ? "匿名" : visible.DisplayName;
        }

        var orderedRoots = roots
            .OrderByDescending(root => root.CreatedTime)
            .ThenByDescending(root => root.Id, StringComparer.Ordinal)
            .ToList();
        var totalThreads = orderedRoots.Count;
        var pageRoots = orderedRoots.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        var items = pageRoots.Select(root => {
            var rootId = root.Id;
            var threadReplies = visibles
                .Where(comment =>
                    string.Equals(
                        string.IsNullOrWhiteSpace(comment.ThreadRootId) ? comment.Id : comment.ThreadRootId,
                        rootId,
                        StringComparison.Ordinal)
                    && !string.Equals(comment.Id, rootId, StringComparison.Ordinal))
                .OrderBy(comment => comment.CreatedTime)
                .ThenBy(comment => comment.Id, StringComparer.Ordinal)
                .ToList();
            var replyTotal = threadReplies.Count;
            var preview = threadReplies.Take(replyLimit)
                .Select(reply => CommentResponse.From(
                    reply,
                    replyToDisplayName: ResolveReplyToDisplayName(reply.ParentId, displayNames)))
                .ToList();
            var placeholder = !root.Visible;
            return CommentResponse.From(
                root,
                placeholder: placeholder,
                replies: preview.Count == 0 ? null : preview,
                replyTotalCount: replyTotal,
                hasMoreReplies: replyTotal > preview.Count);
        }).ToList();

        return new CommentThreadsResponse {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalThreads,
            TotalPages = pageSize <= 0 ? 0 : (int)Math.Ceiling(totalThreads / (double)pageSize),
            PublicCommentCount = publicCommentCount
        };
    }

    /// <summary>分页加载某讨论下的扁平回复。</summary>
    public async Task<PageResult<CommentResponse>?> GetThreadRepliesAsync(
        string rootId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default) {
        page = Paging.NormalizePage(page);
        pageSize = Paging.NormalizePageSize(pageSize);

        var root = await _db.Comments.AsNoTracking().FirstOrDefaultAsync(comment => comment.Id == rootId, cancellationToken);
        if (root == null) {
            var hasVisibleChildren = await _db.Comments.AsNoTracking()
                .AnyAsync(comment => comment.ThreadRootId == rootId && comment.Visible, cancellationToken);
            if (!hasVisibleChildren) return null;
        }

        var query = _db.Comments.AsNoTracking()
            .Where(comment => comment.ThreadRootId == rootId && comment.Visible && comment.Id != rootId)
            .OrderBy(comment => comment.CreatedTime)
            .ThenBy(comment => comment.Id);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

        var parentIds = items.Select(item => item.ParentId).Where(id => !string.IsNullOrWhiteSpace(id)).Cast<string>().Distinct().ToList();
        var names = await _db.Comments.AsNoTracking()
            .Where(comment => parentIds.Contains(comment.Id))
            .Select(comment => new { comment.Id, comment.DisplayName, comment.Visible })
            .ToListAsync(cancellationToken);
        var displayNames = names.ToDictionary(
            item => item.Id,
            item => string.IsNullOrWhiteSpace(item.DisplayName)
                ? (item.Visible ? "匿名" : "已隐藏用户")
                : item.DisplayName,
            StringComparer.Ordinal);

        return new PageResult<CommentResponse> {
            Items = items.Select(item => CommentResponse.From(item, ResolveReplyToDisplayName(item.ParentId, displayNames))).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    private static string? ResolveReplyToDisplayName(string? parentId, IReadOnlyDictionary<string, string> displayNames) {
        if (string.IsNullOrWhiteSpace(parentId)) return null;
        return displayNames.TryGetValue(parentId, out var name) ? name : "已隐藏用户";
    }

    /// <summary>
    /// 发表评论。成功时 Error 为 null；失败时 StatusCode 为 400/409/429。
    /// </summary>
    public async Task<(CommentResponse? Comment, string? Error, int StatusCode, string Message)> AddAsync(
        CommentCreateRequest request,
        string? ip,
        string? userAgent,
        string? userId = null,
        CancellationToken cancellationToken = default) {
        var validationError = ValidateCreateRequest(request);
        if (validationError != null) return (null, validationError, StatusCodes.Status400BadRequest, validationError);

        var rateError = _rateLimiter.TryAcquire(ip, userId, request.PostId, request.Content);
        if (rateError != null) {
            var status = rateError.Contains("重复", StringComparison.Ordinal) ? StatusCodes.Status409Conflict : StatusCodes.Status429TooManyRequests;
            return (null, rateError, status, rateError);
        }

        var displayName = request.UserName.Trim();
        var contactEmail = NormalizeEmail(request.Email);
        var url = NormalizeUrl(request.Url);
        var parentId = string.IsNullOrWhiteSpace(request.ParentId) ? null : request.ParentId.Trim();
        string threadRootId;
        string? replyToDisplayName = null;
        if (parentId == null) {
            threadRootId = string.Empty; // filled with Id after allocation
        }
        else {
            var parent = await _db.Comments.AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == parentId, cancellationToken);
            if (parent == null) return (null, "父评论不存在", StatusCodes.Status400BadRequest, "父评论不存在");
            if (!string.Equals(parent.PostId, request.PostId.Trim(), StringComparison.Ordinal)) {
                return (null, "父评论不属于该文章", StatusCodes.Status400BadRequest, "父评论不属于该文章");
            }

            threadRootId = string.IsNullOrWhiteSpace(parent.ThreadRootId) ? parent.Id : parent.ThreadRootId;
            replyToDisplayName = parent.Visible
                ? (string.IsNullOrWhiteSpace(parent.DisplayName) ? "匿名" : parent.DisplayName)
                : "已隐藏用户";
        }

        var commentId = Guid.NewGuid().ToString("N")[..16];
        if (parentId == null) threadRootId = commentId;

        var comment = new Comment {
            Id = commentId,
            ParentId = parentId,
            ThreadRootId = threadRootId,
            PostId = request.PostId.Trim(),
            AnonymousUserId = null,
            UserId = userId,
            DisplayName = displayName,
            ContactEmail = contactEmail,
            Url = url,
            AuthorKind = CommentAuthorKinds.Guest,
            UserAgent = userAgent,
            Content = request.Content.Trim(),
            CreatedTime = _clock.Now,
            UpdatedTime = _clock.Now
        };

        string message;
        if (_filter.ContainsBadWord(comment.Content)) {
            comment.IsNeedAudit = true;
            comment.Visible = false;
            message = "小管家发现您可能使用了不良用语，该评论将在审核通过后展示~";
        }
        else {
            comment.Visible = true;
            message = "评论由小管家审核通过，感谢您参与讨论~";
        }

        _db.Comments.Add(comment);

        if (request.NotifyOnReply) {
            await UpsertSubscriptionAndMaybeSendConfirmAsync(contactEmail!, displayName, cancellationToken);
        }

        if (comment.ParentId != null && comment.Visible) {
            await EnqueueReplyNotificationAsync(comment, cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return (CommentResponse.From(comment, replyToDisplayName), null, StatusCodes.Status200OK, message);
    }

    /// <summary>创建或轮转订阅确认邮件。</summary>
    public async Task<(bool Ok, string Message)> SubscribeAsync(string email, CancellationToken cancellationToken) {
        var normalized = NormalizeEmail(email);
        if (normalized == null) return (false, "提供的邮箱地址无效");
        await UpsertSubscriptionAndMaybeSendConfirmAsync(normalized, normalized, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return (true, "若该邮箱尚未确认，我们已发送确认邮件；确认前不会发送回复通知。");
    }

    /// <summary>凭 token 确认订阅。</summary>
    public async Task<(bool Ok, string Message)> ConfirmSubscriptionAsync(string token, CancellationToken cancellationToken) {
        if (string.IsNullOrWhiteSpace(token)) return (false, "确认令牌无效");
        var subscription = await _db.CommentNotificationSubscriptions
            .FirstOrDefaultAsync(item => item.ConfirmToken == token.Trim(), cancellationToken);
        if (subscription == null) return (false, "确认令牌无效或已过期");
        if (subscription.ConfirmedAt == null) {
            subscription.ConfirmedAt = _clock.Now;
            subscription.UpdatedAt = _clock.Now;
            await _db.SaveChangesAsync(cancellationToken);
        }

        return (true, "已确认订阅，之后该邮箱收到的回复将发送通知。");
    }

    public async Task<CommentResponse?> AcceptAsync(string id, string? reason, CancellationToken cancellationToken) {
        var comment = await _db.Comments.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (comment == null) return null;
        var wasNeedAudit = comment.IsNeedAudit;
        var wasVisible = comment.Visible;
        comment.Visible = true;
        comment.IsNeedAudit = false;
        comment.Reason = reason;
        comment.UpdatedTime = _clock.Now;
        if (comment.ParentId != null && (wasNeedAudit || !wasVisible)) {
            await EnqueueReplyNotificationAsync(comment, cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return CommentResponse.From(comment);
    }

    public async Task<CommentResponse?> RejectAsync(string id, string? reason, CancellationToken cancellationToken) {
        var comment = await _db.Comments.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (comment == null) return null;
        comment.Visible = false;
        comment.IsNeedAudit = false;
        comment.Reason = reason;
        comment.UpdatedTime = _clock.Now;
        await _db.SaveChangesAsync(cancellationToken);
        return CommentResponse.From(comment);
    }

    private static string? ValidateCreateRequest(CommentCreateRequest request) {
        if (string.IsNullOrWhiteSpace(request.PostId)) return "文章 ID 无效";
        var content = request.Content?.Trim() ?? "";
        if (content.Length is < 1 or > 5000) return "评论内容长度须在 1 到 5000 个字符之间";
        var name = request.UserName?.Trim() ?? "";
        if (name.Length is < 1 or > 64) return "昵称长度须在 1 到 64 个字符之间";
        if (DisplayNameUrlPattern.IsMatch(name)) return "昵称不能包含网址";
        if (!string.IsNullOrWhiteSpace(request.Email) && NormalizeEmail(request.Email) == null) return "提供的邮箱地址无效";
        if (request.NotifyOnReply && NormalizeEmail(request.Email) == null) return "开启回复通知时必须填写有效邮箱";
        if (!string.IsNullOrWhiteSpace(request.Url) && NormalizeUrl(request.Url) == null) return "个人主页仅支持 http 或 https 链接";
        return null;
    }

    private static string? NormalizeUrl(string? url) {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var trimmed = url.Trim();
        if (trimmed.Length > 512) return null;
        if (!UrlSchemePattern.IsMatch(trimmed)) return null;
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme is not ("http" or "https")) return null;
        return trimmed;
    }

    private async Task UpsertSubscriptionAndMaybeSendConfirmAsync(string normalizedEmail, string toName, CancellationToken cancellationToken) {
        var existing = await _db.CommentNotificationSubscriptions
            .FirstOrDefaultAsync(item => item.Email == normalizedEmail, cancellationToken);
        if (existing?.ConfirmedAt != null) {
            existing.UpdatedAt = _clock.Now;
            return;
        }

        var token = Guid.NewGuid().ToString("N");
        if (existing == null) {
            existing = new CommentNotificationSubscription {
                Email = normalizedEmail,
                ConfirmToken = token,
                ConfirmedAt = null,
                CreatedAt = _clock.Now,
                UpdatedAt = _clock.Now
            };
            _db.CommentNotificationSubscriptions.Add(existing);
        }
        else {
            existing.ConfirmToken = token;
            existing.UpdatedAt = _clock.Now;
        }

        var baseUrl = (await _configuration.GetAsync("host", cancellationToken) ?? "https://blog.deali.cn").TrimEnd('/');
        var confirmUrl = $"{baseUrl}/comments/notify/confirm?token={Uri.EscapeDataString(token)}";
        var encoder = HtmlEncoder.Default;
        var subject = "[StarBlog]请确认评论回复通知";
        var body = $"""
            <p>你好，{encoder.Encode(toName)}：</p>
            <p>请点击以下链接确认接收评论回复通知。确认前我们不会向该邮箱发送回复提醒。</p>
            <p><a href="{encoder.Encode(confirmUrl)}">{encoder.Encode(confirmUrl)}</a></p>
            <p>如果您没有请求此邮件，请忽略。</p>
            """;
        await _outbox.EnqueueEmailAsync(subject, body, toName, normalizedEmail, $"comment-notify-confirm:{normalizedEmail}:{token}", cancellationToken);
    }

    private async Task EnqueueReplyNotificationAsync(Comment reply, CancellationToken cancellationToken) {
        if (reply.ParentId == null || !reply.Visible) return;

        var parent = await _db.Comments
            .Include(comment => comment.AnonymousUser)
            .FirstOrDefaultAsync(comment => comment.Id == reply.ParentId, cancellationToken);
        if (parent == null) return;

        var parentEmail = NormalizeEmail(parent.ContactEmail ?? parent.AnonymousUser?.Email);
        if (parentEmail == null) return;

        var subscription = await _db.CommentNotificationSubscriptions.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Email == parentEmail, cancellationToken);
        if (subscription?.ConfirmedAt == null) return;

        var replierEmail = NormalizeEmail(reply.ContactEmail);
        if (replierEmail != null && string.Equals(replierEmail, parentEmail, StringComparison.Ordinal)) return;
        if (reply.UserId != null && parent.UserId != null && reply.UserId == parent.UserId) return;

        var parentDisplay = !string.IsNullOrWhiteSpace(parent.DisplayName)
            ? parent.DisplayName
            : parent.AnonymousUser?.Name ?? "读者";
        var replyDisplay = !string.IsNullOrWhiteSpace(reply.DisplayName) ? reply.DisplayName : "读者";

        var post = await _posts.GetByIdAsync(reply.PostId, cancellationToken);
        var baseUrl = (await _configuration.GetAsync("host", cancellationToken) ?? "https://blog.deali.cn").TrimEnd('/');
        var postUrl = $"{baseUrl}{PublicContentPaths.Post(post?.Id ?? reply.PostId, post?.Slug)}";
        var encoder = HtmlEncoder.Default;
        var subject = $"[StarBlog]你在《{encoder.Encode(post?.Title ?? reply.PostId)}》下的评论收到了回复";
        var body = new StringBuilder();
        body.AppendLine($"<p>你好，{encoder.Encode(parentDisplay)}：</p>");
        body.AppendLine($"<p>你的评论收到了 <b>{encoder.Encode(replyDisplay)}</b> 的回复：</p>");
        body.AppendLine($"<blockquote style=\"margin:12px 0;padding:10px 12px;border-left:4px solid #ddd;background:#fafafa;\">{encoder.Encode(reply.Content).Replace("\n", "<br>")}</blockquote>");
        body.AppendLine($"<p>点击查看：<a href=\"{encoder.Encode(postUrl)}\">{encoder.Encode(postUrl)}</a></p>");
        await _outbox.EnqueueEmailAsync(subject, body.ToString(), parentDisplay, subscription.Email, $"comment-reply:{reply.Id}", cancellationToken);
    }

}
