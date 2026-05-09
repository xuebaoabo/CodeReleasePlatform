using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Data.SqlClient;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;

namespace CodeReleasePlatform.Web.Pages.Admin.Releases;

/// <summary>
/// 版本上传页面模型，负责上传 release 包并写入数据库。
/// </summary>
public class UploadModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly StorageOptions _storage;
    private readonly AuditLogService _auditLog;
    private readonly ReleasePrepareService _releasePrepareService;

    /// <summary>
    /// 初始化版本上传页面模型依赖。
    /// </summary>
    public UploadModel(
        ReleaseDbContext db,
        IOptions<StorageOptions> storage,
        AuditLogService auditLog,
        ReleasePrepareService releasePrepareService)
    {
        _db = db;
        _storage = storage.Value;
        _auditLog = auditLog;
        _releasePrepareService = releasePrepareService;
    }

    public SelectList AppOptions { get; set; } = default!;
    public SelectList PackageTypeOptions { get; set; } = default!;
    public string? ResultMessage { get; set; }

    /// <summary>
    /// 版本上传表单输入模型。
    /// </summary>
    public class InputModel
    {
        [Required]
        public long AppId { get; set; }

        [Range(1, 3)]
        public int PackageType { get; set; } = (int)ReleasePackageType.Backend;

        [Required, StringLength(64)]
        public string Version { get; set; } = "";

        [Required]
        public IFormFile ZipFile { get; set; } = default!;

        public bool PrepareAfterUpload { get; set; }

        public string? ManifestJson { get; set; }
    }

    [BindProperty] public InputModel Input { get; set; } = new();

    /// <summary>
    /// 加载上传页所需下拉数据。
    /// </summary>
    public async Task OnGetAsync()
    {
        await LoadAppsAsync();
        LoadPackageTypes();
    }

    /// <summary>
    /// 处理版本包上传、落盘、入库与审计写入。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        await LoadAppsAsync();
        LoadPackageTypes();

        if (!ModelState.IsValid) return Page();

        if (!Input.ZipFile.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("Input.ZipFile", "只允许上传 .zip 文件");
            return Page();
        }

        var app = await _db.RelApps.AsNoTracking().FirstOrDefaultAsync(x => x.Id == Input.AppId);
        if (app == null)
        {
            ModelState.AddModelError("Input.AppId", "应用不存在");
            return Page();
        }

        var version = Input.Version.Trim();
        if (string.IsNullOrWhiteSpace(version))
        {
            ModelState.AddModelError("Input.Version", "版本号不能为空");
            return Page();
        }

        var exists = await _db.RelReleases.AnyAsync(r =>
            r.AppId == Input.AppId
            && r.Version == version
            && r.PackageType == Input.PackageType);
        if (exists)
        {
            ModelState.AddModelError("Input.Version", "该版本已存在");
            return Page();
        }

        var appKey = app.AppKey.Trim();
        var dir = Path.Combine(_storage.PackageRoot, appKey, version);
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

        var op = User.Identity?.Name ?? "system";
        var rel = new RelRelease
        {
            AppId = Input.AppId,
            Version = version,
            ManifestJson = Input.ManifestJson,
            PackageType = Input.PackageType,
            PackagePath = fullPath,
            PackageSha256 = sha256,
            PackageSize = size,
            UploadedBy = op,
            UploadedAt = DateTime.Now,
            IsDeleted = false
        };

        _db.RelReleases.Add(rel);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IsReleaseUniqueConflict(ex))
        {
            TryDeleteUploadedFile(fullPath);
            ModelState.AddModelError("Input.Version", "同一应用下，该版本与包类型组合已存在。");
            return Page();
        }

        await _auditLog.WriteAsync(
            action: "release_upload",
            targetType: "release",
            targetId: rel.Id,
            httpContext: HttpContext,
            detail: new { appId = rel.AppId, appKey, rel.Version, rel.PackageType, rel.PackageSize });

        ResultMessage = $"上传成功：{appKey}/{version}，size={size} bytes";
        if (Input.PrepareAfterUpload)
        {
            try
            {
                var preparedPath = await _releasePrepareService.PrepareReleaseAsync(rel.Id, op);
                ResultMessage = $"上传成功，并已添加到部署目录：{preparedPath}";
            }
            catch (Exception ex)
            {
                ResultMessage = $"上传成功，但添加到部署目录失败：{ex.Message}";
            }
        }

        return Page();
    }

    /// <summary>
    /// 判断数据库异常是否为 rel_release 唯一键冲突。
    /// </summary>
    private static bool IsReleaseUniqueConflict(DbUpdateException ex)
    {
        if (ex.InnerException is SqlException sqlEx && (sqlEx.Number == 2601 || sqlEx.Number == 2627))
        {
            var message = sqlEx.Message;
            return message.Contains("ux_rel_release_app_version_type", StringComparison.OrdinalIgnoreCase)
                || message.Contains("ux_rel_release_app_version", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    /// <summary>
    /// 上传入库失败时尝试删除已写入的临时包文件。
    /// </summary>
    private static void TryDeleteUploadedFile(string path)
    {
        try
        {
            if (System.IO.File.Exists(path))
            {
                System.IO.File.Delete(path);
            }
        }
        catch
        {
            // Ignore cleanup failure; user will retry upload.
        }
    }

    /// <summary>
    /// 加载应用下拉选项。
    /// </summary>
    private async Task LoadAppsAsync()
    {
        var apps = await _db.RelApps
            .AsNoTracking()
            .OrderBy(x => x.AppKey)
            .Select(x => new { x.Id, Display = x.AppKey + " - " + x.Name })
            .ToListAsync();

        AppOptions = new SelectList(apps, "Id", "Display");
    }

    /// <summary>
    /// 加载包类型下拉选项。
    /// </summary>
    private void LoadPackageTypes()
    {
        var items = new[]
        {
            new { Value = (int)ReleasePackageType.Frontend, Text = "前端包" },
            new { Value = (int)ReleasePackageType.Backend, Text = "后端包" },
            new { Value = (int)ReleasePackageType.Database, Text = "数据库包" }
        };

        PackageTypeOptions = new SelectList(items, "Value", "Text", Input.PackageType);
    }
}
