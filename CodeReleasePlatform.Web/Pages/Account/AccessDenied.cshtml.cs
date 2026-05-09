using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CodeReleasePlatform.Web.Pages.Account;

/// <summary>
/// 权限不足提示页模型，用于展示 403 访问拒绝结果。
/// </summary>
[AllowAnonymous]
public class AccessDeniedModel : PageModel
{
    /// <summary>
    /// 渲染权限不足页面。
    /// </summary>
    public void OnGet()
    {
    }
}
