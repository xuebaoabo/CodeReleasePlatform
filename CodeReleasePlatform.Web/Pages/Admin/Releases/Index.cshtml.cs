using CodeReleasePlatform.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Releases;

// 版本列表页数据加载。
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    public IndexModel(ReleaseDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)]
    public long? AppId { get; set; }

    public string? AppKey { get; set; }
    public string? AppName { get; set; }

    public List<Row> Items { get; set; } = new();

    // 列表行视图模型。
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
    }

    // 按应用筛选并加载最近版本。
    public async Task OnGetAsync()
    {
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
                PackageType = x.r.PackageType
            })
            .Take(200)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostDeleteAsync(long id)
    {
        var release = await _db.RelReleases.FirstOrDefaultAsync(x => x.Id == id);
        if (release == null)
        {
            return RedirectToPage(new { appId = AppId });
        }

        release.IsDeleted = true;
        await _db.SaveChangesAsync();

        return RedirectToPage(new { appId = AppId });
    }
}
