using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Infrastructure.Paging;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Security;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Installers;

/// <summary>
/// 安装器包列表页面模型，负责筛选、分页、下载、软删除与重新生成。
/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;
    private readonly InstallerPackageService _installerService;
    private readonly IDataProtector _protector;

    /// <summary>
    /// 初始化安装器包列表页面模型依赖。
    /// </summary>
    public IndexModel(
        ReleaseDbContext db,
        AuditLogService auditLog,
        InstallerPackageService installerService,
        IDataProtectionProvider dataProtectionProvider)
    {
        _db = db;
        _auditLog = auditLog;
        _installerService = installerService;
        _protector = dataProtectionProvider.CreateProtector("CodeReleasePlatform.InstallerSqlPassword");
    }

    [BindProperty(SupportsGet = true)]
    public long? AppId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    [BindProperty(SupportsGet = true)]
    public int PageNo { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public int PageSize { get; set; } = 50;

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }

    public SelectList AppOptions { get; set; } = default!;

    public List<ItemView> Items { get; set; } = new();

    /// <summary>
    /// 安装器包列表行视图模型。
    /// </summary>
    public class ItemView
    {
        public long Id { get; set; }
        public string AppKey { get; set; } = string.Empty;
        public string AppName { get; set; } = string.Empty;
        public string FrontVersion { get; set; } = string.Empty;
        public string BackVersion { get; set; } = string.Empty;
        public string StartVersion { get; set; } = string.Empty;
        public string PackagePath { get; set; } = string.Empty;
        public string? PackageSha256 { get; set; }
        public long? PackageSize { get; set; }
        public System.DateTime GeneratedAt { get; set; }
    }

    /// <summary>
    /// 加载安装器包列表数据。
    /// </summary>
    public async Task OnGetAsync()
    {
        PageNo = PagingHelper.NormalizePageNo(PageNo);
        PageSize = PagingHelper.NormalizePageSize(PageSize);

        var apps = await _db.RelApps
            .AsNoTracking()
            .OrderBy(x => x.AppKey)
            .Select(x => new { x.Id, Display = x.AppKey + " - " + x.Name })
            .ToListAsync();
        AppOptions = new SelectList(apps, "Id", "Display", AppId);

        var query =
            from p in _db.RelInstallerPackages.AsNoTracking()
            join a in _db.RelApps.AsNoTracking() on p.AppId equals a.Id
            join f in _db.RelReleases.AsNoTracking() on p.FrontReleaseId equals f.Id
            join b in _db.RelReleases.AsNoTracking() on p.BackReleaseId equals b.Id
            join s in _db.RelStarterPackages.AsNoTracking() on p.StartPackageId equals s.Id
            where !p.IsDeleted
            select new { p, a, f, b, s };

        if (AppId.HasValue)
        {
            query = query.Where(x => x.p.AppId == AppId.Value);
        }

        if (!string.IsNullOrWhiteSpace(Q))
        {
            var q = Q.Trim();
            query = query.Where(x =>
                x.a.AppKey.Contains(q) ||
                x.a.Name.Contains(q) ||
                x.f.Version.Contains(q) ||
                x.b.Version.Contains(q) ||
                x.s.Name.Contains(q));
        }

        TotalCount = await query.CountAsync();
        TotalPages = PagingHelper.CalculateTotalPages(TotalCount, PageSize);
        PageNo = PagingHelper.ClampPageNo(PageNo, TotalPages);

        Items = await query
            .OrderByDescending(x => x.p.Id)
            .Select(x => new ItemView
            {
                Id = x.p.Id,
                AppKey = x.a.AppKey,
                AppName = x.a.Name,
                FrontVersion = x.f.Version,
                BackVersion = x.b.Version,
                StartVersion = x.s.Name,
                PackagePath = x.p.PackagePath,
                PackageSha256 = x.p.PackageSha256,
                PackageSize = x.p.PackageSize,
                GeneratedAt = x.p.GeneratedAt
            })
            .Skip((PageNo - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();
    }

    /// <summary>
    /// 下载指定安装器包文件。
    /// </summary>
    public async Task<IActionResult> OnGetDownloadAsync(long id)
    {
        var pkg = await _db.RelInstallerPackages
            .AsNoTracking()
            .Include(x => x.App)
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (pkg == null || string.IsNullOrWhiteSpace(pkg.PackagePath))
        {
            return NotFound();
        }

        if (!System.IO.File.Exists(pkg.PackagePath))
        {
            return NotFound();
        }

        var downloadName = $"{pkg.App.AppKey}_installer_{pkg.Id}.exe";
        await _auditLog.WriteAsync(
            action: "installer_download",
            targetType: "installer",
            targetId: pkg.Id,
            httpContext: HttpContext,
            detail: new { pkg.AppId, pkg.PackagePath });
        return PhysicalFile(pkg.PackagePath, "application/octet-stream", downloadName);
    }

    /// <summary>
    /// 软删除指定安装器包记录。
    /// </summary>
    public async Task<IActionResult> OnPostDeleteAsync(long id)
    {
        if (!User.IsInRole(AppRoles.Admin) && !User.IsInRole(AppRoles.Software))
        {
            return Forbid();
        }

        var pkg = await _db.RelInstallerPackages.FirstOrDefaultAsync(x => x.Id == id);
        if (pkg == null)
        {
            return RedirectToPage(new { AppId, Q, PageNo, PageSize });
        }

        pkg.IsDeleted = true;
        await _db.SaveChangesAsync();
        await _auditLog.WriteAsync(
            action: "installer_delete",
            targetType: "installer",
            targetId: pkg.Id,
            httpContext: HttpContext,
            detail: new { pkg.AppId, pkg.PackagePath });
        return RedirectToPage(new { AppId, Q, PageNo, PageSize });
    }

    /// <summary>
    /// 基于已有安装器记录重新生成一个新的安装器包。
    /// </summary>
    public async Task<IActionResult> OnPostRegenerateAsync(long id)
    {
        if (!User.IsInRole(AppRoles.Admin) && !User.IsInRole(AppRoles.Software))
        {
            return Forbid();
        }

        var pkg = await _db.RelInstallerPackages
            .Include(x => x.App)
            .Include(x => x.FrontRelease)
            .Include(x => x.BackRelease)
            .Include(x => x.StartPackage)
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (pkg == null)
        {
            return RedirectToPage(new { AppId, Q, PageNo, PageSize });
        }

        if (!System.IO.File.Exists(pkg.FrontRelease.PackagePath) ||
            !System.IO.File.Exists(pkg.BackRelease.PackagePath) ||
            !System.IO.File.Exists(pkg.StartPackage.PackagePath))
        {
            TempData["InstallerError"] = "重新生成失败：前端包、后端包或启动器包文件不存在。";
            return RedirectToPage(new { AppId, Q, PageNo, PageSize });
        }

        JsonObject manifestNode;
        try
        {
            manifestNode = string.IsNullOrWhiteSpace(pkg.ManifestJson)
                ? new JsonObject()
                : JsonNode.Parse(pkg.ManifestJson) as JsonObject ?? new JsonObject();
        }
        catch (System.Exception ex)
        {
            TempData["InstallerError"] = $"重新生成失败：安装器清单格式不正确。{ex.Message}";
            return RedirectToPage(new { AppId, Q, PageNo, PageSize });
        }

        var installManifest = manifestNode["installManifest"] as JsonObject;
        var items = installManifest?["items"] as JsonArray;
        var manifestContainsSql = items != null && items.Any(x =>
            x is JsonObject obj &&
            string.Equals(obj["type"]?.GetValue<string>(), "sqlserver", System.StringComparison.OrdinalIgnoreCase));
        if (manifestContainsSql && !pkg.InstallSqlServer)
        {
            TempData["InstallerError"] = "该安装器是历史 SQL 安装包，缺少已持久化的 SQL 参数，请在生成页重新选择 SQL 参数后生成。";
            return RedirectToPage(new { AppId, Q, PageNo, PageSize });
        }

        RelSqlPackage? sqlPackage = null;
        string? sqlSaPassword = null;
        if (pkg.InstallSqlServer)
        {
            if (!pkg.SqlPackageId.HasValue)
            {
                TempData["InstallerError"] = "重新生成失败：SQL 安装包参数未保存。";
                return RedirectToPage(new { AppId, Q, PageNo, PageSize });
            }

            sqlPackage = await _db.RelSqlPackages
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == pkg.SqlPackageId.Value && !x.IsDeleted && x.IsEnabled);
            if (sqlPackage == null)
            {
                TempData["InstallerError"] = "重新生成失败：SQL 安装包不存在或已禁用。";
                return RedirectToPage(new { AppId, Q, PageNo, PageSize });
            }

            if (!System.IO.File.Exists(sqlPackage.PackagePath))
            {
                TempData["InstallerError"] = "重新生成失败：SQL 安装包文件不存在。";
                return RedirectToPage(new { AppId, Q, PageNo, PageSize });
            }

            if (string.IsNullOrWhiteSpace(pkg.SqlSaPasswordProtected))
            {
                TempData["InstallerError"] = "重新生成失败：SQL SA 密码未保存，请到生成页重新生成一次。";
                return RedirectToPage(new { AppId, Q, PageNo, PageSize });
            }

            try
            {
                sqlSaPassword = _protector.Unprotect(pkg.SqlSaPasswordProtected);
            }
            catch (System.Exception ex)
            {
                TempData["InstallerError"] = $"重新生成失败：SQL SA 密码解密失败。{ex.Message}";
                return RedirectToPage(new { AppId, Q, PageNo, PageSize });
            }

            if (!string.IsNullOrWhiteSpace(pkg.SqlInitFilePath) && !System.IO.File.Exists(pkg.SqlInitFilePath))
            {
                TempData["InstallerError"] = "重新生成失败：SQL 初始化脚本文件不存在。";
                return RedirectToPage(new { AppId, Q, PageNo, PageSize });
            }
        }

        var startConfigJson = manifestNode["startConfig"]?.ToJsonString() ?? "{}";
        var installRootName = installManifest?["installRootName"]?.GetValue<string>() ?? pkg.App.AppKey;
        var shortcutTitle = pkg.App.Name;
        if (items != null)
        {
            foreach (var item in items)
            {
                if (item is JsonObject obj &&
                    string.Equals(obj["id"]?.GetValue<string>(), "shortcut", System.StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(obj["title"]?.GetValue<string>()))
                {
                    shortcutTitle = obj["title"]!.GetValue<string>();
                }
            }
        }

        try
        {
            var result = await _installerService.BuildAsync(new InstallerBuildRequest
            {
                AppKey = pkg.App.AppKey,
                FrontPackagePath = pkg.FrontRelease.PackagePath,
                BackPackagePath = pkg.BackRelease.PackagePath,
                StartPackagePath = pkg.StartPackage.PackagePath,
                StartConfigJson = startConfigJson,
                InstallRootName = installRootName,
                ShortcutTitle = shortcutTitle,
                InstallSqlServer = pkg.InstallSqlServer,
                SqlPackagePath = sqlPackage?.PackagePath,
                SqlPackageName = sqlPackage?.Name,
                SqlInstanceName = pkg.SqlInstanceName,
                SqlSaPassword = sqlSaPassword,
                SqlFeatures = pkg.SqlFeatures,
                SqlTcpPort = pkg.SqlTcpPort,
                SqlDatabaseName = pkg.SqlDatabaseName,
                SqlInitSqlFilePath = pkg.SqlInitFilePath,
                SqlInitSqlFileName = pkg.SqlInitFileName
            }, HttpContext.RequestAborted);

            var manifest = new JsonObject
            {
                ["installManifest"] = JsonNode.Parse(result.ManifestJson),
                ["startConfig"] = JsonNode.Parse(startConfigJson)
            };

            var rel = new Models.RelInstallerPackage
            {
                AppId = pkg.AppId,
                FrontReleaseId = pkg.FrontReleaseId,
                BackReleaseId = pkg.BackReleaseId,
                StartPackageId = pkg.StartPackageId,
                ManifestJson = manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
                PackagePath = result.PackagePath,
                PackageSha256 = result.PackageSha256,
                PackageSize = result.PackageSize,
                GeneratedBy = User.Identity?.Name ?? "system",
                GeneratedAt = System.DateTime.Now,
                IsDeleted = false,
                InstallSqlServer = pkg.InstallSqlServer,
                SqlPackageId = pkg.SqlPackageId,
                SqlInstanceName = pkg.SqlInstanceName,
                SqlSaPasswordProtected = pkg.SqlSaPasswordProtected,
                SqlFeatures = pkg.SqlFeatures,
                SqlTcpPort = pkg.SqlTcpPort,
                SqlDatabaseName = pkg.SqlDatabaseName,
                SqlInitFileName = pkg.SqlInitFileName,
                SqlInitFilePath = pkg.SqlInitFilePath
            };

            _db.RelInstallerPackages.Add(rel);
            await _db.SaveChangesAsync();

            await _auditLog.WriteAsync(
                action: "installer_regenerate",
                targetType: "installer",
                targetId: rel.Id,
                httpContext: HttpContext,
                detail: new { sourceInstallerId = pkg.Id, rel.AppId, rel.PackagePath });

            TempData["InstallerMessage"] = "安装器已重新生成。";
        }
        catch (System.Exception ex)
        {
            TempData["InstallerError"] = $"重新生成失败：{ex.Message}";
        }

        return RedirectToPage(new { AppId, Q, PageNo, PageSize });
    }
}
