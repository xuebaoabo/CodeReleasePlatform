using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Installers;

public class CreateModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly InstallerPackageService _installerService;

    public CreateModel(ReleaseDbContext db, InstallerPackageService installerService)
    {
        _db = db;
        _installerService = installerService;
    }

    [BindProperty(SupportsGet = true)]
    public long? AppId { get; set; }

    public SelectList AppOptions { get; set; } = default!;
    public SelectList FrontReleaseOptions { get; set; } = default!;
    public SelectList BackReleaseOptions { get; set; } = default!;
    public SelectList StarterPackageOptions { get; set; } = default!;
    public SelectList SqlPackageOptions { get; set; } = default!;
    public string? ResultMessage { get; set; }

    public class InputModel
    {
        [Range(1, long.MaxValue)]
        public long AppId { get; set; }

        [Range(1, long.MaxValue)]
        public long FrontReleaseId { get; set; }

        [Range(1, long.MaxValue)]
        public long BackReleaseId { get; set; }

        [Range(1, long.MaxValue)]
        public long StarterPackageId { get; set; }

        [StringLength(64)]
        public string? InstallRootName { get; set; }

        [StringLength(128)]
        public string? ShortcutTitle { get; set; }

        public bool AutoGenerateStartConfig { get; set; } = true;

        [Required]
        public string StartConfigJson { get; set; } = "";

        public bool InstallSqlServer { get; set; }

        [Range(1, long.MaxValue)]
        public long? SqlPackageId { get; set; }

        [StringLength(64)]
        public string? SqlInstanceName { get; set; }

        [StringLength(128)]
        public string? SqlSaPassword { get; set; }

        [StringLength(64)]
        public string? SqlFeatures { get; set; }

        [Range(1, 65535)]
        public int? SqlTcpPort { get; set; }

        [StringLength(128)]
        public string? SqlDatabaseName { get; set; }

        public IFormFile? SqlInitFile { get; set; }
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public async Task OnGetAsync()
    {
        await LoadOptionsAsync();
        if (string.IsNullOrWhiteSpace(Input.StartConfigJson))
        {
            Input.StartConfigJson = DefaultStartConfigJson();
        }
        if (string.IsNullOrWhiteSpace(Input.SqlInstanceName))
        {
            Input.SqlInstanceName = "MSSQLSERVER";
        }
        if (string.IsNullOrWhiteSpace(Input.SqlFeatures))
        {
            Input.SqlFeatures = "SQLEngine";
        }
        if (!Input.SqlTcpPort.HasValue)
        {
            Input.SqlTcpPort = 1433;
        }
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadOptionsAsync();

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var app = await _db.RelApps.AsNoTracking().FirstOrDefaultAsync(x => x.Id == Input.AppId);
        if (app == null)
        {
            ModelState.AddModelError("Input.AppId", "应用不存在。");
            return Page();
        }

        var front = await ResolveReleaseAsync(Input.FrontReleaseId, Input.AppId, ReleasePackageType.Frontend);
        var back = await ResolveReleaseAsync(Input.BackReleaseId, Input.AppId, ReleasePackageType.Backend);
        var start = await ResolveStarterPackageAsync(Input.StarterPackageId);

        if (front == null || back == null || start == null)
        {
            return Page();
        }

        if (!System.IO.File.Exists(front.PackagePath) ||
            !System.IO.File.Exists(back.PackagePath) ||
            !System.IO.File.Exists(start.PackagePath))
        {
            ModelState.AddModelError(string.Empty, "有包文件不存在，请确认上传路径。");
            return Page();
        }

        if (Input.AutoGenerateStartConfig || string.IsNullOrWhiteSpace(Input.StartConfigJson))
        {
            Input.StartConfigJson = BuildStartConfigJson(front, back, app);
        }

        if (!IsValidJson(Input.StartConfigJson))
        {
            ModelState.AddModelError("Input.StartConfigJson", "start.config.json 不是合法 JSON。");
            return Page();
        }

        RelSqlPackage? sqlPackage = null;
        string? sqlInitTempPath = null;
        string? sqlInitFileName = null;
        if (Input.InstallSqlServer)
        {
            sqlPackage = await ResolveSqlPackageAsync(Input.SqlPackageId);
            if (sqlPackage == null)
            {
                return Page();
            }

            if (string.IsNullOrWhiteSpace(Input.SqlInstanceName))
            {
                Input.SqlInstanceName = "MSSQLSERVER";
            }

            if (string.IsNullOrWhiteSpace(Input.SqlFeatures))
            {
                Input.SqlFeatures = "SQLEngine";
            }

            if (string.IsNullOrWhiteSpace(Input.SqlSaPassword))
            {
                ModelState.AddModelError("Input.SqlSaPassword", "SA 密码必须填写。");
                return Page();
            }

            if (!System.IO.File.Exists(sqlPackage.PackagePath))
            {
                ModelState.AddModelError(string.Empty, "SQL 安装包文件不存在，请选择其他包。");
                return Page();
            }

            if (!string.IsNullOrWhiteSpace(Input.SqlDatabaseName) || Input.SqlInitFile != null)
            {
                if (string.IsNullOrWhiteSpace(Input.SqlDatabaseName))
                {
                    ModelState.AddModelError("Input.SqlDatabaseName", "请填写初始化数据库名。");
                    return Page();
                }
                if (Input.SqlInitFile == null || Input.SqlInitFile.Length <= 0)
                {
                    ModelState.AddModelError("Input.SqlInitFile", "请上传初始化 SQL 脚本文件。");
                    return Page();
                }

                var ext = Path.GetExtension(Input.SqlInitFile.FileName);
                if (!string.Equals(ext, ".sql", StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError("Input.SqlInitFile", "仅支持 .sql 文件。");
                    return Page();
                }

                sqlInitFileName = Path.GetFileName(Input.SqlInitFile.FileName);
                var tempDir = Path.Combine(Path.GetTempPath(), "crp_sql_init");
                Directory.CreateDirectory(tempDir);
                sqlInitTempPath = Path.Combine(tempDir, $"{Guid.NewGuid():N}_{sqlInitFileName}");
                await using (var fs = System.IO.File.Create(sqlInitTempPath))
                {
                    await Input.SqlInitFile.CopyToAsync(fs);
                }
            }
        }

        var installRootName = string.IsNullOrWhiteSpace(Input.InstallRootName)
            ? app.AppKey
            : Input.InstallRootName.Trim();
        var shortcutTitle = string.IsNullOrWhiteSpace(Input.ShortcutTitle)
            ? app.Name
            : Input.ShortcutTitle.Trim();

        try
        {
            var result = await _installerService.BuildAsync(new InstallerBuildRequest
            {
                AppKey = app.AppKey,
                FrontPackagePath = front.PackagePath,
                BackPackagePath = back.PackagePath,
                StartPackagePath = start.PackagePath,
                StartConfigJson = Input.StartConfigJson,
                InstallRootName = installRootName,
                ShortcutTitle = shortcutTitle,
                InstallSqlServer = Input.InstallSqlServer,
                SqlPackagePath = sqlPackage?.PackagePath,
                SqlPackageName = sqlPackage?.Name,
                SqlInstanceName = Input.SqlInstanceName,
                SqlSaPassword = Input.SqlSaPassword,
                SqlFeatures = Input.SqlFeatures,
                SqlTcpPort = Input.SqlTcpPort,
                SqlDatabaseName = Input.SqlDatabaseName,
                SqlInitSqlFilePath = sqlInitTempPath,
                SqlInitSqlFileName = sqlInitFileName
            }, HttpContext.RequestAborted);

            var manifest = new JsonObject
            {
                ["installManifest"] = JsonNode.Parse(result.ManifestJson),
                ["startConfig"] = JsonNode.Parse(Input.StartConfigJson)
            };

            var rel = new RelInstallerPackage
            {
                AppId = app.Id,
                FrontReleaseId = front.Id,
                BackReleaseId = back.Id,
                StartPackageId = start.Id,
                ManifestJson = manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
                PackagePath = result.PackagePath,
                PackageSha256 = result.PackageSha256,
                PackageSize = result.PackageSize,
                GeneratedBy = "admin",
                GeneratedAt = DateTime.Now,
                IsDeleted = false
            };

            _db.RelInstallerPackages.Add(rel);
            await _db.SaveChangesAsync();

            ResultMessage = $"生成成功：{app.AppKey} 安装器包已输出。";
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, $"生成失败：{ex.Message}");
        }

        return Page();
    }

    private async Task LoadOptionsAsync()
    {
        var apps = await _db.RelApps
            .AsNoTracking()
            .OrderBy(x => x.AppKey)
            .Select(x => new { x.Id, Display = x.AppKey + " - " + x.Name })
            .ToListAsync();

        var selectedAppId = AppId ?? (Input.AppId > 0 ? Input.AppId : (long?)null);
        AppOptions = new SelectList(apps, "Id", "Display", selectedAppId);

        if (selectedAppId.HasValue)
        {
            Input.AppId = selectedAppId.Value;
        }

        StarterPackageOptions = await LoadStarterPackageOptionsAsync(Input.StarterPackageId);
        SqlPackageOptions = await LoadSqlPackageOptionsAsync(Input.SqlPackageId);

        if (Input.AppId > 0)
        {
            FrontReleaseOptions = await LoadReleaseOptionsAsync(Input.AppId, ReleasePackageType.Frontend, Input.FrontReleaseId);
            BackReleaseOptions = await LoadReleaseOptionsAsync(Input.AppId, ReleasePackageType.Backend, Input.BackReleaseId);

            var app = await _db.RelApps.AsNoTracking().FirstOrDefaultAsync(x => x.Id == Input.AppId);
            if (app != null)
            {
                if (string.IsNullOrWhiteSpace(Input.InstallRootName))
                {
                    Input.InstallRootName = app.AppKey;
                }
                if (string.IsNullOrWhiteSpace(Input.ShortcutTitle))
                {
                    Input.ShortcutTitle = app.Name;
                }
            }
        }
        else
        {
            FrontReleaseOptions = new SelectList(Enumerable.Empty<SelectListItem>(), "Value", "Text");
            BackReleaseOptions = new SelectList(Enumerable.Empty<SelectListItem>(), "Value", "Text");
        }
    }

    private async Task<SelectList> LoadReleaseOptionsAsync(long appId, ReleasePackageType type, long selectedId)
    {
        var releases = await _db.RelReleases
            .AsNoTracking()
            .Where(r => r.AppId == appId && r.PackageType == (int)type)
            .OrderByDescending(r => r.Id)
            .Select(r => new { r.Id, Display = r.Version })
            .ToListAsync();
        return new SelectList(releases, "Id", "Display", selectedId);
    }

    private async Task<RelRelease?> ResolveReleaseAsync(long releaseId, long appId, ReleasePackageType type)
    {
        if (releaseId <= 0)
        {
            ModelState.AddModelError(string.Empty, $"请选择{type}版本。");
            return null;
        }

        var release = await _db.RelReleases
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == releaseId && r.AppId == appId);
        if (release == null)
        {
            ModelState.AddModelError(string.Empty, $"版本不存在：{type}。");
            return null;
        }

        if (release.PackageType != (int)type)
        {
            ModelState.AddModelError(string.Empty, $"版本类型不匹配：{type}。");
            return null;
        }

        return release;
    }

    private async Task<SelectList> LoadStarterPackageOptionsAsync(long selectedId)
    {
        var packages = await _db.RelStarterPackages
            .AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderByDescending(x => x.Id)
            .Select(x => new { x.Id, Display = x.Name })
            .ToListAsync();
        return new SelectList(packages, "Id", "Display", selectedId);
    }

    private async Task<RelStarterPackage?> ResolveStarterPackageAsync(long packageId)
    {
        if (packageId <= 0)
        {
            ModelState.AddModelError(string.Empty, "请选择启动器包。");
            return null;
        }

        var pkg = await _db.RelStarterPackages
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == packageId && !x.IsDeleted);
        if (pkg == null)
        {
            ModelState.AddModelError(string.Empty, "启动器包不存在。");
            return null;
        }

        return pkg;
    }

    private async Task<SelectList> LoadSqlPackageOptionsAsync(long? selectedId)
    {
        var packages = await _db.RelSqlPackages
            .AsNoTracking()
            .Where(x => !x.IsDeleted && x.IsEnabled)
            .OrderByDescending(x => x.Id)
            .Select(x => new { x.Id, Display = x.Name + " (" + x.Version + " " + x.Edition + ")" })
            .ToListAsync();
        return new SelectList(packages, "Id", "Display", selectedId);
    }

    private async Task<RelSqlPackage?> ResolveSqlPackageAsync(long? packageId)
    {
        if (!packageId.HasValue || packageId.Value <= 0)
        {
            ModelState.AddModelError("Input.SqlPackageId", "请选择 SQL 安装包。");
            return null;
        }

        var pkg = await _db.RelSqlPackages
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == packageId && !x.IsDeleted && x.IsEnabled);
        if (pkg == null)
        {
            ModelState.AddModelError("Input.SqlPackageId", "SQL 安装包不存在或已禁用。");
            return null;
        }

        return pkg;
    }

    private static bool IsValidJson(string json)
    {
        try
        {
            JsonDocument.Parse(json);
            return true;
        }
        catch
        {
        }

        return false;
    }

    private static string DefaultStartConfigJson()
    {
        return """
{
  "webViewUrl": "http://127.0.0.1:8082#/",
  "processes": [
    {
      "id": "back",
      "path": "BackProgram/Api.exe",
      "autoStart": true,
      "restartOnExit": true
    },
    {
      "id": "front",
      "path": "ForeProgram/nginx.exe",
      "autoStart": true,
      "restartOnExit": true
    }
  ]
}
""".Trim();
    }

    private static string BuildStartConfigJson(RelRelease front, RelRelease back, RelApp app)
    {
        var url = TryGetWebViewUrl(front.ManifestJson) ?? "http://127.0.0.1:8082#/";
        var payload = new
        {
            webViewUrl = url,
            processes = new[]
            {
                new
                {
                    id = "back",
                    path = "BackProgram/Api.exe",
                    autoStart = true,
                    restartOnExit = true
                },
                new
                {
                    id = "front",
                    path = "ForeProgram/nginx.exe",
                    autoStart = true,
                    restartOnExit = true
                }
            }
        };

        return JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
    }

    private static string? TryGetWebViewUrl(string? manifestJson)
    {
        if (string.IsNullOrWhiteSpace(manifestJson))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(manifestJson);
            if (doc.RootElement.TryGetProperty("webViewUrl", out var value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }
        catch
        {
        }

        return null;
    }
}
