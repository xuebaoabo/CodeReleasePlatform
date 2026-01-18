using CodeReleasePlatform.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Releases;

public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    public IndexModel(ReleaseDbContext db) => _db = db;

    public List<Row> Items { get; set; } = new();

    public class Row
    {
        public string AppKey { get; set; } = "";
        public string Version { get; set; } = "";
        public DateTime UploadedAt { get; set; }
        public long? PackageSize { get; set; }
        public string? PackageSha256 { get; set; }
        public string PackagePath { get; set; } = "";
    }

    public async Task OnGetAsync()
    {
        Items = await (
            from r in _db.RelReleases
            join a in _db.RelApps on r.AppId equals a.Id
            orderby r.Id descending
            select new Row
            {
                AppKey = a.AppKey,
                Version = r.Version,
                UploadedAt = r.UploadedAt,
                PackageSize = r.PackageSize,
                PackageSha256 = r.PackageSha256,
                PackagePath = r.PackagePath
            }
        ).Take(200).ToListAsync();
    }
}
