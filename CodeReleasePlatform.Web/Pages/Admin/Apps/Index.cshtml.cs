using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Apps;

/// <summary>
/// 应用列表页面模型，负责筛选与分页查询。
/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    /// <summary>
    /// 初始化应用列表页面模型依赖。
    /// </summary>
    public IndexModel(ReleaseDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    [BindProperty(SupportsGet = true)]
    public int PageNo { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public int PageSize { get; set; } = 50;

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }

    public List<RelApp> Items { get; set; } = new();

    /// <summary>
    /// 加载应用列表数据。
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

        var query = _db.RelApps.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(Q))
        {
            var q = Q.Trim();
            query = query.Where(x => x.AppKey.Contains(q) || x.Name.Contains(q));
        }

        TotalCount = await query.CountAsync();
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
        if (PageNo > TotalPages)
        {
            PageNo = TotalPages;
        }

        Items = await query
            .OrderBy(x => x.AppKey)
            .Skip((PageNo - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();
    }
}
