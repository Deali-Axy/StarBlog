using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace StarBlog.Api.Modules.Comments;

/// <summary>
/// 评论提交频率与重复内容检测（进程内 MemoryCache）。
/// </summary>
public sealed class CommentRateLimiter {
    private static readonly Regex MultiWhitespace = new(@"\s+", RegexOptions.Compiled);
    private readonly IMemoryCache _cache;
    private readonly CommentRateLimitOptions _options;

    public CommentRateLimiter(IMemoryCache cache, IOptions<CommentOptions> options) {
        _cache = cache;
        _options = options.Value.RateLimit;
    }

    /// <summary>返回拒绝原因；null 表示通过。通过后会计入计数并记录去重指纹。</summary>
    public string? TryAcquire(string? ip, string? userId, string postId, string content) {
        var bucket = string.IsNullOrWhiteSpace(userId)
            ? $"ip:{(string.IsNullOrWhiteSpace(ip) ? "unknown" : ip.Trim())}"
            : $"user:{userId.Trim()}";

        if (!TryIncrement($"comment-rl:{bucket}:m", TimeSpan.FromMinutes(1), _options.PerMinute)) {
            return "发表过于频繁，请稍后再试（每分钟限制）";
        }

        if (!TryIncrement($"comment-rl:{bucket}:h", TimeSpan.FromHours(1), _options.PerHour)) {
            return "发表过于频繁，请稍后再试（每小时限制）";
        }

        var hash = HashContent(postId, content);
        var dupKey = $"comment-dup:{bucket}:{hash}";
        if (_cache.TryGetValue(dupKey, out _)) {
            return "检测到重复评论，请勿短时间内重复提交相同内容";
        }

        _cache.Set(dupKey, 1, TimeSpan.FromMinutes(Math.Max(1, _options.DuplicateWindowMinutes)));
        return null;
    }

    private bool TryIncrement(string key, TimeSpan window, int limit) {
        if (limit <= 0) return true;
        var count = _cache.GetOrCreate(key, entry => {
            entry.AbsoluteExpirationRelativeToNow = window;
            return 0;
        });
        if (count >= limit) return false;
        _cache.Set(key, count + 1, window);
        return true;
    }

    internal static string NormalizeContent(string content) =>
        MultiWhitespace.Replace(content.Trim(), " ");

    internal static string HashContent(string postId, string content) {
        var normalized = $"{postId}\n{NormalizeContent(content)}";
        var bytes = SHA256.HashData(Encoding.Unicode.GetBytes(normalized));
        return Convert.ToHexString(bytes);
    }
}
