using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Apps;

public class EditModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;
    public EditModel(ReleaseDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    [BindProperty]
    public RelApp? Entity { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        Entity = await _db.RelApps.AsNoTracking().FirstOrDefaultAsync(x => x.Id == Id);
        if (Entity == null) return Page();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (Entity == null) return Redirect("/Admin/Apps");

        // 基础校验（你也可以依赖 DB 约束）
        if (string.IsNullOrWhiteSpace(Entity.AppKey))
            ModelState.AddModelError("Entity.AppKey", "AppKey 不能为空");
        if (string.IsNullOrWhiteSpace(Entity.Name))
            ModelState.AddModelError("Entity.Name", "名称不能为空");

        if (!ModelState.IsValid) return Page();

        var dbEntity = await _db.RelApps.FirstOrDefaultAsync(x => x.Id == Entity.Id);
        if (dbEntity == null) return Redirect("/Admin/Apps");

        // 如果你有唯一索引 app_key，建议防重复
        var newKey = Entity.AppKey.Trim();
        var exists = await _db.RelApps.AnyAsync(x => x.Id != dbEntity.Id && x.AppKey == newKey);
        if (exists)
        {
            ModelState.AddModelError("Entity.AppKey", "AppKey 已存在");
            return Page();
        }

        dbEntity.AppKey = newKey;
        dbEntity.Name = Entity.Name.Trim();
        dbEntity.Description = Entity.Description;
        dbEntity.IsEnabled = Entity.IsEnabled;
        dbEntity.UpdatedAt = DateTime.Now;

        await _db.SaveChangesAsync();
        await _auditLog.WriteAsync(
            action: "app_edit",
            targetType: "app",
            targetId: dbEntity.Id,
            httpContext: HttpContext,
            detail: new { dbEntity.AppKey, dbEntity.Name, dbEntity.IsEnabled });
        return Redirect("/Admin/Apps");
    }
}
