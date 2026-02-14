using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace CodeReleasePlatform.Web.Pages.Admin.SqlPackages;

public class CreateModel : PageModel
{
    private static readonly string[] AllowedExtensions = new[] { ".exe", ".iso", ".zip" };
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

        [Required, StringLength(32)]
        public string Version { get; set; } = "";

        [Required, StringLength(32)]
        public string Edition { get; set; } = "";

        public bool IsEnabled { get; set; } = true;

        [Required]
        public IFormFile PackageFile { get; set; } = default!;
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

        var ext = Path.GetExtension(Input.PackageFile.FileName).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(ext) || Array.IndexOf(AllowedExtensions, ext) < 0)
        {
            ModelState.AddModelError("Input.PackageFile", "仅允许上传 .exe/.iso/.zip 文件。");
            return Page();
        }

        var root = ResolveSqlRoot();
        if (string.IsNullOrWhiteSpace(root))
        {
            ModelState.AddModelError(string.Empty, "Storage:SqlRoot 或 Storage:InstallerRoot 未配置。");
            return Page();
        }

        Directory.CreateDirectory(root);
        var fileName = $"{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(root, fileName);

        long size;
        string sha256;
        await using (var fs = System.IO.File.Create(fullPath))
        {
            await Input.PackageFile.CopyToAsync(fs);
            size = fs.Length;
        }

        await using (var fs = System.IO.File.OpenRead(fullPath))
        {
            var hash = await SHA256.HashDataAsync(fs);
            sha256 = Convert.ToHexString(hash).ToLowerInvariant();
        }

        var rel = new RelSqlPackage
        {
            Name = Input.Name.Trim(),
            Version = Input.Version.Trim(),
            Edition = Input.Edition.Trim(),
            PackagePath = fullPath,
            PackageSha256 = sha256,
            PackageSize = size,
            IsEnabled = Input.IsEnabled,
            IsDeleted = false,
            UploadedBy = "admin",
            UploadedAt = DateTime.Now
        };

        _db.RelSqlPackages.Add(rel);
        await _db.SaveChangesAsync();

        ResultMessage = $"上传成功：{rel.Name}";
        return RedirectToPage("/Admin/SqlPackages/Index");
    }

    private string? ResolveSqlRoot()
    {
        if (!string.IsNullOrWhiteSpace(_storage.SqlRoot))
        {
            return _storage.SqlRoot;
        }

        if (!string.IsNullOrWhiteSpace(_storage.InstallerRoot))
        {
            return Path.Combine(_storage.InstallerRoot, "sql");
        }

        return null;
    }
}
