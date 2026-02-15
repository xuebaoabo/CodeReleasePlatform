using System;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Threading.Tasks;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CodeReleasePlatform.Web.Pages.Admin.Starters;

public class EditModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;
    private readonly StorageOptions _storage;

    public EditModel(ReleaseDbContext db, AuditLogService auditLog, IOptions<StorageOptions> storage)
    {
        _db = db;
        _auditLog = auditLog;
        _storage = storage.Value;
    }

    public RelStarterPackage? Starter { get; set; }

    public class InputModel
    {
        [Required]
        public long Id { get; set; }

        [Required, StringLength(128)]
        public string Name { get; set; } = "";

        [StringLength(256)]
        public string? Description { get; set; }

        public IFormFile? ZipFile { get; set; }
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(long id)
    {
        var starter = await _db.RelStarterPackages
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (starter == null)
        {
            return NotFound();
        }

        Starter = starter;
        Input = new InputModel
        {
            Id = starter.Id,
            Name = starter.Name,
            Description = starter.Description
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var starter = await _db.RelStarterPackages.FirstOrDefaultAsync(x => x.Id == Input.Id && !x.IsDeleted);
        if (starter == null)
        {
            return NotFound();
        }

        var replacedPackage = false;

        starter.Name = Input.Name.Trim();
        starter.Description = Input.Description?.Trim();

        if (Input.ZipFile != null)
        {
            if (!Input.ZipFile.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("Input.ZipFile", "只允许上传 .zip 文件。");
                return Page();
            }

            if (string.IsNullOrWhiteSpace(_storage.InstallerRoot))
            {
                ModelState.AddModelError(string.Empty, "Storage:InstallerRoot 未配置。");
                return Page();
            }

            var dir = Path.Combine(_storage.InstallerRoot, "starter");
            Directory.CreateDirectory(dir);

            var fileName = $"{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid():N}.zip";
            var fullPath = Path.Combine(dir, fileName);

            long size;
            string sha256;
            await using (var fs = System.IO.File.Create(fullPath))
            {
                await Input.ZipFile.CopyToAsync(fs);
                size = fs.Length;
            }

            await using (var fs = System.IO.File.OpenRead(fullPath))
            {
                var hash = await SHA256.HashDataAsync(fs);
                sha256 = Convert.ToHexString(hash).ToLowerInvariant();
            }

            starter.PackagePath = fullPath;
            starter.PackageSha256 = sha256;
            starter.PackageSize = size;
            replacedPackage = true;
        }

        await _db.SaveChangesAsync();
        await _auditLog.WriteAsync(
            action: "starter_edit",
            targetType: "starter",
            targetId: starter.Id,
            httpContext: HttpContext,
            detail: new
            {
                starter.Name,
                starter.PackagePath,
                starter.PackageSize,
                replacedPackage
            });
        return RedirectToPage("/Admin/Starters/Index");
    }
}
