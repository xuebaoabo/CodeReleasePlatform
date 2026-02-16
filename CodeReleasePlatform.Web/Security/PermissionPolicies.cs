namespace CodeReleasePlatform.Web.Security;

/// <summary>
/// 平台授权策略名称常量。
/// </summary>
public static class PermissionPolicies
{
    /// <summary>
    /// 仅平台管理员可访问。
    /// </summary>
    public const string AdminOnly = "AdminOnly";

    /// <summary>
    /// 全部平台角色均可访问（管理员/软件部门/综合工程）。
    /// </summary>
    public const string AdminOrSoftwareOrField = "AdminOrSoftwareOrField";

    /// <summary>
    /// 管理类操作可访问（管理员/软件部门）。
    /// </summary>
    public const string AdminOrSoftware = "AdminOrSoftware";
}
