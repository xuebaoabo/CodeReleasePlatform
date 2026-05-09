using System.ComponentModel.DataAnnotations;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Infrastructure;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CodeReleasePlatform.Web.Pages.Admin.SqlPackages;

/// <summary>
/// SQL 安装包新增/编辑页面模型，通过 Id 复用同一页面。
/// </summary>
public class EditModel : PageModel
{
    private static readonly string[] AllowedExtensions = { ".exe", ".iso", ".zip" };
    private readonly ReleaseDbContext _db;
    private readonly StorageOptions _storage;
    private readonly AuditLogService _auditLog;

    /// <summary>
    /// 初始化 SQL 安装包新增/编辑页面依赖。
    /// </summary>
    public EditModel(ReleaseDbContext db, IOptions<StorageOptions> storage, AuditLogService auditLog)
    {
        _db = db;
        _storage = storage.Value;
        _auditLog = auditLog;
    }

    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    public bool IsCreate => Id <= 0 && Input.Id <= 0;

    public RelSqlPackage? SqlPackage { get; set; }

    /// <summary>
    /// SQL 安装包新增/编辑输入模型。
    /// </summary>
    public class InputModel
    {
        public long Id { get; set; }

        [Required, StringLength(128)]
        public string Name { get; set; } = string.Empty;

        [Required, StringLength(32)]
        public string Version { get; set; } = string.Empty;

        [Required, StringLength(32)]
        public string Edition { get; set; } = string.Empty;

        public bool IsEnabled { get; set; } = true;

        public IFormFile? PackageFile { get; set; }
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    /// <summary>
    /// 加载 SQL 安装包新增或编辑页面。
    /// </summary>
    public async Task<IActionResult> OnGetAsync()
    {
        if (IsCreate)
        {
            return Page();
        }

        var pkg = await _db.RelSqlPackages
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == Id && !x.IsDeleted);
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

    /// <summary>
    /// 保存 SQL 安装包新增或编辑结果，并写入审计日志。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        if (IsCreate && Input.PackageFile == null)
        {
            ModelState.AddModelError("Input.PackageFile", "请上传安装包文件。");
        }

        if (!ModelState.IsValid)
        {
            if (!IsCreate)
            {
                SqlPackage = await _db.RelSqlPackages.AsNoTracking().FirstOrDefaultAsync(x => x.Id == Input.Id && !x.IsDeleted);
            }
            return Page();
        }

        var root = ResolveSqlRoot();
        if (string.IsNullOrWhiteSpace(root))
        {
            ModelState.AddModelError(string.Empty, "Storage:SqlRoot 或 Storage:InstallerRoot 未配置。");
            return Page();
        }

        SavedUploadFile? savedFile = null;
        if (Input.PackageFile != null)
        {
            try
            {
                savedFile = await FileUploadHelper.SaveAsync(Input.PackageFile, root, AllowedExtensions, HttpContext.RequestAborted);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("Input.PackageFile", ex.Message);
                return Page();
            }
        }

        if (IsCreate)
        {
            var rel = new RelSqlPackage
            {
                Name = Input.Name.Trim(),
                Version = Input.Version.Trim(),
                Edition = Input.Edition.Trim(),
                PackagePath = savedFile!.FilePath,
                PackageSha256 = savedFile.Sha256,
                PackageSize = savedFile.FileSize,
                IsEnabled = Input.IsEnabled,
                IsDeleted = false,
                UploadedBy = User.Identity?.Name ?? "system",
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

            return RedirectToPage("/Admin/SqlPackages/Index");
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

        if (savedFile != null)
        {
            pkg.PackagePath = savedFile.FilePath;
            pkg.PackageSha256 = savedFile.Sha256;
            pkg.PackageSize = savedFile.FileSize;
        }

        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: "sql_package_edit",
            targetType: "sql_package",
            targetId: pkg.Id,
            httpContext: HttpContext,
            detail: new
            {
                pkg.Name,
                pkg.Version,
                pkg.Edition,
                pkg.IsEnabled,
                replacedPackage = savedFile != null
            });

        return RedirectToPage("/Admin/SqlPackages/Index");
    }

    /// <summary>
    /// 解析 SQL 安装包存储根目录。
    /// </summary>
    private string? ResolveSqlRoot()
    {
        if (!string.IsNullOrWhiteSpace(_storage.SqlRoot))
        {
            return _storage.SqlRoot;
        }

        return string.IsNullOrWhiteSpace(_storage.InstallerRoot)
            ? null
            : Path.Combine(_storage.InstallerRoot, "sql");
    }
}
