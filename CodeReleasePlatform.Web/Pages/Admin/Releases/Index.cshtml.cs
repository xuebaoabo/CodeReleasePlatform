using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Infrastructure.Paging;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Security;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Releases;

/// <summary>
/// 版本列表页面模型，负责查询、软删与下载版本包。
/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;
    private readonly ReleasePrepareService _releasePrepareService;

    /// <summary>
    /// 初始化发布列表页面模型依赖。
    /// </summary>
    public IndexModel(ReleaseDbContext db, AuditLogService auditLog, ReleasePrepareService releasePrepareService)
    {
        _db = db;
        _auditLog = auditLog;
        _releasePrepareService = releasePrepareService;
    }

    [BindProperty(SupportsGet = true)]
    public long? AppId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? PackageType { get; set; }

    [BindProperty(SupportsGet = true)]
    public int PageNo { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public int PageSize { get; set; } = 50;

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }

    public string? AppKey { get; set; }
    public string? AppName { get; set; }

    public List<Row> Items { get; set; } = new();

    /// <summary>
    /// 版本列表行视图模型。
    /// </summary>
    public class Row
    {
        public long Id { get; set; }
        public string AppKey { get; set; } = "";
        public string Version { get; set; } = "";
        public DateTime UploadedAt { get; set; }
        public long? PackageSize { get; set; }
        public string? PackageSha256 { get; set; }
        public string PackagePath { get; set; } = "";
        public int PackageType { get; set; }
        public bool IsPrepared { get; set; }
        public string? PreparedPath { get; set; }
        public DateTime? PreparedAt { get; set; }
        public string? PreparedBy { get; set; }
    }

    /// <summary>
    /// 加载版本列表数据。
    /// </summary>
    public async Task OnGetAsync()
    {
        PageNo = PagingHelper.NormalizePageNo(PageNo);
        PageSize = PagingHelper.NormalizePageSize(PageSize);

        if (AppId.HasValue)
        {
            var app = await _db.RelApps.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == AppId.Value);
            AppKey = app?.AppKey;
            AppName = app?.Name;
        }

        var query =
            from r in _db.RelReleases.AsNoTracking()
            join a in _db.RelApps.AsNoTracking() on r.AppId equals a.Id
            where !r.IsDeleted
            select new { r, a };

        if (AppId.HasValue)
        {
            query = query.Where(x => x.r.AppId == AppId.Value);
        }

        if (!string.IsNullOrWhiteSpace(Q))
        {
            var q = Q.Trim();
            query = query.Where(x => x.r.Version.Contains(q) || x.a.AppKey.Contains(q));
        }

        if (PackageType.HasValue)
        {
            query = query.Where(x => x.r.PackageType == PackageType.Value);
        }

        TotalCount = await query.CountAsync();
        TotalPages = PagingHelper.CalculateTotalPages(TotalCount, PageSize);
        PageNo = PagingHelper.ClampPageNo(PageNo, TotalPages);

        Items = await query
            .OrderByDescending(x => x.r.Id)
            .Select(x => new Row
            {
                Id = x.r.Id,
                AppKey = x.a.AppKey,
                Version = x.r.Version,
                UploadedAt = x.r.UploadedAt,
                PackageSize = x.r.PackageSize,
                PackageSha256 = x.r.PackageSha256,
                PackagePath = x.r.PackagePath,
                PackageType = x.r.PackageType,
                IsPrepared = x.r.IsPrepared,
                PreparedPath = x.r.PreparedPath,
                PreparedAt = x.r.PreparedAt,
                PreparedBy = x.r.PreparedBy
            })
            .Skip((PageNo - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();
    }

    /// <summary>
    /// 将指定版本包添加或重新添加到部署目录。
    /// </summary>
    public async Task<IActionResult> OnPostPrepareAsync(long id)
    {
        if (!User.IsInRole(AppRoles.Admin) && !User.IsInRole(AppRoles.Software))
        {
            return Forbid();
        }

        try
        {
            var preparedPath = await _releasePrepareService.PrepareReleaseAsync(id, User.Identity?.Name ?? "system");
            TempData["ReleaseMessage"] = $"已添加到部署目录：{preparedPath}";
        }
        catch (Exception ex)
        {
            TempData["ReleaseError"] = $"添加到部署目录失败：{ex.Message}";
        }

        return RedirectToPage(new { appId = AppId, Q, PackageType, PageNo, PageSize });
    }

    /// <summary>
    /// 将指定版本包移出部署目录。
    /// </summary>
    public async Task<IActionResult> OnPostUnprepareAsync(long id)
    {
        if (!User.IsInRole(AppRoles.Admin) && !User.IsInRole(AppRoles.Software))
        {
            return Forbid();
        }

        try
        {
            var message = await _releasePrepareService.RemovePreparedReleaseAsync(id, User.Identity?.Name ?? "system");
            TempData["ReleaseMessage"] = message;
        }
        catch (Exception ex)
        {
            TempData["ReleaseError"] = $"移出部署目录失败：{ex.Message}";
        }

        return RedirectToPage(new { appId = AppId, Q, PackageType, PageNo, PageSize });
    }

    /// <summary>
    /// 软删除指定版本包记录。
    /// </summary>
    public async Task<IActionResult> OnPostDeleteAsync(long id)
    {
        if (!User.IsInRole(AppRoles.Admin) && !User.IsInRole(AppRoles.Software))
        {
            return Forbid();
        }

        var release = await _db.RelReleases.FirstOrDefaultAsync(x => x.Id == id);
        if (release == null)
        {
            return RedirectToPage(new { appId = AppId, Q, PackageType, PageNo, PageSize });
        }

        release.IsDeleted = true;
        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: "release_delete",
            targetType: "release",
            targetId: release.Id,
            httpContext: HttpContext,
            detail: new { release.AppId, release.Version, release.PackageType });

        return RedirectToPage(new { appId = AppId, Q, PackageType, PageNo, PageSize });
    }

    /// <summary>
    /// 下载指定版本包文件。
    /// </summary>
    public async Task<IActionResult> OnGetDownloadAsync(long id)
    {
        if (id <= 0)
        {
            return NotFound();
        }

        var release = await _db.RelReleases
            .AsNoTracking()
            .Include(x => x.App)
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (release == null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(release.PackagePath) || !System.IO.File.Exists(release.PackagePath))
        {
            return NotFound("包文件不存在。");
        }

        var ext = Path.GetExtension(release.PackagePath);
        if (string.IsNullOrWhiteSpace(ext))
        {
            ext = ".zip";
        }

        var packageType = ((ReleasePackageType)release.PackageType).ToString().ToLowerInvariant();
        var downloadName = $"{release.App.AppKey}_{release.Version}_{packageType}{ext}";

        await _auditLog.WriteAsync(
            action: "release_download",
            targetType: "release",
            targetId: release.Id,
            httpContext: HttpContext,
            detail: new { release.AppId, release.Version, release.PackageType, release.PackagePath });

        return PhysicalFile(release.PackagePath, "application/octet-stream", downloadName);
    }
}


