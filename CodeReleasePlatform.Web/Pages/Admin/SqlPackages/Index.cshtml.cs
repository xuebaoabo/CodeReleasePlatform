using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.SqlPackages;

/// <summary>
/// SQL 安装包列表页面模型，负责查询与软删除。
/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;

    /// <summary>
    /// 初始化 SQL 包列表页面模型依赖。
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

    public List<RelSqlPackage> Items { get; set; } = new();

    /// <summary>
    /// 加载 SQL 安装包列表。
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

        var query = _db.RelSqlPackages
            .AsNoTracking()
            .Where(x => !x.IsDeleted)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(Q))
        {
            var q = Q.Trim();
            query = query.Where(x =>
                x.Name.Contains(q) ||
                x.Version.Contains(q) ||
                x.Edition.Contains(q));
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
    /// 软删除指定 SQL 安装包。
    /// </summary>
    public async Task<IActionResult> OnPostDeleteAsync(long id)
    {
        if (id <= 0)
        {
            return RedirectToPage(new { Q, PageNo, PageSize });
        }

        var pkg = await _db.RelSqlPackages.FirstOrDefaultAsync(x => x.Id == id);
        if (pkg == null)
        {
            return RedirectToPage(new { Q, PageNo, PageSize });
        }

        pkg.IsDeleted = true;
        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: "sql_package_delete",
            targetType: "sql_package",
            targetId: pkg.Id,
            httpContext: HttpContext,
            detail: new { pkg.Name, pkg.Version, pkg.Edition });

        return RedirectToPage(new { Q, PageNo, PageSize });
    }
}
