using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.NginxInstances;

/// <summary>
/// NGINX 管理列表页面模型，负责展示和维护系统级 NGINX 实例。
/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;

    /// <summary>
    /// 初始化 NGINX 管理列表页面模型依赖。
    /// </summary>
    public IndexModel(ReleaseDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    [BindProperty(SupportsGet = true)]
    public bool ShowDeleted { get; set; }

    public List<RelNginxInstance> Items { get; set; } = new();

    /// <summary>
    /// 加载 NGINX 实例列表。
    /// </summary>
    public async Task OnGetAsync()
    {
        var query = _db.RelNginxInstances.AsNoTracking().AsQueryable();
        if (!ShowDeleted)
        {
            query = query.Where(x => !x.IsDeleted);
        }

        Items = await query
            .OrderBy(x => x.IsDeleted)
            .ThenByDescending(x => x.IsDefault)
            .ThenByDescending(x => x.IsEnabled)
            .ThenBy(x => x.Name)
            .ToListAsync();
    }

    /// <summary>
    /// 启用或停用指定 NGINX 实例。
    /// </summary>
    public async Task<IActionResult> OnPostToggleAsync(long id, bool enabled)
    {
        var entity = await _db.RelNginxInstances.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (entity == null)
        {
            return RedirectToPage(new { ShowDeleted });
        }

        entity.IsEnabled = enabled;
        if (!enabled)
        {
            entity.IsDefault = false;
        }

        entity.UpdatedAt = DateTime.Now;
        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: enabled ? "nginx_instance_enable" : "nginx_instance_disable",
            targetType: "nginx_instance",
            targetId: entity.Id,
            httpContext: HttpContext,
            detail: new { entity.Name, entity.NginxExePath, entity.IsEnabled, entity.IsDefault });

        return RedirectToPage(new { ShowDeleted });
    }

    /// <summary>
    /// 将指定 NGINX 实例设为默认实例。
    /// </summary>
    public async Task<IActionResult> OnPostSetDefaultAsync(long id)
    {
        var entity = await _db.RelNginxInstances.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (entity == null)
        {
            return RedirectToPage(new { ShowDeleted });
        }

        var all = await _db.RelNginxInstances.Where(x => !x.IsDeleted).ToListAsync();
        foreach (var item in all)
        {
            item.IsDefault = item.Id == entity.Id;
            item.UpdatedAt = DateTime.Now;
        }

        entity.IsEnabled = true;
        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: "nginx_instance_set_default",
            targetType: "nginx_instance",
            targetId: entity.Id,
            httpContext: HttpContext,
            detail: new { entity.Name, entity.NginxExePath });

        return RedirectToPage(new { ShowDeleted });
    }

    /// <summary>
    /// 软删除指定 NGINX 实例。
    /// </summary>
    public async Task<IActionResult> OnPostDeleteAsync(long id)
    {
        var entity = await _db.RelNginxInstances.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (entity == null)
        {
            return RedirectToPage(new { ShowDeleted });
        }

        entity.IsDeleted = true;
        entity.IsEnabled = false;
        entity.IsDefault = false;
        entity.UpdatedAt = DateTime.Now;
        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: "nginx_instance_delete",
            targetType: "nginx_instance",
            targetId: entity.Id,
            httpContext: HttpContext,
            detail: new { entity.Name, entity.NginxExePath });

        return RedirectToPage(new { ShowDeleted });
    }
}
