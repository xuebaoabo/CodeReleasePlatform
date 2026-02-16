using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;

namespace CodeReleasePlatform.Web.Pages.Admin.Apps;

/// <summary>
/// 兼容旧路由的创建页面模型，统一跳转到 Edit 页面处理。
/// </summary>
public class CreateModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;
    public CreateModel(ReleaseDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    public class InputModel
    {
        [Required, StringLength(64)]
        public string AppKey { get; set; } = "";

        [Required, StringLength(128)]
        public string Name { get; set; } = "";

        [StringLength(512)]
        public string? Description { get; set; }

        public bool IsEnabled { get; set; } = true;
    }

    [BindProperty] public InputModel Input { get; set; } = new();

    /// <summary>
    /// 兼容旧的新增路由，重定向到统一新增/编辑页。
    /// </summary>
    public IActionResult OnGet()
    {
        return RedirectToPage("./Edit");
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var entity = new RelApp
        {
            AppKey = Input.AppKey.Trim(),
            Name = Input.Name.Trim(),
            Description = Input.Description,
            IsEnabled = Input.IsEnabled,
            CreatedAt = DateTime.Now
        };

        _db.RelApps.Add(entity);
        await _db.SaveChangesAsync();
        await _auditLog.WriteAsync(
            action: "app_create",
            targetType: "app",
            targetId: entity.Id,
            httpContext: HttpContext,
            detail: new { entity.AppKey, entity.Name, entity.IsEnabled });

        return Redirect("/Admin/Apps");
    }
}
