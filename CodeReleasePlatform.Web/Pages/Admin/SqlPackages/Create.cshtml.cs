using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace CodeReleasePlatform.Web.Pages.Admin.SqlPackages;

/// <summary>
/// SQL 安装包上传页面模型，负责文件校验、落盘与入库。
/// </summary>
public class CreateModel : PageModel
{
    private static readonly string[] AllowedExtensions = new[] { ".exe", ".iso", ".zip" };
    private readonly ReleaseDbContext _db;
    private readonly StorageOptions _storage;
    private readonly AuditLogService _auditLog;

    /// <summary>
    /// 初始化 SQL 包创建页面模型依赖。
    /// </summary>
    public CreateModel(ReleaseDbContext db, IOptions<StorageOptions> storage, AuditLogService auditLog)
    {
        _db = db;
        _storage = storage.Value;
        _auditLog = auditLog;
    }

    public string? ResultMessage { get; set; }

    /// <summary>
    /// SQL 安装包上传表单输入模型。
    /// </summary>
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

    /// <summary>
    /// 渲染上传页面。
    /// </summary>
    public void OnGet()
    {
    }

    /// <summary>
    /// 处理 SQL 安装包上传并写审计日志。
    /// </summary>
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

        var op = User.Identity?.Name ?? "system";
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
            UploadedBy = op,
            UploadedAt = DateTime.Now
        };

        _db.RelSqlPackages.Add(rel);
        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: "sql_package_upload",
            targetType: "sql_package",
            targetId: rel.Id,
            httpContext: HttpContext,
            detail: new { rel.Name, rel.Version, rel.Edition, rel.PackageSize });

        ResultMessage = $"上传成功：{rel.Name}";
        return RedirectToPage("/Admin/SqlPackages/Index");
    }

    /// <summary>
    /// 解析 SQL 包存储根目录。
    /// </summary>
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
