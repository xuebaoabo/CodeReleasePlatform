namespace CodeReleasePlatform.Web.Security;

/// <summary>
/// 平台认证 Cookie 使用的自定义 Claim 名称。
/// </summary>
public static class AuthClaimTypes
{
    /// <summary>
    /// 用户会话版本，用于在改密、停用或角色变更后让旧 Cookie 失效。
    /// </summary>
    public const string AuthVersion = "crp_auth_version";
}
