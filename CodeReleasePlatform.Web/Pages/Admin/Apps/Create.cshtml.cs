using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;

namespace CodeReleasePlatform.Web.Pages.Admin.Apps;

public class CreateModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;
    public CreateModel(ReleaseDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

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
        await _auditLog.WriteAsync(
            action: "app_create",
            targetType: "app",
            targetId: entity.Id,
            httpContext: HttpContext,
            detail: new { entity.AppKey, entity.Name, entity.IsEnabled });

        return Redirect("/Admin/Apps");
    }
}
