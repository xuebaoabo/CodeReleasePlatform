using CodeReleasePlatform.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin;

public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    public IndexModel(ReleaseDbContext db) => _db = db;

    public int AppCount { get; set; }
    public int ReleaseCount { get; set; }
    public int DeployCount { get; set; }
    public List<RecentRow> Recent { get; set; } = new();

    public class RecentRow
    {
        public DateTime? StartedAt { get; set; }
        public string AppKey { get; set; } = "";
        public string Version { get; set; } = "";
        public string EnvKey { get; set; } = "";
        public int Status { get; set; }
        public string? PublicUrl { get; set; }
    }

    public async Task OnGetAsync()
    {
        // ⚠️ 按你 DbContext 的 DbSet 名字调整：下面是假设 RelApps/RelReleases/RelDeployments/RelEnvironments
        AppCount = await _db.RelApps.CountAsync();
        ReleaseCount = await _db.RelReleases.CountAsync();
        DeployCount = await _db.RelDeployments.CountAsync();

        Recent = await (
            from d in _db.RelDeployments
            join r in _db.RelReleases on d.ReleaseId equals r.Id
            join a in _db.RelApps on r.AppId equals a.Id
            join e in _db.RelEnvironments on d.EnvId equals e.Id
            orderby d.Id descending
            select new RecentRow
            {
                StartedAt = d.StartedAt,
                AppKey = a.AppKey,
                Version = r.Version,
                EnvKey = e.EnvKey,
                Status = d.Status,
                PublicUrl = d.PublicUrl
            }
        ).Take(10).ToListAsync();
    }
}
