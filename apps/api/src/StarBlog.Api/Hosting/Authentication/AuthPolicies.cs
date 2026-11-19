namespace StarBlog.Api.Hosting.Authentication;

/// <summary>
/// 授权策略名。Admin 仅管理员；Reader 允许 admin 或 reader（供后续读者能力复用）。
/// </summary>
public static class AuthPolicies {
    public const string Admin = "Admin";
    public const string Reader = "Reader";
}

/// <summary>
/// JWT / principal 上的自定义 claim 类型。角色使用 "role"，不使用 <see cref="System.Security.Claims.ClaimTypes.Role"/>。
/// </summary>
public static class AuthClaimTypes {
    public const string Role = "role";
}

/// <summary>
/// 站内用户角色取值。
/// </summary>
public static class UserRoles {
    public const string Admin = "admin";
    public const string Reader = "reader";
}
