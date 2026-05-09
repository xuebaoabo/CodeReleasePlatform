using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Apps;

/// <summary>
/// 应用停用确认页模型，保留旧 Delete 路由但不再硬删除数据。
/// </summary>
public class DeleteModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;

    /// <summary>
    /// 初始化应用停用确认页依赖。
    /// </summary>
    public DeleteModel(ReleaseDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    [BindProperty]
    public RelApp? Entity { get; set; }

    /// <summary>
    /// 加载待停用的应用信息。
    /// </summary>
    public async Task<IActionResult> OnGetAsync()
    {
        Entity = await _db.RelApps.AsNoTracking().FirstOrDefaultAsync(x => x.Id == Id);
        return Page();
    }

    /// <summary>
    /// 确认停用应用，并保留关联历史数据。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        if (Entity == null)
        {
            return RedirectToPage("./Index");
        }

        var app = await _db.RelApps.FirstOrDefaultAsync(x => x.Id == Entity.Id);
        if (app == null)
        {
            return RedirectToPage("./Index");
        }

        app.IsEnabled = false;
        app.UpdatedAt = DateTime.Now;
        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: "app_disable",
            targetType: "app",
            targetId: app.Id,
            httpContext: HttpContext,
            detail: new { app.AppKey, app.Name });

        return RedirectToPage("./Index");
    }
}
