using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Apps;

public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    public IndexModel(ReleaseDbContext db) => _db = db;

    public List<RelApp> Items { get; set; } = new();

    public async Task OnGetAsync()
    {
        Items = await _db.RelApps.AsNoTracking().OrderBy(x => x.AppKey).ToListAsync();
    }
}
