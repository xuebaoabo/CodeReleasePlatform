using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using CodeReleasePlatform.Web.Services;

namespace CodeReleasePlatform.Web.Pages.Account;

[Authorize]
/// <summary>
/// 后台登出页面模型，负责注销 Cookie 与登出审计。
/// </summary>
public class LogoutModel : PageModel
{
    private readonly AuditLogService _auditLog;

    public LogoutModel(AuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    /// <summary>
    /// 执行登出并跳转到登录页。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        var username = User.Identity?.Name;

        await _auditLog.WriteAsync(
            action: "logout",
            targetType: "admin_user",
            targetId: null,
            httpContext: HttpContext,
            detail: new { username });

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToPage("/Account/Login");
    }
}
