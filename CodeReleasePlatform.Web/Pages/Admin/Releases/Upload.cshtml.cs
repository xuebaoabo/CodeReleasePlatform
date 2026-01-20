using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;

namespace CodeReleasePlatform.Web.Pages.Admin.Releases;

// 上传版本包并落库。
public class UploadModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly StorageOptions _storage;

    public UploadModel(ReleaseDbContext db, IOptions<StorageOptions> storage)
    {
        _db = db;
        _storage = storage.Value;
    }

    public SelectList AppOptions { get; set; } = default!;
    public SelectList PackageTypeOptions { get; set; } = default!;
    public string? ResultMessage { get; set; }

    // 上传表单模型。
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

        public string? ManifestJson { get; set; }
    }

    [BindProperty] public InputModel Input { get; set; } = new();

    // 初始化下拉数据。
    public async Task OnGetAsync()
    {
        await LoadAppsAsync();
        LoadPackageTypes();
    }

    // 处理上传：保存 zip 到磁盘并写 rel_release。
    public async Task<IActionResult> OnPostAsync()
    {
        await LoadAppsAsync();
        LoadPackageTypes();

        if (!ModelState.IsValid) return Page();

        // 基础检查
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

        // 同 app 下 version 唯一
        var exists = await _db.RelReleases.AnyAsync(r =>
            r.AppId == Input.AppId
            && r.Version == version
            && r.PackageType == Input.PackageType);
        if (exists)
        {
            ModelState.AddModelError("Input.Version", "该版本已存在");
            return Page();
        }

        // 存储目录：{PackageRoot}\{appKey}\{version}\
        var appKey = app.AppKey.Trim();
        var dir = Path.Combine(_storage.PackageRoot, appKey, version);
        Directory.CreateDirectory(dir);

        // 保存为时间+guid，避免重名
        var fileName = $"{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid():N}.zip";
        var fullPath = Path.Combine(dir, fileName);

        long size;
        string sha256;

        // 写文件
        await using (var fs = System.IO.File.Create(fullPath))
        {
            await Input.ZipFile.CopyToAsync(fs);
            size = fs.Length;
        }

        // 计算 sha256
        await using (var fs = System.IO.File.OpenRead(fullPath))
        {
            var hash = await SHA256.HashDataAsync(fs);
            sha256 = Convert.ToHexString(hash).ToLowerInvariant();
        }

        var rel = new RelRelease
        {
            AppId = Input.AppId,
            Version = version,
            ManifestJson = Input.ManifestJson,
            PackageType = Input.PackageType,
            PackagePath = fullPath,
            PackageSha256 = sha256,
            PackageSize = size,
            UploadedBy = "admin",
            UploadedAt = DateTime.Now,
            IsDeleted = false
        };

        _db.RelReleases.Add(rel);
        await _db.SaveChangesAsync();

        ResultMessage = $"上传成功：{appKey}/{version}，size={size} bytes，sha256={sha256}";
        return Page();
    }

    // 加载应用下拉。
    private async Task LoadAppsAsync()
    {
        var apps = await _db.RelApps
            .AsNoTracking()
            .OrderBy(x => x.AppKey)
            .Select(x => new { x.Id, Display = x.AppKey + " - " + x.Name })
            .ToListAsync();

        AppOptions = new SelectList(apps, "Id", "Display");
    }

    // 固定包类型下拉。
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
