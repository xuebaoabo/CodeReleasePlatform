using System.ComponentModel.DataAnnotations;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Infrastructure;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CodeReleasePlatform.Web.Pages.Admin.Starters;

/// <summary>
/// 启动器包新增/编辑页面模型，通过 Id 复用同一页面。
/// </summary>
public class EditModel : PageModel
{
    private static readonly string[] AllowedExtensions = { ".zip" };
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;
    private readonly StorageOptions _storage;

    /// <summary>
    /// 初始化启动器包新增/编辑页面依赖。
    /// </summary>
    public EditModel(ReleaseDbContext db, AuditLogService auditLog, IOptions<StorageOptions> storage)
    {
        _db = db;
        _auditLog = auditLog;
        _storage = storage.Value;
    }

    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    public bool IsCreate => Id <= 0 && Input.Id <= 0;

    public RelStarterPackage? Starter { get; set; }

    /// <summary>
    /// 启动器包新增/编辑输入模型。
    /// </summary>
    public class InputModel
    {
        public long Id { get; set; }

        [Required, StringLength(128)]
        public string Name { get; set; } = string.Empty;

        [StringLength(256)]
        public string? Description { get; set; }

        public IFormFile? ZipFile { get; set; }
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    /// <summary>
    /// 加载启动器包新增或编辑页面。
    /// </summary>
    public async Task<IActionResult> OnGetAsync()
    {
        if (IsCreate)
        {
            return Page();
        }

        var starter = await _db.RelStarterPackages
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == Id && !x.IsDeleted);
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

    /// <summary>
    /// 保存启动器包新增或编辑结果，并写入审计日志。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        if (IsCreate && Input.ZipFile == null)
        {
            ModelState.AddModelError("Input.ZipFile", "请上传启动器 zip。");
        }

        if (!ModelState.IsValid)
        {
            if (!IsCreate)
            {
                Starter = await _db.RelStarterPackages.AsNoTracking().FirstOrDefaultAsync(x => x.Id == Input.Id && !x.IsDeleted);
            }
            return Page();
        }

        if (string.IsNullOrWhiteSpace(_storage.InstallerRoot))
        {
            ModelState.AddModelError(string.Empty, "Storage:InstallerRoot 未配置。");
            return Page();
        }

        var dir = Path.Combine(_storage.InstallerRoot, "starter");
        SavedUploadFile? savedFile = null;
        if (Input.ZipFile != null)
        {
            try
            {
                savedFile = await FileUploadHelper.SaveAsync(Input.ZipFile, dir, AllowedExtensions, HttpContext.RequestAborted);
                StarterPackageValidator.Validate(savedFile.FilePath);
            }
            catch (InvalidOperationException ex)
            {
                if (savedFile != null && System.IO.File.Exists(savedFile.FilePath))
                {
                    System.IO.File.Delete(savedFile.FilePath);
                }

                ModelState.AddModelError("Input.ZipFile", ex.Message);
                return Page();
            }
        }

        if (IsCreate)
        {
            var rel = new RelStarterPackage
            {
                Name = Input.Name.Trim(),
                Description = Input.Description?.Trim(),
                PackagePath = savedFile!.FilePath,
                PackageSha256 = savedFile.Sha256,
                PackageSize = savedFile.FileSize,
                UploadedBy = User.Identity?.Name ?? "system",
                UploadedAt = DateTime.Now,
                IsDeleted = false
            };

            _db.RelStarterPackages.Add(rel);
            await _db.SaveChangesAsync();
            await _auditLog.WriteAsync(
                action: "starter_upload",
                targetType: "starter",
                targetId: rel.Id,
                httpContext: HttpContext,
                detail: new { rel.Name, rel.PackagePath, rel.PackageSize });

            return RedirectToPage("/Admin/Starters/Index");
        }

        var starter = await _db.RelStarterPackages.FirstOrDefaultAsync(x => x.Id == Input.Id && !x.IsDeleted);
        if (starter == null)
        {
            return NotFound();
        }

        starter.Name = Input.Name.Trim();
        starter.Description = Input.Description?.Trim();

        if (savedFile != null)
        {
            starter.PackagePath = savedFile.FilePath;
            starter.PackageSha256 = savedFile.Sha256;
            starter.PackageSize = savedFile.FileSize;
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
                replacedPackage = savedFile != null
            });

        return RedirectToPage("/Admin/Starters/Index");
    }
}
