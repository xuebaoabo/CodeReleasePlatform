using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CodeReleasePlatform.Web.Pages.Account;

[AllowAnonymous]
/// <summary>
/// 后台登录页面模型，负责账号密码登录与登录审计。
/// </summary>
public class LoginModel : PageModel
{
    private readonly AdminUserAuthService _authService;
    private readonly AuditLogService _auditLog;

    public LoginModel(AdminUserAuthService authService, AuditLogService auditLog)
    {
        _authService = authService;
        _auditLog = auditLog;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    /// <summary>
    /// 登录表单输入模型。
    /// </summary>
    public class InputModel
    {
        [Required(ErrorMessage = "请输入账号")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "请输入密码")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }

    /// <summary>
    /// 渲染登录页；已登录用户直接跳转后台首页。
    /// </summary>
    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToPage("/Admin/Index");
        }

        return Page();
    }

    /// <summary>
    /// 处理登录提交，登录成功后签发 Cookie 并写审计日志。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await _authService.ValidateCredentialsAsync(Input.Username, Input.Password);
        if (user == null)
        {
            await _auditLog.WriteAsync(
                action: "login_failed",
                targetType: "admin_user",
                targetId: null,
                httpContext: HttpContext,
                detail: new { username = Input.Username });

            ModelState.AddModelError(string.Empty, "账号或密码错误");
            return Page();
        }

        await _authService.UpdateLastLoginAsync(user.Id);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.DisplayName ?? user.Username)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

        await _auditLog.WriteAsync(
            action: "login_success",
            targetType: "admin_user",
            targetId: user.Id,
            httpContext: HttpContext,
            detail: new { username = user.Username });

        if (!string.IsNullOrWhiteSpace(ReturnUrl) && Url.IsLocalUrl(ReturnUrl))
        {
            return LocalRedirect(ReturnUrl);
        }

        return RedirectToPage("/Admin/Index");
    }
}
