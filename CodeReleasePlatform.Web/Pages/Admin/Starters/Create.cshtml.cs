using System;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Threading.Tasks;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace CodeReleasePlatform.Web.Pages.Admin.Starters;

public class CreateModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly StorageOptions _storage;

    public CreateModel(ReleaseDbContext db, IOptions<StorageOptions> storage)
    {
        _db = db;
        _storage = storage.Value;
    }

    public string? ResultMessage { get; set; }

    public class InputModel
    {
        [Required, StringLength(128)]
        public string Name { get; set; } = "";

        [StringLength(256)]
        public string? Description { get; set; }

        [Required]
        public IFormFile ZipFile { get; set; } = default!;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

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

        var rel = new RelStarterPackage
        {
            Name = Input.Name.Trim(),
            Description = Input.Description?.Trim(),
            PackagePath = fullPath,
            PackageSha256 = sha256,
            PackageSize = size,
            UploadedBy = "admin",
            UploadedAt = DateTime.Now,
            IsDeleted = false
        };

        _db.RelStarterPackages.Add(rel);
        await _db.SaveChangesAsync();

        ResultMessage = $"上传成功：{rel.Name}";
        return RedirectToPage("/Admin/Starters/Index");
    }
}
