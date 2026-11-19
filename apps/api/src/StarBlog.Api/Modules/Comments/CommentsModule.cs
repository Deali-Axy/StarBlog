namespace StarBlog.Api.Modules.Comments;

/// <summary>
/// Comments 模块注册。
/// </summary>
public static class CommentsModule {
    public static IServiceCollection AddCommentsModule(this IServiceCollection services, IConfiguration configuration) {
        services.Configure<CommentOptions>(configuration.GetSection(CommentOptions.SectionName));
        services.AddSingleton<CommentFilter>();
        services.AddSingleton<CommentRateLimiter>();
        services.AddScoped<CommentOperations>();
        return services;
    }

    public static IEndpointRouteBuilder MapCommentsModule(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapCommentEndpoints();
}
