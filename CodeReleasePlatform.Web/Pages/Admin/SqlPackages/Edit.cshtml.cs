using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CodeReleasePlatform.Web.Pages.Admin.SqlPackages;

public class EditModel : PageModel
{
    private static readonly string[] AllowedExtensions = new[] { ".exe", ".iso", ".zip" };
    private readonly ReleaseDbContext _db;
    private readonly StorageOptions _storage;

    public EditModel(ReleaseDbContext db, IOptions<StorageOptions> storage)
    {
        _db = db;
        _storage = storage.Value;
    }

    public RelSqlPackage? SqlPackage { get; set; }

    public class InputModel
    {
        [Required]
        public long Id { get; set; }

        [Required, StringLength(128)]
        public string Name { get; set; } = "";

        [Required, StringLength(32)]
        public string Version { get; set; } = "";

        [Required, StringLength(32)]
        public string Edition { get; set; } = "";

        public bool IsEnabled { get; set; }

        public IFormFile? PackageFile { get; set; }
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(long id)
    {
        var pkg = await _db.RelSqlPackages
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (pkg == null)
        {
            return NotFound();
        }

        SqlPackage = pkg;
        Input = new InputModel
        {
            Id = pkg.Id,
            Name = pkg.Name,
            Version = pkg.Version,
            Edition = pkg.Edition,
            IsEnabled = pkg.IsEnabled
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var pkg = await _db.RelSqlPackages.FirstOrDefaultAsync(x => x.Id == Input.Id && !x.IsDeleted);
        if (pkg == null)
        {
            return NotFound();
        }

        pkg.Name = Input.Name.Trim();
        pkg.Version = Input.Version.Trim();
        pkg.Edition = Input.Edition.Trim();
        pkg.IsEnabled = Input.IsEnabled;

        if (Input.PackageFile != null)
        {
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

            pkg.PackagePath = fullPath;
            pkg.PackageSha256 = sha256;
            pkg.PackageSize = size;
        }

        await _db.SaveChangesAsync();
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
