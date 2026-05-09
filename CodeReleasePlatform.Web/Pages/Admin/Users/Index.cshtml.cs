using System.Security.Claims;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Infrastructure.Paging;
using CodeReleasePlatform.Web.Security;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Users;

/// <summary>
/// 后台用户列表页面模型，负责用户筛选、分页与启停。
/// </summary>
[Authorize(Policy = PermissionPolicies.AdminOnly)]
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;

    /// <summary>
    /// 初始化用户列表页面模型依赖。
    /// </summary>
    /// <param name="db">数据库上下文。</param>
    /// <param name="auditLog">审计日志服务。</param>
    public IndexModel(ReleaseDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? RoleCode { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool? IsEnabled { get; set; }

    [BindProperty(SupportsGet = true)]
    public int PageNo { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public int PageSize { get; set; } = 50;

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }

    public List<Row> Items { get; set; } = new();

    /// <summary>
    /// 用户列表行模型。
    /// </summary>
    public class Row
    {
        public long Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string? DisplayName { get; set; }
        public string RoleCode { get; set; } = string.Empty;
        public bool IsEnabled { get; set; }
        public DateTime? LastLoginAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>
    /// 加载用户列表数据。
    /// </summary>
    public async Task OnGetAsync()
    {
        await LoadAsync();
    }

    /// <summary>
    /// 处理启用或停用用户请求。
    /// </summary>
    /// <param name="userId">目标用户 ID。</param>
    public async Task<IActionResult> OnPostToggleEnabledAsync(long userId)
    {
        if (userId <= 0)
        {
            return RedirectToPage(new { Q, RoleCode, IsEnabled, PageNo, PageSize });
        }

        var currentUserId = GetCurrentUserId();
        if (currentUserId == userId)
        {
            TempData["UserError"] = "不能停用当前登录账号。";
            return RedirectToPage(new { Q, RoleCode, IsEnabled, PageNo, PageSize });
        }

        var user = await _db.RelAdminUsers.FirstOrDefaultAsync(x => x.Id == userId && !x.IsDeleted);
        if (user == null)
        {
            return RedirectToPage(new { Q, RoleCode, IsEnabled, PageNo, PageSize });
        }

        if (user.IsEnabled && string.Equals(AdminUserAuthService.NormalizeRole(user.RoleCode), AppRoles.Admin, StringComparison.Ordinal))
        {
            var enabledAdminCount = await _db.RelAdminUsers
                .AsNoTracking()
                .CountAsync(x => !x.IsDeleted && x.IsEnabled && x.RoleCode == AppRoles.Admin);
            if (enabledAdminCount <= 1)
            {
                TempData["UserError"] = "至少需要保留 1 个启用的平台管理员账号。";
                return RedirectToPage(new { Q, RoleCode, IsEnabled, PageNo, PageSize });
            }
        }

        user.IsEnabled = !user.IsEnabled;
        user.UpdatedAt = DateTime.Now;
        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: user.IsEnabled ? "admin_user_enable" : "admin_user_disable",
            targetType: "admin_user",
            targetId: user.Id,
            httpContext: HttpContext,
            detail: new { user.Username, user.DisplayName, user.RoleCode, user.IsEnabled });

        return RedirectToPage(new { Q, RoleCode, IsEnabled, PageNo, PageSize });
    }

    /// <summary>
    /// 加载页面所需用户列表。
    /// </summary>
    private async Task LoadAsync()
    {
        PageNo = PagingHelper.NormalizePageNo(PageNo);
        PageSize = PagingHelper.NormalizePageSize(PageSize);

        var query = _db.RelAdminUsers
            .AsNoTracking()
            .Where(x => !x.IsDeleted)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(Q))
        {
            var q = Q.Trim();
            query = query.Where(x => x.Username.Contains(q) || (x.DisplayName ?? string.Empty).Contains(q));
        }

        if (!string.IsNullOrWhiteSpace(RoleCode))
        {
            var role = AdminUserAuthService.NormalizeRole(RoleCode);
            query = query.Where(x => x.RoleCode == role);
        }

        if (IsEnabled.HasValue)
        {
            query = query.Where(x => x.IsEnabled == IsEnabled.Value);
        }

        TotalCount = await query.CountAsync();
        TotalPages = PagingHelper.CalculateTotalPages(TotalCount, PageSize);
        PageNo = PagingHelper.ClampPageNo(PageNo, TotalPages);

        Items = await query
            .OrderBy(x => x.Username)
            .Skip((PageNo - 1) * PageSize)
            .Take(PageSize)
            .Select(x => new Row
            {
                Id = x.Id,
                Username = x.Username,
                DisplayName = x.DisplayName,
                RoleCode = AdminUserAuthService.NormalizeRole(x.RoleCode),
                IsEnabled = x.IsEnabled,
                LastLoginAt = x.LastLoginAt,
                CreatedAt = x.CreatedAt
            })
            .ToListAsync();
    }

    /// <summary>
    /// 获取当前登录用户 ID。
    /// </summary>
    /// <returns>若无法解析返回 0。</returns>
    private long GetCurrentUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return long.TryParse(value, out var userId) ? userId : 0;
    }
}
