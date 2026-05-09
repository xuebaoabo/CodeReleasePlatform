using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using CodeReleasePlatform.Web;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CodeReleasePlatform.Web.Pages.Admin.Installers;

/// <summary>
/// 安装器生成页面模型，负责收集参数、校验资源并调用打包服务。
/// </summary>
public class CreateModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly InstallerPackageService _installerService;
    private readonly AuditLogService _auditLog;
    private readonly InstallerBuildOptions _installerOptions;
    private readonly StorageOptions _storage;
    private readonly IWebHostEnvironment _env;
    private readonly IDataProtector _protector;

    /// <summary>
    /// 初始化安装器生成页面模型依赖。
    /// </summary>
    public CreateModel(
        ReleaseDbContext db,
        InstallerPackageService installerService,
        AuditLogService auditLog,
        IOptions<InstallerBuildOptions> installerOptions,
        IOptions<StorageOptions> storage,
        IWebHostEnvironment env,
        IDataProtectionProvider dataProtectionProvider)
    {
        _db = db;
        _installerService = installerService;
        _auditLog = auditLog;
        _installerOptions = installerOptions.Value;
        _storage = storage.Value;
        _env = env;
        _protector = dataProtectionProvider.CreateProtector("CodeReleasePlatform.InstallerSqlPassword");
    }

    [BindProperty(SupportsGet = true)]
    public long? AppId { get; set; }

    public SelectList AppOptions { get; set; } = default!;
    public SelectList FrontReleaseOptions { get; set; } = default!;
    public SelectList BackReleaseOptions { get; set; } = default!;
    public SelectList StarterPackageOptions { get; set; } = default!;
    public SelectList SqlPackageOptions { get; set; } = default!;
    public string? ResultMessage { get; set; }
    public string? ManifestTemplatePathResolved { get; set; }
    public bool ManifestTemplateExists { get; set; }

    /// <summary>
    /// 安装器生成表单输入模型。
    /// </summary>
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

    /// <summary>
    /// 渲染生成页面并初始化默认参数。
    /// </summary>
    public async Task OnGetAsync()
    {
        ResolveManifestTemplateStatus();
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

    /// <summary>
    /// 处理生成提交并写入安装器包记录。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        ResolveManifestTemplateStatus();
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

                var sqlRoot = ResolveSqlRoot();
                if (string.IsNullOrWhiteSpace(sqlRoot))
                {
                    ModelState.AddModelError("Input.SqlInitFile", "SQL 文件持久化目录未配置，请配置 Storage:SqlRoot 或 Storage:InstallerRoot。");
                    return Page();
                }

                sqlInitFileName = Path.GetFileName(Input.SqlInitFile.FileName);
                var initDir = Path.Combine(sqlRoot, "init");
                Directory.CreateDirectory(initDir);
                sqlInitTempPath = Path.Combine(initDir, $"{Guid.NewGuid():N}_{sqlInitFileName}");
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
                GeneratedBy = User.Identity?.Name ?? "system",
                GeneratedAt = DateTime.Now,
                IsDeleted = false,
                InstallSqlServer = Input.InstallSqlServer,
                SqlPackageId = sqlPackage?.Id,
                SqlInstanceName = Input.InstallSqlServer ? Input.SqlInstanceName : null,
                SqlSaPasswordProtected = Input.InstallSqlServer && !string.IsNullOrWhiteSpace(Input.SqlSaPassword)
                    ? _protector.Protect(Input.SqlSaPassword)
                    : null,
                SqlFeatures = Input.InstallSqlServer ? Input.SqlFeatures : null,
                SqlTcpPort = Input.InstallSqlServer ? Input.SqlTcpPort : null,
                SqlDatabaseName = Input.InstallSqlServer ? Input.SqlDatabaseName : null,
                SqlInitFileName = Input.InstallSqlServer ? sqlInitFileName : null,
                SqlInitFilePath = Input.InstallSqlServer ? sqlInitTempPath : null
            };

            _db.RelInstallerPackages.Add(rel);
            await _db.SaveChangesAsync();
            await _auditLog.WriteAsync(
                action: "installer_create",
                targetType: "installer",
                targetId: rel.Id,
                httpContext: HttpContext,
                detail: new
                {
                    rel.AppId,
                    rel.FrontReleaseId,
                    rel.BackReleaseId,
                    rel.StartPackageId,
                    rel.PackagePath
                });

            ResultMessage = $"生成成功：{app.AppKey} 安装器包已输出。";
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, $"生成失败：{ex.Message}");
        }

        return Page();
    }

    /// <summary>
    /// 加载页面所有下拉数据。
    /// </summary>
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

    /// <summary>
    /// 解析并检查 manifest 模板路径状态，供页面展示使用。
    /// </summary>
    private void ResolveManifestTemplateStatus()
    {
        var configured = _installerOptions.ManifestTemplatePath?.Trim();
        var defaultPath = Path.Combine(_env.ContentRootPath, "Resources", "install.manifest.template.json");

        if (string.IsNullOrWhiteSpace(configured))
        {
            ManifestTemplatePathResolved = defaultPath;
            ManifestTemplateExists = System.IO.File.Exists(defaultPath);
            return;
        }

        if (Path.IsPathRooted(configured))
        {
            ManifestTemplatePathResolved = configured;
            ManifestTemplateExists = System.IO.File.Exists(configured);
            return;
        }

        var fromContentRoot = Path.GetFullPath(Path.Combine(_env.ContentRootPath, configured));
        if (System.IO.File.Exists(fromContentRoot))
        {
            ManifestTemplatePathResolved = fromContentRoot;
            ManifestTemplateExists = true;
            return;
        }

        var fromCurrent = Path.GetFullPath(configured);
        ManifestTemplatePathResolved = fromCurrent;
        ManifestTemplateExists = System.IO.File.Exists(fromCurrent);
    }

    /// <summary>
    /// 加载指定应用下的版本下拉选项。
    /// </summary>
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

    /// <summary>
    /// 校验并获取指定类型的版本记录。
    /// </summary>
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

    /// <summary>
    /// 加载启动器包下拉选项。
    /// </summary>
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

    /// <summary>
    /// 校验并获取启动器包记录。
    /// </summary>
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

    /// <summary>
    /// 加载 SQL 安装包下拉选项。
    /// </summary>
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

    /// <summary>
    /// 校验并获取 SQL 安装包记录。
    /// </summary>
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

    /// <summary>
    /// 解析 SQL 初始化脚本的持久化根目录。
    /// </summary>
    private string? ResolveSqlRoot()
    {
        if (!string.IsNullOrWhiteSpace(_storage.SqlRoot))
        {
            return _storage.SqlRoot.Trim();
        }

        if (!string.IsNullOrWhiteSpace(_storage.InstallerRoot))
        {
            return Path.Combine(_storage.InstallerRoot.Trim(), "sql");
        }

        return null;
    }

    /// <summary>
    /// 校验字符串是否为合法 JSON。
    /// </summary>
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

    /// <summary>
    /// 返回默认 start.config.json 模板内容。
    /// </summary>
    private static string DefaultStartConfigJson()
    {
        return """
{
  "webViewUrl": "http://127.0.0.1:8082#/",
  "webViewWaitSeconds": 30,
  "processes": [
    {
      "id": "back",
      "path": "BackProgram/Api.exe",
      "autoStart": true,
      "restartOnExit": true,
      "stopOnExit": true
    },
    {
      "id": "front",
      "path": "ForeProgram/nginx.exe",
      "autoStart": true,
      "restartOnExit": true,
      "stopOnExit": true
    }
  ]
}
""".Trim();
    }

    /// <summary>
    /// 根据选择的版本生成 start.config.json。
    /// </summary>
    private static string BuildStartConfigJson(RelRelease front, RelRelease back, RelApp app)
    {
        var url = TryGetWebViewUrl(front.ManifestJson) ?? "http://127.0.0.1:8082#/";
        var payload = new
        {
            webViewUrl = url,
            webViewWaitSeconds = 30,
            processes = new[]
            {
                new
                {
                    id = "back",
                    path = "BackProgram/Api.exe",
                    autoStart = true,
                    restartOnExit = true,
                    stopOnExit = true
                },
                new
                {
                    id = "front",
                    path = "ForeProgram/nginx.exe",
                    autoStart = true,
                    restartOnExit = true,
                    stopOnExit = true
                }
            }
        };

        return JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// 从 manifest 中尝试读取 webViewUrl。
    /// </summary>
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
