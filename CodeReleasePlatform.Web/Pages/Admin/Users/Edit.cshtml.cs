using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Security;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Users;

/// <summary>
/// 后台用户新增/编辑页面模型，通过 Id 复用同一页面。
/// </summary>
[Authorize(Policy = PermissionPolicies.AdminOnly)]
public class EditModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;

    /// <summary>
    /// 初始化用户新增/编辑页面模型依赖。
    /// </summary>
    /// <param name="db">数据库上下文。</param>
    /// <param name="auditLog">审计日志服务。</param>
    public EditModel(ReleaseDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool IsCreate => Id <= 0;

    /// <summary>
    /// 用户新增/编辑输入模型。
    /// </summary>
    public class InputModel
    {
        [Required(ErrorMessage = "请输入账号")]
        [StringLength(64)]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "请输入显示名")]
        [StringLength(128)]
        public string DisplayName { get; set; } = string.Empty;

        [Required(ErrorMessage = "请选择角色")]
        [StringLength(32)]
        public string RoleCode { get; set; } = AppRoles.Software;

        public bool IsEnabled { get; set; } = true;

        [StringLength(64, MinimumLength = 8, ErrorMessage = "密码长度至少 8 位")]
        public string? Password { get; set; }
    }

    /// <summary>
    /// 加载新增/编辑页面数据。
    /// </summary>
    public async Task<IActionResult> OnGetAsync()
    {
        if (IsCreate)
        {
            return Page();
        }

        var user = await _db.RelAdminUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == Id && !x.IsDeleted);
        if (user == null)
        {
            return RedirectToPage("./Index");
        }

        Input = new InputModel
        {
            Username = user.Username,
            DisplayName = user.DisplayName ?? user.Username,
            RoleCode = AdminUserAuthService.NormalizeRole(user.RoleCode),
            IsEnabled = user.IsEnabled
        };

        return Page();
    }

    /// <summary>
    /// 提交新增或编辑用户。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        Input.RoleCode = AdminUserAuthService.NormalizeRole(Input.RoleCode);
        Input.Username = Input.Username.Trim();
        Input.DisplayName = Input.DisplayName.Trim();

        if (IsCreate && string.IsNullOrWhiteSpace(Input.Password))
        {
            ModelState.AddModelError("Input.Password", "新增用户必须设置初始密码。");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (IsCreate)
        {
            var exists = await _db.RelAdminUsers
                .AsNoTracking()
                .AnyAsync(x => x.Username == Input.Username && !x.IsDeleted);
            if (exists)
            {
                ModelState.AddModelError("Input.Username", "该账号已存在");
                return Page();
            }

            var user = new Models.RelAdminUser
            {
                Username = Input.Username,
                DisplayName = Input.DisplayName,
                RoleCode = Input.RoleCode,
                IsEnabled = Input.IsEnabled,
                IsDeleted = false,
                PasswordHash = PasswordHashing.HashPassword(Input.Password!),
                CreatedAt = DateTime.Now
            };

            _db.RelAdminUsers.Add(user);
            await _db.SaveChangesAsync();

            await _auditLog.WriteAsync(
                action: "admin_user_create",
                targetType: "admin_user",
                targetId: user.Id,
                httpContext: HttpContext,
                detail: new { user.Username, user.DisplayName, user.RoleCode, user.IsEnabled });

            TempData["UserMessage"] = $"已新增账号 {user.Username}。";
            return RedirectToPage("./Index");
        }

        var currentUserId = GetCurrentUserId();
        var dbUser = await _db.RelAdminUsers.FirstOrDefaultAsync(x => x.Id == Id && !x.IsDeleted);
        if (dbUser == null)
        {
            return RedirectToPage("./Index");
        }

        if (!string.Equals(dbUser.Username, Input.Username, StringComparison.Ordinal))
        {
            ModelState.AddModelError("Input.Username", "编辑模式不允许修改账号。");
            return Page();
        }

        if (currentUserId == dbUser.Id && !Input.IsEnabled)
        {
            ModelState.AddModelError("Input.IsEnabled", "不能停用当前登录账号。");
            return Page();
        }

        if (currentUserId == dbUser.Id && !string.Equals(dbUser.RoleCode, Input.RoleCode, StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("Input.RoleCode", "不能修改当前登录账号的角色。");
            return Page();
        }

        var isRemovingEnabledAdmin =
            string.Equals(AdminUserAuthService.NormalizeRole(dbUser.RoleCode), AppRoles.Admin, StringComparison.Ordinal) &&
            (!Input.IsEnabled || !string.Equals(Input.RoleCode, AppRoles.Admin, StringComparison.Ordinal));
        if (isRemovingEnabledAdmin)
        {
            var hasOtherEnabledAdmin = await _db.RelAdminUsers
                .AsNoTracking()
                .AnyAsync(x => x.Id != dbUser.Id && !x.IsDeleted && x.IsEnabled && x.RoleCode == AppRoles.Admin);
            if (!hasOtherEnabledAdmin)
            {
                ModelState.AddModelError("Input.RoleCode", "至少需要保留 1 个启用的平台管理员账号。");
                return Page();
            }
        }

        dbUser.DisplayName = Input.DisplayName;
        dbUser.RoleCode = Input.RoleCode;
        dbUser.IsEnabled = Input.IsEnabled;
        dbUser.UpdatedAt = DateTime.Now;

        var changedPassword = !string.IsNullOrWhiteSpace(Input.Password);
        if (changedPassword)
        {
            dbUser.PasswordHash = PasswordHashing.HashPassword(Input.Password!);
        }

        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: "admin_user_edit",
            targetType: "admin_user",
            targetId: dbUser.Id,
            httpContext: HttpContext,
            detail: new
            {
                dbUser.Username,
                dbUser.DisplayName,
                dbUser.RoleCode,
                dbUser.IsEnabled,
                passwordChanged = changedPassword
            });

        TempData["UserMessage"] = $"已更新账号 {dbUser.Username}。";
        return RedirectToPage("./Index");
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
