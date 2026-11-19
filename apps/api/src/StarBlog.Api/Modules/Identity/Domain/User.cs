namespace StarBlog.Api.Modules.Identity.Domain;

/// <summary>
/// 站内用户。角色由 <see cref="Role"/> 区分管理员与读者；管理接口需 Admin 策略，不能仅凭「已登录」。
/// </summary>
public sealed class User {
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    /// <summary>站内角色：admin 或 reader。现有用户迁移默认 admin。</summary>
    public string Role { get; set; } = "admin";
}
