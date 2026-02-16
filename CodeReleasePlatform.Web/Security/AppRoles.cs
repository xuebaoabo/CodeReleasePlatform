namespace CodeReleasePlatform.Web.Security;

/// <summary>
/// 平台角色常量定义。
/// </summary>
public static class AppRoles
{
    /// <summary>
    /// 平台管理员，拥有全部权限。
    /// </summary>
    public const string Admin = "admin";

    /// <summary>
    /// 软件部门角色，负责上传与管理版本。
    /// </summary>
    public const string Software = "software";

    /// <summary>
    /// 综合工程角色，负责下载与现场安装调试。
    /// </summary>
    public const string Field = "field";
}
