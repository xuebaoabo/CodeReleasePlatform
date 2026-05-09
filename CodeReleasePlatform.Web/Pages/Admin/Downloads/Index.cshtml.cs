using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Infrastructure.Paging;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Downloads;

/// <summary>
/// 下载中心页面模型，聚合版本包与安装器包下载入口。
/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;

    /// <summary>
    /// 初始化下载中心页面模型依赖。
    /// </summary>
    public IndexModel(ReleaseDbContext db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)]
    public long? AppId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    [BindProperty(SupportsGet = true)]
    public int PageNo { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public int PageSize { get; set; } = 20;

    public int ReleaseTotalCount { get; set; }

    public int InstallerTotalCount { get; set; }

    public int ReleaseTotalPages { get; set; }

    public SelectList AppOptions { get; set; } = default!;

    public List<ReleaseRow> Releases { get; set; } = new();

    public List<InstallerRow> Installers { get; set; } = new();

    /// <summary>
    /// 下载中心版本包展示行。
    /// </summary>
    public class ReleaseRow
    {
        public long Id { get; set; }
        public string AppKey { get; set; } = string.Empty;
        public string AppName { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public int PackageType { get; set; }
        public long? PackageSize { get; set; }
        public DateTime UploadedAt { get; set; }
    }

    /// <summary>
    /// 下载中心安装器包展示行。
    /// </summary>
    public class InstallerRow
    {
        public long Id { get; set; }
        public string AppKey { get; set; } = string.Empty;
        public string AppName { get; set; } = string.Empty;
        public string FrontVersion { get; set; } = string.Empty;
        public string BackVersion { get; set; } = string.Empty;
        public long? PackageSize { get; set; }
        public DateTime GeneratedAt { get; set; }
    }

    /// <summary>
    /// 加载下载中心筛选项、版本包与安装器包列表。
    /// </summary>
    public async Task OnGetAsync()
    {
        PageNo = PagingHelper.NormalizePageNo(PageNo);
        PageSize = PagingHelper.NormalizePageSize(PageSize, 20);

        var apps = await _db.RelApps
            .AsNoTracking()
            .OrderBy(x => x.AppKey)
            .Select(x => new { x.Id, Display = x.AppKey + " - " + x.Name })
            .ToListAsync();
        AppOptions = new SelectList(apps, "Id", "Display", AppId);

        var releaseQuery =
            from r in _db.RelReleases.AsNoTracking()
            join a in _db.RelApps.AsNoTracking() on r.AppId equals a.Id
            where !r.IsDeleted
            select new { r, a };

        var installerQuery =
            from p in _db.RelInstallerPackages.AsNoTracking()
            join a in _db.RelApps.AsNoTracking() on p.AppId equals a.Id
            join f in _db.RelReleases.AsNoTracking() on p.FrontReleaseId equals f.Id
            join b in _db.RelReleases.AsNoTracking() on p.BackReleaseId equals b.Id
            where !p.IsDeleted
            select new { p, a, f, b };

        if (AppId.HasValue)
        {
            releaseQuery = releaseQuery.Where(x => x.r.AppId == AppId.Value);
            installerQuery = installerQuery.Where(x => x.p.AppId == AppId.Value);
        }

        if (!string.IsNullOrWhiteSpace(Q))
        {
            var q = Q.Trim();
            releaseQuery = releaseQuery.Where(x => x.a.AppKey.Contains(q) || x.a.Name.Contains(q) || x.r.Version.Contains(q));
            installerQuery = installerQuery.Where(x =>
                x.a.AppKey.Contains(q) ||
                x.a.Name.Contains(q) ||
                x.f.Version.Contains(q) ||
                x.b.Version.Contains(q));
        }

        ReleaseTotalCount = await releaseQuery.CountAsync();
        InstallerTotalCount = await installerQuery.CountAsync();
        ReleaseTotalPages = PagingHelper.CalculateTotalPages(Math.Max(ReleaseTotalCount, InstallerTotalCount), PageSize);
        PageNo = PagingHelper.ClampPageNo(PageNo, ReleaseTotalPages);

        Releases = await releaseQuery
            .OrderByDescending(x => x.r.Id)
            .Skip((PageNo - 1) * PageSize)
            .Take(PageSize)
            .Select(x => new ReleaseRow
            {
                Id = x.r.Id,
                AppKey = x.a.AppKey,
                AppName = x.a.Name,
                Version = x.r.Version,
                PackageType = x.r.PackageType,
                PackageSize = x.r.PackageSize,
                UploadedAt = x.r.UploadedAt
            })
            .ToListAsync();

        Installers = await installerQuery
            .OrderByDescending(x => x.p.Id)
            .Skip((PageNo - 1) * PageSize)
            .Take(PageSize)
            .Select(x => new InstallerRow
            {
                Id = x.p.Id,
                AppKey = x.a.AppKey,
                AppName = x.a.Name,
                FrontVersion = x.f.Version,
                BackVersion = x.b.Version,
                PackageSize = x.p.PackageSize,
                GeneratedAt = x.p.GeneratedAt
            })
            .ToListAsync();
    }
}
