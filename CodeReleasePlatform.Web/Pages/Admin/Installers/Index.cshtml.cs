using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CodeReleasePlatform.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Installers;

public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;

    public IndexModel(ReleaseDbContext db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)]
    public long? AppId { get; set; }

    public SelectList AppOptions { get; set; } = default!;

    public List<ItemView> Items { get; set; } = new();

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

    public async Task OnGetAsync()
    {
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
            .ToListAsync();
    }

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
        return PhysicalFile(pkg.PackagePath, "application/octet-stream", downloadName);
    }

    public async Task<IActionResult> OnPostDeleteAsync(long id)
    {
        var pkg = await _db.RelInstallerPackages.FirstOrDefaultAsync(x => x.Id == id);
        if (pkg == null)
        {
            return RedirectToPage();
        }

        pkg.IsDeleted = true;
        await _db.SaveChangesAsync();
        return RedirectToPage();
    }
}
