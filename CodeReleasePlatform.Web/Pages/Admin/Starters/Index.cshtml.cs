using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Starters;

/// <summary>
/// 启动器包列表页面模型，负责筛选、分页与软删除。
/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;

    /// <summary>
    /// 初始化启动器包列表页面模型依赖。
    /// </summary>
    public IndexModel(ReleaseDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    [BindProperty(SupportsGet = true)]
    public int PageNo { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public int PageSize { get; set; } = 50;

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }

    public List<RelStarterPackage> Items { get; set; } = new();

    /// <summary>
    /// 加载启动器包列表。
    /// </summary>
    public async Task OnGetAsync()
    {
        if (PageNo <= 0)
        {
            PageNo = 1;
        }

        var allowedPageSizes = new[] { 20, 50, 100, 200 };
        if (!allowedPageSizes.Contains(PageSize))
        {
            PageSize = 50;
        }

        var query = _db.RelStarterPackages
            .AsNoTracking()
            .Where(x => !x.IsDeleted)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(Q))
        {
            var q = Q.Trim();
            query = query.Where(x => x.Name.Contains(q) || (x.Description != null && x.Description.Contains(q)));
        }

        TotalCount = await query.CountAsync();
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
        if (PageNo > TotalPages)
        {
            PageNo = TotalPages;
        }

        Items = await query
            .OrderByDescending(x => x.Id)
            .Skip((PageNo - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();
    }

    /// <summary>
    /// 软删除指定启动器包。
    /// </summary>
    public async Task<IActionResult> OnPostDeleteAsync(long id)
    {
        if (id <= 0)
        {
            return RedirectToPage(new { Q, PageNo, PageSize });
        }

        var pkg = await _db.RelStarterPackages.FirstOrDefaultAsync(x => x.Id == id);
        if (pkg == null)
        {
            return RedirectToPage(new { Q, PageNo, PageSize });
        }

        pkg.IsDeleted = true;
        await _db.SaveChangesAsync();
        await _auditLog.WriteAsync(
            action: "starter_delete",
            targetType: "starter",
            targetId: pkg.Id,
            httpContext: HttpContext,
            detail: new { pkg.Name, pkg.PackagePath });

        return RedirectToPage(new { Q, PageNo, PageSize });
    }
}
