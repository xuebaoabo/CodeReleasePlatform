using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Apps;

public class DeleteModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;
    public DeleteModel(ReleaseDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    [BindProperty]
    public RelApp? Entity { get; set; }

    public string? Error { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        Entity = await _db.RelApps.AsNoTracking().FirstOrDefaultAsync(x => x.Id == Id);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (Entity == null) return Redirect("/Admin/Apps");

        var e = await _db.RelApps.FirstOrDefaultAsync(x => x.Id == Entity.Id);
        if (e == null) return Redirect("/Admin/Apps");

        try
        {
            await using var tx = await _db.Database.BeginTransactionAsync();

            var releases = await _db.RelReleases
                .Where(r => r.AppId == e.Id)
                .ToListAsync();

            var envs = await _db.RelEnvironments
                .Where(x => x.AppId == e.Id)
                .ToListAsync();

            var installerPackages = await _db.RelInstallerPackages
                .Where(x => x.AppId == e.Id)
                .ToListAsync();

            var releaseIds = releases.Select(x => x.Id).ToList();
            var envIds = envs.Select(x => x.Id).ToList();

            var deployments = await _db.RelDeployments
                .Where(d => releaseIds.Contains(d.ReleaseId) || envIds.Contains(d.EnvId))
                .ToListAsync();

            if (deployments.Count > 0)
            {
                _db.RelDeployments.RemoveRange(deployments);
            }

            if (installerPackages.Count > 0)
            {
                _db.RelInstallerPackages.RemoveRange(installerPackages);
            }

            if (releases.Count > 0)
            {
                _db.RelReleases.RemoveRange(releases);
            }

            if (envs.Count > 0)
            {
                _db.RelEnvironments.RemoveRange(envs);
            }

            _db.RelApps.Remove(e);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            await _auditLog.WriteAsync(
                action: "app_delete",
                targetType: "app",
                targetId: e.Id,
                httpContext: HttpContext,
                detail: new
                {
                    e.AppKey,
                    releaseCount = releases.Count,
                    envCount = envs.Count,
                    deploymentCount = deployments.Count,
                    installerCount = installerPackages.Count
                });
            return Redirect("/Admin/Apps");
        }
        catch (DbUpdateException)
        {
            // 常见：FK 约束导致删不掉
            Error = "删除失败：该应用可能存在关联的版本/部署记录。建议先改为禁用（IsEnabled=false）。";
            // 重新加载用于显示
            Entity = await _db.RelApps.AsNoTracking().FirstOrDefaultAsync(x => x.Id == e.Id);
            return Page();
        }
    }
}
