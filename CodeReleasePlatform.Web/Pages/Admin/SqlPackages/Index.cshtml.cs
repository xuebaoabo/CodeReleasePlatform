using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.SqlPackages;

public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;

    public IndexModel(ReleaseDbContext db)
    {
        _db = db;
    }

    public List<RelSqlPackage> Items { get; set; } = new();

    public async Task OnGetAsync()
    {
        Items = await _db.RelSqlPackages
            .AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderByDescending(x => x.Id)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostDeleteAsync(long id)
    {
        if (id <= 0)
        {
            return RedirectToPage();
        }

        var pkg = await _db.RelSqlPackages.FirstOrDefaultAsync(x => x.Id == id);
        if (pkg == null)
        {
            return RedirectToPage();
        }

        pkg.IsDeleted = true;
        await _db.SaveChangesAsync();
        return RedirectToPage();
    }
}
