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

        return PasswordHashing.VerifyPassword(password, user.PasswordHash) ? user : null;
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
}
