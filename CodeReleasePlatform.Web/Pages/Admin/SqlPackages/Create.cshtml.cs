using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CodeReleasePlatform.Web.Pages.Admin.SqlPackages;

/// <summary>
/// SQL 安装包旧新增入口，负责兼容跳转到统一编辑页。
/// </summary>
public class CreateModel : PageModel
{
    /// <summary>
    /// 访问旧新增页时跳转到统一新增/编辑页。
    /// </summary>
    public IActionResult OnGet()
    {
        return RedirectToPage("./Edit");
    }

    /// <summary>
    /// 兼容旧表单提交入口，统一跳转到编辑页。
    /// </summary>
    public IActionResult OnPost()
    {
        return RedirectToPage("./Edit");
    }
}
