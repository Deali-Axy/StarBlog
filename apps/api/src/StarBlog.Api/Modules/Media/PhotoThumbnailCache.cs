using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Net.Http.Headers;

namespace StarBlog.Api.Modules.Media;

internal sealed record PhotoThumbnail(byte[] Bytes, EntityTagHeaderValue EntityTag);

public sealed class PhotoThumbnailCache : IDisposable {
    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = 32 * 1024 * 1024 });
    // Limit parallel decodes and let requests for the same variant share the result.
    private readonly SemaphoreSlim[] _encoders = [new(1), new(1)];

    private sealed record CacheKey(string Path, DateTime LastWriteTime, long Length, int Width, int Quality);

    internal async Task<PhotoThumbnail?> GetAsync(string path, int width, int quality, CancellationToken cancellationToken) {
        var source = new FileInfo(path);
        if (!source.Exists) return null;
        var key = new CacheKey(path, source.LastWriteTimeUtc, source.Length, width, quality);
        if (_cache.TryGetValue<PhotoThumbnail>(key, out var thumbnail)) return thumbnail;

        var encoder = _encoders[(uint)key.GetHashCode() % _encoders.Length];
        await encoder.WaitAsync(cancellationToken);
        try {
            if (_cache.TryGetValue<PhotoThumbnail>(key, out thumbnail)) return thumbnail;

            var bytes = await MediaOperations.EncodeThumbnailAsync(path, width, quality, cancellationToken);
            thumbnail = new PhotoThumbnail(bytes, new EntityTagHeaderValue($"\"{Convert.ToHexString(SHA256.HashData(bytes))}\""));
            _cache.Set(key, thumbnail, new MemoryCacheEntryOptions {
                Size = bytes.Length + 512,
                SlidingExpiration = TimeSpan.FromHours(1)
            });
            return thumbnail;
        }
        catch (FileNotFoundException) {
            return null;
        }
        catch (DirectoryNotFoundException) {
            return null;
        }
        finally {
            encoder.Release();
        }
    }

    public void Dispose() {
        _cache.Dispose();
        foreach (var encoder in _encoders) encoder.Dispose();
    }
}
