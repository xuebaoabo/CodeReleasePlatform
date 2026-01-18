using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Apps;

public class DeleteModel : PageModel
{
    private readonly ReleaseDbContext _db;
    public DeleteModel(ReleaseDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    [BindProperty]
    public RelApp? Entity { get; set; }

    public string? Error { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        Entity = await _db.RelApps.AsNoTracking().FirstOrDefaultAsync(x => x.Id == Id);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (Entity == null) return Redirect("/Admin/Apps");

        var e = await _db.RelApps.FirstOrDefaultAsync(x => x.Id == Entity.Id);
        if (e == null) return Redirect("/Admin/Apps");

        try
        {
            _db.RelApps.Remove(e);
            await _db.SaveChangesAsync();
            return Redirect("/Admin/Apps");
        }
        catch (DbUpdateException ex)
        {
            // 常见：FK 约束导致删不掉
            Error = "删除失败：该应用可能存在关联的版本/部署记录。建议先改为禁用（IsEnabled=false）。";
            // 重新加载用于显示
            Entity = await _db.RelApps.AsNoTracking().FirstOrDefaultAsync(x => x.Id == e.Id);
            return Page();
        }
    }
}
