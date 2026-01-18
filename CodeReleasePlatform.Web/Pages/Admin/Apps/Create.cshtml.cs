using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;

namespace CodeReleasePlatform.Web.Pages.Admin.Apps;

public class CreateModel : PageModel
{
    private readonly ReleaseDbContext _db;
    public CreateModel(ReleaseDbContext db) => _db = db;

    public class InputModel
    {
        [Required, StringLength(64)]
        public string AppKey { get; set; } = "";

        [Required, StringLength(128)]
        public string Name { get; set; } = "";

        [StringLength(512)]
        public string? Description { get; set; }

        public bool IsEnabled { get; set; } = true;
    }

    [BindProperty] public InputModel Input { get; set; } = new();

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var entity = new RelApp
        {
            AppKey = Input.AppKey.Trim(),
            Name = Input.Name.Trim(),
            Description = Input.Description,
            IsEnabled = Input.IsEnabled,
            CreatedAt = DateTime.Now
        };

        _db.RelApps.Add(entity);
        await _db.SaveChangesAsync();

        return Redirect("/Admin/Apps");
    }
}
