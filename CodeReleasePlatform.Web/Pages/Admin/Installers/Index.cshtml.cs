using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Infrastructure.Paging;
using CodeReleasePlatform.Web.Security;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Installers;

/// <summary>
/// 安装器包列表页面模型，负责筛选、分页、下载与软删除。
/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;

    /// <summary>
    /// 初始化安装器包列表页面模型依赖。
    /// </summary>
    public IndexModel(ReleaseDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    [BindProperty(SupportsGet = true)]
    public long? AppId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    [BindProperty(SupportsGet = true)]
    public int PageNo { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public int PageSize { get; set; } = 50;

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }

    public SelectList AppOptions { get; set; } = default!;

    public List<ItemView> Items { get; set; } = new();

    /// <summary>
    /// 安装器包列表行视图模型。
    /// </summary>
    public class ItemView
    {
        public long Id { get; set; }
        public string AppKey { get; set; } = "";
        public string AppName { get; set; } = "";
        public string FrontVersion { get; set; } = "";
        public string BackVersion { get; set; } = "";
        public string StartVersion { get; set; } = "";
        public string PackagePath { get; set; } = "";
        public string? PackageSha256 { get; set; }
        public long? PackageSize { get; set; }
        public System.DateTime GeneratedAt { get; set; }
    }

    /// <summary>
    /// 加载安装器包列表数据。
    /// </summary>
    public async Task OnGetAsync()
    {
        PageNo = PagingHelper.NormalizePageNo(PageNo);
        PageSize = PagingHelper.NormalizePageSize(PageSize);

        var apps = await _db.RelApps
            .AsNoTracking()
            .OrderBy(x => x.AppKey)
            .Select(x => new { x.Id, Display = x.AppKey + " - " + x.Name })
            .ToListAsync();
        AppOptions = new SelectList(apps, "Id", "Display", AppId);

        var query =
            from p in _db.RelInstallerPackages.AsNoTracking()
            join a in _db.RelApps.AsNoTracking() on p.AppId equals a.Id
            join f in _db.RelReleases.AsNoTracking() on p.FrontReleaseId equals f.Id
            join b in _db.RelReleases.AsNoTracking() on p.BackReleaseId equals b.Id
            join s in _db.RelStarterPackages.AsNoTracking() on p.StartPackageId equals s.Id
            where !p.IsDeleted
            select new { p, a, f, b, s };

        if (AppId.HasValue)
        {
            query = query.Where(x => x.p.AppId == AppId.Value);
        }

        if (!string.IsNullOrWhiteSpace(Q))
        {
            var q = Q.Trim();
            query = query.Where(x =>
                x.a.AppKey.Contains(q) ||
                x.a.Name.Contains(q) ||
                x.f.Version.Contains(q) ||
                x.b.Version.Contains(q) ||
                x.s.Name.Contains(q));
        }

        TotalCount = await query.CountAsync();
        TotalPages = PagingHelper.CalculateTotalPages(TotalCount, PageSize);
        PageNo = PagingHelper.ClampPageNo(PageNo, TotalPages);

        Items = await query
            .OrderByDescending(x => x.p.Id)
            .Select(x => new ItemView
            {
                Id = x.p.Id,
                AppKey = x.a.AppKey,
                AppName = x.a.Name,
                FrontVersion = x.f.Version,
                BackVersion = x.b.Version,
                StartVersion = x.s.Name,
                PackagePath = x.p.PackagePath,
                PackageSha256 = x.p.PackageSha256,
                PackageSize = x.p.PackageSize,
                GeneratedAt = x.p.GeneratedAt
            })
            .Skip((PageNo - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();
    }

    /// <summary>
    /// 下载指定安装器包文件。
    /// </summary>
    public async Task<IActionResult> OnGetDownloadAsync(long id)
    {
        var pkg = await _db.RelInstallerPackages
            .AsNoTracking()
            .Include(x => x.App)
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (pkg == null || string.IsNullOrWhiteSpace(pkg.PackagePath))
        {
            return NotFound();
        }

        if (!System.IO.File.Exists(pkg.PackagePath))
        {
            return NotFound();
        }

        var downloadName = $"{pkg.App.AppKey}_installer_{pkg.Id}.exe";
        await _auditLog.WriteAsync(
            action: "installer_download",
            targetType: "installer",
            targetId: pkg.Id,
            httpContext: HttpContext,
            detail: new { pkg.AppId, pkg.PackagePath });
        return PhysicalFile(pkg.PackagePath, "application/octet-stream", downloadName);
    }

    /// <summary>
    /// 软删除指定安装器包记录。
    /// </summary>
    public async Task<IActionResult> OnPostDeleteAsync(long id)
    {
        if (!User.IsInRole(AppRoles.Admin) && !User.IsInRole(AppRoles.Software))
        {
            return Forbid();
        }

        var pkg = await _db.RelInstallerPackages.FirstOrDefaultAsync(x => x.Id == id);
        if (pkg == null)
        {
            return RedirectToPage(new { AppId, Q, PageNo, PageSize });
        }

        pkg.IsDeleted = true;
        await _db.SaveChangesAsync();
        await _auditLog.WriteAsync(
            action: "installer_delete",
            targetType: "installer",
            targetId: pkg.Id,
            httpContext: HttpContext,
            detail: new { pkg.AppId, pkg.PackagePath });
        return RedirectToPage(new { AppId, Q, PageNo, PageSize });
    }
}


