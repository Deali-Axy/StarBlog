using EasyImageSharp;
using Microsoft.AspNetCore.Mvc;
using StarBlog.Api.Hosting.Authentication;
using StarBlog.Api.Shared;

namespace StarBlog.Api.Modules.Media;

/// <summary>
/// 摄影作品与精选图片 HTTP 边界。
/// </summary>
public static class MediaEndpoints {
    public static IEndpointRouteBuilder MapMediaEndpoints(this IEndpointRouteBuilder endpoints) {
        var photos = endpoints.MapGroup("/api/v1/photos").WithTags("photo").WithGroupName("photo");
        photos.MapGet("/", ListAsync).AllowAnonymous();
        photos.MapGet("/{id}", GetAsync).AllowAnonymous();
        photos.MapGet("/{id}/thumbnail", GetThumbAsync).AllowAnonymous();
        photos.MapPost("/", CreateAsync).RequireAuthorization(AuthPolicies.Admin).DisableAntiforgery();
        photos.MapPut("/{id}", UpdateAsync).RequireAuthorization(AuthPolicies.Admin);
        photos.MapDelete("/{id}", DeleteAsync).RequireAuthorization(AuthPolicies.Admin);
        photos.MapPost("/{id}/featured-photo", SetFeaturedAsync).RequireAuthorization(AuthPolicies.Admin);
        photos.MapDelete("/{id}/featured-photo", CancelFeaturedAsync).RequireAuthorization(AuthPolicies.Admin);

        endpoints.MapGet("/api/v1/featured-photos", GetFeaturedAsync)
            .AllowAnonymous()
            .WithTags("photo")
            .WithGroupName("photo");
        return endpoints;
    }

    private static Task<PageResult<PhotoResponse>> ListAsync(
        MediaOperations operations,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default) =>
        operations.GetPagedAsync(page, pageSize, cancellationToken);

    private static async Task<IResult> GetAsync(string id, MediaOperations operations, CancellationToken cancellationToken) {
        var photo = await operations.GetByIdAsync(id, cancellationToken);
        return photo == null ? HttpErrors.NotFound($"图片 {id} 不存在") : Results.Ok(photo);
    }

    private static async Task<IResult> GetThumbAsync(
        string id,
        MediaOperations operations,
        HttpResponse response,
        [FromQuery] int width = 300,
        [FromQuery] int quality = 85,
        CancellationToken cancellationToken = default) {
        if (width is < 1 or > 2000) return HttpErrors.BadRequest("width 参数范围为 1-2000");
        if (quality is < 1 or > 100) return HttpErrors.BadRequest("quality 参数范围为 1-100");
        var thumbnail = await operations.GetThumbAsync(id, width, quality, cancellationToken);
        if (thumbnail == null) return HttpErrors.NotFound($"图片 {id} 不存在");
        response.Headers.CacheControl = "public, max-age=604800";
        return Results.File(thumbnail.Bytes, "image/jpeg", entityTag: thumbnail.EntityTag);
    }

    private static async Task<IResult> CreateAsync(
        HttpRequest request,
        MediaOperations operations,
        CancellationToken cancellationToken) {
        var form = await request.ReadFormAsync(cancellationToken);
        var file = form.Files.GetFile("file");
        if (file == null) return HttpErrors.BadRequest("请上传图片文件");
        var title = form["title"].ToString();
        var location = form["location"].ToString();
        await using var stream = file.OpenReadStream();
        try {
            var photo = await operations.AddAsync(title, location, stream, cancellationToken);
            return Results.Ok(photo);
        }
        catch (ImageSizeLimitExceededException) {
            return HttpErrors.BadRequest("图片超过处理上限：文件 32 MiB、单帧 5000 万像素、全部帧合计 1 亿像素");
        }
        catch (ImageFormatException) {
            return HttpErrors.BadRequest("图片格式不支持或内容已损坏");
        }
    }

    private static async Task<IResult> UpdateAsync(
        string id,
        [FromBody] PhotoUpdateRequest request,
        MediaOperations operations,
        CancellationToken cancellationToken) {
        var photo = await operations.UpdateAsync(id, request, cancellationToken);
        return photo == null ? HttpErrors.NotFound($"图片 {id} 不存在") : Results.Ok(photo);
    }

    private static async Task<IResult> DeleteAsync(string id, MediaOperations operations, CancellationToken cancellationToken) {
        var deleted = await operations.DeleteAsync(id, cancellationToken);
        return deleted ? Results.NoContent() : HttpErrors.NotFound($"图片 {id} 不存在");
    }

    private static async Task<IResult> SetFeaturedAsync(string id, MediaOperations operations, CancellationToken cancellationToken) {
        var featured = await operations.SetFeaturedAsync(id, cancellationToken);
        return featured == null ? HttpErrors.NotFound($"图片 {id} 不存在") : Results.Ok(featured);
    }

    private static async Task<IResult> CancelFeaturedAsync(string id, MediaOperations operations, CancellationToken cancellationToken) {
        var cancelled = await operations.CancelFeaturedAsync(id, cancellationToken);
        return cancelled ? Results.NoContent() : HttpErrors.NotFound($"图片 {id} 不存在或未推荐");
    }

    private static Task<IReadOnlyList<PhotoResponse>> GetFeaturedAsync(MediaOperations operations, CancellationToken cancellationToken) =>
        operations.GetFeaturedAsync(cancellationToken);
}
