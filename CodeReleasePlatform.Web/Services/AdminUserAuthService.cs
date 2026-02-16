using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Services;

/// <summary>
/// 后台管理员认证服务，负责账号口令校验与登录时间更新。
/// </summary>
public class AdminUserAuthService
{
    private readonly ReleaseDbContext _db;

    /// <summary>
    /// 初始化后台用户认证服务依赖。
    /// </summary>
    public AdminUserAuthService(ReleaseDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// 校验用户名和密码，校验成功返回管理员实体，否则返回 null。
    /// </summary>
    public async Task<RelAdminUser?> ValidateCredentialsAsync(string username, string password)
    {
        var user = await _db.RelAdminUsers
            .AsNoTracking()
            .Where(x => x.Username == username && x.IsEnabled && !x.IsDeleted)
            .SingleOrDefaultAsync();

        if (user == null)
        {
            return null;
        }

        if (!PasswordHashing.VerifyPassword(password, user.PasswordHash))
        {
            return null;
        }

        user.RoleCode = NormalizeRole(user.RoleCode);
        return user;
    }

    /// <summary>
    /// 更新指定管理员的最后登录时间。
    /// </summary>
    public async Task UpdateLastLoginAsync(long userId)
    {
        await _db.RelAdminUsers
            .Where(x => x.Id == userId)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(x => x.LastLoginAt, DateTime.Now)
                .SetProperty(x => x.UpdatedAt, DateTime.Now));
    }

    /// <summary>
    /// 归一化角色编码，异常值回退到 software。
    /// </summary>
    /// <param name="roleCode">原始角色编码。</param>
    /// <returns>标准化后的角色编码。</returns>
    public static string NormalizeRole(string? roleCode)
    {
        if (string.Equals(roleCode, AppRoles.Admin, StringComparison.OrdinalIgnoreCase))
        {
            return AppRoles.Admin;
        }

        if (string.Equals(roleCode, AppRoles.Field, StringComparison.OrdinalIgnoreCase))
        {
            return AppRoles.Field;
        }

        return AppRoles.Software;
    }
}
