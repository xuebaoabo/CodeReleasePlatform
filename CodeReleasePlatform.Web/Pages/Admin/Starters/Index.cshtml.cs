using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Starters;

public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;

    public IndexModel(ReleaseDbContext db)
    {
        _db = db;
    }

    public List<RelStarterPackage> Items { get; set; } = new();

    public async Task OnGetAsync()
    {
        Items = await _db.RelStarterPackages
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

        var pkg = await _db.RelStarterPackages.FirstOrDefaultAsync(x => x.Id == id);
        if (pkg == null)
        {
            return RedirectToPage();
        }

        pkg.IsDeleted = true;
        await _db.SaveChangesAsync();
        return RedirectToPage();
    }
}
