using Microsoft.AspNetCore.Mvc;
using StarBlog.Api.Hosting.Authentication;
using StarBlog.Api.Shared;

namespace StarBlog.Api.Modules.Content;

/// <summary>
/// 文章、分类、精选、翻译与发布 HTTP 边界。
/// </summary>
public static class ContentEndpoints {
    public static IEndpointRouteBuilder MapContentEndpoints(this IEndpointRouteBuilder endpoints) {
        var posts = endpoints.MapGroup("/api/v1/posts").WithTags("blog").WithGroupName("blog");
        posts.MapGet("/", ListPosts).AllowAnonymous();
        posts.MapGet("/random", GetRandomPost).AllowAnonymous();
        posts.MapGet("/by-slug/{slug}", GetPostBySlug).AllowAnonymous();
        posts.MapGet("/{id}/related", GetRelatedPosts).AllowAnonymous();
        posts.MapGet("/{id}/translations", ListTranslations).AllowAnonymous();
        posts.MapGet("/{id}/translations/{language}", GetTranslation).AllowAnonymous();
        posts.MapGet("/{id}", GetPost).AllowAnonymous();
        posts.MapPost("/", CreatePost).RequireAuthorization(AuthPolicies.Admin);
        posts.MapPut("/{id}", UpdatePost).RequireAuthorization(AuthPolicies.Admin);
        posts.MapPut("/{id}/cover", SetCover).RequireAuthorization(AuthPolicies.Admin);
        posts.MapDelete("/{id}", DeletePost).RequireAuthorization(AuthPolicies.Admin);
        posts.MapPost("/imports", ImportMarkdown).RequireAuthorization(AuthPolicies.Admin).DisableAntiforgery();
        posts.MapPost("/{id}/images", UploadImage).RequireAuthorization(AuthPolicies.Admin).DisableAntiforgery();
        posts.MapPost("/{id}/featured-post", FeaturePost).RequireAuthorization(AuthPolicies.Admin);
        posts.MapPut("/{id}/top-placement", TopPost).RequireAuthorization(AuthPolicies.Admin);
        posts.MapPost("/{id}/translations", Translate).RequireAuthorization(AuthPolicies.Admin);

        var categories = endpoints.MapGroup("/api/v1/categories").WithTags("blog").WithGroupName("blog");
        categories.MapGet("/", ListCategories).AllowAnonymous();
        categories.MapGet("/tree", CategoryTree).AllowAnonymous();
        categories.MapGet("/word-cloud", WordCloud).AllowAnonymous();
        categories.MapPost("/", CreateCategory).RequireAuthorization(AuthPolicies.Admin);
        categories.MapPut("/{id:int}", UpdateCategory).RequireAuthorization(AuthPolicies.Admin);
        categories.MapDelete("/{id:int}", DeleteCategory).RequireAuthorization(AuthPolicies.Admin);
        categories.MapPost("/{id:int}/featured-category", FeatureCategory).RequireAuthorization(AuthPolicies.Admin);

        var channels = endpoints.MapGroup("/api/v1/admin/publication-channels")
            .RequireAuthorization(AuthPolicies.Admin)
            .WithTags("admin")
            .WithGroupName("admin");
        channels.MapGet("/", ListChannels);
        channels.MapPost("/", SaveChannel);

        endpoints.MapPost("/api/v1/admin/posts/{postId}/publications", PreparePublication)
            .RequireAuthorization(AuthPolicies.Admin)
            .WithTags("admin")
            .WithGroupName("admin");
        endpoints.MapPost("/api/v1/admin/publications/{id}/deliveries", DeliverPublication)
            .RequireAuthorization(AuthPolicies.Admin)
            .WithTags("admin")
            .WithGroupName("admin");
        return endpoints;
    }

    private static Task<PageResult<PostResponse>> ListPosts(
        ContentOperations operations,
        HttpContext context,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? search = null,
        [FromQuery] int? categoryId = null,
        [FromQuery] bool? isPublish = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortType = null,
        [FromQuery] bool includeDescendants = false,
        [FromQuery] string? lang = null,
        CancellationToken cancellationToken = default) =>
        operations.GetPostsAsync(
            page,
            pageSize,
            context.User.Identity?.IsAuthenticated == true,
            search,
            categoryId,
            isPublish,
            sortBy,
            sortType,
            includeDescendants,
            cancellationToken,
            lang);

    private static async Task<IResult> GetRandomPost(ContentOperations operations, CancellationToken cancellationToken) {
        var post = await operations.GetRandomPublishedAsync(cancellationToken);
        return post == null ? HttpErrors.NotFound("当前没有已发布文章") : Results.Ok(post);
    }

    private static async Task<IResult> GetRelatedPosts(
        string id,
        ContentOperations operations,
        HttpContext context,
        [FromQuery] int limit = 4,
        [FromQuery] string? lang = null,
        CancellationToken cancellationToken = default) {
        if (await HideUnpublishedAsync(id, operations, context, cancellationToken)) {
            return HttpErrors.NotFound($"文章 {id} 不存在");
        }

        return Results.Ok(await operations.GetRelatedPublishedAsync(id, limit, cancellationToken, lang));
    }

    private static async Task<IResult> ListTranslations(string id, ContentOperations operations, HttpContext context, CancellationToken cancellationToken) {
        if (await HideUnpublishedAsync(id, operations, context, cancellationToken)) {
            return HttpErrors.NotFound($"文章 {id} 不存在");
        }

        return Results.Ok(await operations.ListPublishedTranslationsAsync(id, cancellationToken));
    }

    private static async Task<IResult> GetTranslation(string id, string language, ContentOperations operations, HttpContext context, CancellationToken cancellationToken) {
        if (await HideUnpublishedAsync(id, operations, context, cancellationToken)) {
            return HttpErrors.NotFound($"文章 {id} 不存在");
        }

        var translation = await operations.GetPublishedTranslationAsync(id, language, cancellationToken);
        return translation == null ? HttpErrors.NotFound($"译文 {language} 不存在") : Results.Ok(translation);
    }

    private static async Task<IResult> GetPost(
        string id,
        ContentOperations operations,
        HttpContext context,
        [FromQuery] string? lang = null,
        [FromQuery] bool includeToc = true,
        CancellationToken cancellationToken = default) {
        var post = await operations.GetPostAsync(id, cancellationToken, lang, includeToc);
        if (post == null || HideFromAnonymous(post.IsPublish, context)) {
            return HttpErrors.NotFound($"文章 {id} 不存在");
        }

        return Results.Ok(post);
    }

    private static async Task<bool> HideUnpublishedAsync(string id, ContentOperations operations, HttpContext context, CancellationToken cancellationToken) {
        var post = await operations.GetPostAsync(id, cancellationToken);
        return post == null || HideFromAnonymous(post.IsPublish, context);
    }

    private static bool HideFromAnonymous(bool isPublish, HttpContext context) =>
        !isPublish && context.User.Identity?.IsAuthenticated != true;

    private static async Task<IResult> GetPostBySlug(string slug, ContentOperations operations, [FromQuery] bool includeToc = true, CancellationToken cancellationToken = default) {
        var post = await operations.GetPublishedPostBySlugAsync(slug, cancellationToken, includeToc);
        return post == null ? HttpErrors.NotFound($"文章 {slug} 不存在") : Results.Ok(post);
    }

    private static async Task<IResult> CreatePost([FromBody] PostUpsertRequest request, ContentOperations operations, CancellationToken cancellationToken) {
        var (post, error) = await operations.CreatePostAsync(request, cancellationToken);
        if (error != null) return HttpErrors.BadRequest(error);
        return Results.Ok(post);
    }

    private static async Task<IResult> UpdatePost(string id, [FromBody] PostUpsertRequest request, ContentOperations operations, CancellationToken cancellationToken) {
        var (post, error) = await operations.UpdatePostAsync(id, request, cancellationToken);
        if (error != null) return HttpErrors.BadRequest(error);
        return post == null ? HttpErrors.NotFound($"文章 {id} 不存在") : Results.Ok(post);
    }

    private static async Task<IResult> DeletePost(string id, ContentOperations operations, CancellationToken cancellationToken) {
        var deleted = await operations.DeletePostAsync(id, cancellationToken);
        return deleted ? Results.NoContent() : HttpErrors.NotFound($"文章 {id} 不存在");
    }

    private static async Task<IResult> SetCover(string id, [FromBody] PostCoverRequest request, ContentOperations operations, CancellationToken cancellationToken) {
        var (post, error) = await operations.SetCoverAsync(id, request, cancellationToken);
        if (error != null) return HttpErrors.BadRequest(error);
        return post == null ? HttpErrors.NotFound($"文章 {id} 不存在") : Results.Ok(post);
    }

    private static async Task<IResult> UploadImage(string id, HttpRequest request, ContentOperations operations, CancellationToken cancellationToken) {
        var form = await request.ReadFormAsync(cancellationToken);
        var file = form.Files.FirstOrDefault();
        if (file == null) return HttpErrors.BadRequest("请上传图片文件");
        await using var stream = file.OpenReadStream();
        var url = await operations.UploadImageAsync(id, stream, file.FileName, cancellationToken);
        return url == null ? HttpErrors.NotFound($"文章 {id} 不存在") : Results.Ok(new { url });
    }

    /// <summary>接收 Markdown zip，按文件夹创建分类并导入文章。</summary>
    private static async Task<IResult> ImportMarkdown(HttpRequest request, MarkdownPostImporter importer, CancellationToken cancellationToken) {
        var form = await request.ReadFormAsync(cancellationToken);
        var file = form.Files.FirstOrDefault();
        if (file == null) return HttpErrors.BadRequest("请上传包含 Markdown 的 zip 文件");
        await using var stream = file.OpenReadStream();
        var result = await importer.ImportZipAsync(stream, cancellationToken);
        return Results.Ok(result);
    }

    private static async Task<IResult> FeaturePost(string id, ContentOperations operations, CancellationToken cancellationToken) {
        var featured = await operations.AddFeaturedPostAsync(id, cancellationToken);
        return featured == null ? HttpErrors.NotFound($"文章 {id} 不存在") : Results.Ok(featured);
    }

    private static async Task<IResult> TopPost(string id, ContentOperations operations, CancellationToken cancellationToken) {
        var top = await operations.SetTopPostAsync(id, cancellationToken);
        return top == null ? HttpErrors.NotFound($"文章 {id} 不存在") : Results.Ok(top);
    }

    private static async Task<IResult> Translate(string id, TranslationOperations operations, [FromQuery] string language = "en", CancellationToken cancellationToken = default) {
        var (translation, error) = await operations.TranslateAsync(id, language, cancellationToken);
        if (error != null) return HttpErrors.BadRequest(error);
        return translation == null ? HttpErrors.NotFound($"文章 {id} 不存在") : Results.Ok(translation);
    }

    private static Task<PageResult<CategoryResponse>> ListCategories(
        ContentOperations operations,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default) =>
        operations.GetCategoriesAsync(page, pageSize, cancellationToken);

    private static Task<IReadOnlyList<CategoryNodeResponse>?> CategoryTree(ContentOperations operations, CancellationToken cancellationToken) =>
        operations.GetCategoryTreeAsync(cancellationToken);

    private static Task<IReadOnlyList<CategoryWordCloudItem>> WordCloud(ContentOperations operations, CancellationToken cancellationToken) =>
        operations.GetWordCloudAsync(cancellationToken);

    private static Task<CategoryResponse> CreateCategory([FromBody] CategoryUpsertRequest request, ContentOperations operations, CancellationToken cancellationToken) =>
        operations.CreateCategoryAsync(request, cancellationToken);

    private static async Task<IResult> UpdateCategory(int id, [FromBody] CategoryUpsertRequest request, ContentOperations operations, CancellationToken cancellationToken) {
        var category = await operations.UpdateCategoryAsync(id, request, cancellationToken);
        return category == null ? HttpErrors.NotFound($"分类 {id} 不存在") : Results.Ok(category);
    }

    private static async Task<IResult> DeleteCategory(int id, ContentOperations operations, CancellationToken cancellationToken) {
        var deleted = await operations.DeleteCategoryAsync(id, cancellationToken);
        return deleted ? Results.NoContent() : HttpErrors.NotFound($"分类 {id} 不存在");
    }

    private static async Task<IResult> FeatureCategory(int id, [FromBody] FeaturedCategoryCreateRequest request, ContentOperations operations, CancellationToken cancellationToken) {
        var featured = await operations.AddFeaturedCategoryAsync(id, request, cancellationToken);
        return featured == null ? HttpErrors.NotFound($"分类 {id} 不存在") : Results.Ok(featured);
    }

    private static Task<IReadOnlyList<PublicationChannelResponse>> ListChannels(PublicationOperations operations, CancellationToken cancellationToken) =>
        operations.GetChannelsAsync(cancellationToken);

    private static Task<PublicationChannelResponse> SaveChannel([FromBody] PublicationChannelUpsertRequest request, PublicationOperations operations, CancellationToken cancellationToken) =>
        operations.SaveChannelAsync(null, request, cancellationToken);

    private static async Task<IResult> PreparePublication(string postId, [FromBody] PreparePublicationRequest request, PublicationOperations operations, CancellationToken cancellationToken) {
        var publication = await operations.PrepareAsync(postId, request, cancellationToken);
        return publication == null ? HttpErrors.BadRequest("文章或渠道不存在，或渠道已停用") : Results.Ok(publication);
    }

    private static async Task<IResult> DeliverPublication(string id, PublicationOperations operations, CancellationToken cancellationToken) {
        var publication = await operations.PublishAsync(id, cancellationToken);
        return publication == null ? HttpErrors.NotFound($"发布记录 {id} 不存在") : Results.Ok(publication);
    }
}
