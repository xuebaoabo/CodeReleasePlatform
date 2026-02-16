using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin;

/// <summary>
/// 后台首页页面模型，负责加载首页概览指标与最近部署信息。
/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;

    /// <summary>
    /// 初始化后台首页页面模型。
    /// </summary>
    /// <param name="db">发布平台数据库上下文。</param>
    public IndexModel(ReleaseDbContext db) => _db = db;

    public int AppCount { get; set; }
    public int ReleaseCount { get; set; }
    public int DeployCount { get; set; }
    public List<RecentRow> Recent { get; set; } = new();
    public List<FailedRow> RecentFailed { get; set; } = new();
    public List<AppDeployStatRow> AppDeployStats { get; set; } = new();

    [Microsoft.AspNetCore.Mvc.BindProperty(SupportsGet = true)]
    public int StatWindowDays { get; set; } = 30;

    /// <summary>
    /// 最近部署展示行。
    /// </summary>
    public class RecentRow
    {
        public DateTime? StartedAt { get; set; }
        public string AppKey { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string EnvKey { get; set; } = string.Empty;
        public int Status { get; set; }
        public string? PublicUrl { get; set; }
    }

    /// <summary>
    /// 最近失败部署展示行。
    /// </summary>
    public class FailedRow
    {
        public long DeploymentId { get; set; }
        public DateTime? StartedAt { get; set; }
        public string AppKey { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string EnvKey { get; set; } = string.Empty;
        public string? ErrorMessage { get; set; }
    }

    /// <summary>
    /// 按应用聚合的部署统计行。
    /// </summary>
    public class AppDeployStatRow
    {
        public string AppKey { get; set; } = string.Empty;
        public int TotalCount { get; set; }
        public int SuccessCount { get; set; }
        public int FailedCount { get; set; }
    }

    /// <summary>
    /// 加载后台首页数据。
    /// </summary>
    public async Task OnGetAsync()
    {
        if (StatWindowDays != 7 && StatWindowDays != 30 && StatWindowDays != 0)
        {
            StatWindowDays = 30;
        }

        AppCount = await _db.RelApps.AsNoTracking().CountAsync();
        ReleaseCount = await _db.RelReleases.AsNoTracking().CountAsync();
        DeployCount = await _db.RelDeployments.AsNoTracking().CountAsync();

        Recent = await (
            from d in _db.RelDeployments.AsNoTracking()
            join r in _db.RelReleases.AsNoTracking() on d.ReleaseId equals r.Id
            join a in _db.RelApps.AsNoTracking() on r.AppId equals a.Id
            join e in _db.RelEnvironments.AsNoTracking() on d.EnvId equals e.Id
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

        RecentFailed = await (
            from d in _db.RelDeployments.AsNoTracking()
            join r in _db.RelReleases.AsNoTracking() on d.ReleaseId equals r.Id
            join a in _db.RelApps.AsNoTracking() on r.AppId equals a.Id
            join e in _db.RelEnvironments.AsNoTracking() on d.EnvId equals e.Id
            where d.Status == (int)DeploymentStatus.Failed
            orderby d.Id descending
            select new FailedRow
            {
                DeploymentId = d.Id,
                StartedAt = d.StartedAt,
                AppKey = a.AppKey,
                Version = r.Version,
                EnvKey = e.EnvKey,
                ErrorMessage = d.ErrorMessage
            }
        ).Take(5).ToListAsync();

        var deploymentQuery = _db.RelDeployments.AsNoTracking().AsQueryable();
        if (StatWindowDays > 0)
        {
            var fromTime = DateTime.Now.AddDays(-StatWindowDays);
            deploymentQuery = deploymentQuery.Where(x => x.StartedAt.HasValue && x.StartedAt.Value >= fromTime);
        }

        AppDeployStats = await (
            from d in deploymentQuery
            join r in _db.RelReleases.AsNoTracking() on d.ReleaseId equals r.Id
            join a in _db.RelApps.AsNoTracking() on r.AppId equals a.Id
            group d by a.AppKey into g
            orderby g.Count() descending
            select new AppDeployStatRow
            {
                AppKey = g.Key,
                TotalCount = g.Count(),
                SuccessCount = g.Count(x => x.Status == (int)DeploymentStatus.Success),
                FailedCount = g.Count(x => x.Status == (int)DeploymentStatus.Failed)
            }
        ).Take(8).ToListAsync();
    }
}
