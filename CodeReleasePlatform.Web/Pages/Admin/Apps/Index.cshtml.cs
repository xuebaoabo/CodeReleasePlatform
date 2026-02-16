using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Infrastructure.Paging;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Apps;

/// <summary>
/// 搴旂敤鍒楄〃椤甸潰妯″瀷锛岃礋璐ｇ瓫閫変笌鍒嗛〉鏌ヨ銆?/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    /// <summary>
    /// 鍒濆鍖栧簲鐢ㄥ垪琛ㄩ〉闈㈡ā鍨嬩緷璧栥€?    /// </summary>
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
    /// 鍔犺浇搴旂敤鍒楄〃鏁版嵁銆?    /// </summary>
    public async Task OnGetAsync()
    {
        PageNo = PagingHelper.NormalizePageNo(PageNo);
        PageSize = PagingHelper.NormalizePageSize(PageSize);

        var query = _db.RelApps.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(Q))
        {
            var q = Q.Trim();
            query = query.Where(x => x.AppKey.Contains(q) || x.Name.Contains(q));
        }

        TotalCount = await query.CountAsync();
        TotalPages = PagingHelper.CalculateTotalPages(TotalCount, PageSize);
        PageNo = PagingHelper.ClampPageNo(PageNo, TotalPages);

        Items = await query
            .OrderBy(x => x.AppKey)
            .Skip((PageNo - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();
    }
}


